using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;

namespace CandyKart.Tests
{
    /// <summary>
    /// The four modes' rules (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md, Part 1)
    /// and the Daily Challenge maths: seed, tiers, one ranked attempt a day.
    /// </summary>
    public sealed class ModeRulesTests
    {
        private static readonly DateTime Today = new DateTime(2026, 12, 28, 23, 59, 0, DateTimeKind.Utc);
        private readonly List<ScriptableObject> _made = new List<ScriptableObject>();

        private ModeDef Mode(string id, ModeKind kind, int unlockLevel = 1, float coinRate = 1f)
        {
            ModeDef def = ScriptableObject.CreateInstance<ModeDef>();
            def.id = id;
            def.kind = kind;
            def.unlockLevel = unlockLevel;
            def.coinRate = coinRate;
            _made.Add(def);
            return def;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject o in _made) UnityEngine.Object.DestroyImmediate(o);
            _made.Clear();
        }

        [Test]
        public void Classic_ends_on_wrong_gate_and_scores()
        {
            IRunRules rules = Mode("classic", ModeKind.Classic).CreateRules(Today);
            Assert.AreEqual(WrongGateOutcome.EndRun, rules.OnWrongGate());
            Assert.IsTrue(rules.ScoresPoints);
            Assert.IsTrue(rules.AllowsRevive);
            Assert.IsTrue(rules.AllowsHeadStart);
            Assert.IsTrue(rules.AllowsPerks);
            Assert.AreEqual(1f, rules.CoinRate);
            Assert.IsTrue(float.IsNaN(rules.TimeLeft));
            rules.Tick(1000f);
            Assert.IsFalse(rules.IsOver);
            Assert.IsNull(rules.Twists);
        }

        [Test]
        public void Zen_bumps_never_ends_and_scores_nothing()
        {
            IRunRules rules = Mode("zen", ModeKind.Zen, coinRate: 0.5f).CreateRules(Today);
            Assert.AreEqual(WrongGateOutcome.Bump, rules.OnWrongGate());
            Assert.IsFalse(rules.ScoresPoints);
            Assert.AreEqual(0.5f, rules.CoinRate);
            rules.Tick(1000f);
            Assert.IsFalse(rules.IsOver);
            Assert.IsTrue(float.IsNaN(rules.TimeLeft));
        }

        [Test]
        public void TimeAttack_counts_down_penalises_and_rewards_perfects()
        {
            IRunRules rules = Mode("time_attack", ModeKind.TimeAttack, 5).CreateRules(Today);
            var deltas = new List<float>();
            rules.TimeChanged += d => deltas.Add(d);

            Assert.AreEqual(60f, rules.TimeLeft, 1e-4f);
            rules.Tick(10f);
            Assert.AreEqual(50f, rules.TimeLeft, 1e-4f);
            Assert.AreEqual(WrongGateOutcome.Bump, rules.OnWrongGate());
            Assert.AreEqual(47f, rules.TimeLeft, 1e-4f);
            rules.OnGraded(GateGrade.Perfect);
            Assert.AreEqual(48f, rules.TimeLeft, 1e-4f);
            rules.OnGraded(GateGrade.Great);
            Assert.AreEqual(48f, rules.TimeLeft, 1e-4f);
            Assert.IsFalse(rules.IsOver);
            rules.Tick(100f);
            Assert.AreEqual(0f, rules.TimeLeft, 1e-4f);
            Assert.IsTrue(rules.IsOver);
            CollectionAssert.AreEqual(new[] { -3f, 1f }, deltas);
            Assert.IsTrue(rules.ScoresPoints);
        }

        [Test]
        public void TimeAttack_penalty_never_goes_below_zero()
        {
            IRunRules rules = Mode("time_attack", ModeKind.TimeAttack, 5).CreateRules(Today);
            rules.Tick(59f);
            rules.OnWrongGate();
            Assert.AreEqual(0f, rules.TimeLeft, 1e-4f);
            Assert.IsTrue(rules.IsOver);
        }

        [Test]
        public void Daily_is_equal_terms()
        {
            IRunRules rules = Mode("daily", ModeKind.Daily, 3).CreateRules(Today);
            Assert.AreEqual(WrongGateOutcome.EndRun, rules.OnWrongGate());
            Assert.IsFalse(rules.AllowsRevive);
            Assert.IsFalse(rules.AllowsHeadStart);
            Assert.IsFalse(rules.AllowsPerks);
            Assert.IsTrue(rules.ScoresPoints);
            Assert.IsNotNull(rules.Twists);
            Assert.AreEqual(DailyChallenge.ModifierFor(DailyChallenge.Seed(Today)), rules.Twists.modifier);
        }

