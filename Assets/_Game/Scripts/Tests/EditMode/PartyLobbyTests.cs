using NUnit.Framework;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>The party lobby and garage: seats, picks and ready-up.</summary>
    public sealed class PartyLobbyTests
    {
        private static PartyLobby Lobby(params string[] names)
        {
            var lobby = new PartyLobby();
            for (int i = 0; i < names.Length; i++) lobby.Join(i + 1, names[i]);
            return lobby;
        }

        private static PlayerProfile Equipped(string bodyId, bool owned)
        {
            var p = new PlayerProfile { EquippedKartId = bodyId };
            if (owned) p.OwnedItemIds.Add(bodyId);
            return p;
        }

        // body_tub, body_scooter, body_buggy, body_pod, body_luxe
        private static void BrowseTo(PartyLobby lobby, int slot, string bodyId)
        {
            for (int i = 0; i < PartyKarts.Order.Length && lobby.Seat(slot).BodyId != bodyId; i++)
                lobby.Browse(slot, 1);
        }

        [Test]
        public void GarageNeedsTwoPlayers()
        {
            var lobby = Lobby("A");
            Assert.IsFalse(lobby.OpenGarage());
            lobby.Join(2, "B");
            Assert.IsTrue(lobby.OpenGarage());
            Assert.AreEqual(PartyPhase.Garage, lobby.Phase);
        }

        [Test]
        public void FirstPickIsEquippedWhenRaceable()
        {
            var lobby = Lobby("A", "B");
            lobby.SetProfile(1, Equipped("body_pod", false));
            lobby.SetProfile(2, Equipped("body_pod", true));
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);
            Assert.AreEqual("body_pod", lobby.Seat(2).BodyId);
        }

        [Test]
        public void LockedKartCannotBeReady()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            lobby.TryReady(1);
            BrowseTo(lobby, 2, "body_pod");
            Assert.IsFalse(lobby.TryReady(2));
            Assert.IsFalse(lobby.Seat(2).Ready);
            Assert.IsFalse(lobby.AllReady);
        }

        [Test]
        public void BrowsingClearsReady()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            Assert.IsTrue(lobby.TryReady(1));
            lobby.Browse(1, 1);
            Assert.IsFalse(lobby.Seat(1).Ready);
        }

        [Test]
        public void BrowseWrapsAround()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            lobby.Browse(1, -1);
            Assert.AreEqual("body_luxe", lobby.Seat(1).BodyId);
            lobby.Browse(1, 1);
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);
        }

        [Test]
        public void AllReadyWhenEveryJoinedSeatReady()
        {
            var lobby = Lobby("A", "B", "C");
            lobby.OpenGarage();
            lobby.TryReady(1);
            lobby.TryReady(2);
            Assert.IsFalse(lobby.AllReady);
            lobby.TryReady(3);
            Assert.IsTrue(lobby.AllReady);
        }

        [Test]
        public void LeaveCompactsSeats()
        {
            var lobby = Lobby("A", "B", "C", "D");
            lobby.OpenGarage();
            BrowseTo(lobby, 4, "body_buggy");
            lobby.TryReady(4);
            lobby.Leave(3);
            Assert.AreEqual(3, lobby.Count);
            Assert.AreEqual("D", lobby.Seat(3).Name);
            Assert.AreEqual(3, lobby.Seat(3).Slot);
            Assert.AreEqual("body_buggy", lobby.Seat(3).BodyId);
            Assert.IsTrue(lobby.Seat(3).Ready);
            Assert.IsFalse(lobby.Seat(4).Joined);
            Assert.AreEqual(4, lobby.Seat(4).Slot);
        }

        [Test]
        public void LeaveDuringGarageBelowTwoReturnsToLobby()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            lobby.Leave(2);
            Assert.AreEqual(PartyPhase.Lobby, lobby.Phase);
        }

        [Test]
        public void PlayAgainKeepsPicksClearsReady()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            lobby.Browse(2, 1);
            lobby.TryReady(1);
            lobby.TryReady(2);
            lobby.BeginRace();
            Assert.AreEqual(PartyPhase.Racing, lobby.Phase);
            lobby.ShowResults();
            Assert.AreEqual(PartyPhase.Results, lobby.Phase);
            Assert.IsTrue(lobby.OpenGarage());
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);
            Assert.AreEqual("body_scooter", lobby.Seat(2).BodyId);
            Assert.IsFalse(lobby.Seat(1).Ready);
            Assert.IsFalse(lobby.Seat(2).Ready);
        }

        [Test]
        public void LateProfileKeepsABrowsedPickAndDropsReadyItCannotRace()
        {
            var lobby = Lobby("A", "B");
            lobby.SetProfile(1, Equipped("body_luxe", true));
            lobby.OpenGarage();
            lobby.TryReady(1);
            lobby.Browse(2, 1);
            lobby.SetProfile(1, new PlayerProfile());
            lobby.SetProfile(2, Equipped("body_buggy", false));
            Assert.IsFalse(lobby.Seat(2).Ready);
            Assert.AreEqual("body_scooter", lobby.Seat(2).BodyId);   // browsed: pick stays
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);       // not browsed: first pick again
            Assert.IsFalse(lobby.Seat(1).Ready);                     // a READY does not carry to a kart it never confirmed

            lobby.Browse(2, -1);
            lobby.Browse(2, -1);                                     // body_luxe
            PlayerProfile owner = Equipped("body_luxe", true);
            lobby.SetProfile(2, owner);
            Assert.IsTrue(lobby.TryReady(2));
            lobby.SetProfile(2, new PlayerProfile());
            Assert.AreEqual("body_luxe", lobby.Seat(2).BodyId);
            Assert.IsFalse(lobby.Seat(2).Ready);
        }

        [Test]
        public void LateProfileThatMovesTheKartClearsReady()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            Assert.IsTrue(lobby.TryReady(1));
            Assert.IsTrue(lobby.TryReady(2));

            lobby.SetProfile(1, Equipped("body_tub", false));      // same kart: READY stays
            lobby.SetProfile(2, Equipped("body_pod", true));       // moved to the equipped kart

            Assert.IsTrue(lobby.Seat(1).Ready);
            Assert.AreEqual("body_pod", lobby.Seat(2).BodyId);
            Assert.IsFalse(lobby.Seat(2).Ready);
        }

        [Test]
        public void LateProfileDuringARaceKeepsTheKartUntilTheNextGarage()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            lobby.TryReady(1);
            lobby.TryReady(2);
            lobby.BeginRace();

            lobby.SetProfile(2, Equipped("body_pod", true));
            Assert.AreEqual("body_tub", lobby.Seat(2).BodyId);     // the track's kart
            lobby.ShowResults();
            lobby.SetProfile(1, Equipped("body_luxe", true));
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);

            Assert.IsTrue(lobby.OpenGarage());
            Assert.AreEqual("body_luxe", lobby.Seat(1).BodyId);
            Assert.AreEqual("body_pod", lobby.Seat(2).BodyId);
        }

        [Test]
        public void LeaveOfASlotNeverSeenJoinedStillCompacts()
        {
            var lobby = new PartyLobby();
            lobby.Join(1, "A");
            lobby.Join(3, "C");   // seat 2's join was missed

            lobby.Leave(2);

            Assert.AreEqual("C", lobby.Seat(2).Name);
            Assert.IsTrue(lobby.Seat(2).Joined);
            Assert.AreEqual(2, lobby.Seat(2).Slot);
            Assert.IsFalse(lobby.Seat(3).Joined);
            Assert.AreEqual(2, lobby.Count);
        }

        [Test]
        public void PicksAndReadyOnlyChangeInTheGarage()
        {
            var lobby = Lobby("A", "B");
            lobby.Browse(1, 1);
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);
            Assert.IsFalse(lobby.TryReady(1));
            Assert.IsFalse(lobby.Seat(1).Ready);
            lobby.OpenGarage();
            lobby.TryReady(1);
            lobby.TryReady(2);
            lobby.BeginRace();
            lobby.Unready(1);
            lobby.Browse(1, 1);
            Assert.IsTrue(lobby.Seat(1).Ready);
            Assert.AreEqual("body_tub", lobby.Seat(1).BodyId);
        }

        [Test]
        public void ChangedIsRaisedOncePerChangeOnly()
        {
            var lobby = new PartyLobby();
            int raised = 0;
            lobby.Changed += () => raised++;
            void Expect(int times, System.Action call)
            {
                raised = 0;
                call();
                Assert.AreEqual(times, raised);
            }

            Expect(1, () => lobby.Join(1, "A"));
            Expect(0, () => lobby.Join(1, "A"));
            Expect(0, () => lobby.Rename(2, "B"));
            Expect(0, () => lobby.Browse(1, 1));
            Expect(0, () => lobby.OpenGarage());
            Expect(0, () => lobby.Leave(2));
            lobby.Join(2, "B");
            Expect(1, () => lobby.OpenGarage());
            Expect(1, () => lobby.TryReady(1));
            Expect(0, () => lobby.TryReady(1));
            Expect(0, () => lobby.Unready(2));
            Expect(0, () => lobby.Browse(1, 0));
            Expect(0, () => lobby.BeginRace());
            Expect(0, () => lobby.ShowResults());
            Expect(1, () => lobby.Leave(1));          // compacts and drops to the lobby
            Expect(0, () => lobby.BackToLobby());
        }

        [Test]
        public void AwaySeatIsNotCountedAndCannotReady()
        {
            var lobby = Lobby("A", "B", "C");
            lobby.SetAway(2, true);
            Assert.AreEqual(2, lobby.Count);
            Assert.AreEqual(3, lobby.Seated);
            Assert.IsTrue(lobby.OpenGarage());
            Assert.IsFalse(lobby.TryReady(2));
            lobby.TryReady(1);
            lobby.TryReady(3);
            Assert.IsTrue(lobby.AllReady, "the garage does not wait for an away seat");
        }

        [Test]
        public void AwayDropsReadyAndAGarageOfOneGoesBackToTheLobby()
        {
            var lobby = Lobby("A", "B");
            lobby.OpenGarage();
            lobby.TryReady(1);
            lobby.TryReady(2);
            lobby.SetAway(2, true);
            Assert.AreEqual(PartyPhase.Lobby, lobby.Phase);
            Assert.IsFalse(lobby.Seat(1).Ready);
            Assert.IsFalse(lobby.Seat(2).Ready);
            Assert.IsFalse(lobby.OpenGarage(), "one player present is a solo run, not a garage");
            lobby.SetAway(2, false);
            Assert.IsTrue(lobby.OpenGarage());
        }

        [Test]
        public void TheHostIsTheFirstSeatThatIsHere()
        {
            var lobby = Lobby("A", "B", "C");
            Assert.AreEqual(1, lobby.Host);
            lobby.SetAway(1, true);
            Assert.AreEqual(2, lobby.Host, "an away seat 1 must not leave the others without START");
            lobby.SetAway(2, true);
            Assert.AreEqual(3, lobby.Host);
            lobby.SetAway(1, false);
            Assert.AreEqual(1, lobby.Host);
        }

        [Test]
        public void AwayMovesWithItsSeatWhenSeatsRenumber()
        {
            var lobby = Lobby("A", "B", "C");
            lobby.SetAway(3, true);
            lobby.Leave(1);
            Assert.AreEqual("C", lobby.Seat(2).Name);
            Assert.IsTrue(lobby.Seat(2).Away);
            Assert.IsFalse(lobby.Seat(1).Away);
            Assert.IsFalse(lobby.Seat(3).Joined);
        }

        [Test]
        public void SetAwayRaisesChangedOnlyOnChange()
        {
            var lobby = Lobby("A", "B");
            int raised = 0;
            lobby.Changed += () => raised++;
            lobby.SetAway(2, true);
            lobby.SetAway(2, true);
            lobby.SetAway(3, true); // nobody there
            Assert.AreEqual(1, raised);
        }
    }
}
