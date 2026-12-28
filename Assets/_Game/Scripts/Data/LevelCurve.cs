using System;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// Player level from lifetime XP. The level is the spine every unlock hangs off (shop items,
    /// later the modes), so it is one small pure class the shop, the menu and the tests share.
    /// Only the XP total is saved; the level is always worked out from it, so retuning the curve
    /// can never leave a save holding a level its XP does not reach.
    /// </summary>
    [Serializable]
    public sealed class LevelCurve
    {
        [Tooltip("XP to go from level 1 to 2 is base + perLevel × 1; from L to L+1 it is base + perLevel × L.")]
        [SerializeField, Min(1)] private int xpBase = 100;

        [SerializeField, Min(0)] private int xpPerLevel = 60;

        [SerializeField, Min(1)] private int maxLevel = 30;

        [Tooltip("A run earns one XP for every this-many points.")]
        [SerializeField, Min(1)] private int pointsPerXp = 10;

        [Tooltip("A finished run earns at least this much XP, so a bad run still moves the bar.")]
        [SerializeField, Min(0)] private int minXpPerRun = 5;

        public LevelCurve() { }

        public LevelCurve(int xpBase, int xpPerLevel, int maxLevel, int pointsPerXp, int minXpPerRun)
        {
            this.xpBase = Math.Max(1, xpBase);
            this.xpPerLevel = Math.Max(0, xpPerLevel);
            this.maxLevel = Math.Max(1, maxLevel);
            this.pointsPerXp = Math.Max(1, pointsPerXp);
            this.minXpPerRun = Math.Max(0, minXpPerRun);
        }

        public int MaxLevel => maxLevel;

        /// <summary>XP needed to climb from <paramref name="level"/> to the next one.</summary>
        public int XpToNext(int level) => xpBase + xpPerLevel * Math.Max(1, level);

        /// <summary>Lifetime XP at which <paramref name="level"/> is reached (level 1 = 0).</summary>
        public int XpAtLevel(int level)
        {
            level = Math.Clamp(level, 1, maxLevel);
            long total = 0;
            for (int l = 1; l < level; l++) total += XpToNext(l);
            return (int)Math.Min(int.MaxValue, total);
        }

        /// <summary>The level a lifetime XP total has reached, 1..MaxLevel.</summary>
        public int LevelFor(int totalXp)
        {
            int level = 1;
            long spent = 0;
            while (level < maxLevel)
            {
                spent += XpToNext(level);
                if (totalXp < spent) break;
                level++;
            }
            return level;
        }

        /// <summary>Progress through the current level, 0..1 (1 at the top level).</summary>
        public float FractionIntoLevel(int totalXp)
        {
            int level = LevelFor(totalXp);
            if (level >= maxLevel) return 1f;
            int into = totalXp - XpAtLevel(level);
            return Mathf.Clamp01(into / (float)XpToNext(level));
        }

        /// <summary>XP a run that scored <paramref name="points"/> earns.</summary>
        public int XpForRun(int points) => Math.Max(minXpPerRun, Math.Max(0, points) / pointsPerXp);
    }
}