        [Test]
        public void Daily_seed_is_the_utc_date()
        {
            Assert.AreEqual(20261228, DailyChallenge.Seed(Today));
            Assert.AreEqual(20261228, DailyChallenge.Seed(new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(20261229, DailyChallenge.Seed(Today.AddMinutes(2)));
            Assert.AreEqual(DailyChallenge.ModifierFor(20261228), DailyChallenge.ModifierFor(20261228));
        }

        [Test]
        public void Daily_seed_uses_utc_not_local_time()
        {
            var local = new DateTimeOffset(2026, 12, 29, 1, 0, 0, TimeSpan.FromHours(5)).DateTime;
            DateTime asLocal = DateTime.SpecifyKind(local, DateTimeKind.Local);
            Assert.AreEqual(DailyChallenge.Seed(asLocal.ToUniversalTime()), DailyChallenge.Seed(asLocal));
        }

        [Test]
        public void Daily_tiers()
        {
            ModeDef daily = Mode("daily", ModeKind.Daily, 3);
            Assert.AreEqual(DailyTier.None, DailyChallenge.TierFor(499, daily));
            Assert.AreEqual(DailyTier.Bronze, DailyChallenge.TierFor(500, daily));
            Assert.AreEqual(DailyTier.Silver, DailyChallenge.TierFor(1500, daily));
            Assert.AreEqual(DailyTier.Gold, DailyChallenge.TierFor(3000, daily));
            Assert.AreEqual(0, DailyChallenge.ChestCoins(DailyTier.None, daily));
            Assert.AreEqual(100, DailyChallenge.ChestCoins(DailyTier.Bronze, daily));
            Assert.AreEqual(200, DailyChallenge.ChestCoins(DailyTier.Silver, daily));
            Assert.AreEqual(350, DailyChallenge.ChestCoins(DailyTier.Gold, daily));
        }

        [Test]
        public void Daily_ranked_only_once_a_day_and_not_after_clock_rewind()
        {
            Assert.IsTrue(DailyChallenge.IsRankedAttempt(-1, 5));
            Assert.IsFalse(DailyChallenge.IsRankedAttempt(5, 5), "second try the same day is practice");
            Assert.IsFalse(DailyChallenge.IsRankedAttempt(5, 4), "moving the clock back ranks nothing");
            Assert.IsTrue(DailyChallenge.IsRankedAttempt(5, 6));
        }

        [Test]
        public void Day_numbers_count_utc_days_from_2026()
        {
            Assert.AreEqual(0, GameClock.DayNumber(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(361, GameClock.DayNumber(Today));
        }

        [Test]
        public void ModeSet_resolves_locked_and_unknown_to_classic()
        {
            ModeSet set = ScriptableObject.CreateInstance<ModeSet>();
            _made.Add(set);
            set.modes = new[]
            {
                Mode("classic", ModeKind.Classic), Mode("zen", ModeKind.Zen),
                Mode("daily", ModeKind.Daily, 3), Mode("time_attack", ModeKind.TimeAttack, 5),
            };
            Assert.AreEqual("classic", set.Resolve("time_attack", 4).id);
            Assert.AreEqual("time_attack", set.Resolve("time_attack", 5).id);
            Assert.AreEqual("classic", set.Resolve("nope", 30).id);
            Assert.AreEqual("classic", set.Resolve(null, 30).id);
            Assert.AreEqual("zen", set.Resolve("zen", 1).id);
        }

        [Test]
        public void Twist_overrides_replace_config_ramps()
        {
            TwistOverrides icon = TwistOverrides.For(DailyModifier.IconParty);
            Assert.IsTrue(icon.icon.HasValue);
            Assert.AreEqual(0, icon.icon.Value.fromScore);
            Assert.IsTrue(TwistOverrides.For(DailyModifier.ShuffleStorm).shuffle.HasValue);
            Assert.IsTrue(TwistOverrides.For(DailyModifier.LiarsDay).lieFrom.HasValue);
            Assert.IsTrue(TwistOverrides.For(DailyModifier.AvoidRush).avoid.HasValue);
            foreach (DailyModifier m in Enum.GetValues(typeof(DailyModifier)))
                Assert.IsFalse(string.IsNullOrEmpty(TwistOverrides.For(m).title), m.ToString());
        }
    }
}
