using System;
using CandyKart.Data;

namespace CandyKart.Modes
{
    public enum DailyTier { None, Bronze, Silver, Gold }

    /// <summary>
    /// The clock the game reads. Swappable so tests (and the capture director) can pin a day.
    /// A "day" is the UTC date; everything daily resets at 00:00 UTC.
    /// </summary>
    public static class GameClock
    {
        private static readonly DateTime Epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static Func<DateTime> UtcNow = () => DateTime.UtcNow;

        public static DateTime ToUtc(DateTime time) => time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : time;

        /// <summary>Whole UTC days since 2026-01-01. Saved to know which day was last claimed.</summary>
        public static int DayNumber(DateTime time) => (int)(ToUtc(time).Date - Epoch).TotalDays;

        public static int Today => DayNumber(UtcNow());

        /// <summary>Time until the next 00:00 UTC.</summary>
        public static TimeSpan UntilReset(DateTime time)
        {
            DateTime utc = ToUtc(time);
            return utc.Date.AddDays(1) - utc;
        }
    }

    /// <summary>The Daily Challenge's maths: today's seed and twist, the tiers, one ranked try a day.</summary>
    public static class DailyChallenge
    {
        /// <summary>yyyymmdd of the UTC date: the same road for everyone today.</summary>
        public static int Seed(DateTime time)
        {
            DateTime utc = GameClock.ToUtc(time);
            return utc.Year * 10000 + utc.Month * 100 + utc.Day;
        }

        /// <summary>Today's twist, mixed from the seed so it does not cycle in an obvious order.</summary>
        public static DailyModifier ModifierFor(int seed)
        {
            int count = Enum.GetValues(typeof(DailyModifier)).Length;
            uint h = unchecked((uint)seed * 2654435761u);
            return (DailyModifier)((h >> 16) % (uint)count);
        }

        public static DailyTier TierFor(int points, ModeDef mode)
        {
            if (mode == null) return DailyTier.None;
            if (points >= mode.goldPoints) return DailyTier.Gold;
            if (points >= mode.silverPoints) return DailyTier.Silver;
            return points >= mode.bronzePoints ? DailyTier.Bronze : DailyTier.None;
        }

        public static int ChestCoins(DailyTier tier, ModeDef mode)
        {
            if (mode == null) return 0;
            return tier switch
            {
                DailyTier.Gold => mode.goldCoins,
                DailyTier.Silver => mode.silverCoins,
                DailyTier.Bronze => mode.bronzeCoins,
                _ => 0,
            };
        }

        /// <summary>
        /// Only the first try of a day is ranked. A day not later than the last ranked one never
        /// is, so moving the device clock back ranks nothing twice.
        /// </summary>
        public static bool IsRankedAttempt(int lastRankedDay, int today) => today > lastRankedDay;
    }
}
