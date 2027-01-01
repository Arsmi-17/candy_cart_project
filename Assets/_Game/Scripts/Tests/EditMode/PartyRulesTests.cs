using NUnit.Framework;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>Party mode rules: which karts race, what a place pays, seat names and colours.</summary>
    public sealed class PartyRulesTests
    {
        private static (int, int) Pair(PartyReward r) => (r.Coins, r.Xp);

        [Test]
        public void FreeBodiesRaceWithoutOwnership()
        {
            var p = new PlayerProfile();
            Assert.AreEqual(PartyKartState.Free, PartyKarts.StateOf(p, "body_buggy"));
            Assert.AreEqual(PartyKartState.Locked, PartyKarts.StateOf(p, "body_pod"));
            Assert.IsFalse(PartyKarts.CanRace(p, "body_luxe"));
        }

        [Test]
        public void OwnedPremiumBodyRaces()
        {
            var p = new PlayerProfile();
            p.OwnedItemIds.Add("body_luxe");
            Assert.AreEqual(PartyKartState.Owned, PartyKarts.StateOf(p, "body_luxe"));
            Assert.IsTrue(PartyKarts.CanRace(p, "body_luxe"));
        }

        [Test]
        public void UnknownBodyIsLocked() =>
            Assert.AreEqual(PartyKartState.Locked, PartyKarts.StateOf(new PlayerProfile(), "body_rocket"));

        [Test]
        public void RewardRule()
        {
            Assert.AreEqual((54, 66), Pair(PartyRewards.For(1, 12)));   // 24+30, 36+30
            Assert.AreEqual((29, 36), Pair(PartyRewards.For(2, 7)));    // 14+15, 21+15
            Assert.AreEqual((5, 10), Pair(PartyRewards.For(3, 0)));     // 0+5, max(5,0)+5
            Assert.AreEqual((10, 15), Pair(PartyRewards.For(4, 5)));
            Assert.AreEqual((6, 9), Pair(PartyRewards.For(0, 3)));      // draw row: no bonus
        }

        [Test]
        public void ApplyAddsCoinsAndXp()
        {
            var p = new PlayerProfile();
            PartyRewards.Apply(p, PartyRewards.For(1, 12));
            Assert.AreEqual(54, p.Coins);
            Assert.AreEqual(66, p.TotalXp);
        }

        [Test]
        public void NameFromDisplayNameThenUsernameThenSeat()
        {
            Assert.AreEqual("Mira", PocketSeatName.From("{\"playerSlot\":2,\"displayName\":\"  Mira \",\"username\":\"mira7\"}", 2));
            Assert.AreEqual("mira7", PocketSeatName.From("{\"playerSlot\":2,\"username\":\"mira7\"}", 2));
            Assert.AreEqual("P2", PocketSeatName.From("{\"playerSlot\":2}", 2));
            Assert.AreEqual("P3", PocketSeatName.From("not json", 3));
            Assert.AreEqual("Bartholomew", PocketSeatName.From("{\"displayName\":\"Bartholomew Candyfloss\"}", 1)); // cut to 12, then trimmed
        }

        [Test]
        public void SeatColoursMatchThePhone()
        {
            Assert.AreEqual("#FF4D4D", SeatColors.Hex(1));
            Assert.AreEqual("#5AD469", SeatColors.Hex(4));
        }
    }
}
