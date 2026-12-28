using System;
using System.Collections.Generic;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>
    /// Everything that survives between sessions. Plain serialisable data with no
    /// Unity object references, so it round-trips through JsonUtility cleanly and
    /// can be moved to a cloud save later without touching gameplay code.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        /// <summary>Bumped whenever the shape of this class changes, so old saves can be migrated.</summary>
        /// <remarks>
        /// 2 (2026-12-28): the score became points (Sweet Timing). <see cref="BestScore"/> keeps
        /// the old meaning - most gates in a run, now shown as distance - and
        /// <see cref="BestPoints"/> starts at zero, because a gate count is not a points score.
        /// 3 (2026-12-28): progression and the shop. Lifetime XP, one owned-items list for every
        /// tab (v2's <see cref="OwnedKartIds"/> is folded into it), an equipped item per tab, power-up
        /// upgrade levels and head-start shields.
        /// </remarks>
        public const int CurrentVersion = 3;

        [SerializeField] private int version = CurrentVersion;

        [Header("Records")]
        [Tooltip("Best points in one run: the score, and the record NEW BEST! is measured against.")]
        public int BestPoints;
        [Tooltip("Most gates cleared in one run (distance). Called BestScore before profile v2.")]
        public int BestScore;
        public int BestMultiplier;
        public int BestStreak;
        public int RunsPlayed;
        public int TotalGatesCleared;

        [Header("Wallet")]
        [SerializeField] private int coins;

        [Header("Progress")]
        [Tooltip("Lifetime XP. The level is worked out from it (GameConfig.Levels), never stored.")]
        public int TotalXp;

        [Header("Options")]
        public bool Muted;
        public bool HasSeenSteerHint;
        /// <summary>Set once the player has cleared a lying sign; until then the first one is taught.</summary>
        public bool HasSeenLieTip;

        /// <summary>
        /// On-screen lane arrows in portrait. Off by default: tapping either half of the screen
        /// and swiping already steer, and the spec lists the arrows as an option (SCREENS.md 2).
        /// </summary>
        public bool ShowArrows;

        [Header("Collection")]
        [Tooltip("Ids of every cosmetic the player owns, all tabs. The starter items are always owned.")]
        public List<string> OwnedItemIds = new List<string>();
        public string EquippedKartId = StarterItems.Kart;
        public string EquippedDriverId = StarterItems.Driver;
        public string EquippedTrailId = StarterItems.Trail;

        [Tooltip("Upgrade level per power-up, indexed by PowerUpKind. 0 = not upgraded.")]
        public List<int> BoostLevels = new List<int>();

        [Tooltip("Head-start shields bought and not yet used. One goes up at the start of each run.")]
        public int HeadStartShields;

        [Tooltip("Profile v2 and older: the karts owned. Folded into OwnedItemIds on load; kept only " +
                 "so old saves still read.")]
        public List<string> OwnedKartIds = new List<string>();

        public int Coins => coins;
        public int Version => version;

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            coins = Mathf.Clamp(coins + amount, 0, int.MaxValue);
        }

        /// <summary>Spends coins if the player can afford it. Returns false when they cannot.</summary>
        public bool TrySpendCoins(int amount)
        {
            if (amount < 0 || coins < amount) return false;
            coins -= amount;
            return true;
        }

        public bool Owns(string itemId) =>
            !string.IsNullOrEmpty(itemId) && (OwnedItemIds.Contains(itemId) || IsStarter(itemId));

        private static bool IsStarter(string id) =>
            id == StarterItems.Kart || id == StarterItems.Driver || id == StarterItems.Trail;

        public string EquippedId(ShopCategory category) => category switch
        {
            ShopCategory.Kart => EquippedKartId,
            ShopCategory.Driver => EquippedDriverId,
            _ => EquippedTrailId,
        };

        public void SetEquipped(ShopCategory category, string id)
        {
            switch (category)
            {
                case ShopCategory.Kart: EquippedKartId = id; break;
                case ShopCategory.Driver: EquippedDriverId = id; break;
                default: EquippedTrailId = id; break;
            }
        }

        public int BoostLevel(PowerUpKind kind)
        {
            int i = (int)kind;
            return BoostLevels != null && i >= 0 && i < BoostLevels.Count ? BoostLevels[i] : 0;
        }

        public void SetBoostLevel(PowerUpKind kind, int level)
        {
            EnsureBoostSlots();
            BoostLevels[(int)kind] = Mathf.Max(0, level);
        }

        private void EnsureBoostSlots()
        {
            BoostLevels ??= new List<int>();
            while (BoostLevels.Count < PowerUpSet.KindCount) BoostLevels.Add(0);
        }

        /// <summary>Repairs anything a hand-edited or partial save might have left broken.</summary>
        public void Sanitise()
        {
            // v1 -> v2 needs nothing moved: the new fields deserialise as zero and false, and
            // BestScore already holds the most gates. A v1 player has met lying signs, though.
            if (version < 2 && RunsPlayed > 0) HasSeenLieTip = true;

            version = CurrentVersion;
            coins = Mathf.Max(0, coins);
            BestPoints = Mathf.Max(0, BestPoints);
            BestMultiplier = Mathf.Max(0, BestMultiplier);
            BestScore = Mathf.Max(0, BestScore);
            BestStreak = Mathf.Max(0, BestStreak);
            RunsPlayed = Mathf.Max(0, RunsPlayed);
            TotalGatesCleared = Mathf.Max(0, TotalGatesCleared);

            TotalXp = Mathf.Max(0, TotalXp);
            HeadStartShields = Mathf.Max(0, HeadStartShields);

            // v2 -> v3: karts owned move into the one list every tab shares.
            OwnedItemIds ??= new List<string>();
            if (OwnedKartIds != null)
            {
                foreach (string id in OwnedKartIds)
                    if (!string.IsNullOrEmpty(id) && !OwnedItemIds.Contains(id)) OwnedItemIds.Add(id);
                OwnedKartIds.Clear();
            }
            OwnedKartIds ??= new List<string>();
            OwnedItemIds.RemoveAll(string.IsNullOrEmpty);
            foreach (ShopCategory category in new[] { ShopCategory.Kart, ShopCategory.Driver, ShopCategory.Trail })
            {
                string starter = StarterItems.For(category);
                if (!OwnedItemIds.Contains(starter)) OwnedItemIds.Add(starter);
                if (!Owns(EquippedId(category))) SetEquipped(category, starter);
            }

            EnsureBoostSlots();
            for (int i = 0; i < BoostLevels.Count; i++) BoostLevels[i] = Mathf.Max(0, BoostLevels[i]);
        }
    }
}
