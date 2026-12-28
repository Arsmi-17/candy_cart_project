using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Loops a UI Image through rendered frames (the menu and game-over kart heroes).
    /// Runs on unscaled time so it keeps moving while the game is paused or slowed.
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Image Frame Animator")]
    [RequireComponent(typeof(Image))]
    public sealed class ImageFrameAnimator : MonoBehaviour
    {
        [Tooltip("The loop, in order.")]
        [SerializeField] private Sprite[] frames;

        [Tooltip("Frames per second.")]
        [SerializeField] private float fps = 12f;

        private Image _image;
        private float _clock;

        private void Awake() => _image = GetComponent<Image>();

        private void OnEnable() => _clock = 0f;

        private void Update()
        {
            if (frames == null || frames.Length == 0 || _image == null) return;
            _clock = Mathf.Repeat(_clock + Time.unscaledDeltaTime * fps, frames.Length);
            Sprite next = frames[Mathf.Min((int)_clock, frames.Length - 1)];
            if (next != null && _image.sprite != next) _image.sprite = next;
        }
    }
}
