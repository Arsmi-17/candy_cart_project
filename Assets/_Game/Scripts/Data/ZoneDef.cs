using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// A themed stretch of road. Every ten gates the run moves to the next zone and
    /// <see cref="CandyKart.Gameplay.ZoneDresser"/> repaints the world from one of these.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Zone", fileName = "Zone_")]
    public sealed class ZoneDef : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string zoneName = "CANDYLAND";
        [Tooltip("Colour of the transition banner that announces this zone.")]
        [SerializeField] private Color bannerColor = new Color(0.878f, 0.098f, 0.372f);

        [Header("Sky")]
        [SerializeField] private Color skyTop = new Color(0.435f, 0.827f, 1f);
        [SerializeField] private Color skyHorizon = new Color(1f, 0.918f, 0.957f);
        [Tooltip("Three rolling hills behind the horizon, far to near.")]
        [SerializeField] private Color[] hillColors = new Color[3];

        [Header("Ground and road")]
        [SerializeField] private Color ground = new Color(0.373f, 0.878f, 0.659f);
        [Tooltip("The two alternating road tile shades that make the checker.")]
        [SerializeField] private Color roadDark = new Color(0.42f, 0.227f, 0.165f);
        [SerializeField] private Color roadLight = new Color(0.478f, 0.271f, 0.2f);
        [Tooltip("Kerb stripe colour that alternates with white down the road edge.")]
        [SerializeField] private Color kerb = new Color(1f, 0.302f, 0.553f);
        [SerializeField] private Color laneDash = new Color(1f, 0.831f, 0.231f);

        [Header("Scenery")]
        [Tooltip("Lollipop head colours picked at random for roadside trees.")]
        [SerializeField] private Color[] lollipopColors = new Color[4];

        public string ZoneName => zoneName;
        public Color BannerColor => bannerColor;
        public Color SkyTop => skyTop;
        public Color SkyHorizon => skyHorizon;
        public Color[] HillColors => hillColors;
        public Color Ground => ground;
        public Color RoadDark => roadDark;
        public Color RoadLight => roadLight;
        public Color Kerb => kerb;
        public Color LaneDash => laneDash;
        public Color[] LollipopColors => lollipopColors;

        public Color RoadShade(bool odd) => odd ? roadLight : roadDark;

        public Color RandomLollipop(System.Random rng)
        {
            if (lollipopColors == null || lollipopColors.Length == 0) return Color.white;
            return lollipopColors[rng.Next(lollipopColors.Length)];
        }
    }
}
