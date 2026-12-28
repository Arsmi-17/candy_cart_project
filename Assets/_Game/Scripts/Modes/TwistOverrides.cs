using CandyKart.Data;

namespace CandyKart.Modes
{
    /// <summary>The Daily Challenge's twist of the day.</summary>
    public enum DailyModifier { IconParty, ShuffleStorm, LiarsDay, AvoidRush }

    /// <summary>
    /// Replaces some of <see cref="GameConfig"/>'s twist ramps for one run. Anything left null
    /// keeps the config's ramp.
    /// </summary>
    public sealed class TwistOverrides
    {
        public DailyModifier modifier;
        public string title;
        public TwistRamp? icon;
        public TwistRamp? shuffle;
        public TwistRamp? avoid;
        /// <summary>Lying signs start at this gate, and always lie from <see cref="lieAlwaysFrom"/>.</summary>
        public int? lieFrom;
        public int? lieAlwaysFrom;

        public static TwistOverrides For(DailyModifier modifier) => modifier switch
        {
            DailyModifier.IconParty => new TwistOverrides
            {
                modifier = modifier, title = "ICON PARTY", icon = new TwistRamp(0, 0.5f, 20, 0.6f),
            },
            DailyModifier.ShuffleStorm => new TwistOverrides
            {
                modifier = modifier, title = "SHUFFLE STORM", shuffle = new TwistRamp(5, 0.45f, 25, 0.6f),
            },
            DailyModifier.LiarsDay => new TwistOverrides
            {
                modifier = modifier, title = "LIAR'S DAY", lieFrom = 3, lieAlwaysFrom = 15,
            },
            _ => new TwistOverrides
            {
                modifier = DailyModifier.AvoidRush, title = "AVOID RUSH", avoid = new TwistRamp(10, 0.35f, 30, 0.45f),
            },
        };
    }
}
