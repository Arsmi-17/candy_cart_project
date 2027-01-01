using NUnit.Framework;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Gameplay;
using CandyKart.Modes;

namespace CandyKart.Tests
{
    /// <summary>
    /// The Daily Challenge deals the same road on every machine: twist rolls are keyed to the
    /// row's place in the deal, not to how many gates the frame timing had judged by then.
    /// </summary>
    public sealed class DealScoreTests
    {
        [Test]
        public void First_fill_deals_at_the_score_of_the_reset()
        {
            var c = new DealCounter();
            c.Reset(0);
            Assert.AreEqual(0, c.Next());
            Assert.AreEqual(0, c.Next());
            Assert.AreEqual(0, c.Next());
            c.FillDone();
            Assert.AreEqual(1, c.Next(), "the first row after the fill is dealt as gate 1 is reached");
            Assert.AreEqual(2, c.Next());
        }

        [Test]
        public void Reset_mid_run_continues_from_the_gates_cleared()
        {
            var c = new DealCounter();
            c.Reset(0);
            c.Next(); c.Next(); c.FillDone();
            c.Next();
            c.Reset(17);
            Assert.AreEqual(17, c.Next());
            Assert.AreEqual(17, c.Next());
            c.FillDone();
            Assert.AreEqual(18, c.Next());
        }

        [Test]
        public void FillDone_only_counts_once_per_reset()
        {
            var c = new DealCounter();
            c.Reset(0);
            c.Next(); c.Next(); c.FillDone();
            c.Next();
            c.FillDone();
            Assert.AreEqual(2, c.Next());
        }

        [Test]
        public void Same_seed_rolls_the_same_twists()
        {
            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                string Roll(int seed)
                {
                    var rng = new System.Random(seed);
                    var sb = new System.Text.StringBuilder();
                    for (int score = 0; score < 60; score++)
                        sb.Append(config.ShouldShowIcon(score, rng) ? 'i' : '.')
                          .Append(config.ShouldShuffle(score, rng) ? 's' : '.')
                          .Append(config.ShouldAvoid(score, rng) ? 'a' : '.');
                    return sb.ToString();
                }
                Assert.AreEqual(Roll(20261228), Roll(20261228));
                Assert.AreNotEqual(Roll(20261228), Roll(20261229));
            }
            finally { Object.DestroyImmediate(config); }
        }

        [Test]
        public void Overrides_replace_the_config_ramps()
        {
            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                var rng = new System.Random(1);
                TwistOverrides party = TwistOverrides.For(DailyModifier.IconParty);
                bool any = false;
                for (int i = 0; i < 40; i++)
                {
                    Assert.IsFalse(config.ShouldShowIcon(0, rng), "no icons at gate 0 by default");
                    any |= config.ShouldShowIcon(0, rng, party);
                }
                Assert.IsTrue(any, "Icon Party asks with icons from gate 0");

                TwistOverrides liars = TwistOverrides.For(DailyModifier.LiarsDay);
                Assert.IsTrue(config.ShouldMismatch(15, rng, newPlayer: false, liars), "Liar's Day always lies from 15");
                Assert.IsFalse(config.ShouldMismatch(2, rng, newPlayer: false, liars));
            }
            finally { Object.DestroyImmediate(config); }
        }
    }
}
