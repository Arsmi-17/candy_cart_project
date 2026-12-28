using System;
using UnityEngine;
using CandyKart.Modes;

namespace CandyKart.Data
{
    /// <summary>
    /// One way to play: its card on the Modes screen, its unlock level and the numbers its
    /// rules use. Built by ModeBuilder into Data/Modes; listed by <see cref="ModeSet"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Mode", fileName = "Mode")]
    public sealed class ModeDef : ScriptableObject
    {
        [Header("Card")]
        public string id = "classic";
        public string title = "CLASSIC";
        [TextArea] public string rulesLine = "One wrong gate ends the run.";
        public Sprite icon;
        public Color colour = Color.white;

        [Header("Rules")]
        public ModeKind kind = ModeKind.Classic;
        [Min(1)] public int unlockLevel = 1;
        [Tooltip("Coins are multiplied by this before perks. Zen pays half.")]
        [Min(0f)] public float coinRate = 1f;
        [Tooltip("The platform leaderboard this mode will post to once ranks are online. Empty = none.")]
        public string leaderboardKey = "";

        [Header("Time Attack")]
        [Min(1f)] public float timeLimit = 60f;
        [Min(0f)] public float timePenalty = 3f;
        [Min(0f)] public float perfectBonus = 1f;

        [Header("Daily Challenge tiers (points → chest coins)")]
        public int bronzePoints = 500;
        public int silverPoints = 1500;
        public int goldPoints = 3000;
        public int bronzeCoins = 100;
        public int silverCoins = 200;
        public int goldCoins = 350;

        /// <summary>A fresh set of rules for one run started at <paramref name="utcNow"/>.</summary>
        public IRunRules CreateRules(DateTime utcNow) => kind switch
        {
            ModeKind.Zen => new ZenRules(coinRate),
            ModeKind.TimeAttack => new TimeAttackRules(coinRate, timeLimit, timePenalty, perfectBonus),
            ModeKind.Daily => new DailyRules(coinRate,
                TwistOverrides.For(DailyChallenge.ModifierFor(DailyChallenge.Seed(utcNow)))),
            _ => new ClassicRules(coinRate),
        };

        public bool IsUnlocked(int level) => level >= unlockLevel;
    }
}
