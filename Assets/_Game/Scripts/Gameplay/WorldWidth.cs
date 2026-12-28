using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// How wide the world is built for the window shape in front of it.
    ///
    /// A perspective camera sees a horizontal span proportional to the aspect ratio, so
    /// the same four-lane road that fills a 390 x 844 phone covers barely a third of a
    /// 1280 x 720 window. The two artboards agree that this is wrong: the landscape one
    /// draws the road across 53% of its frame where the portrait one runs it off both
    /// edges. The fix is to build the road, the lanes and the gates wider as the window
    /// gets wider.
    ///
    /// Only X and Y are touched. Z - tile length, row spacing, speed - is left alone, so
    /// the game plays identically whatever shape the screen is; it is framed differently,
    /// not paced differently.
    ///
    /// <see cref="WorldWidthScaler"/> applies this to the world roots. Anything that
    /// positions itself in the unscaled frame but lives outside one of those roots - the
    /// kart is the only such thing - multiplies by <see cref="Scale"/> itself.
    /// </summary>
    public static class WorldWidth
    {
        /// <summary>Width multiplier for the current window. 1 on a portrait phone.</summary>
        public static float Scale { get; private set; } = 1f;

        /// <summary>
        /// Recomputes the multiplier. Called by <see cref="CameraFramer"/> whenever the
        /// window changes shape, which is also the only time it can change.
        /// </summary>
        public static void Solve(GameConfig config, float aspect)
        {
            if (config == null || aspect <= 0f || float.IsNaN(aspect))
            {
                Scale = 1f;
                return;
            }

            float from = config.PortraitAspect;
            float to = config.ReferenceAspect;
            if (to - from < 0.01f)
            {
                Scale = 1f;
                return;
            }

            // Linear in aspect, clamped at both ends: a window taller than the portrait
            // artboard does not get narrower than the authored road, and one wider than
            // 16:9 does not keep growing without a mockup to justify it.
            float t = Mathf.Clamp01((aspect - from) / (to - from));
            Scale = Mathf.Lerp(config.PortraitWidthScale, Mathf.Max(1f, config.LandscapeWidthScale), t);
        }

        /// <summary>Resets to the authored width. Used when leaving play mode.</summary>
        public static void Reset() => Scale = 1f;
    }
}
