using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Bobs each child letter of the logotype in turn (design-tokens motion.logoBob): a lift and a
    /// small rock, staggered along the word so it ripples.
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Logo Bob")]
    public sealed class LogoBob : MonoBehaviour
    {
        [SerializeField] private float periodSeconds = 1.5f;
        [SerializeField] private float staggerPerLetterSeconds = 0.12f;
        [SerializeField] private float liftPixels = 10f;
        [SerializeField] private float rotateDegrees = 4f;

        [Tooltip("Letters, in reading order. Their authored positions are the rest pose.")]
        [SerializeField] private RectTransform[] letters = new RectTransform[0];

        private Vector2[] _rest;
        private float[] _restAngle;

        private void Awake()
        {
            _rest = new Vector2[letters.Length];
            _restAngle = new float[letters.Length];
            for (int i = 0; i < letters.Length; i++)
            {
                if (letters[i] == null) continue;
                _rest[i] = letters[i].anchoredPosition;
                _restAngle[i] = letters[i].localEulerAngles.z;
            }
        }

        private void Update()
        {
            if (periodSeconds <= 0f) return;
            for (int i = 0; i < letters.Length; i++)
            {
                if (letters[i] == null) continue;
                float phase = (Time.unscaledTime - i * staggerPerLetterSeconds) * Mathf.PI * 2f / periodSeconds;
                float s = Mathf.Sin(phase);
                letters[i].anchoredPosition = _rest[i] + Vector2.up * (Mathf.Max(0f, s) * liftPixels);
                letters[i].localRotation = Quaternion.Euler(0f, 0f, _restAngle[i] + Mathf.Cos(phase) * rotateDegrees * 0.5f);
            }
        }
    }
}
