using UnityEngine;

namespace CandyKart.Daily
{
    public enum MissionKind
    {
        /// <summary>Drive through N gates of one colour (AVOID rows do not count).</summary>
        ColourGates,
        /// <summary>Reach combo xN.</summary>
        Combo,
        Perfects,
        /// <summary>Clear N rows whose word is printed in the wrong colour.</summary>
        LyingSigns,
        AvoidRows,
        /// <summary>Reach zone N (1 = the first zone).</summary>
        ReachZone,
        Gumdrops,
        PowerUps,
        /// <summary>Score N points in one Time Attack run.</summary>
        TimeAttackScore,
        /// <summary>Finish N runs in any mode.</summary>
        Runs,
        /// <summary>Finish a Zen run of N gates.</summary>
        ZenGates,
    }

    public enum MissionDifficulty { Easy, Medium, Hard }

    /// <summary>Per run: the best single run counts. Today: everything today adds up.</summary>
    public enum MissionScope { PerRun, Today }

    /// <summary>One mission the daily pick can choose (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md).</summary>
    [CreateAssetMenu(menuName = "Candy Kart/Mission", fileName = "Mission")]
    public sealed class MissionTemplate : ScriptableObject
    {
        [Tooltip("Saved in the profile. Never rename a shipped id.")]
        public string id;
        public MissionKind kind;
        public MissionDifficulty difficulty;
        public MissionScope scope;
        [Min(1)] public int target = 1;
        [Tooltip("ColourGates only: the CandyColorDef id to count.")]
        public string colourId = "";
        [Tooltip("ColourGates only: the word {colour} becomes.")]
        public string colourWord = "";
        [Tooltip("Shown on the Daily screen. {n} = target, {colour} = colourWord.")]
        public string text = "Do it {n} times";

        public string Describe() =>
            (text ?? "").Replace("{n}", target.ToString("N0")).Replace("{colour}", colourWord ?? "");
    }
}
