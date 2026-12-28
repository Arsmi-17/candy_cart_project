using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>What a shop card shows (SCREENS.md 8 and the ShopCard spec states).</summary>
    public enum ItemState
    {
        Equipped,
        Owned,
        /// <summary>Player level below the item's unlock level: padlock and "LEVEL N".</summary>
        LockedByLevel,
        /// <summary>Not sold for coins (a calendar reward) and not owned yet.</summary>
        LockedBySource,
        Affordable,
        /// <summary>For sale but the wallet is short: price shown in red.</summary>
        TooExpensive,
    }

    public enum PurchaseResult
    {
        Bought,
        AlreadyOwned,
        Locked,
        NotEnoughCoins,
        MaxedOut,
        Invalid,
    }

    /// <summary>
    /// The shop's rules as pure functions over a profile, the catalog and the player's level:
    /// what a card shows, what may be bought, and what an upgrade is worth. No Unity state and no
    /// saving, so the shop screen, the run and the tests all agree; callers save and raise events.
    /// </summary>
    public static class ShopRules
    {
        public static ItemState StateOf(PlayerProfile profile, ShopCatalog.ItemDef item, int level)
        {
            if (profile.Owns(item.id))
                return profile.EquippedId(item.category) == item.id ? ItemState.Equipped : ItemState.Owned;
            if (item.source != UnlockSource.Shop) return ItemState.LockedBySource;
            if (level < item.unlockLevel) return ItemState.LockedByLevel;
            return profile.Coins >= item.price ? ItemState.Affordable : ItemState.TooExpensive;
        }

        /// <summary>Buys a cosmetic and equips it, the way the mockup's single BUY button reads.</summary>
        public static PurchaseResult TryBuy(PlayerProfile profile, ShopCatalog.ItemDef item, int level)
        {
            if (item == null || string.IsNullOrEmpty(item.id)) return PurchaseResult.Invalid;
            switch (StateOf(profile, item, level))
            {
                case ItemState.Equipped:
                case ItemState.Owned: return PurchaseResult.AlreadyOwned;
                case ItemState.LockedByLevel:
                case ItemState.LockedBySource: return PurchaseResult.Locked;
                case ItemState.TooExpensive: return PurchaseResult.NotEnoughCoins;
            }

            if (!profile.TrySpendCoins(item.price)) return PurchaseResult.NotEnoughCoins;
            profile.OwnedItemIds.Add(item.id);
            profile.SetEquipped(item.category, item.id);
            return PurchaseResult.Bought;
        }

        /// <summary>Equips an owned item. Returns false for one the player does not own.</summary>
        public static bool TryEquip(PlayerProfile profile, ShopCatalog.ItemDef item)
        {
            if (item == null || !profile.Owns(item.id)) return false;
            profile.SetEquipped(item.category, item.id);
            return true;
        }

        // --- power-up upgrades ---------------------------------------------------------------------

        /// <summary>Price of the next upgrade level, or -1 when the boost is maxed or unknown.</summary>
        public static int NextUpgradePrice(PlayerProfile profile, ShopCatalog.BoostDef boost)
        {
            if (boost == null) return -1;
            int level = profile.BoostLevel(boost.kind);
            return level < boost.MaxLevel ? boost.prices[level] : -1;
        }

        public static PurchaseResult TryUpgrade(PlayerProfile profile, ShopCatalog.BoostDef boost)
        {
            int price = NextUpgradePrice(profile, boost);
            if (boost == null) return PurchaseResult.Invalid;
            if (price < 0) return PurchaseResult.MaxedOut;
            if (!profile.TrySpendCoins(price)) return PurchaseResult.NotEnoughCoins;
            profile.SetBoostLevel(boost.kind, profile.BoostLevel(boost.kind) + 1);
            return PurchaseResult.Bought;
        }

        /// <summary>Seconds the player's upgrades add to a power-up (0 with no catalog or upgrade).</summary>
        public static float BonusSeconds(PlayerProfile profile, ShopCatalog catalog, PowerUpKind kind)
        {
            ShopCatalog.BoostDef boost = catalog != null ? catalog.Boost(kind) : null;
            if (boost == null) return 0f;
            int level = System.Math.Min(profile.BoostLevel(kind), boost.MaxLevel);
            return level <= 0 ? 0f : boost.bonusSeconds[level - 1];
        }

        // --- consumables ---------------------------------------------------------------------------

        public static PurchaseResult TryBuyHeadStartShield(PlayerProfile profile, ShopCatalog catalog)
        {
            if (catalog == null) return PurchaseResult.Invalid;
            if (profile.HeadStartShields >= catalog.MaxHeadStartShields) return PurchaseResult.MaxedOut;
            if (!profile.TrySpendCoins(catalog.HeadStartShieldPrice)) return PurchaseResult.NotEnoughCoins;
            profile.HeadStartShields++;
            return PurchaseResult.Bought;
        }
    }
}
