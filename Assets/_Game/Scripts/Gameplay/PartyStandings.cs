using System.Collections.Generic;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Party places by seat (1-4). Everyone a row knocks out shares the place just above the karts
    /// still racing (aliveAfter + 1). At the finish a lone survivor takes 1st; if the last row took
    /// everyone, that row is 1st and there is no winner (a draw).
    /// </summary>
    public sealed class PartyStandings
    {
        private readonly int[] _places = new int[5];
        private int _players;

        public PartyStandings(int players)
        {
            _players = players < 0 ? 0 : players > 4 ? 4 : players;
        }

        /// <summary>The winning seat, or 0 while racing or after a draw.</summary>
        public int Winner { get; private set; }

        public void RowJudged(IReadOnlyList<int> eliminatedSlots, int aliveAfter)
        {
            if (eliminatedSlots == null) return;
            int place = aliveAfter + 1;
            for (int i = 0; i < eliminatedSlots.Count; i++)
            {
                int slot = eliminatedSlots[i];
                if (Valid(slot)) _places[slot] = place;
            }
        }

        /// <summary>The seat's place, or 0 until it is decided (and for unknown seats).</summary>
        public int PlaceOf(int slot) => Valid(slot) ? _places[slot] : 0;

        public void Finish(IReadOnlyList<int> aliveSlots)
        {
            Winner = 0;
            if (aliveSlots == null) return;
            for (int i = 0; i < aliveSlots.Count; i++)
                if (Valid(aliveSlots[i])) _places[aliveSlots[i]] = 1;
            if (aliveSlots.Count == 1 && Valid(aliveSlots[0])) Winner = aliveSlots[0];
        }

        /// <summary>A phone left: later seats move down one, as Pocket Console renumbers them.</summary>
        public void Leave(int slot)
        {
            if (!Valid(slot)) return;
            for (int s = slot; s < _players; s++) _places[s] = _places[s + 1];
            _places[_players] = 0;
            if (Winner == slot) Winner = 0;
            else if (Winner > slot) Winner--;
            _players--;
        }

        private bool Valid(int slot) => slot >= 1 && slot <= _players;
    }
}
