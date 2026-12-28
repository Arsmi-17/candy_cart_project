using TMPro;
using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Sizes a pill or chip to its content - padding, optional icon, label, padding - the way the
    /// mockups' CSS <c>padding: 0 14px</c> does, keeping the rect's pivot where it is. A coin chip
    /// on the left grows to the right; a BEST pill on the right grows to the left.
    ///
    /// A layout group on the root would also rearrange the sticker's shadow and border layers,
    /// which is why this measures instead.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("Candy Kart/Kit/Sticker Auto Width")]
    public sealed class StickerAutoWidth : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private RectTransform icon;
        [SerializeField] private RectTransform extra;
        [SerializeField] private float padding = 14f;
        [SerializeField] private float spacing = 8f;
        [SerializeField] private float minWidth;

        private RectTransform _rect;
        private float _lastWidth = -1f;

        private void OnEnable() => _lastWidth = -1f;

        private void LateUpdate() => Fit();

        public void Fit()
        {
            if (_rect == null) _rect = transform as RectTransform;
            if (_rect == null) return;

            float w = padding * 2f;
            int parts = 0;
            if (icon != null && icon.gameObject.activeSelf) { w += icon.rect.width; parts++; }
            if (label != null && label.gameObject.activeSelf && !string.IsNullOrEmpty(label.text))
            {
                w += label.GetPreferredValues(label.text).x;
                parts++;
            }
            if (extra != null && extra.gameObject.activeSelf) { w += extra.rect.width; parts++; }
            if (parts > 1) w += spacing * (parts - 1);
            w = Mathf.Max(w, minWidth, _rect.rect.height);

            if (Mathf.Abs(w - _lastWidth) < 0.5f && Mathf.Abs(_rect.rect.width - w) < 0.5f) return;
            _lastWidth = w;

            // Keep the pivot fixed: sizeDelta only works for point anchors, which every chip uses.
            if (_rect.anchorMin.x == _rect.anchorMax.x)
            {
                Vector2 size = _rect.sizeDelta;
                size.x = w;
                _rect.sizeDelta = size;
            }
        }
    }
}
