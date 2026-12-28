using NUnit.Framework;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>
    /// Old saves as a live player's device would load them: v1 (gate-count score), v2 (points) and
    /// on to v3 (progression and the shop).
    /// </summary>
    public sealed class ProfileMigrationTests
    {
        private const string V1Veteran =
            "{\"version\":1,\"BestScore\":23,\"BestStreak\":23,\"RunsPlayed\":41,\"TotalGatesCleared\":380," +
            "\"coins\":512,\"Muted\":false,\"HasSeenSteerHint\":true,\"ShowArrows\":false," +
            "\"OwnedKartIds\":[\"kart_classic\"],\"EquippedKartId\":\"kart_classic\"}";

        [Test]
        public void V1_save_keeps_its_records_and_coins()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V1Veteran);
            p.Sanitise();

            Assert.AreEqual(PlayerProfile.CurrentVersion, p.Version);
            Assert.AreEqual(23, p.BestScore, "most gates survives as distance");
            Assert.AreEqual(0, p.BestPoints, "a gate count is not a points score");
            Assert.AreEqual(512, p.Coins);
            Assert.AreEqual(41, p.RunsPlayed);
        }

        [Test]
        public void V1_veteran_is_not_taught_the_lie_again()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V1Veteran);
            p.Sanitise();
            Assert.IsTrue(p.HasSeenLieTip);
        }

        [Test]
        public void Brand_new_profile_is_taught_the_lie()
        {
            var p = new PlayerProfile();
            p.Sanitise();
            Assert.IsFalse(p.HasSeenLieTip);
            Assert.AreEqual(PlayerProfile.CurrentVersion, p.Version);
        }

        [Test]
        public void V2_round_trips()
        {
            var p = new PlayerProfile { BestPoints = 940, BestMultiplier = 4, HasSeenLieTip = true };
            p.AddCoins(77);
            PlayerProfile back = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            back.Sanitise();
            Assert.AreEqual(940, back.BestPoints);
            Assert.AreEqual(4, back.BestMultiplier);
            Assert.AreEqual(77, back.Coins);
            Assert.IsTrue(back.HasSeenLieTip);
        }

        private const string V2WithKarts =
            "{\"version\":2,\"BestPoints\":1800,\"BestScore\":40,\"BestMultiplier\":5,\"RunsPlayed\":12," +
            "\"coins\":930,\"HasSeenLieTip\":true," +
            "\"OwnedKartIds\":[\"kart_classic\",\"kart_sky\"],\"EquippedKartId\":\"kart_sky\"}";

        [Test]
        public void V2_karts_fold_into_owned_items_and_stay_equipped()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V2WithKarts);
            p.Sanitise();

            Assert.AreEqual(3, p.Version);
            Assert.AreEqual(930, p.Coins);
            Assert.AreEqual(1800, p.BestPoints);
            Assert.IsTrue(p.Owns("kart_sky"));
            Assert.AreEqual("kart_sky", p.EquippedKartId);
            Assert.IsEmpty(p.OwnedKartIds, "the legacy list is emptied once folded in");
            Assert.AreEqual(StarterItems.Driver, p.EquippedDriverId);
            Assert.AreEqual(StarterItems.Trail, p.EquippedTrailId);
            Assert.AreEqual(0, p.TotalXp);
            Assert.AreEqual(PowerUpSet.KindCount, p.BoostLevels.Count);
        }

        [Test]
        public void V1_save_migrates_all_the_way_to_v3()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V1Veteran);
            p.Sanitise();
            Assert.AreEqual(3, p.Version);
            Assert.AreEqual(512, p.Coins);
            Assert.AreEqual(StarterItems.Kart, p.EquippedKartId);
            Assert.IsTrue(p.Owns(StarterItems.Driver));
        }

        [Test]
        public void Equipped_item_not_owned_falls_back_to_the_starter()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(
                "{\"version\":3,\"EquippedKartId\":\"kart_hacked\",\"EquippedTrailId\":\"\"}");
            p.Sanitise();
            Assert.AreEqual(StarterItems.Kart, p.EquippedKartId);
            Assert.AreEqual(StarterItems.Trail, p.EquippedTrailId);
        }

        [Test]
        public void V3_round_trips()
        {
            var p = new PlayerProfile { TotalXp = 4321, HeadStartShields = 2 };
            p.Sanitise();
            p.OwnedItemIds.Add("trail_stars");
            p.EquippedTrailId = "trail_stars";
            p.SetBoostLevel(PowerUpKind.Magnet, 3);

            PlayerProfile back = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            back.Sanitise();
            Assert.AreEqual(4321, back.TotalXp);
            Assert.AreEqual(2, back.HeadStartShields);
            Assert.AreEqual("trail_stars", back.EquippedTrailId);
            Assert.AreEqual(3, back.BoostLevel(PowerUpKind.Magnet));
            Assert.AreEqual(0, back.BoostLevel(PowerUpKind.Taffy));
        }
    }
}
