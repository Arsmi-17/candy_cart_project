using System.Linq;
using System.Reflection;
using NUnit.Framework;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>
    /// Kart perks (Docs/superpowers/specs/2026-12-28-kart-bodies-design.md): coins, power-up
    /// durations and the start shield. Never points.
    /// </summary>
    public sealed class PerkTests
    {
        private static ShopCatalog.ItemDef Body(string id, KartPerk perk, float value) =>
            new ShopCatalog.ItemDef { id = id, category = ShopCategory.Kart, perk = perk, perkValue = value };

        private static readonly ShopCatalog.ItemDef Tub = Body(StarterItems.Kart, KartPerk.None, 0f);
        private static readonly ShopCatalog.ItemDef Scooter = Body("body_scooter", KartPerk.MagnetLonger, 1.3f);
        private static readonly ShopCatalog.ItemDef Buggy = Body("body_buggy", KartPerk.CoinBonus, 1.1f);
        private static readonly ShopCatalog.ItemDef Pod = Body("body_pod", KartPerk.StartShield, 0f);
        private static readonly ShopCatalog.ItemDef Luxe = Body("body_luxe", KartPerk.PowerUpLonger, 1.2f);

        [Test]
        public void Buggy_adds_a_tenth_to_coins_rounded_up()
        {
            Assert.AreEqual(11, PerkRules.Coins(10, Buggy));
            Assert.AreEqual(2, PerkRules.Coins(1, Buggy), "ceil(1.1): small awards round up");
            Assert.AreEqual(0, PerkRules.Coins(0, Buggy));
            Assert.AreEqual(10, PerkRules.Coins(10, Tub));
            Assert.AreEqual(10, PerkRules.Coins(10, Luxe));
            Assert.AreEqual(10, PerkRules.Coins(10, null));
        }

        [Test]
        public void Scooter_lengthens_only_the_magnet()
        {
            Assert.AreEqual(13f, PerkRules.Duration(PowerUpKind.Magnet, 10f, Scooter), 1e-4f);
            Assert.AreEqual(10f, PerkRules.Duration(PowerUpKind.Taffy, 10f, Scooter), 1e-4f);
            Assert.AreEqual(10f, PerkRules.Duration(PowerUpKind.Magnet, 10f, Tub), 1e-4f);
            Assert.AreEqual(10f, PerkRules.Duration(PowerUpKind.Magnet, 10f, null), 1e-4f);
        }

        [Test]
        public void Luxe_lengthens_every_timed_power_up()
        {
            Assert.AreEqual(12f, PerkRules.Duration(PowerUpKind.Taffy, 10f, Luxe), 1e-4f);
            Assert.AreEqual(12f, PerkRules.Duration(PowerUpKind.Magnet, 10f, Luxe), 1e-4f);
            Assert.AreEqual(12f, PerkRules.Duration(PowerUpKind.Double, 10f, Luxe), 1e-4f);
            Assert.AreEqual(0f, PerkRules.Duration(PowerUpKind.Shield, 0f, Luxe), 1e-4f, "the shield is not timed");
        }

        [Test]
        public void Pod_starts_shielded()
        {
            Assert.IsTrue(PerkRules.StartsShielded(Pod));
            Assert.IsFalse(PerkRules.StartsShielded(Tub));
            Assert.IsFalse(PerkRules.StartsShielded(null));
        }

        [Test]
        public void Perks_have_no_say_in_points()
        {
            // Perks reach a run only through these three. A points perk would need a new one here,
            // and that is a leaderboard decision, not a tuning one.
            string[] api = typeof(PerkRules).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Select(m => m.Name).Distinct().OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "Coins", "Duration", "StartsShielded" }, api);
        }

        [Test]
        public void Old_kart_ids_map_to_their_bodies()
        {
            Assert.AreEqual(StarterItems.Kart, LegacyKarts.BodyOf("kart_classic"));
            Assert.AreEqual("body_scooter", LegacyKarts.BodyOf("kart_sky"));
            Assert.AreEqual("body_scooter", LegacyKarts.BodyOf("kart_minty"));
            Assert.AreEqual("body_buggy", LegacyKarts.BodyOf("kart_berry"));
            Assert.AreEqual("body_pod", LegacyKarts.BodyOf("kart_mochi"));
            Assert.AreEqual("body_pod", LegacyKarts.BodyOf("kart_plum"));
            Assert.AreEqual("body_luxe", LegacyKarts.BodyOf("kart_licorice"));
            Assert.AreEqual("body_luxe", LegacyKarts.BodyOf("kart_sugarstar"));
            Assert.AreEqual(StarterItems.Kart, LegacyKarts.BodyOf("kart_unknown"));
        }
    }
}
