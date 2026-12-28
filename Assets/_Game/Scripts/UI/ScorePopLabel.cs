using System.Collections;
using TMPro;
using UnityEngine;

namespace CandyKart.UI
{
    /// <summary>
    /// The little "+1" that floats off the score badge. One reusable label rather
    /// than a pool, because only one can be in flight at the pace the game awards them.
    /// </summary>
    public sealed class ScorePopLabel : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private RectTransform rect;

        [Tooltip("How far it drifts up, in reference pixels.")]
        [SerializeField] private float riseDistance = 60f;

        [SerializeField] private float seconds = 0.75f;

        private Coroutine _playing;
        private Vector2 _home;

        private void Awake()
        {
            if (rect == null) rect = transform as RectTransform;
            if (label == null) label = GetComponentInChildren<TMP_Text>();
            if (rect != null) _home = rect.anchoredPosition;
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Plays from where the label was authored rather than from a point in the world, in
        /// the given colour. Used for the grade shout (PERFECT!), which has a fixed home.
        /// </summary>
        public void PlayInPlace(string text, Color colour)
        {
            if (rect == null || label == null) return;

            gameObject.SetActive(true);
            label.text = text;
            label.color = colour;
            rect.anchoredPosition = _home;

            if (_playing != null) StopCoroutine(_playing);
            _playing = StartCoroutine(Rise());
        }

        /// <summary>Shows <paramref name="text"/> drifting up from a world-space point.</summary>
        public void Play(string text, Vector3 worldPosition)
        {
            if (rect == null || label == null) return;

            gameObject.SetActive(true);
            label.text = text;
            rect.position = worldPosition;

            if (_playing != null) StopCoroutine(_playing);
            _playing = StartCoroutine(Rise());
        }

        private IEnumerator Rise()
        {
            Vector2 start = rect.anchoredPosition;
            Color colour = label.color;
            float elapsed = 0f;

            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);

                rect.anchoredPosition = start + Vector2.up * (riseDistance * t);
                colour.a = 1f - t * t;
                label.color = colour;

                yield return null;
            }

            colour.a = 1f;
            label.color = colour;
            gameObject.SetActive(false);
            _playing = null;
        }
    }
}
