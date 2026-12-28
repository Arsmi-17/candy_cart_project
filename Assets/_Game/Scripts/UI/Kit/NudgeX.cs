using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>Side-to-side nudge on the tutorial tip (motion.tutorialNudge).</summary>
    [AddComponentMenu("Candy Kart/Kit/Nudge X")]
    public sealed class NudgeX : MonoBehaviour
    {
        [SerializeField] private float periodSeconds = 1f;
        [SerializeField] private float pixels = 10f;

        private RectTransform _rect;
        private float _restX;

        private void OnEnable()
        {
            _rect = transform as RectTransform;
            if (_rect != null) _restX = _rect.anchoredPosition.x;
        }

        private void OnDisable()
        {
            if (_rect == null) return;
            Vector2 p = _rect.anchoredPosition; p.x = _restX; _rect.anchoredPosition = p;
        }

        private void Update()
        {
            if (_rect == null || periodSeconds <= 0f) return;
            Vector2 p = _rect.anchoredPosition;
            p.x = _restX + Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / periodSeconds) * pixels;
            _rect.anchoredPosition = p;
        }
    }
}
