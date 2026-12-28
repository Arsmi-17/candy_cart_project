using System;
using CandyKart.Core;

namespace CandyKart.Modes
{
    public enum ModeKind { Classic, Zen, TimeAttack, Daily }

    /// <summary>What a wrong gate does to the run (after the Sprinkle Shield has had its say).</summary>
    public enum WrongGateOutcome
    {
        /// <summary>The crash, then CONTINUE? or game over: Classic and Daily.</summary>
        EndRun,
        /// <summary>A short stun and the run carries on: Zen and Time Attack.</summary>
        Bump,
    }

    /// <summary>
    /// One run's rules for its mode. <see cref="GameManager"/> asks these at the points it used
    /// to decide alone: the wrong gate, scoring, the clock, revive, the head start and the
    /// twists. Plain C#, made fresh per run by <c>ModeDef.CreateRules</c>, so each mode is
    /// testable without a scene.
    /// </summary>
    public interface IRunRules
    {
        ModeKind Kind { get; }

        /// <summary>False in Zen: gates are counted, never scored.</summary>
        bool ScoresPoints { get; }

        bool AllowsRevive { get; }

        /// <summary>The bought Head-start Shield and the Mochi Pod's free one.</summary>
        bool AllowsHeadStart { get; }

        /// <summary>Kart body perks and boost upgrades. Off in the Daily: everyone races equal.</summary>
        bool AllowsPerks { get; }

        /// <summary>Coins are multiplied by this before perks (Zen pays half).</summary>
        float CoinRate { get; }

        WrongGateOutcome OnWrongGate();

        /// <summary>A gate was cleared with this grade.</summary>
        void OnGraded(GateGrade grade);

        /// <summary>Live play time passed. Only called while the run is moving.</summary>
        void Tick(float seconds);

        /// <summary>The run has run out (Time Attack's clock).</summary>
        bool IsOver { get; }

        /// <summary>Seconds on the clock; NaN for modes without one.</summary>
        float TimeLeft { get; }

        /// <summary>The Daily's modifier of the day; null means the GameConfig ramps.</summary>
        TwistOverrides Twists { get; }

        /// <summary>The clock jumped by this many seconds (−3 for a wrong gate, +1 for a Perfect).</summary>
        event Action<float> TimeChanged;
    }
}
