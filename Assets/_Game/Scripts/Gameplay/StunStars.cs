using UnityEngine;
using CandyKart.Core;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// The ring of stars that circles over the kart while it is stunned.
    ///
    /// Like every other effect in this project the stars are real child sprites authored
    /// in the scene, not particles and not spawned at runtime. They are switched on when
    /// the run enters <see cref="GameState.Crashing"/> and faded out again when it leaves,
    /// which is the beat the game over card waits for.
    ///
    /// The orbit is an ellipse rather than a circle, and a star on the far side of it is
    /// dimmed and shrunk. That is what sells a flat sprite as going round the kart's head.
    /// </summary>
    public sealed class StunStars : MonoBehaviour
    {
        [Header("Pieces")]
        [Tooltip("Star sprites authored as children. They are spread evenly round the orbit.")]
        [SerializeField] private SpriteRenderer[] stars = new SpriteRenderer[0];

        [Header("Orbit")]
        [Tooltip("Half-width of the ring, in world units.")]
        [SerializeField] private float radius = 0.62f;

        [Tooltip("How flat the ring is. 1 would be a circle seen head on.")]
        [SerializeField, Range(0.05f, 1f)] private float flatten = 0.3f;

        [SerializeField] private float turnsPerSecond = 0.8f;

        [Tooltip("How much smaller a star gets at the back of the orbit.")]
        [SerializeField, Range(0f, 0.9f)] private float depthShrink = 0.45f;

        [Tooltip("Size of a star at the front of the orbit, as a multiplier on its sprite.")]
        [SerializeField] private float starScale = 0.55f;

        [Header("Feel")]
        [Tooltip("Seconds the ring takes to fade up as the kart is hit, and back down after.")]
        [SerializeField] private float fadeSeconds = 0.18f;

        [Tooltip("Degrees per second each star spins about its own centre.")]
        [SerializeField] private float selfSpin = 220f;

        private float _orbit;
        private float _fade;
        private bool _stunned;

        private void Awake() => ApplyFade(0f);

        private void OnEnable()
        {
            GameEvents.StateChanged += OnStateChanged;
            GameManager game = GameManager.Instance;
            _stunned = game != null && game.State == GameState.Crashing;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Crashing && from != GameState.Crashing) _orbit = 0f;
            _stunned = to == GameState.Crashing;
        }

        private void Update()
        {
            float step = fadeSeconds <= 0f ? 1f : Time.deltaTime / fadeSeconds;
            float wanted = _stunned ? 1f : 0f;
            float faded = Mathf.MoveTowards(_fade, wanted, step);

            // Nothing to do only once the ring is fully down and has been applied that way.
            bool wasDown = _fade <= 0f;
            _fade = faded;
            if (!_stunned && wasDown && faded <= 0f) return;

            if (_stunned) _orbit += Time.deltaTime * turnsPerSecond;

            ApplyFade(_fade);
        }

        private void ApplyFade(float fade)
        {
            if (stars.Length == 0) return;

            bool visible = fade > 0.001f;

            for (int i = 0; i < stars.Length; i++)
            {
                SpriteRenderer star = stars[i];
                if (star == null) continue;

                if (star.enabled != visible) star.enabled = visible;
                if (!visible) continue;

                float angle = (_orbit + i / (float)stars.Length) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                Transform t = star.transform;
                t.localPosition = new Vector3(cos * radius, sin * radius * flatten, 0f);

                // sin runs -1 at the front of the orbit to +1 at the back.
                float depth = (sin + 1f) * 0.5f;
                float size = Mathf.Lerp(1f, 1f - depthShrink, depth);
                t.localScale = Vector3.one * (starScale * size * fade);
                t.localRotation = Quaternion.Euler(0f, 0f, _orbit * selfSpin);

                Color c = star.color;
                c.a = fade * Mathf.Lerp(1f, 0.45f, depth);
                star.color = c;
            }
        }
    }
}
