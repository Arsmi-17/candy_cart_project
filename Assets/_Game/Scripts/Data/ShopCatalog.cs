using System;
using System.Collections.Generic;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>The shop's tabs (Docs/PRODUCTION_PLAN.md 5). Cosmetics carry no stats.</summary>
    public enum ShopCategory
    {
        Kart,
        Driver,
        Trail,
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
        public const string Kart = "kart_classic";
        public const string Driver = "driver_mascot";
        public const string Trail = "trail_none";

        public static string For(ShopCategory category) => category switch
        {
            ShopCategory.Kart => Kart,
            ShopCategory.Driver => Driver,
            _ => Trail,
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

            [Tooltip("Karts: the body colour. Drivers: the helmet colour. Trails: the main particle colour.")]
            public Color primary = Color.white;
            [Tooltip("Karts: the trim. Drivers: the helmet stripe. Trails: the second particle colour.")]
            public Color secondary = Color.white;
            [Tooltip("Card art. Empty until the tintable renders exist; the card tints its kart instead.")]
            public Sprite icon;
            [Tooltip("Trails only: the particle the exhaust throws. Empty = the default puff.")]
            public Sprite particle;
            [Tooltip("Trails only: every particle a random hue (at the primary colour's saturation " +
                     "and brightness) instead of primary to secondary.")]
            public bool rainbow;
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
