using System;
using System.Collections.Generic;
using UnityEngine;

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
        /// </remarks>
        public const int CurrentVersion = 2;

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
        [Tooltip("Ids of karts the player owns. The default kart is always owned.")]
        public List<string> OwnedKartIds = new List<string> { "kart_classic" };
        public string EquippedKartId = "kart_classic";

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

        public bool Owns(string kartId) => !string.IsNullOrEmpty(kartId) && OwnedKartIds.Contains(kartId);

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

            OwnedKartIds ??= new List<string>();
            if (!OwnedKartIds.Contains("kart_classic")) OwnedKartIds.Insert(0, "kart_classic");
            if (string.IsNullOrEmpty(EquippedKartId) || !OwnedKartIds.Contains(EquippedKartId))
                EquippedKartId = "kart_classic";
        }
    }
}
