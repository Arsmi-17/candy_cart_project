using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>The JSON each phone gets with its Party screen.</summary>
    public sealed class PocketScreensTests
    {
        private sealed class FakeRound : IPartyRound
        {
            public readonly Dictionary<int, int> Places = new Dictionary<int, int>();
            public readonly Dictionary<int, int> GateCounts = new Dictionary<int, int>();
            public readonly HashSet<int> Alive = new HashSet<int>();

            public int PlayerCount { get; set; }
            public int WinnerSlot { get; set; }
            public bool IsSeatAlive(int slot) => Alive.Contains(slot);
            public int Gates(int slot) => GateCounts.TryGetValue(slot, out int g) ? g : 0;
            public int PlaceOf(int slot) => Places.TryGetValue(slot, out int p) ? p : 0;
            public readonly HashSet<int> SatOutSeats = new HashSet<int>();
            public bool SatOut(int slot) => SatOutSeats.Contains(slot);
        }

        // The kart catalogue's prices and unlock levels (ShopBuilder: Buggy LV 2, Pod LV 5, Luxe LV 12).
        private static readonly Dictionary<string, (int price, int level)> Karts = new Dictionary<string, (int, int)>
        {
            { "body_tub", (0, 1) }, { "body_scooter", (500, 1) }, { "body_buggy", (800, 2) }, { "body_pod", (1000, 5) }, { "body_luxe", (2500, 12) },
        };

        private static ShopCatalog.ItemDef ItemOf(string id) =>
            Karts.TryGetValue(id, out var k)
                ? new ShopCatalog.ItemDef { id = id, category = ShopCategory.Kart, source = UnlockSource.Shop, price = k.price, unlockLevel = k.level }
                : null;

        private static SeatSave Save(bool signedIn = false, bool saved = true, int level = 20) => new SeatSave(signedIn, saved, level);

        private static PartyLobby Lobby(params string[] names)
        {
            var lobby = new PartyLobby();
            for (int i = 0; i < names.Length; i++) lobby.Join(i + 1, names[i]);
            return lobby;
        }

        private static PlayerProfile WithCoins(int coins)
        {
            var p = new PlayerProfile();
            p.Sanitise();
            p.AddCoins(coins);
            return p;
        }

        private static SeatScreen Parse(string json) => JsonUtility.FromJson<SeatScreen>(json);

        [Test]
        public void GaragePayloadForLockedPick()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");
            lobby.OpenGarage();
            while (lobby.Seat(2).BodyId != "body_pod") lobby.Browse(2, 1);

            string json = PocketScreens.Seat(lobby, 2, null, Save(), ItemOf);

            StringAssert.Contains("\"kart\":\"body_pod\"", json);
            StringAssert.Contains("\"kartState\":\"locked\"", json);
            StringAssert.Contains("\"ready\":false", json);
            StringAssert.Contains("\"host\":false", json);
        }

        [Test]
        public void PlayersListStates()
        {
            PartyLobby lobby = Lobby("Ann", "Bob", "Cat");
            lobby.OpenGarage();
            lobby.TryReady(1);

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 1, null, Save(), ItemOf));

            Assert.AreEqual(3, screen.players.Length);
            Assert.AreEqual("ready", screen.players[0].state);
            Assert.AreEqual("picking", screen.players[2].state);
            Assert.AreEqual("Cat", screen.players[2].name);
            Assert.IsTrue(screen.host);
        }

        [Test]
        public void LobbyStatesShowTheHost()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 2, null, Save(), ItemOf));

            Assert.AreEqual("host", screen.players[0].state);
            Assert.AreEqual("joined", screen.players[1].state);
        }

        [Test]
        public void OutPayloadCarriesPlaceAndRewards()
        {
            PartyLobby lobby = Lobby("Ann", "Bob", "Cat");
            var round = new FakeRound { PlayerCount = 3 };
            round.Alive.Add(1);
            round.Places[3] = 3;
            round.GateCounts[3] = 7;

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 3, round, Save(signedIn: true), ItemOf));

            PartyReward expected = PartyRewards.For(3, 7);
            Assert.AreEqual(3, screen.place);
            Assert.AreEqual(7, screen.gates);
            Assert.AreEqual(19, screen.rewardCoins);
            Assert.AreEqual(26, screen.rewardXp);
            Assert.AreEqual(expected.Coins, screen.rewardCoins);
            Assert.AreEqual(expected.Xp, screen.rewardXp);
            Assert.IsTrue(screen.signedIn);
        }

        [Test]
        public void ASeatThatSatOutEarnsNothingOnItsScreenOrTheRanks()
        {
            PartyLobby lobby = Lobby("Ann", "Bob", "Cat");
            lobby.SetAway(3, true); // Cat's phone left the controls before the race
            lobby.OpenGarage();
            lobby.TryReady(1);
            lobby.TryReady(2);
            lobby.BeginRace();
            lobby.ShowResults();
            Assert.AreEqual(PartyPhase.Results, lobby.Phase);
            var round = new FakeRound { PlayerCount = 3, WinnerSlot = 1 };
            round.Places[1] = 1;
            round.Places[2] = 2;
            round.Places[3] = 3;
            round.SatOutSeats.Add(3);

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 3, round, Save(signedIn: true), ItemOf));

            Assert.AreEqual(3, screen.place);
            Assert.AreEqual(0, screen.rewardCoins);
            Assert.AreEqual(0, screen.rewardXp);
            SeatRank cat = System.Array.Find(screen.ranks, r => r.slot == 3);
            Assert.AreEqual(0, cat.coins);
            Assert.AreEqual(0, cat.xp);
            Assert.AreEqual(PartyRewards.For(2, 0).Coins, System.Array.Find(screen.ranks, r => r.slot == 2).coins);
        }

        [Test]
        public void ResultsRanksSortedByPlace()
        {
            PartyLobby lobby = Lobby("Ann", "Bob", "Cat");
            lobby.OpenGarage();
            for (int slot = 1; slot <= 3; slot++) lobby.TryReady(slot);
            lobby.BeginRace();
            lobby.ShowResults();
            var round = new FakeRound { PlayerCount = 3, WinnerSlot = 2 };
            round.Places[1] = 3; round.GateCounts[1] = 1;
            round.Places[2] = 1; round.GateCounts[2] = 9;
            round.Places[3] = 2; round.GateCounts[3] = 4;

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 1, round, Save(), ItemOf));

            Assert.AreEqual(2, screen.winner);
            Assert.AreEqual(3, screen.ranks.Length);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, new[] { screen.ranks[0].place, screen.ranks[1].place, screen.ranks[2].place });
            CollectionAssert.AreEqual(new[] { 2, 3, 1 }, new[] { screen.ranks[0].slot, screen.ranks[1].slot, screen.ranks[2].slot });
            Assert.AreEqual("Bob", screen.ranks[0].name);
            Assert.AreEqual(9, screen.ranks[0].gates);
            Assert.AreEqual(PartyRewards.For(1, 9).Coins, screen.ranks[0].coins);
            Assert.AreEqual(PartyRewards.For(1, 9).Xp, screen.ranks[0].xp);
        }

        [Test]
        public void PlayersAndRanksCarryEachSeatsKartAndGates()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");
            lobby.OpenGarage();
            while (lobby.Seat(2).BodyId != "body_scooter") lobby.Browse(2, 1);
            lobby.TryReady(1);
            lobby.TryReady(2);
            lobby.BeginRace();
            var round = new FakeRound { PlayerCount = 2 };
            round.Alive.Add(2);
            round.GateCounts[1] = 3; round.Places[1] = 2;
            round.GateCounts[2] = 7;

            SeatScreen racing = Parse(PocketScreens.Seat(lobby, 1, round, Save(), ItemOf));

            Assert.AreEqual("body_tub", racing.players[0].kart);
            Assert.AreEqual(3, racing.players[0].gates);
            Assert.AreEqual("body_scooter", racing.players[1].kart);
            Assert.AreEqual(7, racing.players[1].gates);

            round.Places[2] = 1; round.WinnerSlot = 2;
            lobby.ShowResults();
            SeatScreen results = Parse(PocketScreens.Seat(lobby, 1, round, Save(), ItemOf));

            Assert.AreEqual(2, results.ranks[0].slot);
            Assert.AreEqual("body_scooter", results.ranks[0].kart);
            Assert.AreEqual("body_tub", results.ranks[1].kart);
        }

        [Test]
        public void PlayersOutsideARaceHaveNoGates()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 2, null, Save(), ItemOf));

            Assert.AreEqual("body_tub", screen.players[1].kart);
            Assert.AreEqual(0, screen.players[1].gates);
        }

        [Test]
        public void ShopStates()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");
            lobby.SetProfile(2, WithCoins(900));

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 2, null, Save(), ItemOf));

            Assert.AreEqual(900, screen.coins);
            Assert.AreEqual(5, screen.shop.Length);
            for (int i = 0; i < PartyKarts.Order.Length; i++) Assert.AreEqual(PartyKarts.Order[i], screen.shop[i].id);
            Assert.AreEqual("owned", screen.shop[0].state);                                // body_tub
            Assert.AreEqual("buy", screen.shop[2].state);                                  // body_buggy, 800
            Assert.AreEqual(800, screen.shop[2].price);
            Assert.AreEqual("short", screen.shop[4].state);                                // body_luxe, 2500
        }

        [TestCase(1, "locked")]   // below Berry Buggy's LV 2
        [TestCase(2, "buy")]      // at it
        [TestCase(3, "buy")]      // above it
        public void ShopItemFollowsTheSeatsLevel(int level, string buggyState)
        {
            PartyLobby lobby = Lobby("Ann", "Bob");
            lobby.SetProfile(2, WithCoins(900));

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 2, null, Save(level: level), ItemOf));

            SeatShopItem buggy = screen.shop[2];
            Assert.AreEqual("body_buggy", buggy.id);
            Assert.AreEqual(buggyState, buggy.state);
            Assert.AreEqual(buggyState == "locked" ? 2 : 0, buggy.level);
            Assert.AreEqual(800, buggy.price);
            Assert.AreEqual("owned", screen.shop[0].state);   // owned karts never show a level lock
        }

        [Test]
        public void LevelLockComesBeforeCoins()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");
            lobby.SetProfile(2, WithCoins(100));

            SeatScreen screen = Parse(PocketScreens.Seat(lobby, 2, null, Save(level: 4), ItemOf));

            Assert.AreEqual("short", screen.shop[2].state);   // Buggy LV 2: unlocked, but 800 > 100
            Assert.AreEqual("locked", screen.shop[3].state);  // Pod LV 5
            Assert.AreEqual(5, screen.shop[3].level);
            Assert.AreEqual("locked", screen.shop[4].state);  // Luxe LV 12
            Assert.AreEqual(12, screen.shop[4].level);
        }

        [Test]
        public void SavedFollowsTheSeatsSave()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");

            StringAssert.Contains("\"saved\":true", PocketScreens.Seat(lobby, 2, null, Save(saved: true), ItemOf));
            StringAssert.Contains("\"saved\":false", PocketScreens.Seat(lobby, 2, null, Save(saved: false), ItemOf));
        }

        [Test]
        public void NamesFallBack()
        {
            PartyLobby lobby = Lobby("Ann", "");

            string json = PocketScreens.Seat(lobby, 2, null, Save(), ItemOf);

            StringAssert.Contains("\"name\":\"P2\"", json);
            StringAssert.Contains("\"slot\":2", json);
        }

        [Test]
        public void ScreenIdsFollowThePhaseAndTheSeat()
        {
            Assert.AreEqual("lobby", PocketScreens.PartyScreen(PartyPhase.Lobby, false, false, false, false));
            Assert.AreEqual("party_garage", PocketScreens.PartyScreen(PartyPhase.Garage, false, false, false, false));
            Assert.AreEqual("party_race", PocketScreens.PartyScreen(PartyPhase.Racing, true, true, false, false));
            Assert.AreEqual("party_out", PocketScreens.PartyScreen(PartyPhase.Racing, true, false, false, false));
            Assert.AreEqual("party_shop", PocketScreens.PartyScreen(PartyPhase.Racing, true, false, false, true));
            Assert.AreEqual("party_paused", PocketScreens.PartyScreen(PartyPhase.Racing, true, false, true, true));
            Assert.AreEqual("party_wait", PocketScreens.PartyScreen(PartyPhase.Racing, false, false, false, false));
            Assert.AreEqual("party_wait", PocketScreens.PartyScreen(PartyPhase.Results, false, false, false, false));
            Assert.AreEqual("party_over", PocketScreens.PartyScreen(PartyPhase.Results, true, true, false, false));
            Assert.AreEqual("party_shop", PocketScreens.PartyScreen(PartyPhase.Results, true, false, false, true));
        }

        [Test]
        public void WithSeatOneAwayTheNextSeatIsHost()
        {
            PartyLobby lobby = Lobby("Ann", "Bob");
            lobby.SetAway(1, true);
            SeatScreen bob = Parse(PocketScreens.Seat(lobby, 2, null, Save(), ItemOf));
            Assert.IsTrue(bob.host);
            Assert.AreEqual(2, bob.hostSlot);
            Assert.AreEqual("host", bob.players[1].state);
            Assert.IsFalse(Parse(PocketScreens.Seat(lobby, 1, null, Save(), ItemOf)).host);
        }

        [Test]
        public void AnAwaySeatShowsAwayInTheLobbyAndTheGarage()
        {
            PartyLobby lobby = Lobby("Ann", "Bob", "Cat");
            lobby.SetAway(2, true);
            Assert.AreEqual("away", Parse(PocketScreens.Seat(lobby, 1, null, Save(), ItemOf)).players[1].state);
            lobby.OpenGarage();
            SeatScreen garage = Parse(PocketScreens.Seat(lobby, 1, null, Save(), ItemOf));
            Assert.AreEqual("away", garage.players[1].state);
            Assert.AreEqual("picking", garage.players[2].state);
        }
    }
}
