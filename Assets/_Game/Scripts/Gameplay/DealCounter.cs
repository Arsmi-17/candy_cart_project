using UnityEngine;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// The "score" each dealt row rolls its twists at. Rows are dealt several gates ahead of the
    /// kart, so reading <c>GameManager.Gates</c> at deal time depends on whether this frame judged
    /// a row first. Counting rows instead makes the roll depend only on the row's place in the
    /// deal, so one seed deals one road on every machine (the Daily Challenge).
    ///
    /// The rows of the first fill after a reset roll at the reset's gate count, as before; each
    /// row after the fill counts one gate on from there, which is what <c>Gates</c> reads in
    /// steady play.
    /// </summary>
    public sealed class DealCounter
    {
        private int _base;
        private int _dealt;
        private int _lead = -1;

        /// <summary>The road was cleared with this many gates already cleared (run start: 0, revive: Gates).</summary>
        public void Reset(int gatesCleared)
        {
            _base = Mathf.Max(0, gatesCleared);
            _dealt = 0;
            _lead = -1;
        }

        /// <summary>The first fill of the road is done. Only the first call after a reset counts.</summary>
        public void FillDone()
        {
            if (_lead < 0) _lead = _dealt;
        }

        /// <summary>The score for the row about to be dealt; counts it.</summary>
        public int Next()
        {
            int score = _lead < 0 ? _base : _base + (_dealt - _lead) + 1;
            _dealt++;
            return score;
        }
    }
}
