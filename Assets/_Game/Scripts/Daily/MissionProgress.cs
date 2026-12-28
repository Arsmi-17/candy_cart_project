using System.Collections.Generic;
using CandyKart.Systems;

namespace CandyKart.Daily
{
    /// <summary>
    /// Turns what happened in a run into mission progress. Per-run missions keep the best single run;
    /// today missions add up. Claimed missions stop counting. Pure: <see cref="MissionTracker"/> feeds it.
    /// </summary>
    public sealed class MissionProgress
    {
        private readonly Dictionary<string, int> _run = new Dictionary<string, int>();

        public void BeginRun(PlayerProfile p, MissionSet set, string modeId) => _run.Clear();

        public bool Gate(PlayerProfile p, MissionSet set, string colourId, bool lied, bool avoid, bool perfect)
        {
            bool changed = false;
            // An AVOID row names the door to stay out of: the player did not drive through that colour.
            if (!avoid) changed |= Add(p, set, MissionKind.ColourGates, 1, colourId);
            if (lied) changed |= Add(p, set, MissionKind.LyingSigns, 1);
            if (avoid) changed |= Add(p, set, MissionKind.AvoidRows, 1);
            if (perfect) changed |= Add(p, set, MissionKind.Perfects, 1);
            return changed;
        }

        public bool Combo(PlayerProfile p, MissionSet set, int combo) => Peak(p, set, MissionKind.Combo, combo);

        /// <summary>Zone index 0 is the first zone, so reaching index 2 is "zone 3".</summary>
        public bool Zone(PlayerProfile p, MissionSet set, int zoneIndex) => Peak(p, set, MissionKind.ReachZone, zoneIndex + 1);

        public bool Gumdrop(PlayerProfile p, MissionSet set) => Add(p, set, MissionKind.Gumdrops, 1);

        public bool PowerUp(PlayerProfile p, MissionSet set) => Add(p, set, MissionKind.PowerUps, 1);

        public bool EndRun(PlayerProfile p, MissionSet set, string modeId, int points, int gates)
        {
            bool changed = Add(p, set, MissionKind.Runs, 1);
            if (modeId == "time_attack") changed |= Peak(p, set, MissionKind.TimeAttackScore, points);
            if (modeId == "zen") changed |= Peak(p, set, MissionKind.ZenGates, gates);
            return changed;
        }

        private static string Key(MissionKind kind, string colourId) => kind == MissionKind.ColourGates ? "c:" + colourId : kind.ToString();

        /// <summary>A count: per run it is this run's total, today it is added on.</summary>
        private bool Add(PlayerProfile p, MissionSet set, MissionKind kind, int delta, string colourId = null)
        {
            string key = Key(kind, colourId);
            _run.TryGetValue(key, out int run);
            _run[key] = run + delta;
            return Apply(p, set, kind, colourId, t => t.scope == MissionScope.PerRun ? run + delta : -delta);
        }

        /// <summary>A high mark (combo, zone, score): the best value counts, whatever the scope.</summary>
        private bool Peak(PlayerProfile p, MissionSet set, MissionKind kind, int value)
        {
            string key = Key(kind, null);
            _run.TryGetValue(key, out int run);
            if (value > run) _run[key] = value;
            return Apply(p, set, kind, null, _ => value);
        }

        /// <summary>value(t) &gt;= 0 is a level to raise progress to; a negative value is -delta to add.</summary>
        private static bool Apply(PlayerProfile p, MissionSet set, MissionKind kind, string colourId, System.Func<MissionTemplate, int> value)
        {
            if (set == null || p.Missions == null) return false;
            bool changed = false;
            for (int i = 0; i < p.Missions.Count; i++)
            {
                MissionSlot slot = p.Missions[i];
                MissionTemplate t = set.Find(slot?.TemplateId);
                if (t == null || slot.Claimed || t.kind != kind) continue;
                if (kind == MissionKind.ColourGates && t.colourId != colourId) continue;
                int v = value(t);
                int next = v < 0 ? slot.Progress - v : System.Math.Max(slot.Progress, v);
                next = System.Math.Min(next, t.target);
                if (next == slot.Progress) continue;
                slot.Progress = next;
                changed = true;
            }
            return changed;
        }
    }
}
