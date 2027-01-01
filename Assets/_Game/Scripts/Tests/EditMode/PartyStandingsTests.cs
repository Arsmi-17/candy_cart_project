using NUnit.Framework;
using CandyKart.Gameplay;

namespace CandyKart.Tests
{
    /// <summary>Party places: a row shares a place, the survivor wins, and leaving compacts seats.</summary>
    public sealed class PartyStandingsTests
    {
        [Test]
        public void FirstOutOfFourIsFourth()
        {
            var s = new PartyStandings(4);
            s.RowJudged(new[] { 3 }, 3);
            Assert.AreEqual(4, s.PlaceOf(3));
            Assert.AreEqual(0, s.PlaceOf(1));
        }

        [Test]
        public void SameRowSharesPlace()
        {
            var s = new PartyStandings(4);
            s.RowJudged(new[] { 2, 4 }, 2);
            Assert.AreEqual(3, s.PlaceOf(2));
            Assert.AreEqual(3, s.PlaceOf(4));
        }

        [Test]
        public void SurvivorWins()
        {
            var s = new PartyStandings(4);
            s.RowJudged(new[] { 3 }, 3);
            s.RowJudged(new[] { 2, 4 }, 1);
            s.Finish(new[] { 1 });
            Assert.AreEqual(1, s.PlaceOf(1));
            Assert.AreEqual(1, s.Winner);
            Assert.AreEqual(2, s.PlaceOf(2));
            Assert.AreEqual(4, s.PlaceOf(3));
        }

        [Test]
        public void LastRowTakesEveryoneIsADraw()
        {
            var s = new PartyStandings(2);
            s.RowJudged(new[] { 1, 2 }, 0);
            s.Finish(new int[0]);
            Assert.AreEqual(1, s.PlaceOf(1));
            Assert.AreEqual(1, s.PlaceOf(2));
            Assert.AreEqual(0, s.Winner);
        }

        [Test]
        public void LeaveCompacts()
        {
            var s = new PartyStandings(4);
            s.RowJudged(new[] { 4 }, 3);
            s.Leave(2);
            Assert.AreEqual(4, s.PlaceOf(3));
            Assert.AreEqual(0, s.PlaceOf(4));
        }
    }
}
