using System;
using System.Collections.Generic;
using System.Linq;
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
        /// 4 (2026-12-28): kart bodies. The old kart ids are paints now (<see cref="EquippedPaintId"/>);
        /// <see cref="EquippedKartId"/> holds a body, and every old kart owned grants its body
        /// (<see cref="LegacyKarts"/>).
        /// 5 (2026-12-28): modes. The chosen mode, the modes already seen (NEW badge), the Time
        /// Attack best and today's ranked Daily Challenge. Nothing moves: new fields take defaults.
        /// </remarks>
        public const int CurrentVersion = 6;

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
        [Tooltip("The kart body (shape and perk).")]
        public string EquippedKartId = StarterItems.Kart;
        [Tooltip("The kart's colour, shared by every body.")]
        public string EquippedPaintId = StarterItems.Paint;
        public string EquippedDriverId = StarterItems.Driver;
        public string EquippedTrailId = StarterItems.Trail;

        [Tooltip("Upgrade level per power-up, indexed by PowerUpKind. 0 = not upgraded.")]
        public List<int> BoostLevels = new List<int>();

        [Tooltip("Head-start shields bought and not yet used. One goes up at the start of each run.")]
        public int HeadStartShields;

        [Header("Modes")]
        [Tooltip("The mode PLAY starts. Locked or unknown ids play Classic (ModeSet.Resolve).")]
        public string SelectedModeId = "classic";
        [Tooltip("Unlocked modes the player has seen on the Modes screen; the rest carry a NEW badge.")]
        public List<string> SeenModeIds = new List<string>();
        [Tooltip("Best points in a Time Attack run.")]
        public int BestTimeAttack;
        [Tooltip("UTC day number (GameClock.DayNumber) of the last ranked Daily Challenge; -1 = never.")]
        public int ChallengeDayNumber = -1;
        [Tooltip("Points of that ranked attempt.")]
        public int ChallengeRankedPoints;
        [Tooltip("Its tier: 0 none, 1 bronze, 2 silver, 3 gold.")]
        public int ChallengeTier;

        [Header("Login calendar")]
        [Tooltip("The calendar day (1-7) the next claim gives if the streak holds.")]
        public int CalendarDay = 1;
        [Tooltip("UTC day number of the last claim; -1 = never. Only later days can be claimed.")]
        public int LastClaimDayNumber = -1;
        [Tooltip("The one forgiven missed day of this 7-day cycle has been used.")]
        public bool FreezeUsedThisCycle;
        [Tooltip("The exclusive the last Day-7 chest gave, for the reveal.")]
        public string LastChestItemId = "";

        [Header("Daily missions")]
        [Tooltip("UTC day number the three missions were picked for; -1 = never.")]
        public int MissionDayNumber = -1;
        [Tooltip("Today's three missions: easy, medium, hard.")]
        public List<MissionSlot> Missions = new List<MissionSlot>();
        [Tooltip("The chest for finishing all three has been opened today.")]
        public bool MissionChestClaimed;
        [Tooltip("UTC day number of the last mission reroll; -1 = never.")]
        public int RerollUsedDay = -1;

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
            !string.IsNullOrEmpty(itemId) && (OwnedItemIds.Contains(itemId) || StarterItems.IsStarter(itemId));

        public string EquippedId(ShopCategory category) => category switch
        {
            ShopCategory.Kart => EquippedKartId,
            ShopCategory.Paint => EquippedPaintId,
            ShopCategory.Driver => EquippedDriverId,
            _ => EquippedTrailId,
        };

        public void SetEquipped(ShopCategory category, string id)
        {
            switch (category)
            {
                case ShopCategory.Kart: EquippedKartId = id; break;
                case ShopCategory.Paint: EquippedPaintId = id; break;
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
            bool before4 = version < 4;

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

            // v3 -> v4: the equipped kart was a colour; it becomes the paint, and its body is
            // equipped. Every old kart owned also grants the body it was sold on.
            if (before4)
            {
                EquippedPaintId = string.IsNullOrEmpty(EquippedKartId) ? StarterItems.Paint : EquippedKartId;
                EquippedKartId = LegacyKarts.BodyOf(EquippedPaintId);
                foreach (string id in OwnedItemIds.ToArray())
                {
                    if (!id.StartsWith("kart_")) continue;
                    string body = LegacyKarts.BodyOf(id);
                    if (!OwnedItemIds.Contains(body)) OwnedItemIds.Add(body);
                }
                if (!Owns(EquippedPaintId)) EquippedPaintId = StarterItems.Paint;
                if (!Owns(EquippedKartId)) EquippedKartId = StarterItems.Kart;
            }

            foreach (ShopCategory category in StarterItems.Categories)
            {
                string starter = StarterItems.For(category);
                if (!OwnedItemIds.Contains(starter)) OwnedItemIds.Add(starter);
                if (!Owns(EquippedId(category))) SetEquipped(category, starter);
            }

            EnsureBoostSlots();
            for (int i = 0; i < BoostLevels.Count; i++) BoostLevels[i] = Mathf.Max(0, BoostLevels[i]);

            // v5: modes.
            if (string.IsNullOrEmpty(SelectedModeId)) SelectedModeId = "classic";
            SeenModeIds ??= new List<string>();
            SeenModeIds.RemoveAll(string.IsNullOrEmpty);
            BestTimeAttack = Mathf.Max(0, BestTimeAttack);
            ChallengeDayNumber = Mathf.Max(-1, ChallengeDayNumber);
            ChallengeRankedPoints = Mathf.Max(0, ChallengeRankedPoints);
            ChallengeTier = Mathf.Clamp(ChallengeTier, 0, 3);

            // v6: login calendar and daily missions. A day out of range restarts the cycle.
            if (CalendarDay < 1 || CalendarDay > 7) CalendarDay = 1;
            LastClaimDayNumber = Mathf.Max(-1, LastClaimDayNumber);
            LastChestItemId ??= "";
            Missions ??= new List<MissionSlot>();
            Missions.RemoveAll(m => m == null);
            foreach (MissionSlot m in Missions)
            {
                m.TemplateId ??= "";
                m.Progress = Mathf.Max(0, m.Progress);
            }
            MissionDayNumber = Mathf.Max(-1, MissionDayNumber);
            RerollUsedDay = Mathf.Max(-1, RerollUsedDay);
        }
    }

    /// <summary>One of today's missions in the save.</summary>
    [Serializable]
    public sealed class MissionSlot
    {
        public string TemplateId = "";
        public int Progress;
        public bool Claimed;
    }
}
