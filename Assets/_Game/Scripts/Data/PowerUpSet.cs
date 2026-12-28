using System;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>The five power-ups (Docs/PRODUCTION_PLAN.md 3.3). Order is the HUD's stacking order.</summary>
    public enum PowerUpKind
    {
        /// <summary>Sprinkle Shield: absorbs one wrong gate; the streak and combo survive.</summary>
        Shield,
        /// <summary>Taffy Time: the road slows for a while.</summary>
        Taffy,
        /// <summary>Coin Magnet: gumdrops in every lane come to the kart.</summary>
        Magnet,
        /// <summary>Double Coins: every coin counts twice.</summary>
        Double,
        /// <summary>Truth Specs: the ink stops lying; signs already on the road are put right.</summary>
        Specs,
    }

    /// <summary>
    /// Everything about the things that ride the road between gate rows: the power-up pickups
    /// and the gumdrop coin trails. What each power-up does, how long it lasts, how often the
    /// road deals one, and where. Tuning is an inspector job; nothing here needs a recompile.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Power-Up Set", fileName = "PowerUpSet")]
    public sealed class PowerUpSet : ScriptableObject
    {
        public const int KindCount = 5;

        [Serializable]
        public sealed class PowerUpDef
        {
            public PowerUpKind kind;
            [Tooltip("Shouted on pickup, in the grade spot (\"SHIELD!\").")]
            public string shout = "POWER UP!";
            [Tooltip("Badge sprite: the pickup on the road and the HUD timer icon.")]
            public Sprite icon;
            [Tooltip("Colour of the shout.")]
            public Color colour = Color.white;
            [Tooltip("Seconds it lasts. The shield ignores this: it lasts until it is used.")]
            [Min(0f)] public float duration = 8f;
            [Tooltip("Relative chance of being the one dealt.")]
            [Min(0f)] public float weight = 1f;
            [Tooltip("Not dealt before this many gates (Truth Specs is useless before the ink lies).")]
            [Min(0)] public int fromGates;
        }

        [Header("Power-ups")]
        [SerializeField] private PowerUpDef[] powerUps = Array.Empty<PowerUpDef>();

        [Tooltip("No pickups before this many gates: the first gates are for learning to read.")]
        [SerializeField, Min(0)] private int powerUpFromGates = 8;

        [Tooltip("Chance that a gap between two rows carries a pickup.")]
        [SerializeField, Range(0f, 1f)] private float powerUpChancePerGap = 0.16f;

        [Tooltip("At least this many gaps between two pickups.")]
        [SerializeField, Min(0)] private int minGapsBetweenPowerUps = 3;

        [Tooltip("Where in the gap the pickup sits: 0 = just past the nearer row, 1 = at the farther one.")]
        [SerializeField, Range(0.2f, 0.9f)] private float powerUpGapPosition = 0.62f;

        [Header("Effects")]
        [Tooltip("Taffy Time: road speed multiplier.")]
        [SerializeField, Range(0.2f, 1f)] private float taffySpeedScale = 0.6f;

        [Tooltip("Double Coins: coin multiplier.")]
        [SerializeField, Min(1)] private int doubleCoinsMultiplier = 2;

        [Tooltip("Coin Magnet: gumdrops closer than this (along the road) start sliding to the kart's lane.")]
        [SerializeField, Min(1f)] private float magnetReach = 16f;

        [Header("Gumdrop trails")]
        [SerializeField, Min(0)] private int gumdropFromGates = 1;

        [Tooltip("Chance that a gap between two rows carries a trail.")]
        [SerializeField, Range(0f, 1f)] private float trailChancePerGap = 0.6f;

        [SerializeField, Min(1)] private int trailLength = 5;

        [Tooltip("Road distance between two gumdrops in a trail.")]
        [SerializeField, Min(0.5f)] private float trailSpacing = 2.6f;

        [Tooltip("Distance past the nearer row where a trail starts.")]
        [SerializeField, Min(0f)] private float trailStartOffset = 7f;

        [Tooltip("Chance that a trail steps one lane over halfway, so it has to be steered.")]
        [SerializeField, Range(0f, 1f)] private float trailWeaveChance = 0.35f;

        [SerializeField, Min(1)] private int coinsPerGumdrop = 1;

        [Header("Look")]
        [Tooltip("Height the pickups float above the road.")]
        [SerializeField] private float floatHeight = 0.55f;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobRate = 4f;
        [Tooltip("World scale of a power-up badge and of a gumdrop.")]
        [SerializeField] private float powerUpScale = 0.9f;
        [SerializeField] private float gumdropScale = 0.55f;

        public int PowerUpFromGates => powerUpFromGates;
        public float PowerUpChancePerGap => powerUpChancePerGap;
        public int MinGapsBetweenPowerUps => minGapsBetweenPowerUps;
        public float PowerUpGapPosition => powerUpGapPosition;
        public float TaffySpeedScale => taffySpeedScale;
        public int DoubleCoinsMultiplier => doubleCoinsMultiplier;
        public float MagnetReach => magnetReach;
        public int GumdropFromGates => gumdropFromGates;
        public float TrailChancePerGap => trailChancePerGap;
        public int TrailLength => trailLength;
        public float TrailSpacing => trailSpacing;
        public float TrailStartOffset => trailStartOffset;
        public float TrailWeaveChance => trailWeaveChance;
        public int CoinsPerGumdrop => coinsPerGumdrop;
        public float FloatHeight => floatHeight;
        public float BobHeight => bobHeight;
        public float BobRate => bobRate;
        public float PowerUpScale => powerUpScale;
        public float GumdropScale => gumdropScale;

        /// <summary>The definition for a kind, or null if this set does not deal it.</summary>
        public PowerUpDef Find(PowerUpKind kind)
        {
            if (powerUps == null) return null;
            foreach (PowerUpDef def in powerUps)
                if (def != null && def.kind == kind) return def;
            return null;
        }

        /// <summary>Weighted pick among the power-ups allowed at this many gates; null if none is.</summary>
        public PowerUpDef Pick(int gates, System.Random rng)
        {
            if (powerUps == null) return null;
            float total = 0f;
            foreach (PowerUpDef def in powerUps)
                if (def != null && def.weight > 0f && gates >= def.fromGates) total += def.weight;
            if (total <= 0f) return null;

            double roll = rng.NextDouble() * total;
            foreach (PowerUpDef def in powerUps)
            {
                if (def == null || def.weight <= 0f || gates < def.fromGates) continue;
                roll -= def.weight;
                if (roll < 0) return def;
            }
            return null;
        }

        /// <summary>Lets the builder and tests fill the set from code.</summary>
        public void SetPowerUps(PowerUpDef[] defs) => powerUps = defs ?? Array.Empty<PowerUpDef>();
    }
}
