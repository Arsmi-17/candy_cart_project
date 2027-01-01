using System;
using CandyKart.Data;

namespace CandyKart.Core
{
    /// <summary>
    /// A single, explicit broadcast point between gameplay and everything that
    /// watches it (HUD, audio, FX, analytics). Gameplay never holds a reference to
    /// a UI script, and the UI never pokes gameplay - they only meet here.
    ///
    /// Subscribers must unsubscribe in OnDisable; these are static and outlive scenes.
    /// </summary>
    public static class GameEvents
    {
        /// <summary>Fired after the state machine has moved. (previous, current)</summary>
        public static event Action<GameState, GameState> StateChanged;

        /// <summary>A gate row was cleared correctly. (gatesCleared, streak)</summary>
        public static event Action<int, int> GateCleared;

        /// <summary>
        /// The cleared gate was graded on how early the kart settled in the right lane, and
        /// points were added. Raised right after <see cref="GateCleared"/>.
        /// </summary>
        public static event Action<GateScore> GateGraded;

        /// <summary>The wrong gate was taken. (signColour, gateTheyHit)</summary>
        public static event Action<CandyColorDef, CandyColorDef> GateMissed;

        /// <summary>Coin balance changed. (newTotal, delta)</summary>
        public static event Action<int, int> CoinsChanged;

        /// <summary>The next row became the one to read. (wordColour, inkColour, how it asks)</summary>
        public static event Action<CandyColorDef, CandyColorDef, PromptStyle> PromptChanged;

        /// <summary>A new zone began. (zoneIndex, zone)</summary>
        public static event Action<int, ZoneDef> ZoneEntered;

        /// <summary>Streak hit a round number worth celebrating. (streak)</summary>
        public static event Action<int> StreakMilestone;

        /// <summary>The run just beat the player's previous best. Fires once per run. (points)</summary>
        public static event Action<int> NewBestReached;

        /// <summary>A power-up was picked up off the road (or refilled).</summary>
        public static event Action<PowerUpSet.PowerUpDef> PowerUpCollected;

        /// <summary>A timed power-up ran out.</summary>
        public static event Action<PowerUpKind> PowerUpEnded;

        /// <summary>The shield took a wrong gate: the run goes on. (gatesCleared)</summary>
        public static event Action<int> ShieldSaved;

        /// <summary>A gumdrop was collected. (coinsGained)</summary>
        public static event Action<int> GumdropCollected;

        /// <summary>Run finished and totals are final.</summary>
        public static event Action<RunResult> RunEnded;

        /// <summary>
        /// The run is offering a revive. Raised once as the offer opens; the screen reads the
        /// price and the timer off the GameManager.
        /// </summary>
        public static event Action ReviveOffered;

        /// <summary>Progress through the current zone, 0..1, for the HUD bar.</summary>
        public static event Action<float> ZoneProgressChanged;

        /// <summary>
        /// The resume countdown ticked. 3, 2 and 1 are the numbers; 0 is the "GO!" beat
        /// that plays as the road lets go. Fires once per change, never per frame.
        /// </summary>
        public static event Action<int> ResumeCountdown;

        /// <summary>The mode clock jumped (Time Attack: −3 for a wrong gate, +1 for a Perfect). (delta, secondsLeft)</summary>
        public static event Action<float, float> TimeChanged;

        /// <summary>The player picked a different mode to play.</summary>
        public static event Action<ModeDef> ModeChanged;

        /// <summary>
        /// A row was cleared: what it asked and how it went. Raised right after <see cref="GateCleared"/>
        /// (and <see cref="GateGraded"/>); daily missions count from it.
        /// </summary>
        public static event Action<GatePass> GatePassed;

        /// <summary>Something on the Daily screen changed: a claim, mission progress, a reroll, the challenge.</summary>
        public static event Action DailyChanged;

        internal static void RaiseStateChanged(GameState from, GameState to) => StateChanged?.Invoke(from, to);
        internal static void RaiseGateCleared(int score, int streak) => GateCleared?.Invoke(score, streak);
        internal static void RaiseGateMissed(CandyColorDef sign, CandyColorDef hit) => GateMissed?.Invoke(sign, hit);
        internal static void RaiseCoinsChanged(int total, int delta) => CoinsChanged?.Invoke(total, delta);
        internal static void RaisePromptChanged(CandyColorDef word, CandyColorDef ink, PromptStyle style) => PromptChanged?.Invoke(word, ink, style);
        internal static void RaiseZoneEntered(int index, ZoneDef zone) => ZoneEntered?.Invoke(index, zone);
        internal static void RaiseStreakMilestone(int streak) => StreakMilestone?.Invoke(streak);
        internal static void RaiseNewBestReached(int score) => NewBestReached?.Invoke(score);
        internal static void RaiseGateGraded(GateScore score) => GateGraded?.Invoke(score);
        internal static void RaisePowerUpCollected(PowerUpSet.PowerUpDef def) => PowerUpCollected?.Invoke(def);
        internal static void RaisePowerUpEnded(PowerUpKind kind) => PowerUpEnded?.Invoke(kind);
        internal static void RaiseShieldSaved(int gates) => ShieldSaved?.Invoke(gates);
        internal static void RaiseGumdropCollected(int coins) => GumdropCollected?.Invoke(coins);
        internal static void RaiseRunEnded(RunResult result) => RunEnded?.Invoke(result);
        internal static void RaiseReviveOffered() => ReviveOffered?.Invoke();
        internal static void RaiseZoneProgressChanged(float t) => ZoneProgressChanged?.Invoke(t);
        internal static void RaiseResumeCountdown(int secondsLeft) => ResumeCountdown?.Invoke(secondsLeft);
        internal static void RaiseTimeChanged(float delta, float left) => TimeChanged?.Invoke(delta, left);
        internal static void RaiseModeChanged(ModeDef mode) => ModeChanged?.Invoke(mode);
        internal static void RaiseGatePassed(GatePass pass) => GatePassed?.Invoke(pass);
        internal static void RaiseDailyChanged() => DailyChanged?.Invoke();

