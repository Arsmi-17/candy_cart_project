using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// The kit's popIn: scale up from small with an overshoot and a little untwist, used for the
    /// prompt plate (motion.promptInSec) and anything else that should land like a slapped sticker.
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Sticker Pop")]
    public sealed class StickerPop : MonoBehaviour
    {
        [SerializeField] private float seconds = 0.35f;
        [SerializeField] private float fromScale = 0.6f;
        [SerializeField] private float fromTwistDegrees = -6f;
        [SerializeField] private bool playOnEnable = true;

        private float _t = -1f;
        private float _restAngle;
        private bool _captured;

        private void OnEnable()
        {
            if (!_captured) { _restAngle = transform.localEulerAngles.z; _captured = true; }
            if (playOnEnable) Play();
        }

        private void OnDisable()
        {
            _t = -1f;
            transform.localScale = Vector3.one;
            if (_captured) transform.localRotation = Quaternion.Euler(0f, 0f, _restAngle);
        }

        public void Play()
        {
            if (!_captured) { _restAngle = transform.localEulerAngles.z; _captured = true; }
            _t = 0f;
            Step(0f);
        }

        private void Update()
        {
            if (_t < 0f) return;
            _t += Time.unscaledDeltaTime;
            float k = seconds <= 0f ? 1f : Mathf.Clamp01(_t / seconds);
            Step(k);
            if (k >= 1f) _t = -1f;
        }

        private void Step(float k)
        {
            // cubic-bezier(.2,1.6,.4,1) is an overshoot ease-out; this back-ease is its close cousin.
            const float c = 2.2f;
            float e = 1f + (c + 1f) * Mathf.Pow(k - 1f, 3f) + c * Mathf.Pow(k - 1f, 2f);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(fromScale, 1f, e);
            transform.localRotation = Quaternion.Euler(0f, 0f, _restAngle + Mathf.LerpUnclamped(fromTwistDegrees, 0f, e));
        }
    }
}
