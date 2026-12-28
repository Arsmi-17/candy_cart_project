using System;
using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// The component library's measurements, transcribed from the handoff spec
    /// (spec/components.json and spec/design-tokens.json). Sizes are reference pixels.
    ///
    /// Where a value differs between the orientations it is stored as a <see cref="Vector2"/>
    /// with x = portrait (390x844) and y = landscape (1280x720).
    ///
    /// UIKitBuilder reads this asset to build every kit prefab and every screen, so a value
    /// changed here is a value changed everywhere after Candy Kart > Rebuild UI Kit.
    /// Colours live in <see cref="UITheme"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/UI Kit Spec", fileName = "UIKitSpec")]
    public sealed class UIKitSpec : ScriptableObject
    {
        [Serializable]
        public struct Shadow
        {
            public Vector2 offset;
            [Range(0f, 1f)] public float alpha;
            public Shadow(float x, float y, float a) { offset = new Vector2(x, y); alpha = a; }
        }

        [Header("stickerStyle")]
        public float outlineSmall = 3f;
        public float outline = 5f;
        public float outlineLarge = 6f;
        public float radiusSm = 15f;
        public float radiusMd = 20f;
        public float radiusLg = 30f;
        public float radiusCard = 24f;
        public float radiusModal = 30f;
        public Shadow shadowRest = new Shadow(3f, -5f, 0.3f);
        public Shadow shadowChip = new Shadow(3f, -4f, 0.3f);
        public Shadow shadowLarge = new Shadow(4f, -7f, 0.35f);
        public Shadow shadowModal = new Shadow(4f, -8f, 0.4f);
        [Tooltip("buttonStates.selected: ink ring width and its gap from the outline.")]
        public float selectedRingWidth = 4f;
        public float selectedRingOffset = 3f;

        [Header("Buttons")]
        public Vector2 primaryLargeHeight = new Vector2(76f, 92f);
        public Vector2 primaryLargeFont = new Vector2(42f, 52f);
        public float primaryHeight = 64f;
        public float primaryMinWidth = 136f;
        public float primaryFont = 28f;
        public float secondaryHeight = 54f;
        public float secondaryMinWidth = 122f;
        public float secondaryFont = 21f;
        public float buttonHPadding = 20f;
        public Vector2 iconRoundSize = new Vector2(52f, 60f);
        public float iconSize = 26f;
        public Vector2 iconTileHeight = new Vector2(72f, 76f);
        public Vector2 iconTileFont = new Vector2(18f, 24f);
        public float arrowSize = 60f;
        public float arrowChevron = 22f;
        public float arrowEdge = 18f;
        public float arrowBottom = 92f;
        public float arrowTilt = 8f;
        public Vector2 linkFont = new Vector2(18f, 20f);

        [Header("Pill / chips")]
        public float pillHeight = 40f;
        public float pillFont = 19f;
        public float pillHPadding = 16f;
        public Vector2 hudChipHeight = new Vector2(42f, 50f);
        public Vector2 hudChipFont = new Vector2(20f, 24f);
        public Vector2 streakFont = new Vector2(19f, 26f);
        public Vector2 scoreBubbleSize = new Vector2(76f, 84f);
        public Vector2 scoreBubbleNumber = new Vector2(36f, 42f);
        public Vector2 scoreBubbleCaption = new Vector2(11f, 13f);
        public float badgeSize = 24f;
        public float badgeFont = 13f;

        [Header("SignPlate (HUD prompt)")]
        public Vector2 signPlateWidth = new Vector2(210f, 280f);
        public Vector2 signPlateHeight = new Vector2(56f, 68f);
        [Tooltip("Icon prompt: inset (px) of the emblem from the plate's top (x, clears the caption pill " +
                 "that overlaps the top edge) and bottom (y). The emblem stays inside the plate.")]
        public Vector2 signIconInset = new Vector2(8f, 3f);
        public Vector2 signPlateFont = new Vector2(38f, 46f);
        public Vector2 signPlateRadius = new Vector2(14f, 16f);
        public Vector2 signCaptionHeight = new Vector2(24f, 28f);
        public Vector2 signCaptionFont = new Vector2(13f, 15f);
        [Tooltip("Distance from the top of the screen to the plate's centre.")]
        public Vector2 signPlateCentreFromTop = new Vector2(344f, 292f);

        [Header("Panels")]
        public Vector2 ribbonHeight = new Vector2(42f, 48f);
        public Vector2 ribbonFont = new Vector2(26f, 30f);
        public Vector2 resultScoreFont = new Vector2(104f, 130f);
        public float modalWidth = 440f;
        public float modalTitleFont = 30f;
        public float modalTextFont = 19f;

        [Header("Controls")]
        public Vector2 toggleSize = new Vector2(76f, 40f);
        public float toggleKnob = 26f;
        public float keyCapHeight = 30f;
        public float keyCapRadius = 9f;
        public float keyCapFont = 15f;
        public Vector2 progressHeight = new Vector2(32f, 38f);
        public Vector2 zoneBannerHeight = new Vector2(104f, 124f);
        public Vector2 zoneBannerTitle = new Vector2(40f, 64f);
        public float zoneBannerOutline = 7f;
        public float zoneBannerRadius = 16f;
        public float zoneBannerTilt = 3f;
        [Tooltip("Banner centre below the top of the safe area (portrait / landscape). It lives in the sky " +
                 "band under the HUD's top row, clear of the prompt plate even when the gate row is far away.")]
        public Vector2 zoneBannerCentreFromTop = new Vector2(169f, 150f);   // landscape: chip clears the streak chip
        [Tooltip("Banner scale (portrait / landscape), so it fits that sky band.")]
        public Vector2 zoneBannerScale = new Vector2(0.9f, 0.8f);
        public Vector2 countdownSize = new Vector2(112f, 128f);
        public Vector2 countdownNumber = new Vector2(58f, 66f);

        [Header("Tilts (Unity degrees, + = counter-clockwise)")]
        public float tiltPause = 6f;
        public float tiltStreak = -2f;
        public float tiltScore = -5f;
        public float tiltCoin = 2f;
        public float tiltSign = 3f;
        public float tiltRibbon = 3f;
        public Vector3 tiltMenuTiles = new Vector3(2f, -1f, 1f);

        [Header("World art: gate emblem (components.json worldArt.gate.emblem)")]
        [Tooltip("Emblem centre height in gate-local units: on the arch crown, slightly above it.")]
        public float gateEmblemY = 3.45f;
        [Tooltip("Emblem scale; 0.22 x gate width radius plus its white outline.")]
        public float gateEmblemScale = 1.3f;

        [Tooltip("Height above the gate row's base where the prompt plate's bottom edge sits: just " +
                 "clear of the emblems on the arch crowns (row-local units).")]
        public float signAnchorY = 3.35f;

        [Header("Motion")]
        [Tooltip("Playback rate of the rendered kart hero loops on the menu and game-over screens.")]
        public float heroFps = 12f;

        public float buttonTransitionSec = 0.12f;
        public float popInSec = 0.45f;
        public float promptInSec = 0.35f;
        public float scoreBumpSec = 0.3f;
        public float scoreBumpScale = 1.3f;
        public float zoneBannerSec = 2.6f;
        public Vector3 zoneBannerPhases = new Vector3(0.14f, 0.78f, 1f);
        public float logoBobPeriod = 1.5f;
        public float logoBobStagger = 0.12f;
        public float logoBobLift = 10f;
        public float logoBobRotate = 4f;
        public float playPulsePeriod = 1.3f;
        public float playPulseScale = 1.06f;
        public float tutorialNudgePeriod = 1f;
        public float tutorialNudgePx = 10f;
        public float tutorialShowSec = 4.5f;
        public float scoreCountUpMsPerPoint = 35f;
    }
}
