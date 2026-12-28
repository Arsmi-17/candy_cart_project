using System;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// The art of every kart body (Tools/kart3d): its drive loop for the road, and its two hero
    /// layers for the screens, plus the driver loops every body shares. The shop item with the
    /// same id (ShopCatalog, category Kart) carries the price and the perk; this carries pictures.
    /// Filled by KartFxBuilder from Art/Sprites/Kart.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Kart Body Set", fileName = "KartBodySet")]
    public sealed class KartBodySet : ScriptableObject
    {
        [Serializable]
        public sealed class BodyArt
        {
            [Tooltip("The body's shop item id, e.g. body_scooter.")]
            public string id;
            [Tooltip("The idle-drive loop on the road (rider included), in order.")]
            public Sprite[] driveFrames = Array.Empty<Sprite>();
            [Tooltip("Hero: the kart alone, with its sticker border. Drawn under the driver.")]
            public Sprite heroBack;
            [Tooltip("Hero: only where the kart hides the rider. Drawn over the driver.")]
            public Sprite heroFront;
        }

        [SerializeField] private BodyArt[] bodies = Array.Empty<BodyArt>();

        [Header("Hero driver (shared by every body)")]
        [SerializeField] private Sprite[] driverHappy = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] driverDizzy = Array.Empty<Sprite>();

        [Header("Hero layout (Tools/kart3d/.../hero_layout.json)")]
        [Tooltip("Where the old camera hop and roll pivot, as a fraction of the hero artboard.")]
        [SerializeField] private Vector2 heroPivot = new Vector2(0.5f, 0.5f);
        [Tooltip("Height of the happy hop, in artboard pixels.")]
        [SerializeField] private float heroHopPx = 4f;
        [Tooltip("Width of the driver's sticker border, in artboard pixels.")]
        [SerializeField] private float heroBorderPx = 9f;
        [Tooltip("The hero artboard, in pixels.")]
        [SerializeField] private Vector2 heroCanvas = new Vector2(576, 528);

        public Vector2 HeroPivot => heroPivot;
        public float HeroHopPx => heroHopPx;
        public float HeroBorderPx => heroBorderPx;
        public Vector2 HeroCanvas => heroCanvas;

        /// <summary>The body's art; an unknown id gets the starter tub's, never nothing.</summary>
        public BodyArt Find(string id)
        {
            if (bodies == null || bodies.Length == 0) return null;
            BodyArt starter = null;
            foreach (BodyArt b in bodies)
            {
                if (b == null) continue;
                if (b.id == id) return b;
                if (b.id == StarterItems.Kart) starter = b;
            }
            return starter ?? bodies[0];
        }

        public Sprite[] Driver(bool dizzy) => dizzy ? driverDizzy : driverHappy;

        /// <summary>Builders fill the set through this.</summary>
        public void SetContent(BodyArt[] newBodies, Sprite[] happy, Sprite[] dizzy,
                               Vector2 pivot, float hopPx, float borderPx, Vector2 canvas)
        {
            bodies = newBodies ?? Array.Empty<BodyArt>();
            driverHappy = happy ?? Array.Empty<Sprite>();
            driverDizzy = dizzy ?? Array.Empty<Sprite>();
            heroPivot = pivot;
            heroHopPx = hopPx;
            heroBorderPx = borderPx;
            heroCanvas = canvas;
        }
    }
}
