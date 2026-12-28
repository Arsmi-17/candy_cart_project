using System;
using System.Collections.Generic;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// What a cosmetic is. Kart = a body (its shape and perk); Paint = the kart's colour, shared by
    /// every body; Driver = the helmet colour. Values are saved in the catalog asset: append only.
    /// </summary>
    public enum ShopCategory
    {
        Kart,
        Driver,
        Trail,
        Paint,
    }

    /// <summary>
    /// A kart body's perk. Perks change coins, power-up durations or shields, never points, so the
    /// leaderboards stay fair (Docs/superpowers/specs/2026-12-28-kart-bodies-design.md).
    /// </summary>
    public enum KartPerk
    {
        None,
        /// <summary>Coin Magnet lasts perkValue times as long.</summary>
        MagnetLonger,
        /// <summary>Coins from gates and gumdrops times perkValue, rounded up.</summary>
        CoinBonus,
        /// <summary>Every run starts with a Sprinkle Shield up.</summary>
        StartShield,
        /// <summary>Every timed power-up lasts perkValue times as long.</summary>
        PowerUpLonger,
    }

    /// <summary>Where an item comes from. Only shop items can be bought with coins.</summary>
    public enum UnlockSource
    {
        /// <summary>Bought with coins once the player's level reaches the item's unlock level.</summary>
        Shop,
        /// <summary>Given by the Daily login calendar (M3); shown locked in the shop until then.</summary>
        Calendar,
    }

    /// <summary>
    /// The ids every profile owns and falls back to. Kept apart from the catalog asset because the
    /// profile must be repairable without one (a save is loaded long before any scene asset).
    /// </summary>
    public static class StarterItems
    {
        public const string Kart = "body_tub";
        public const string Paint = "kart_classic";
        public const string Driver = "driver_mascot";
        public const string Trail = "trail_none";

        public static readonly ShopCategory[] Categories =
            { ShopCategory.Kart, ShopCategory.Paint, ShopCategory.Driver, ShopCategory.Trail };

        public static string For(ShopCategory category) => category switch
        {
            ShopCategory.Kart => Kart,
            ShopCategory.Paint => Paint,
            ShopCategory.Driver => Driver,
            _ => Trail,
        };

        public static bool IsStarter(string id) => id == Kart || id == Paint || id == Driver || id == Trail;
    }

    /// <summary>
    /// Before kart bodies (profile v3 and older) every kart was the one body in a colour. Those ids
    /// are paints now; each also stands for the body its colour was sold on, which old owners keep.
    /// </summary>
    public static class LegacyKarts
    {
        public static string BodyOf(string legacyKartId) => legacyKartId switch
        {
            "kart_sky" or "kart_minty" => "body_scooter",
            "kart_berry" => "body_buggy",
            "kart_mochi" or "kart_plum" => "body_pod",
            "kart_licorice" or "kart_sugarstar" => "body_luxe",
            _ => StarterItems.Kart,
        };
    }

    /// <summary>
    /// Everything the shop sells: cosmetics by tab, the power-up upgrades and the consumables.
    /// Prices, unlock levels and colours live here and only here; the shop screen, the purchase
    /// rules and the kart's look all read this asset. Tuning is an inspector job.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Shop Catalog", fileName = "ShopCatalog")]
    public sealed class ShopCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class ItemDef
        {
            [Tooltip("Saved in the profile. Never rename one that has shipped.")]
            public string id;
            public string displayName;
            [TextArea] public string description;
            public ShopCategory category;
            public UnlockSource source;
            [Min(0)] public int price;
            [Tooltip("Player level at which the item can be bought. 1 = from the start.")]
            [Min(1)] public int unlockLevel = 1;

            [Tooltip("Paints: the body colour. Drivers: the helmet colour. Trails: the main particle colour. " +
                     "Karts: the card's backdrop.")]
            public Color primary = Color.white;
            [Tooltip("Paints: the trim. Drivers: the helmet stripe. Trails: the second particle colour.")]
            public Color secondary = Color.white;
            [Tooltip("Card art. Empty until the tintable renders exist; the card tints its kart instead.")]
            public Sprite icon;
            [Tooltip("Trails only: the particle the exhaust throws. Empty = the default puff.")]
            public Sprite particle;
            [Tooltip("Trails only: every particle a random hue (at the primary colour's saturation " +
                     "and brightness) instead of primary to secondary.")]
            public bool rainbow;

            [Tooltip("Karts only: the body's perk. Never anything that changes points.")]
            public KartPerk perk;
            [Tooltip("Karts only: the perk's multiplier (1.3 = 30% longer / more). Unused by StartShield.")]
            public float perkValue = 1f;
            [Tooltip("Karts only: the perk's short name on the card, e.g. GUMDROP GRABBER.")]
            public string perkName;
            [Tooltip("Karts only: one line on what the perk does, for the preview.")]
            public string perkLine;
        }

        [Serializable]
        public sealed class BoostDef
        {
            public PowerUpKind kind;
            public string displayName;
            [Tooltip("Coins for each upgrade level, in order: entry 0 buys level 1.")]
            public int[] prices = Array.Empty<int>();
            [Tooltip("Extra seconds the power-up lasts at each level, entry 0 = level 1.")]
            public float[] bonusSeconds = Array.Empty<float>();

            public int MaxLevel => Math.Min(prices?.Length ?? 0, bonusSeconds?.Length ?? 0);
        }

        [Header("Cosmetics")]
        [SerializeField] private ItemDef[] items = Array.Empty<ItemDef>();

        [Header("Boosts: power-up upgrades")]
        [Tooltip("Upgrades lengthen power-ups. They never change scoring, so boards stay fair.")]
        [SerializeField] private BoostDef[] boosts = Array.Empty<BoostDef>();

        [Header("Boosts: consumables")]
        [Tooltip("A Sprinkle Shield already up when the next run starts. One is used per run.")]
        [SerializeField, Min(0)] private int headStartShieldPrice = 150;

        [Tooltip("Most head-start shields a player can hold.")]
        [SerializeField, Min(1)] private int maxHeadStartShields = 5;

        public IReadOnlyList<ItemDef> Items => items;
        public IReadOnlyList<BoostDef> Boosts => boosts;
        public int HeadStartShieldPrice => headStartShieldPrice;
        public int MaxHeadStartShields => maxHeadStartShields;

        public ItemDef Find(string id)
        {
            if (string.IsNullOrEmpty(id) || items == null) return null;
            foreach (ItemDef item in items)
                if (item != null && item.id == id) return item;
            return null;
        }

        public BoostDef Boost(PowerUpKind kind)
        {
            if (boosts == null) return null;
            foreach (BoostDef b in boosts)
                if (b != null && b.kind == kind) return b;
            return null;
        }

        /// <summary>The items on one tab, in catalog order.</summary>
        public List<ItemDef> ItemsIn(ShopCategory category, List<ItemDef> into = null)
        {
            into ??= new List<ItemDef>();
            into.Clear();
            if (items == null) return into;
            foreach (ItemDef item in items)
                if (item != null && item.category == category) into.Add(item);
            return into;
        }

        /// <summary>Editor builders and tests fill the catalog through these.</summary>
        public void SetContent(ItemDef[] newItems, BoostDef[] newBoosts)
        {
            items = newItems ?? Array.Empty<ItemDef>();
            boosts = newBoosts ?? Array.Empty<BoostDef>();
        }
    }
}
