using NUnit.Framework;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>Level curve (xpToNext = 100 + 60 × level, max 30) and the shop's purchase rules.</summary>
    public sealed class ProgressionTests
    {
        private static LevelCurve Curve() => new LevelCurve(100, 60, 30, 10, 5);

        // --- level curve -------------------------------------------------------------------

        [Test]
        public void Xp_thresholds_follow_the_plan_curve()
        {
            LevelCurve c = Curve();
            Assert.AreEqual(160, c.XpToNext(1));
            Assert.AreEqual(220, c.XpToNext(2));
            Assert.AreEqual(0, c.XpAtLevel(1));
            Assert.AreEqual(160, c.XpAtLevel(2));
            Assert.AreEqual(380, c.XpAtLevel(3));
        }

        [TestCase(0, 1)]
        [TestCase(159, 1)]
        [TestCase(160, 2)]
        [TestCase(379, 2)]
        [TestCase(380, 3)]
        [TestCase(28999, 29)]
        [TestCase(29000, 30)]
        [TestCase(int.MaxValue, 30)]
        public void Level_for_xp(int xp, int level) => Assert.AreEqual(level, Curve().LevelFor(xp));

        [Test]
        public void Fraction_into_level()
        {
            LevelCurve c = Curve();
            Assert.AreEqual(0f, c.FractionIntoLevel(160), 1e-4f);
            Assert.AreEqual(0.5f, c.FractionIntoLevel(160 + 110), 1e-4f);
            Assert.AreEqual(1f, c.FractionIntoLevel(1_000_000), 1e-4f, "top level shows a full bar");
        }

        [Test]
        public void Run_xp_is_points_over_ten_with_a_floor()
        {
            LevelCurve c = Curve();
            Assert.AreEqual(5, c.XpForRun(0));
            Assert.AreEqual(5, c.XpForRun(40));
            Assert.AreEqual(123, c.XpForRun(1234));
        }

        // --- shop rules --------------------------------------------------------------------

        private static ShopCatalog Catalog()
        {
            var catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            catalog.SetContent(new[]
            {
                Item(StarterItems.Kart, ShopCategory.Kart, 0, 1),
                Item("kart_sky", ShopCategory.Kart, 500, 1),
                Item("kart_plum", ShopCategory.Kart, 1500, 8),
                new ShopCatalog.ItemDef { id = "kart_star", category = ShopCategory.Kart, source = UnlockSource.Calendar, unlockLevel = 1 },
                Item("trail_stars", ShopCategory.Trail, 1200, 4),
            }, new[]
            {
                new ShopCatalog.BoostDef
                {
                    kind = PowerUpKind.Taffy, prices = new[] { 250, 500, 1000 }, bonusSeconds = new[] { 1f, 2f, 3f },
                },
            });
            return catalog;
        }

        private static ShopCatalog.ItemDef Item(string id, ShopCategory category, int price, int level) =>
            new ShopCatalog.ItemDef { id = id, category = category, price = price, unlockLevel = level };

        private static PlayerProfile Rich(int coins)
        {
            var p = new PlayerProfile();
            p.AddCoins(coins);
            p.Sanitise();
            return p;
        }

        [Test]
        public void Card_states()
        {
            ShopCatalog c = Catalog();
            PlayerProfile p = Rich(600);
            Assert.AreEqual(ItemState.Equipped, ShopRules.StateOf(p, c.Find(StarterItems.Kart), 1));
            Assert.AreEqual(ItemState.Affordable, ShopRules.StateOf(p, c.Find("kart_sky"), 1));
            Assert.AreEqual(ItemState.LockedByLevel, ShopRules.StateOf(p, c.Find("kart_plum"), 7));
            Assert.AreEqual(ItemState.TooExpensive, ShopRules.StateOf(p, c.Find("kart_plum"), 8));
            Assert.AreEqual(ItemState.LockedBySource, ShopRules.StateOf(p, c.Find("kart_star"), 30));
        }

        [Test]
        public void Buying_spends_coins_owns_and_equips()
        {
            ShopCatalog c = Catalog();
            PlayerProfile p = Rich(600);
            Assert.AreEqual(PurchaseResult.Bought, ShopRules.TryBuy(p, c.Find("kart_sky"), 1));
            Assert.AreEqual(100, p.Coins);
            Assert.IsTrue(p.Owns("kart_sky"));
            Assert.AreEqual("kart_sky", p.EquippedKartId);
            Assert.AreEqual(ItemState.Owned, ShopRules.StateOf(p, c.Find(StarterItems.Kart), 1));
            Assert.AreEqual(PurchaseResult.AlreadyOwned, ShopRules.TryBuy(p, c.Find("kart_sky"), 1));
            Assert.AreEqual(100, p.Coins, "a second buy costs nothing");
        }

        [Test]
        public void Locked_or_unaffordable_items_cannot_be_bought()
        {
            ShopCatalog c = Catalog();
            PlayerProfile p = Rich(5000);
            Assert.AreEqual(PurchaseResult.Locked, ShopRules.TryBuy(p, c.Find("kart_plum"), 7));
            Assert.AreEqual(PurchaseResult.Locked, ShopRules.TryBuy(p, c.Find("kart_star"), 30));
            Assert.AreEqual(5000, p.Coins);

            PlayerProfile poor = Rich(499);
            Assert.AreEqual(PurchaseResult.NotEnoughCoins, ShopRules.TryBuy(poor, c.Find("kart_sky"), 1));
            Assert.AreEqual(499, poor.Coins);
            Assert.IsFalse(poor.Owns("kart_sky"));
        }

        [Test]
        public void Equipping_needs_ownership_and_tabs_are_separate()
        {
            ShopCatalog c = Catalog();
            PlayerProfile p = Rich(2000);
            Assert.IsFalse(ShopRules.TryEquip(p, c.Find("kart_sky")));
            ShopRules.TryBuy(p, c.Find("trail_stars"), 4);
            Assert.AreEqual("trail_stars", p.EquippedTrailId);
            Assert.AreEqual(StarterItems.Kart, p.EquippedKartId, "a trail does not change the kart");
            Assert.IsTrue(ShopRules.TryEquip(p, c.Find(StarterItems.Kart)));
        }

        [Test]
        public void Upgrades_climb_to_max_and_add_seconds()
        {
            ShopCatalog c = Catalog();
            ShopCatalog.BoostDef taffy = c.Boost(PowerUpKind.Taffy);
            PlayerProfile p = Rich(1750);

            Assert.AreEqual(0f, ShopRules.BonusSeconds(p, c, PowerUpKind.Taffy));
            Assert.AreEqual(250, ShopRules.NextUpgradePrice(p, taffy));
            Assert.AreEqual(PurchaseResult.Bought, ShopRules.TryUpgrade(p, taffy));
            Assert.AreEqual(PurchaseResult.Bought, ShopRules.TryUpgrade(p, taffy));
            Assert.AreEqual(2f, ShopRules.BonusSeconds(p, c, PowerUpKind.Taffy));
            Assert.AreEqual(PurchaseResult.Bought, ShopRules.TryUpgrade(p, taffy));
            Assert.AreEqual(0, p.Coins);
            Assert.AreEqual(PurchaseResult.MaxedOut, ShopRules.TryUpgrade(p, taffy));
            Assert.AreEqual(3f, ShopRules.BonusSeconds(p, c, PowerUpKind.Taffy));
            Assert.AreEqual(0f, ShopRules.BonusSeconds(p, c, PowerUpKind.Magnet), "no upgrade defined");
            Assert.AreEqual(0f, ShopRules.BonusSeconds(p, null, PowerUpKind.Taffy), "no catalog, no bonus");
        }

        [Test]
        public void Head_start_shields_are_capped()
        {
            ShopCatalog c = Catalog();   // 150 each, max 5
            PlayerProfile p = Rich(10_000);
            for (int i = 0; i < 5; i++) Assert.AreEqual(PurchaseResult.Bought, ShopRules.TryBuyHeadStartShield(p, c));
            Assert.AreEqual(PurchaseResult.MaxedOut, ShopRules.TryBuyHeadStartShield(p, c));
            Assert.AreEqual(5, p.HeadStartShields);
            Assert.AreEqual(10_000 - 5 * 150, p.Coins);
        }
    }
}
