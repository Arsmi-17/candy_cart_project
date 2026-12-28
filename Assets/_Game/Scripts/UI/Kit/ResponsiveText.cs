using TMPro;
using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Font size per composition. The spec gives most labels two sizes (portrait / landscape), and a
    /// <see cref="ResponsiveRect"/> only carries the rect, so the text size rides along here.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("Candy Kart/Kit/Responsive Text")]
    public sealed class ResponsiveText : MonoBehaviour
    {
        [SerializeField] private float portraitSize = 20f;
        [SerializeField] private float landscapeSize = 24f;

        private TMP_Text _text;

        private void OnEnable()
        {
            ResponsiveSwitcher.OrientationChanged += Apply;
            Apply(ResponsiveSwitcher.CurrentMode);
        }

        private void OnDisable() => ResponsiveSwitcher.OrientationChanged -= Apply;

        private void Apply(ScreenOrientationMode mode)
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (_text == null) return;
            _text.fontSize = mode == ScreenOrientationMode.Landscape ? landscapeSize : portraitSize;
        }
    }
}
