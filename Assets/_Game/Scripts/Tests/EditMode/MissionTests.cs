using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CandyKart.Daily;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>Daily missions: picked by date, progress per run or per day, claim, chest, reroll.</summary>
    public sealed class MissionTests
    {
        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _made) Object.DestroyImmediate(o);
            _made.Clear();
        }

        private MissionTemplate T(string id, MissionKind kind, MissionDifficulty d, MissionScope scope, int target, string colour = "")
        {
            MissionTemplate t = ScriptableObject.CreateInstance<MissionTemplate>();
            t.id = id;
            t.kind = kind;
            t.difficulty = d;
            t.scope = scope;
            t.target = target;
            t.colourId = colour;
            t.colourWord = colour.ToUpperInvariant();
            t.text = "Do {n} {colour}";
            _made.Add(t);
            return t;
        }

        private MissionSet Set(params MissionTemplate[] templates)
        {
            MissionSet set = MissionSet.Create(templates);
            _made.Add(set);
            return set;
        }

        /// <summary>Two templates per difficulty, for picking and rerolls.</summary>
        private MissionSet Pool() => Set(
            T("e1", MissionKind.Runs, MissionDifficulty.Easy, MissionScope.Today, 2),
            T("e2", MissionKind.Gumdrops, MissionDifficulty.Easy, MissionScope.Today, 5),
            T("m1", MissionKind.Combo, MissionDifficulty.Medium, MissionScope.PerRun, 4),
            T("m2", MissionKind.PowerUps, MissionDifficulty.Medium, MissionScope.Today, 3),
            T("h1", MissionKind.ReachZone, MissionDifficulty.Hard, MissionScope.PerRun, 3),
            T("h2", MissionKind.LyingSigns, MissionDifficulty.Hard, MissionScope.Today, 8));

        /// <summary>One template per difficulty, so the slots are known.</summary>
        private MissionSet Fixed(MissionTemplate easy, MissionTemplate medium = null, MissionTemplate hard = null) => Set(
            easy,
            medium ?? T("m", MissionKind.Runs, MissionDifficulty.Medium, MissionScope.Today, 99),
            hard ?? T("h", MissionKind.Runs, MissionDifficulty.Hard, MissionScope.Today, 99));

        [Test]
        public void SameDay_SameThree()
        {
            MissionSet set = Pool();
            var a = new PlayerProfile();
            var b = new PlayerProfile();
            MissionBook.Ensure(a, set, 200);
            MissionBook.Ensure(a, set, 200);
            MissionBook.Ensure(b, set, 200);
            Assert.AreEqual(3, a.Missions.Count);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(b.Missions[i].TemplateId, a.Missions[i].TemplateId);
                Assert.AreEqual((MissionDifficulty)i, set.Find(a.Missions[i].TemplateId).difficulty);
            }
        }

        [Test]
        public void DifferentDays_CanDiffer()
        {
            MissionSet set = Pool();
            var seen = new HashSet<string>();
            for (int day = 200; day < 230; day++) seen.Add(MissionBook.PickId(set, day, MissionDifficulty.Easy));
            Assert.AreEqual(2, seen.Count, "both easy templates come up across a month");
        }

        [Test]
        public void Ensure_NewDay_ResetsSlots()
        {
            MissionSet set = Pool();
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            p.Missions[0].Progress = 1;
            p.MissionChestClaimed = true;
            MissionBook.Ensure(p, set, 201);
            Assert.AreEqual(201, p.MissionDayNumber);
            Assert.AreEqual(0, p.Missions[0].Progress);
            Assert.IsFalse(p.MissionChestClaimed);
        }

        [Test]
        public void Ensure_Rewind_KeepsSlots()
        {
            MissionSet set = Pool();
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            p.Missions[0].Progress = 1;
            p.Missions[0].Claimed = true;
            MissionBook.Ensure(p, set, 199);
            Assert.AreEqual(200, p.MissionDayNumber);
            Assert.IsTrue(p.Missions[0].Claimed, "moving the clock back cannot reopen claimed missions");
        }

        [Test]
        public void Ensure_RepicksMissingTemplate()
        {
            MissionSet set = Pool();
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            p.Missions[0].TemplateId = "gone";
            MissionBook.Ensure(p, set, 200);
            MissionTemplate t = set.Find(p.Missions[0].TemplateId);
            Assert.IsNotNull(t);
            Assert.AreEqual(MissionDifficulty.Easy, t.difficulty);
        }

        [Test]
        public void PerRun_TakesBestRun()
        {
            MissionSet set = Fixed(T("p", MissionKind.Perfects, MissionDifficulty.Easy, MissionScope.PerRun, 3));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            var progress = new MissionProgress();

            progress.BeginRun(p, set, "classic");
            progress.Gate(p, set, "mint", false, false, true);
            progress.Gate(p, set, "mint", false, false, true);
            progress.BeginRun(p, set, "classic");
            progress.Gate(p, set, "mint", false, false, true);
            Assert.AreEqual(2, p.Missions[0].Progress);
            Assert.IsFalse(MissionBook.IsDone(p, set, 0));

            progress.BeginRun(p, set, "classic");
            for (int i = 0; i < 3; i++) progress.Gate(p, set, "mint", false, false, true);
            Assert.IsTrue(MissionBook.IsDone(p, set, 0));
        }

        [Test]
        public void Today_Accumulates()
        {
            MissionSet set = Fixed(T("g", MissionKind.Gumdrops, MissionDifficulty.Easy, MissionScope.Today, 5));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            var progress = new MissionProgress();
            progress.BeginRun(p, set, "classic");
            for (int i = 0; i < 3; i++) progress.Gumdrop(p, set);
            progress.BeginRun(p, set, "zen");
            Assert.IsTrue(progress.Gumdrop(p, set));
            progress.Gumdrop(p, set);
            Assert.IsTrue(MissionBook.IsDone(p, set, 0));
            Assert.AreEqual(5, p.Missions[0].Progress);
        }

        [Test]
        public void ColourGates_CountsOnlyThatColour()
        {
            MissionSet set = Fixed(T("c", MissionKind.ColourGates, MissionDifficulty.Easy, MissionScope.Today, 2, "mint"));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            var progress = new MissionProgress();
            progress.BeginRun(p, set, "classic");
            progress.Gate(p, set, "mint", false, true, false);   // an AVOID row named mint: not driven through
            progress.Gate(p, set, "pink", false, false, false);
            Assert.AreEqual(0, p.Missions[0].Progress);
            progress.Gate(p, set, "mint", false, false, false);
            progress.Gate(p, set, "mint", false, false, false);
            Assert.IsTrue(MissionBook.IsDone(p, set, 0));
        }

        [Test]
        public void Twists_CountLiesAvoidsZonesAndModes()
        {
            MissionSet set = Set(
                T("lie", MissionKind.LyingSigns, MissionDifficulty.Easy, MissionScope.Today, 1),
                T("zone", MissionKind.ReachZone, MissionDifficulty.Medium, MissionScope.PerRun, 2),
                T("ta", MissionKind.TimeAttackScore, MissionDifficulty.Hard, MissionScope.PerRun, 1000));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            var progress = new MissionProgress();
            progress.BeginRun(p, set, "classic");
            progress.Gate(p, set, "mint", true, false, false);
            progress.Zone(p, set, 1);                       // zone index 1 = the second zone
            progress.EndRun(p, set, "classic", 5000, 30);   // not Time Attack: does not count
            Assert.IsTrue(MissionBook.IsDone(p, set, 0));
            Assert.IsTrue(MissionBook.IsDone(p, set, 1));
            Assert.AreEqual(0, p.Missions[2].Progress);
            progress.BeginRun(p, set, "time_attack");
            progress.EndRun(p, set, "time_attack", 1200, 30);
            Assert.IsTrue(MissionBook.IsDone(p, set, 2));
        }

        [Test]
        public void Claim_PaysOnceAndOnlyWhenDone()
        {
            MissionSet set = Fixed(T("r", MissionKind.Runs, MissionDifficulty.Easy, MissionScope.Today, 1));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            Assert.AreEqual((0, 0), MissionBook.Claim(p, set, 0));

            var progress = new MissionProgress();
            progress.BeginRun(p, set, "classic");
            progress.EndRun(p, set, "classic", 10, 1);
            Assert.AreEqual((50, 20), MissionBook.Claim(p, set, 0));
            Assert.AreEqual(50, p.Coins);
            Assert.AreEqual(20, p.TotalXp);
            Assert.AreEqual((0, 0), MissionBook.Claim(p, set, 0));
            Assert.AreEqual(50, p.Coins);
        }

        [Test]
        public void Chest_AfterAllThree()
        {
            MissionSet set = Set(
                T("a", MissionKind.Runs, MissionDifficulty.Easy, MissionScope.Today, 1),
                T("b", MissionKind.Runs, MissionDifficulty.Medium, MissionScope.Today, 1),
                T("c", MissionKind.Runs, MissionDifficulty.Hard, MissionScope.Today, 1));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            var progress = new MissionProgress();
            progress.BeginRun(p, set, "classic");
            progress.EndRun(p, set, "classic", 10, 1);
            MissionBook.Claim(p, set, 0);
            MissionBook.Claim(p, set, 1);
            Assert.IsFalse(MissionBook.ChestReady(p));
            Assert.AreEqual((120, 60), MissionBook.Claim(p, set, 2));
            Assert.IsTrue(MissionBook.ChestReady(p));
            int before = p.Coins;
            Assert.AreEqual(150, MissionBook.ClaimChest(p));
            Assert.AreEqual(before + 150, p.Coins);
            Assert.AreEqual(0, MissionBook.ClaimChest(p));
            Assert.IsFalse(MissionBook.ChestReady(p));
        }

        [Test]
        public void Reroll_OncePerDay()
        {
            MissionSet set = Pool();
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            string before = p.Missions[1].TemplateId;
            p.Missions[1].Progress = 2;
            Assert.IsTrue(MissionBook.Reroll(p, set, 200, 1));
            Assert.AreNotEqual(before, p.Missions[1].TemplateId);
            Assert.AreEqual(MissionDifficulty.Medium, set.Find(p.Missions[1].TemplateId).difficulty);
            Assert.AreEqual(0, p.Missions[1].Progress);
            Assert.IsFalse(MissionBook.CanReroll(p, 200, 2));
            Assert.IsFalse(MissionBook.Reroll(p, set, 200, 2));
            Assert.IsTrue(MissionBook.CanReroll(p, 201, 2), "a new day brings a new reroll");
        }

        [Test]
        public void Reroll_NotOnClaimedSlot()
        {
            MissionSet set = Pool();
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            p.Missions[0].Claimed = true;
            Assert.IsFalse(MissionBook.CanReroll(p, 200, 0));
            Assert.IsFalse(MissionBook.Reroll(p, set, 200, 0));
            Assert.AreEqual(-1, p.RerollUsedDay);
        }

        [Test]
        public void Reroll_NotSpentUntilApplied()
        {
            MissionSet set = Pool();
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            Assert.IsTrue(MissionBook.CanReroll(p, 200, 0));
            Assert.IsTrue(MissionBook.CanReroll(p, 200, 0));
            Assert.AreEqual(-1, p.RerollUsedDay);
        }

        [Test]
        public void ClaimedSlot_StopsCounting()
        {
            MissionSet set = Fixed(T("g", MissionKind.Gumdrops, MissionDifficulty.Easy, MissionScope.Today, 2));
            var p = new PlayerProfile();
            MissionBook.Ensure(p, set, 200);
            var progress = new MissionProgress();
            progress.BeginRun(p, set, "classic");
            progress.Gumdrop(p, set);
            progress.Gumdrop(p, set);
            MissionBook.Claim(p, set, 0);
            Assert.IsFalse(progress.Gumdrop(p, set));
            Assert.AreEqual(2, p.Missions[0].Progress);
        }

        [Test]
        public void Describe_FillsNumberAndColour()
        {
            MissionTemplate t = T("c", MissionKind.ColourGates, MissionDifficulty.Easy, MissionScope.Today, 10, "mint");
            t.text = "Pass {n} {colour} gates";
            Assert.AreEqual("Pass 10 MINT gates", t.Describe());
        }
    }
}
