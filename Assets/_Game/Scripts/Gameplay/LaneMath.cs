using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// The one place that turns a lane index into an X position. Gates, the kart and
    /// the road dashes all go through this, so widening the road is a config change.
    /// </summary>
    public static class LaneMath
    {
        /// <summary>X of the centre of <paramref name="lane"/>, with lane 0 on the left.</summary>
        public static float LaneToX(GameConfig config, int lane)
        {
            float centreOffset = (config.LaneCount - 1) * 0.5f;
            return (lane - centreOffset) * config.LaneSpacing;
        }

        /// <summary>Clamps a lane index into the road.</summary>
        public static int Clamp(GameConfig config, int lane) => Mathf.Clamp(lane, 0, config.LaneCount - 1);

        /// <summary>The lane the player starts in - one of the two middle lanes.</summary>
        public static int StartLane(GameConfig config, System.Random rng)
        {
            int middle = config.LaneCount / 2;
            return Clamp(config, rng.Next(2) == 0 ? middle - 1 : middle);
        }

        /// <summary>Total width of the painted lanes, ignoring the kerbs.</summary>
        public static float LanesWidth(GameConfig config) => config.LaneCount * config.LaneSpacing;
    }
}