        /// <summary>
        /// Drops every subscriber. Called when leaving play mode so that domain
        /// reloading being switched off cannot leave stale delegates behind.
        /// </summary>
        public static void ResetAll()
        {
            StateChanged = null;
            GateCleared = null;
            GateMissed = null;
            CoinsChanged = null;
            PromptChanged = null;
            ZoneEntered = null;
            StreakMilestone = null;
            RunEnded = null;
            GateGraded = null;
            PowerUpCollected = null;
            PowerUpEnded = null;
            ShieldSaved = null;
            GumdropCollected = null;
            ReviveOffered = null;
            NewBestReached = null;
            ZoneProgressChanged = null;
            ResumeCountdown = null;
            TimeChanged = null;
            ModeChanged = null;
            GatePassed = null;
            DailyChanged = null;
        }
    }

    /// <summary>A cleared row, for daily missions.</summary>
    public readonly struct GatePass
    {
        /// <summary>The colour the sign named.</summary>
        public readonly CandyColorDef Colour;
        /// <summary>The word was printed in another colour (and asked as a word, not an icon).</summary>
        public readonly bool Lied;
        /// <summary>The named door was the one to stay out of.</summary>
        public readonly bool Avoid;
        public readonly GateGrade Grade;
        /// <summary>The Sprinkle Shield took the hit: the wrong door, so missions ignore it.</summary>
        public readonly bool Shielded;

        public GatePass(CandyColorDef colour, bool lied, bool avoid, GateGrade grade, bool shielded)
        {
            Colour = colour;
            Lied = lied;
            Avoid = avoid;
            Grade = grade;
            Shielded = shielded;
        }
    }

    /// <summary>How a row asks its question. Flags, because the twists combine late in a run.</summary>
    [Flags]
    public enum PromptStyle
    {
        None = 0,
        /// <summary>Shown at all: a plain colour word when nothing else is set.</summary>
        Shown = 1,
        /// <summary>The target door's emblem instead of the colour word.</summary>
        Icon = 2,
        /// <summary>Every door but the named one is safe.</summary>
        Avoid = 4,
        /// <summary>The doors swap places on the way in.</summary>
        Shuffle = 8,
    }

    /// <summary>How early the kart settled in the right lane, best first.</summary>
    public enum GateGrade
    {
        Perfect,
        Great,
        Sweet,
        /// <summary>A Sweet that was taken in the last moment: same points, a different shout.</summary>
        Phew,
    }

    /// <summary>One graded gate. Plain data, raised through <see cref="GameEvents.GateGraded"/>.</summary>
    public readonly struct GateScore
    {
        public readonly GateGrade Grade;
        /// <summary>Points this gate added, multiplier included.</summary>
        public readonly int Points;
        /// <summary>The run's points after this gate.</summary>
        public readonly int TotalPoints;
        /// <summary>Multiplier that applied to this gate.</summary>
        public readonly int Multiplier;
        /// <summary>Consecutive Perfect/Great gates, after this one.</summary>
        public readonly int Combo;

        public GateScore(GateGrade grade, int points, int totalPoints, int multiplier, int combo)
        {
            Grade = grade;
            Points = points;
            TotalPoints = totalPoints;
            Multiplier = multiplier;
            Combo = combo;
        }
    }

    /// <summary>A finished run's totals, as the game-over card and the audio need them.</summary>
    public readonly struct RunResult
    {
        public readonly int Points;
        public readonly int BestPoints;
        public readonly bool NewBest;
        public readonly int Gates;
        public readonly int Coins;
        public readonly int BestMultiplier;
        /// <summary>XP the run earned.</summary>
        public readonly int Xp;
        public readonly int LevelBefore;
        public readonly int LevelAfter;

        public bool LeveledUp => LevelAfter > LevelBefore;

        /// <summary>The mode played ("classic", "zen", "time_attack", "daily").</summary>
        public readonly string ModeId;
        /// <summary>Daily Challenge: this was the day's ranked try.</summary>
        public readonly bool Ranked;
        /// <summary>Daily Challenge: the tier the ranked try reached.</summary>
        public readonly Modes.DailyTier Tier;
        /// <summary>Daily Challenge: coins from the tier chest (already in <see cref="Coins"/>' wallet, not in Coins).</summary>
        public readonly int ChestCoins;

        public RunResult(int points, int bestPoints, bool newBest, int gates, int coins, int bestMultiplier,
                         int xp = 0, int levelBefore = 1, int levelAfter = 1,
                         string modeId = "classic", bool ranked = false, Modes.DailyTier tier = Modes.DailyTier.None,
                         int chestCoins = 0)
        {
            ModeId = modeId;
            Ranked = ranked;
            Tier = tier;
            ChestCoins = chestCoins;
            Xp = xp;
            LevelBefore = levelBefore;
            LevelAfter = levelAfter;
            Points = points;
            BestPoints = bestPoints;
            NewBest = newBest;
            Gates = gates;
            Coins = coins;
            BestMultiplier = bestMultiplier;
        }
    }
}
