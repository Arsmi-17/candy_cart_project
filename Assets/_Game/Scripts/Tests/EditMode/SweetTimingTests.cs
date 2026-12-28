using NUnit.Framework;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;

namespace CandyKart.Tests
{
    /// <summary>
    /// Sweet Timing and the combo, on the code defaults of <see cref="GameConfig"/>. A designer
    /// retuning the asset does not break these; changing the defaults on purpose should.
    /// </summary>
    public sealed class SweetTimingTests
    {
        private GameConfig _config;

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        [TestCase(1f, GateGrade.Perfect)]
        [TestCase(0.55f, GateGrade.Perfect)]
        [TestCase(0.54f, GateGrade.Great)]
        [TestCase(0.25f, GateGrade.Great)]
        [TestCase(0.24f, GateGrade.Sweet)]
        [TestCase(0.08f, GateGrade.Sweet)]
        [TestCase(0.07f, GateGrade.Phew)]
        [TestCase(0f, GateGrade.Phew)]
        public void Grade_follows_how_much_of_the_window_was_left(float left, GateGrade expected)
        {
            Assert.AreEqual(expected, _config.GradeFor(left));
        }

        [Test]
        public void Points_rank_by_grade_and_phew_pays_like_sweet()
        {
            Assert.Greater(_config.PointsFor(GateGrade.Perfect), _config.PointsFor(GateGrade.Great));
            Assert.Greater(_config.PointsFor(GateGrade.Great), _config.PointsFor(GateGrade.Sweet));
            Assert.AreEqual(_config.PointsFor(GateGrade.Sweet), _config.PointsFor(GateGrade.Phew));
        }

        [TestCase(0, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(5, 2)]
        [TestCase(6, 3)]
        [TestCase(21, 8)]
        [TestCase(500, 8)]
        public void Multiplier_steps_every_three_and_caps_at_eight(int combo, int expected)
        {
            Assert.AreEqual(expected, _config.MultiplierFor(combo));
        }

        [Test]
        public void Only_perfect_and_great_grow_the_combo()
        {
            Assert.IsTrue(GameConfig.GrowsCombo(GateGrade.Perfect));
            Assert.IsTrue(GameConfig.GrowsCombo(GateGrade.Great));
            Assert.IsFalse(GameConfig.GrowsCombo(GateGrade.Sweet));
            Assert.IsFalse(GameConfig.GrowsCombo(GateGrade.Phew));
        }

        [Test]
        public void New_players_meet_the_lie_later()
        {
            var rng = new System.Random(1);
            // Veterans: always lies from 5. New players: never before 6, always from 9.
            Assert.IsTrue(_config.ShouldMismatch(5, rng, newPlayer: false));
            for (int i = 0; i < 50; i++) Assert.IsFalse(_config.ShouldMismatch(5, rng, newPlayer: true));
            Assert.IsTrue(_config.ShouldMismatch(9, rng, newPlayer: true));
        }

        [Test]
        public void Same_seed_rolls_the_same_lies()
        {
            var a = new System.Random(20261228);
            var b = new System.Random(20261228);
            for (int score = 0; score < 60; score++)
            {
                Assert.AreEqual(_config.ShouldMismatch(score, a), _config.ShouldMismatch(score, b), $"lie at {score}");
                Assert.AreEqual(_config.ShouldShowIcon(score, a), _config.ShouldShowIcon(score, b), $"icon at {score}");
                Assert.AreEqual(_config.ShouldAvoid(score, a), _config.ShouldAvoid(score, b), $"avoid at {score}");
            }
        }
    }
}
