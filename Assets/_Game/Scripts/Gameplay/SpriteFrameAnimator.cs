using UnityEngine;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Flips a SpriteRenderer through a looping set of frames (the kart's rendered idle-drive loop:
    /// rolling tread, head bob, waving arm). Allocation-free; the owner decides when it plays.
    /// </summary>
    [AddComponentMenu("Candy Kart/Sprite Frame Animator")]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteFrameAnimator : MonoBehaviour
    {
        [Tooltip("The loop, in order. Frame 0 is shown while stopped.")]
        [SerializeField] private Sprite[] frames;

        [Tooltip("Frames per second at a speed scale of 1.")]
        [SerializeField] private float fps = 12f;

        [SerializeField] private bool playing = true;

        private SpriteRenderer _renderer;
        private float _clock;

        /// <summary>Whether the loop advances. Stopping holds the current frame.</summary>
        public bool Playing { get => playing; set => playing = value; }

        /// <summary>Multiplier on fps, e.g. so the wheels turn faster as the run speeds up.</summary>
        public float SpeedScale { get; set; } = 1f;

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        /// <summary>Swaps the loop (another kart body), keeping the phase.</summary>
        public void SetFrames(Sprite[] next)
        {
            if (next == null || next.Length == 0 || next == frames) return;
            frames = next;
            _clock = Mathf.Repeat(_clock, frames.Length);
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            Sprite now = frames[Mathf.Min((int)_clock, frames.Length - 1)];
            if (_renderer != null && now != null) _renderer.sprite = now;
        }

        private void Update()
        {
            if (!playing || frames == null || frames.Length == 0 || _renderer == null) return;

            _clock = Mathf.Repeat(_clock + Time.deltaTime * fps * SpeedScale, frames.Length);
            Sprite next = frames[Mathf.Min((int)_clock, frames.Length - 1)];
            if (next != null && _renderer.sprite != next) _renderer.sprite = next;
        }
    }
}
