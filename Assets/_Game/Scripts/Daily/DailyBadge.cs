using CandyKart.Systems;

namespace CandyKart.Daily
{
    /// <summary>The red dot on DAILY: the calendar can be claimed, a mission or the chest waits, or today's challenge is unplayed.</summary>
    public static class DailyBadge
    {
        /// <summary>Expects <see cref="MissionBook.Ensure"/> to have run for <paramref name="today"/>.</summary>
        public static bool Show(PlayerProfile p, MissionSet set, int today, bool dailyUnlocked)
        {
            if (LoginCalendar.Status(p, today).CanClaim) return true;
            for (int i = 0; i < MissionBook.Slots; i++)
                if (MissionBook.IsClaimable(p, set, i)) return true;
            if (MissionBook.ChestReady(p)) return true;
            return dailyUnlocked && p.ChallengeDayNumber != today;
        }
    }
}
