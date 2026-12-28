using NUnit.Framework;
using UnityEngine;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>Profile v1 (gate-count score) to v2 (points), as a live player's save would load.</summary>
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
    }
}
