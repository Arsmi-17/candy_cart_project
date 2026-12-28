using System.Collections.Generic;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Daily
{
    public enum CalendarRewardKind { Coins, TaffyLevel, Chest }

    /// <summary>What claiming today would do.</summary>
    public readonly struct CalendarStatus
    {
        public readonly bool CanClaim;
        /// <summary>The calendar day (1-7) a claim today gives.</summary>
        public readonly int Day;
        /// <summary>Claiming today spends this cycle's forgiven missed day.</summary>
        public readonly bool UsesFreeze;
        /// <summary>The streak broke: claiming today starts again at day 1.</summary>
        public readonly bool Restarts;

        public CalendarStatus(bool canClaim, int day, bool usesFreeze, bool restarts)
        {
            CanClaim = canClaim;
            Day = day;
            UsesFreeze = usesFreeze;
            Restarts = restarts;
        }
    }

    /// <summary>What a claim gave.</summary>
    public readonly struct CalendarClaim
    {
        public readonly bool Ok;
        public readonly int Day;
        public readonly int Coins;
        public readonly bool TaffyLevelled;
        /// <summary>The exclusive the Day-7 chest gave; "" when none.</summary>
        public readonly string ItemId;
        /// <summary>Day 7 with every exclusive already owned: extra coins instead.</summary>
        public readonly bool CollectionComplete;

        public CalendarClaim(bool ok, int day, int coins, bool taffyLevelled, string itemId, bool collectionComplete)
        {
            Ok = ok;
            Day = day;
            Coins = coins;
            TaffyLevelled = taffyLevelled;
            ItemId = itemId ?? "";
            CollectionComplete = collectionComplete;
        }
    }

    /// <summary>
    /// The 7-day login calendar (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md).
    /// Days are UTC day numbers (<see cref="Modes.GameClock.DayNumber"/>). Only a day later than the
    /// last claim can be claimed, so moving the clock back only makes the calendar wait.
    /// Changes the profile only; the caller saves.
    /// </summary>
    public static class LoginCalendar
    {
        /// <summary>Coins per day, index day-1. Day 4 levels Taffy; day 7 also opens the chest.</summary>
        public static readonly int[] Rewards = { 50, 75, 100, 0, 150, 200, 300 };
        public const int TaffyMaxedCoins = 250;
        public const int CollectionCompleteCoins = 500;
        public const int Days = 7;

        public static CalendarRewardKind RewardKind(int day) => day switch
        {
            4 => CalendarRewardKind.TaffyLevel,
            7 => CalendarRewardKind.Chest,
            _ => CalendarRewardKind.Coins,
        };

        public static CalendarStatus Status(PlayerProfile p, int today)
        {
            int last = p.LastClaimDayNumber;
            if (last < 0) return new CalendarStatus(true, 1, false, false);
            int gap = today - last;
            if (gap <= 0) return new CalendarStatus(false, Next(p), false, false);
            if (gap == 1) return new CalendarStatus(true, Next(p), false, false);
            if (gap == 2 && !p.FreezeUsedThisCycle) return new CalendarStatus(true, Next(p), true, false);
            return new CalendarStatus(true, 1, false, Next(p) != 1);
        }

        public static CalendarClaim Claim(PlayerProfile p, int today, ShopCatalog catalog, System.Random rng)
        {
            CalendarStatus s = Status(p, today);
            if (!s.CanClaim) return new CalendarClaim(false, s.Day, 0, false, "", false);

            if (s.Day == 1) p.FreezeUsedThisCycle = false;
            if (s.UsesFreeze) p.FreezeUsedThisCycle = true;

            int coins = Rewards[s.Day - 1];
            bool taffy = false;
            string item = "";
            bool complete = false;

            if (RewardKind(s.Day) == CalendarRewardKind.TaffyLevel)
            {
                ShopCatalog.BoostDef boost = TaffyBoost(catalog);
                int level = p.BoostLevel(PowerUpKind.Taffy);
                if (boost != null && level < boost.MaxLevel)
                {
                    p.SetBoostLevel(PowerUpKind.Taffy, level + 1);
                    taffy = true;
                }
                else coins = TaffyMaxedCoins;
            }
            else if (RewardKind(s.Day) == CalendarRewardKind.Chest)
            {
                List<string> pool = UnownedExclusives(p, catalog);
                if (pool.Count > 0)
                {
                    item = pool[rng.Next(pool.Count)];
                    p.OwnedItemIds.Add(item);
                }
                else
                {
                    complete = true;
                    coins += CollectionCompleteCoins;
                }
                p.LastChestItemId = item;
            }

            p.AddCoins(coins);
            p.LastClaimDayNumber = today;
            p.CalendarDay = s.Day == Days ? 1 : s.Day + 1;
            if (s.Day == Days) p.FreezeUsedThisCycle = false;
            return new CalendarClaim(true, s.Day, coins, taffy, item, complete);
        }

        /// <summary>Calendar exclusives in catalog order that the player does not own yet.</summary>
        public static List<string> UnownedExclusives(PlayerProfile p, ShopCatalog catalog)
        {
            var pool = new List<string>();
            if (catalog == null) return pool;
            foreach (ShopCatalog.ItemDef item in catalog.Items)
                if (item != null && item.source == UnlockSource.Calendar && !string.IsNullOrEmpty(item.id) && !p.Owns(item.id))
                    pool.Add(item.id);
            return pool;
        }

        private static int Next(PlayerProfile p) => p.CalendarDay < 1 || p.CalendarDay > Days ? 1 : p.CalendarDay;

        private static ShopCatalog.BoostDef TaffyBoost(ShopCatalog catalog)
        {
            if (catalog == null) return null;
            foreach (ShopCatalog.BoostDef b in catalog.Boosts)
                if (b != null && b.kind == PowerUpKind.Taffy) return b;
            return null;
        }
    }
}
