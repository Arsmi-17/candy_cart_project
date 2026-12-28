using UnityEngine;
using TMPro;

namespace CandyKart.Data
{
    /// <summary>
    /// The Sticker Pop design tokens, as an asset. Screens read their colours and
    /// font from here rather than hard-coding hex values, so a restyle is one file.
    /// Values mirror the UI kit's Foundations artboard.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/UI Theme", fileName = "UITheme")]
    public sealed class UITheme : ScriptableObject
    {
        [Header("Type")]
        [Tooltip("Lilita One once it is imported; falls back to LiberationSans SDF.")]
        [SerializeField] private TMP_FontAsset displayFont;

        [Header("Core palette")]
        [SerializeField] private Color ink = Hex(0x1E1A2E);
        [SerializeField] private Color cream = Hex(0xFFF1C9);
        [SerializeField] private Color card = Hex(0xFFF8E1);
        [SerializeField] private Color paper = Color.white;

        [Header("Candy palette")]
        [SerializeField] private Color candyPink = Hex(0xFF4D8D);
        [SerializeField] private Color bubblegum = Hex(0xFF8FBE);
        [SerializeField] private Color sunshine = Hex(0xFFD43B);
        [SerializeField] private Color lemon = Hex(0xFFE14D);
        [SerializeField] private Color aqua = Hex(0x2EC5FF);
        [SerializeField] private Color mint = Hex(0x43D9AD);
        [SerializeField] private Color violet = Hex(0x7B61FF);
        [SerializeField] private Color lilac = Hex(0xA592FF);
        [SerializeField] private Color orange = Hex(0xFF8A3D);
        [SerializeField] private Color berry = Hex(0xC2005F);
        [SerializeField] private Color ice = Hex(0xBDEBFF);
        [SerializeField] private Color disabled = Hex(0xD9D3C3);
        [SerializeField] private Color alert = Hex(0xE0194F);

        [Header("Elevation")]
        [Tooltip("Sticker drop shadow: offset in reference pixels and its opacity.")]
        [SerializeField] private Vector2 shadowOffset = new Vector2(3f, -5f);
        [SerializeField, Range(0f, 1f)] private float shadowOpacity = 0.3f;
        [SerializeField] private Vector2 modalShadowOffset = new Vector2(4f, -8f);
        [SerializeField, Range(0f, 1f)] private float modalShadowOpacity = 0.4f;

        [Header("Button feel")]
        [Tooltip("How far a pressed sticker sinks, in reference pixels.")]
        [SerializeField] private float pressSink = 4f;
        [SerializeField] private float pressScale = 0.97f;
        [SerializeField] private float hoverLift = 4f;
        [SerializeField] private float transitionSeconds = 0.12f;

        public TMP_FontAsset DisplayFont => displayFont;
        public Color Ink => ink;
        public Color Cream => cream;
        public Color Card => card;
        public Color Paper => paper;
        public Color CandyPink => candyPink;
        public Color Bubblegum => bubblegum;
        public Color Sunshine => sunshine;
        public Color Lemon => lemon;
        public Color Aqua => aqua;
        public Color Mint => mint;
        public Color Violet => violet;
        public Color Lilac => lilac;
        public Color Orange => orange;
        public Color Berry => berry;
        public Color Ice => ice;
        public Color Disabled => disabled;
        public Color Alert => alert;
        public Vector2 ShadowOffset => shadowOffset;
        public Color ShadowColor => new Color(ink.r, ink.g, ink.b, shadowOpacity);
        public Vector2 ModalShadowOffset => modalShadowOffset;
        public Color ModalShadowColor => new Color(ink.r, ink.g, ink.b, modalShadowOpacity);
        public float PressSink => pressSink;
        public float PressScale => pressScale;
        public float HoverLift => hoverLift;
        public float TransitionSeconds => transitionSeconds;

        private static Color Hex(int rgb) => new Color(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            1f);
    }
}
