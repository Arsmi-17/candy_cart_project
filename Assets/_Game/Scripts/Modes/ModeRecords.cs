using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Modes
{
    /// <summary>What a finished run did to its mode's records.</summary>
    public readonly struct ModeRecord
    {
        public readonly bool NewBest;
        /// <summary>The mode's best after this run (0 for Zen, today's ranked score for the Daily).</summary>
        public readonly int Best;
        public readonly bool Ranked;
        public readonly DailyTier Tier;
        public readonly int ChestCoins;

        public ModeRecord(bool newBest, int best, bool ranked, DailyTier tier, int chestCoins)
        {
            NewBest = newBest;
            Best = best;
            Ranked = ranked;
            Tier = tier;
            ChestCoins = chestCoins;
        }
    }

    /// <summary>
    /// The per-mode bookkeeping <c>GameManager</c> does at the start and end of a run, kept out
    /// of the MonoBehaviour so it can be tested: which best a run counts toward, the one ranked
    /// Daily try a day, and its chest.
    /// </summary>
    public static class ModeRecords
    {
        /// <summary>
        /// Starts a Daily Challenge. Returns whether this try is ranked; a ranked try is spent
        /// right here (recorded as 0 points), so quitting and restarting cannot fish for a
        /// better ranked run on the same road.
        /// </summary>
        public static bool BeginDaily(PlayerProfile profile, int today)
        {
            if (!DailyChallenge.IsRankedAttempt(profile.ChallengeDayNumber, today)) return false;
            profile.ChallengeDayNumber = today;
            profile.ChallengeRankedPoints = 0;
            profile.ChallengeTier = 0;
            return true;
        }

        /// <summary>Writes the run's points to its mode's records and pays the Daily chest.</summary>
        public static ModeRecord Finish(PlayerProfile profile, ModeDef mode, int points, bool ranked)
        {
            points = Mathf.Max(0, points);
            switch (mode != null ? mode.kind : ModeKind.Classic)
            {
                case ModeKind.Zen:
                    return new ModeRecord(false, 0, false, DailyTier.None, 0);

                case ModeKind.TimeAttack:
                {
                    bool best = points > profile.BestTimeAttack;
                    if (best) profile.BestTimeAttack = points;
                    return new ModeRecord(best, profile.BestTimeAttack, false, DailyTier.None, 0);
                }

                case ModeKind.Daily:
                {
                    if (!ranked)
                        return new ModeRecord(false, profile.ChallengeRankedPoints, false, DailyTier.None, 0);
                    DailyTier tier = DailyChallenge.TierFor(points, mode);
                    int chest = DailyChallenge.ChestCoins(tier, mode);
                    profile.ChallengeRankedPoints = points;
                    profile.ChallengeTier = (int)tier;
                    profile.AddCoins(chest);
                    return new ModeRecord(false, points, true, tier, chest);
                }

                default:
                {
                    bool best = points > profile.BestPoints;
                    if (best) profile.BestPoints = points;
                    return new ModeRecord(best, profile.BestPoints, false, DailyTier.None, 0);
                }
            }
        }

        /// <summary>
        /// Coins for one award at the mode's rate, worked out on the run's total like the Buggy
        /// perk: most awards are 1 coin, and Zen's half rate rounded per award would pay nothing.
        /// <paramref name="runBaseBefore"/> is the base coins awarded earlier this run.
        /// </summary>
        public static int Coins(int baseCoins, float rate, int runBaseBefore)
        {
            if (baseCoins <= 0) return 0;
            if (rate >= 1f - 1e-4f && rate <= 1f + 1e-4f) return baseCoins;
            int before = Mathf.Max(0, runBaseBefore);
            return Mathf.FloorToInt((before + baseCoins) * rate + 1e-4f) - Mathf.FloorToInt(before * rate + 1e-4f);
        }
    }
}
