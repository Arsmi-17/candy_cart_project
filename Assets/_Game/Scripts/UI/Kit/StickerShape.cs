using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Gives a sliced rounded-rect <see cref="Image"/> an exact corner radius in reference
    /// pixels, whatever size its rect ends up.
    ///
    /// Every sticker layer - shadow, white die-cut border, coloured face, selection ring - is
    /// the same 9-slice sprite. The radius is set by scaling the slice border through
    /// <see cref="Image.pixelsPerUnitMultiplier"/>, so one sprite serves every radius in the
    /// spec, and a pill stays a pill when a responsive layout makes it taller.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    [AddComponentMenu("Candy Kart/Kit/Sticker Shape")]
    public sealed class StickerShape : MonoBehaviour
    {
        [Tooltip("Corner radius in reference pixels. Zero or less means a pill: half the shorter side.")]
        [SerializeField] private float radius = -1f;

        [Tooltip("Added to the radius after it is resolved. The face sits inside the outline, so its " +
                 "radius is the outer radius minus the outline; the selection ring sits outside it.")]
        [SerializeField] private float radiusOffset;

        [Tooltip("Optional radius used while the landscape composition is up. Negative = same as portrait.")]
        [SerializeField] private float landscapeRadius = float.NaN;

        private Image _image;
        private RectTransform _rect;

        public float Radius
        {
            get => radius;
            set { radius = value; Apply(); }
        }

        public float RadiusOffset
        {
            get => radiusOffset;
            set { radiusOffset = value; Apply(); }
        }

        private void OnEnable()
        {
            ResponsiveSwitcher.OrientationChanged += OnOrientation;
            Apply();
        }

        private void OnDisable() => ResponsiveSwitcher.OrientationChanged -= OnOrientation;

        private void OnOrientation(ScreenOrientationMode _) => Apply();

        private void OnRectTransformDimensionsChange() => Apply();

#if UNITY_EDITOR
        private void OnValidate() => Apply();
#endif

        public void Apply()
        {
            if (_image == null) _image = GetComponent<Image>();
            if (_rect == null) _rect = transform as RectTransform;
            if (_image == null || _rect == null || _image.sprite == null) return;

            float border = _image.sprite.border.x;
            if (border <= 0f) return;

            float r = radius;
            if (!float.IsNaN(landscapeRadius) && landscapeRadius >= 0f &&
                ResponsiveSwitcher.CurrentMode == ScreenOrientationMode.Landscape)
                r = landscapeRadius;

            Vector2 size = _rect.rect.size;
            if (r <= 0f) r = Mathf.Min(size.x, size.y) * 0.5f - radiusOffset;
            r = Mathf.Max(1f, r + radiusOffset);

            // Canvas reference px per unit and sprite px per unit are both 100 in this project.
            float multiplier = border / r;
            if (!Mathf.Approximately(_image.pixelsPerUnitMultiplier, multiplier))
            {
                _image.pixelsPerUnitMultiplier = multiplier;
                _image.SetVerticesDirty();
            }
        }
    }
}
