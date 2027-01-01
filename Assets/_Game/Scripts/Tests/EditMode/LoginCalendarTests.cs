using NUnit.Framework;
using UnityEngine;
using CandyKart.Daily;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>The 7-day login calendar: streak, freeze, restarts, the clock guard and the Day-7 chest.</summary>
    public sealed class LoginCalendarTests
    {
        private ShopCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            _catalog.SetContent(new[]
            {
                new ShopCatalog.ItemDef { id = "kart_sky", category = ShopCategory.Paint, price = 300, unlockLevel = 1 },
                new ShopCatalog.ItemDef { id = "excl_a", category = ShopCategory.Paint, source = UnlockSource.Calendar, unlockLevel = 1 },
                new ShopCatalog.ItemDef { id = "excl_b", category = ShopCategory.Trail, source = UnlockSource.Calendar, unlockLevel = 1 },
            }, new[]
            {
                new ShopCatalog.BoostDef { kind = PowerUpKind.Taffy, prices = new[] { 250, 500, 1000 }, bonusSeconds = new[] { 1f, 2f, 3f } },
            });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_catalog);

        private CalendarClaim Claim(PlayerProfile p, int day, int seed = 1) =>
            LoginCalendar.Claim(p, day, _catalog, new System.Random(seed));

        [Test]
        public void FirstClaim_IsDayOne()
        {
            var p = new PlayerProfile();
            CalendarStatus s = LoginCalendar.Status(p, 100);
            Assert.IsTrue(s.CanClaim);
            Assert.AreEqual(1, s.Day);

            CalendarClaim c = Claim(p, 100);
            Assert.IsTrue(c.Ok);
            Assert.AreEqual(50, c.Coins);
            Assert.AreEqual(50, p.Coins);
            Assert.AreEqual(100, p.LastClaimDayNumber);
            Assert.AreEqual(2, p.CalendarDay);
        }

        [Test]
        public void SameDay_CannotClaimTwice()
        {
            var p = new PlayerProfile();
            Claim(p, 100);
            CalendarClaim again = Claim(p, 100);
            Assert.IsFalse(again.Ok);
            Assert.AreEqual(50, p.Coins);
            Assert.IsFalse(LoginCalendar.Status(p, 100).CanClaim);
        }

        [Test]
        public void NextDay_Advances()
        {
            var p = new PlayerProfile();
            Claim(p, 100);
            CalendarClaim c = Claim(p, 101);
            Assert.AreEqual(2, c.Day);
            Assert.AreEqual(75, c.Coins);
        }

        [Test]
        public void OneGap_FreezesOnce()
        {
            var p = new PlayerProfile();
            Claim(p, 100);
            CalendarStatus s = LoginCalendar.Status(p, 102);
            Assert.IsTrue(s.UsesFreeze);
            Assert.AreEqual(2, s.Day);

            CalendarClaim c = Claim(p, 102);
            Assert.AreEqual(2, c.Day);
            Assert.IsTrue(p.FreezeUsedThisCycle);

            CalendarClaim second = Claim(p, 104);
            Assert.AreEqual(1, second.Day, "a second miss in the cycle restarts");
        }

        [Test]
        public void LongGap_Restarts()
        {
            var p = new PlayerProfile();
            Claim(p, 100);
            Claim(p, 101);
            Assert.IsTrue(LoginCalendar.Status(p, 104).Restarts);
            CalendarClaim c = Claim(p, 104);
            Assert.AreEqual(1, c.Day);
            Assert.AreEqual(2, p.CalendarDay);
        }

        [Test]
        public void Day7_ThenNewCycle()
        {
            var p = new PlayerProfile();
            Claim(p, 100);
            Claim(p, 102);   // freeze spent in this cycle
            CalendarClaim c = default;
            for (int d = 103; d <= 107; d++) c = Claim(p, d);
            Assert.AreEqual(7, c.Day);
            Assert.IsFalse(p.FreezeUsedThisCycle, "a new cycle gets its freeze back");
            Assert.AreEqual(1, Claim(p, 108).Day);
        }

        [Test]
        public void Rewind_GrantsNothing()
        {
            var p = new PlayerProfile();
            Claim(p, 100);
            Assert.IsFalse(LoginCalendar.Status(p, 99).CanClaim);
            Assert.IsFalse(LoginCalendar.Status(p, 100).CanClaim);
            Assert.IsFalse(Claim(p, 99).Ok);
            Assert.AreEqual(100, p.LastClaimDayNumber);
            Assert.AreEqual(50, p.Coins);
        }

        [Test]
        public void Day4_LevelsTaffy()
        {
            var p = new PlayerProfile();
            for (int d = 100; d <= 102; d++) Claim(p, d);
            int coins = p.Coins;
            CalendarClaim c = Claim(p, 103);
            Assert.AreEqual(4, c.Day);
            Assert.IsTrue(c.TaffyLevelled);
            Assert.AreEqual(0, c.Coins);
            Assert.AreEqual(1, p.BoostLevel(PowerUpKind.Taffy));
            Assert.AreEqual(coins, p.Coins);

            var maxed = new PlayerProfile();
            maxed.SetBoostLevel(PowerUpKind.Taffy, 3);
            for (int d = 100; d <= 102; d++) Claim(maxed, d);
            CalendarClaim m = Claim(maxed, 103);
            Assert.IsFalse(m.TaffyLevelled);
            Assert.AreEqual(250, m.Coins);
            Assert.AreEqual(3, maxed.BoostLevel(PowerUpKind.Taffy));
        }

        private CalendarClaim ClaimDay7(PlayerProfile p, int seed)
        {
            for (int d = 100; d <= 105; d++) Claim(p, d);
            return Claim(p, 106, seed);
        }

        [Test]
        public void Chest_GivesUnownedExclusive()
        {
            var p = new PlayerProfile();
            CalendarClaim c = ClaimDay7(p, 3);
            Assert.AreEqual(7, c.Day);
            Assert.AreEqual(300, c.Coins);
            Assert.That(c.ItemId, Is.EqualTo("excl_a").Or.EqualTo("excl_b"));
            Assert.IsTrue(p.Owns(c.ItemId));
            Assert.AreEqual(c.ItemId, p.LastChestItemId);
            Assert.IsFalse(c.CollectionComplete);
        }

        [Test]
        public void Chest_NeverDuplicates()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var p = new PlayerProfile();
                p.OwnedItemIds.Add("excl_a");
                Assert.AreEqual("excl_b", ClaimDay7(p, seed).ItemId, "seed " + seed);
            }
        }

        [Test]
        public void Chest_AllOwned_GivesCoins()
        {
            var p = new PlayerProfile();
            p.OwnedItemIds.Add("excl_a");
            p.OwnedItemIds.Add("excl_b");
            CalendarClaim c = ClaimDay7(p, 5);
            Assert.AreEqual("", c.ItemId);
            Assert.IsTrue(c.CollectionComplete);
            Assert.AreEqual(800, c.Coins);
        }
    }
}
