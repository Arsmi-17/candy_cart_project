using System.Collections.Generic;
using NUnit.Framework;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>
    /// The party flow around the lobby: a phone that leaves the controls keeps its Pocket Console
    /// seat (only the platform frees it), so the party marks it away until the phone comes back.
    /// </summary>
    public sealed class PocketPartyFlowTests
    {
        private sealed class NoSaves : ISeatSaveStore
        {
            public bool Ready(int slot) => false;
            public bool SignedIn(int slot) => false;
            public string Get(int slot, string key) => "";
            public void Set(int slot, string key, string value) { }
            public void Flush(int slot) { }
        }

        private static PocketPartyFlow Flow(int phones)
        {
            var flow = new PocketPartyFlow(new NoSaves());
            for (int slot = 1; slot <= phones; slot++) flow.Join(slot, "{\"playerSlot\":" + slot + "}");
            return flow;
        }

        [Test]
        public void LeavingTheControlsInTheLobbyMarksTheSeatAway()
        {
            PocketPartyFlow flow = Flow(2);
            flow.RequestLeave(2);

            Assert.IsTrue(flow.Lobby.Seat(2).Joined, "Pocket Console still holds the seat");
            Assert.IsTrue(flow.Lobby.Seat(2).Away);
            Assert.AreEqual(1, flow.Lobby.Count);
            Assert.IsTrue(flow.ScreenFor(2, out string screen, out _));
            Assert.AreEqual("left", screen);
        }

        [Test]
        public void OpeningTheControlsAgainBringsTheSeatBack()
        {
            PocketPartyFlow flow = Flow(2);
            flow.RequestLeave(2);
            flow.Return(2);

            Assert.IsFalse(flow.Lobby.Seat(2).Away);
            Assert.IsFalse(flow.HasLeft(2));
            Assert.AreEqual(2, flow.Lobby.Count);
            Assert.IsFalse(flow.ScreenFor(2, out _, out _), "back on the lobby's own screen");
        }

        [Test]
        public void ReturnOnAnEmptySeatDoesNothing()
        {
            PocketPartyFlow flow = Flow(1);
            var changes = new List<int>();
            flow.Changed += () => changes.Add(1);
            flow.Return(3);
            Assert.IsFalse(flow.Lobby.Seat(3).Joined);
            Assert.IsEmpty(changes);
        }

        [Test]
        public void ANewPersonOnAnAwaySeatIsPresent()
        {
            PocketPartyFlow flow = Flow(2);
            flow.RequestLeave(2);
            flow.Join(2, "{\"playerSlot\":2}");
            Assert.IsFalse(flow.Lobby.Seat(2).Away);
            Assert.IsFalse(flow.HasLeft(2));
        }

        [Test]
        public void LeavingTheGarageLeavesTheOthersChoosing()
        {
            PocketPartyFlow flow = Flow(3);
            Assert.IsTrue(flow.OpenGarage());
            flow.RequestLeave(3);
            Assert.AreEqual(PartyPhase.Garage, flow.Lobby.Phase);
            Assert.AreEqual(2, flow.Lobby.Count);
            flow.HandleControl(3, "ready");
            Assert.IsFalse(flow.Lobby.Seat(3).Ready, "an away seat cannot ready");
        }

        [Test]
        public void TheGarageOfTwoGoesBackToTheLobbyWhenOneLeaves()
        {
            PocketPartyFlow flow = Flow(2);
            flow.OpenGarage();
            flow.RequestLeave(2);
            Assert.AreEqual(PartyPhase.Lobby, flow.Lobby.Phase);
        }
    }
}
