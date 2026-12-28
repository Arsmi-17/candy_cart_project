using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>What a finished run writes to the profile, per mode: bests, the ranked Daily, its chest.</summary>
    public sealed class ModeRecordsTests
    {
        private readonly List<Object> _made = new List<Object>();

        private ModeDef Mode(string id, ModeKind kind)
        {
            ModeDef def = ScriptableObject.CreateInstance<ModeDef>();
            def.id = id;
            def.kind = kind;
            _made.Add(def);
            return def;
        }

        private static PlayerProfile Fresh()
        {
            var p = new PlayerProfile();
            p.Sanitise();
            return p;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _made) Object.DestroyImmediate(o);
            _made.Clear();
        }

        [Test]
        public void Classic_sets_the_points_best()
        {
            PlayerProfile p = Fresh();
            p.BestPoints = 1000;
            ModeRecord r = ModeRecords.Finish(p, Mode("classic", ModeKind.Classic), 1200, ranked: false);
            Assert.IsTrue(r.NewBest);
            Assert.AreEqual(1200, r.Best);
            Assert.AreEqual(1200, p.BestPoints);
            Assert.AreEqual(0, p.BestTimeAttack);
        }

        [Test]
        public void Time_attack_keeps_its_own_best()
        {
            PlayerProfile p = Fresh();
            p.BestPoints = 5000;
            ModeRecord r = ModeRecords.Finish(p, Mode("time_attack", ModeKind.TimeAttack), 800, ranked: false);
            Assert.IsTrue(r.NewBest);
            Assert.AreEqual(800, p.BestTimeAttack);
            Assert.AreEqual(5000, p.BestPoints, "a Time Attack score is not a Classic best");
        }

        [Test]
        public void Zen_sets_no_best()
        {
            PlayerProfile p = Fresh();
            ModeRecord r = ModeRecords.Finish(p, Mode("zen", ModeKind.Zen), 0, ranked: false);
            Assert.IsFalse(r.NewBest);
            Assert.AreEqual(0, p.BestPoints);
        }

        [Test]
        public void Daily_first_try_is_ranked_and_pays_its_chest()
        {
            PlayerProfile p = Fresh();
            ModeDef daily = Mode("daily", ModeKind.Daily);
            Assert.IsTrue(ModeRecords.BeginDaily(p, today: 361));
            Assert.AreEqual(361, p.ChallengeDayNumber, "the try is spent as it starts");
            int coins = p.Coins;

            ModeRecord r = ModeRecords.Finish(p, daily, 1600, ranked: true);
            Assert.AreEqual(DailyTier.Silver, r.Tier);
            Assert.AreEqual(200, r.ChestCoins);
            Assert.AreEqual(coins + 200, p.Coins);
            Assert.AreEqual(1600, p.ChallengeRankedPoints);
            Assert.AreEqual((int)DailyTier.Silver, p.ChallengeTier);
            Assert.AreEqual(0, p.BestPoints, "Daily points are not a Classic best");
        }

        [Test]
        public void Daily_later_tries_are_practice()
        {
            PlayerProfile p = Fresh();
            ModeDef daily = Mode("daily", ModeKind.Daily);
            ModeRecords.BeginDaily(p, 361);
            ModeRecords.Finish(p, daily, 600, ranked: true);
            int coins = p.Coins;

            Assert.IsFalse(ModeRecords.BeginDaily(p, 361));
            ModeRecord r = ModeRecords.Finish(p, daily, 4000, ranked: false);
            Assert.AreEqual(DailyTier.None, r.Tier);
            Assert.AreEqual(0, r.ChestCoins);
            Assert.AreEqual(coins, p.Coins);
            Assert.AreEqual(600, p.ChallengeRankedPoints, "practice never replaces the ranked score");
        }

        [Test]
        public void Daily_quit_mid_run_spends_the_ranked_try()
        {
            PlayerProfile p = Fresh();
            Assert.IsTrue(ModeRecords.BeginDaily(p, 361));
            // The player quits: Finish is never called.
            Assert.IsFalse(ModeRecords.BeginDaily(p, 361), "restarting does not fish for a better ranked run");
            Assert.AreEqual(0, p.ChallengeRankedPoints);
            Assert.IsTrue(ModeRecords.BeginDaily(p, 362), "tomorrow is a new try");
            Assert.AreEqual(0, p.ChallengeTier, "yesterday's tier is cleared");
        }

        [Test]
        public void Coin_rate_applies_to_the_run_total()
        {
            Assert.AreEqual(3, ModeRecords.Coins(3, 1f, 0));
            Assert.AreEqual(0, ModeRecords.Coins(1, 0.5f, 0), "half of the first coin is carried");
            Assert.AreEqual(1, ModeRecords.Coins(1, 0.5f, 1), "the second coin completes it");
            int paid = 0, before = 0;
            for (int i = 0; i < 9; i++) { paid += ModeRecords.Coins(1, 0.5f, before); before++; }
            Assert.AreEqual(4, paid, "nine 1-coin awards at half rate pay floor(4.5)");
            Assert.AreEqual(0, ModeRecords.Coins(-2, 1f, 0));
        }
    }
}
