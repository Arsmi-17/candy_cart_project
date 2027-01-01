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

            Assert.AreEqual(PlayerProfile.CurrentVersion, p.Version);
            Assert.AreEqual(930, p.Coins);
            Assert.AreEqual(1800, p.BestPoints);
            Assert.IsTrue(p.Owns("kart_sky"), "the old kart is now a paint");
            Assert.IsTrue(p.Owns("body_scooter"), "and owning it grants its body");
            Assert.AreEqual("kart_sky", p.EquippedPaintId);
            Assert.AreEqual("body_scooter", p.EquippedKartId);
            Assert.IsEmpty(p.OwnedKartIds, "the legacy list is emptied once folded in");
            Assert.AreEqual(StarterItems.Driver, p.EquippedDriverId);
            Assert.AreEqual(StarterItems.Trail, p.EquippedTrailId);
            Assert.AreEqual(0, p.TotalXp);
            Assert.AreEqual(PowerUpSet.KindCount, p.BoostLevels.Count);
        }

        [Test]
        public void V1_save_migrates_all_the_way()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V1Veteran);
            p.Sanitise();
            Assert.AreEqual(PlayerProfile.CurrentVersion, p.Version);
            Assert.AreEqual(512, p.Coins);
            Assert.AreEqual(StarterItems.Kart, p.EquippedKartId);
            Assert.AreEqual(StarterItems.Paint, p.EquippedPaintId);
            Assert.IsTrue(p.Owns(StarterItems.Driver));
        }

        [Test]
        public void Equipped_item_not_owned_falls_back_to_the_starter()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(
                "{\"version\":3,\"EquippedKartId\":\"kart_hacked\",\"EquippedTrailId\":\"\"}");
            p.Sanitise();
            Assert.AreEqual(StarterItems.Kart, p.EquippedKartId);
            Assert.AreEqual(StarterItems.Paint, p.EquippedPaintId);
            Assert.AreEqual(StarterItems.Trail, p.EquippedTrailId);
        }

        private const string V3Collector =
            "{\"version\":3,\"coins\":40,\"TotalXp\":9000," +
            "\"OwnedItemIds\":[\"kart_classic\",\"kart_sky\",\"kart_plum\",\"kart_licorice\",\"trail_stars\"]," +
            "\"EquippedKartId\":\"kart_plum\",\"EquippedDriverId\":\"driver_mascot\",\"EquippedTrailId\":\"trail_stars\"}";

        [Test]
        public void V3_karts_become_paints_and_grant_their_bodies()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V3Collector);
            p.Sanitise();
            Assert.AreEqual(PlayerProfile.CurrentVersion, p.Version);
            Assert.AreEqual("kart_plum", p.EquippedPaintId);
            Assert.AreEqual("body_pod", p.EquippedKartId);
            foreach (string body in new[] { StarterItems.Kart, "body_scooter", "body_pod", "body_luxe" })
                Assert.IsTrue(p.Owns(body), body);
            Assert.IsFalse(p.Owns("body_buggy"), "no berry kart, no buggy");
            Assert.AreEqual("trail_stars", p.EquippedTrailId);
            Assert.AreEqual(40, p.Coins);
        }

        [Test]
        public void V4_is_not_migrated_twice()
        {
            var p = new PlayerProfile();
            p.Sanitise();
            p.OwnedItemIds.Add("body_buggy");
            p.OwnedItemIds.Add("kart_mochi");
            p.EquippedKartId = "body_buggy";
            p.EquippedPaintId = "kart_mochi";
            PlayerProfile back = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            back.Sanitise();
            Assert.AreEqual("body_buggy", back.EquippedKartId);
            Assert.AreEqual("kart_mochi", back.EquippedPaintId);
            Assert.IsFalse(back.Owns("body_pod"), "a v4 paint does not grant a body");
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
    

        private const string V4Player =
            "{\"version\":4,\"BestPoints\":2500,\"RunsPlayed\":30,\"coins\":900,\"TotalXp\":3000," +
            "\"OwnedItemIds\":[\"body_tub\",\"kart_classic\",\"body_pod\"],\"EquippedKartId\":\"body_pod\"," +
            "\"EquippedPaintId\":\"kart_classic\"}";

        [Test]
        public void V4_gains_mode_fields_with_defaults()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V4Player);
            p.Sanitise();
            Assert.AreEqual(PlayerProfile.CurrentVersion, p.Version);
            Assert.AreEqual("classic", p.SelectedModeId);
            Assert.IsNotNull(p.SeenModeIds);
            Assert.AreEqual(0, p.SeenModeIds.Count);
            Assert.AreEqual(0, p.BestTimeAttack);
            Assert.AreEqual(-1, p.ChallengeDayNumber, "no Daily has been ranked yet");
            Assert.AreEqual(0, p.ChallengeRankedPoints);
            Assert.AreEqual(0, p.ChallengeTier);
            Assert.AreEqual(2500, p.BestPoints);
            Assert.AreEqual(900, p.Coins);
            Assert.AreEqual("body_pod", p.EquippedKartId);
        }

        [Test]
        public void V5_bad_values_are_repaired()
        {
            var p = new PlayerProfile
            {
                SelectedModeId = "", BestTimeAttack = -5, ChallengeRankedPoints = -1, ChallengeTier = 9,
                ChallengeDayNumber = -40, SeenModeIds = null,
            };
            p.Sanitise();
            Assert.AreEqual("classic", p.SelectedModeId);
            Assert.AreEqual(0, p.BestTimeAttack);
            Assert.AreEqual(0, p.ChallengeRankedPoints);
            Assert.AreEqual(3, p.ChallengeTier);
            Assert.AreEqual(-1, p.ChallengeDayNumber);
            Assert.IsNotNull(p.SeenModeIds);
        }

        [Test]
        public void V5_round_trips()
        {
            var p = new PlayerProfile { SelectedModeId = "zen", BestTimeAttack = 1234, ChallengeDayNumber = 361,
                ChallengeRankedPoints = 1800, ChallengeTier = 2 };
            p.SeenModeIds.Add("zen");
            p.Sanitise();
            PlayerProfile back = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            back.Sanitise();
            Assert.AreEqual("zen", back.SelectedModeId);
            Assert.AreEqual(1234, back.BestTimeAttack);
            Assert.AreEqual(361, back.ChallengeDayNumber);
            Assert.AreEqual(1800, back.ChallengeRankedPoints);
            Assert.AreEqual(2, back.ChallengeTier);
            CollectionAssert.AreEqual(new[] { "zen" }, back.SeenModeIds);
        }

        private const string V5Player =
            "{\"version\":5,\"BestPoints\":2500,\"coins\":900,\"SelectedModeId\":\"zen\"," +
            "\"OwnedItemIds\":[\"body_tub\",\"kart_classic\"]}";

        [Test]
        public void V5Save_GetsCalendarAndMissionDefaults()
        {
            PlayerProfile p = JsonUtility.FromJson<PlayerProfile>(V5Player);
            p.Sanitise();
            Assert.AreEqual(6, PlayerProfile.CurrentVersion);
            Assert.AreEqual(6, p.Version);
            Assert.AreEqual(1, p.CalendarDay);
            Assert.AreEqual(-1, p.LastClaimDayNumber);
            Assert.IsFalse(p.FreezeUsedThisCycle);
            Assert.AreEqual(-1, p.MissionDayNumber);
            Assert.AreEqual(-1, p.RerollUsedDay);
            Assert.IsNotNull(p.Missions);
            Assert.AreEqual(0, p.Missions.Count);
            Assert.AreEqual("zen", p.SelectedModeId);
        }

        [Test]
        public void V6_RepairsBrokenDailyFields()
        {
            var p = new PlayerProfile
            {
                CalendarDay = 9, LastClaimDayNumber = -7, LastChestItemId = null,
                Missions = null, MissionDayNumber = -3, RerollUsedDay = -5,
            };
            p.Sanitise();
            Assert.AreEqual(1, p.CalendarDay, "out of range restarts the cycle");
            Assert.AreEqual(-1, p.LastClaimDayNumber);
            Assert.AreEqual("", p.LastChestItemId);
            Assert.IsNotNull(p.Missions);
            Assert.AreEqual(-1, p.MissionDayNumber);
            Assert.AreEqual(-1, p.RerollUsedDay);

            var q = new PlayerProfile();
            q.Missions.Add(null);
            q.Missions.Add(new MissionSlot { TemplateId = null, Progress = -4 });
            q.Sanitise();
            Assert.AreEqual(1, q.Missions.Count);
            Assert.AreEqual("", q.Missions[0].TemplateId);
            Assert.AreEqual(0, q.Missions[0].Progress);
        }

        [Test]
        public void V6_round_trips()
        {
            var p = new PlayerProfile { CalendarDay = 4, LastClaimDayNumber = 362, FreezeUsedThisCycle = true,
                LastChestItemId = "kart_sugarstar", MissionDayNumber = 362, MissionChestClaimed = true, RerollUsedDay = 362 };
            p.Missions.Add(new MissionSlot { TemplateId = "e_runs", Progress = 2, Claimed = true });
            p.Sanitise();
            PlayerProfile back = JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(p));
            back.Sanitise();
            Assert.AreEqual(4, back.CalendarDay);
            Assert.AreEqual(362, back.LastClaimDayNumber);
            Assert.IsTrue(back.FreezeUsedThisCycle);
            Assert.AreEqual("kart_sugarstar", back.LastChestItemId);
            Assert.IsTrue(back.MissionChestClaimed);
            Assert.AreEqual(362, back.RerollUsedDay);
            Assert.AreEqual("e_runs", back.Missions[0].TemplateId);
            Assert.AreEqual(2, back.Missions[0].Progress);
            Assert.IsTrue(back.Missions[0].Claimed);
        }
    }
}
