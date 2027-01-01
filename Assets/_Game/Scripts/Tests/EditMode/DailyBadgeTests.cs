using NUnit.Framework;
using UnityEngine;
using CandyKart.Daily;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>The red dot on DAILY: something there is waiting for the player.</summary>
    public sealed class DailyBadgeTests
    {
        private MissionSet _set;
        private const int Today = 300;

        [SetUp]
        public void SetUp()
        {
            MissionTemplate Make(string id, MissionDifficulty d)
            {
                MissionTemplate t = ScriptableObject.CreateInstance<MissionTemplate>();
                t.id = id;
                t.kind = MissionKind.Runs;
                t.difficulty = d;
                t.scope = MissionScope.Today;
                t.target = 1;
                return t;
            }
            _set = MissionSet.Create(Make("a", MissionDifficulty.Easy), Make("b", MissionDifficulty.Medium), Make("c", MissionDifficulty.Hard));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (MissionTemplate t in _set.templates) Object.DestroyImmediate(t);
            Object.DestroyImmediate(_set);
        }

        /// <summary>Calendar claimed today, challenge played today, missions picked and untouched.</summary>
        private PlayerProfile Quiet()
        {
            var p = new PlayerProfile { LastClaimDayNumber = Today, ChallengeDayNumber = Today };
            MissionBook.Ensure(p, _set, Today);
            return p;
        }

        [Test]
        public void Badge_Off_WhenNothingWaits()
        {
            Assert.IsFalse(DailyBadge.Show(Quiet(), _set, Today, true));
        }

        [Test]
        public void Badge_CalendarClaimable()
        {
            PlayerProfile p = Quiet();
            p.LastClaimDayNumber = Today - 1;
            Assert.IsTrue(DailyBadge.Show(p, _set, Today, true));
        }

        [Test]
        public void Badge_FinishedUnclaimedMission()
        {
            PlayerProfile p = Quiet();
            p.Missions[1].Progress = 1;
            Assert.IsTrue(DailyBadge.Show(p, _set, Today, true));
            MissionBook.Claim(p, _set, 1);
            Assert.IsFalse(DailyBadge.Show(p, _set, Today, true));
        }

        [Test]
        public void Badge_ChallengeUnplayed_OnlyWhenUnlocked()
        {
            PlayerProfile p = Quiet();
            p.ChallengeDayNumber = Today - 1;
            Assert.IsTrue(DailyBadge.Show(p, _set, Today, true));
            Assert.IsFalse(DailyBadge.Show(p, _set, Today, false));
        }

        [Test]
        public void Badge_ChestReady_ThenOffWhenAllDone()
        {
            PlayerProfile p = Quiet();
            for (int i = 0; i < 3; i++) p.Missions[i].Progress = 1;
            for (int i = 0; i < 3; i++) MissionBook.Claim(p, _set, i);
            Assert.IsTrue(DailyBadge.Show(p, _set, Today, true), "the chest is waiting");
            MissionBook.ClaimChest(p);
            Assert.IsFalse(DailyBadge.Show(p, _set, Today, true));
        }
    }
}
