using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>
    /// Every tuning number for the run lives here, so balancing never means editing code.
    /// One instance is referenced by the bootstrap and handed to the systems that need it.
    /// </summary>
    [CreateAssetMenu(menuName = "Candy Kart/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Road layout")]
        [Tooltip("Number of gates abreast. The whole game assumes 4.")]
        [SerializeField, Range(2, 6)] private int laneCount = 4;

        [Tooltip("Distance in world units between the centres of two neighbouring lanes.")]
        [SerializeField] private float laneSpacing = 2.25f;

        [Tooltip("Half the width of the tarmac, used to place the kerbs.")]
        [SerializeField] private float roadHalfWidth = 4.9f;

        [Tooltip("Length of one recycled road tile along Z.")]
        [SerializeField] private float segmentLength = 6f;

        [Tooltip("How many road tiles are alive at once. Must cover spawnDistance plus a tile behind the camera.")]
        [SerializeField] private int segmentCount = 14;

        [Header("Speed")]
        [Tooltip("Road speed in units per second at the start of a run.")]
        [SerializeField] private float startSpeed = 20f;

        [Tooltip("Hard ceiling on the run speed. At 44 with rowSpacing 40 a row is the current one " +
                 "for about 0.9 s - the end of the curve, not the norm.")]
        [SerializeField] private float maxSpeed = 44f;

        [Tooltip("Units per second added for every gate cleared inside a zone.")]
        [SerializeField] private float speedPerGate = 0.22f;

        [Tooltip("Units per second added to the base speed each time a new zone begins. This is the " +
                 "step the player feels as 'faster' from zone to zone.")]
        [SerializeField] private float zoneSpeedStep = 2.6f;

        [Tooltip("How fast the road speed eases toward its target, in units per second squared, so " +
                 "speed rises as a smooth climb rather than a jolt at each gate.")]
        [SerializeField] private float acceleration = 3f;

        [Tooltip("Extra speed surged on top as a zone begins (the SPEED UP! moment), decaying to zero.")]
        [SerializeField] private float zoneBoostSpeed = 7f;

        [Tooltip("Seconds the zone surge takes to die away.")]
        [SerializeField] private float zoneBoostSeconds = 1.8f;

        [Header("Speed feel")]
        [Tooltip("Degrees the camera widens at top speed. A wider lens is what makes speed read on screen.")]
        [SerializeField] private float speedFovBoost = 5f;

        [Tooltip("Extra degrees during a zone surge, scaled by how much of the surge is left.")]
        [SerializeField] private float surgeFovBoost = 4f;

        [Tooltip("Music pitch added per zone (both music layers together, so they stay in sync).")]
        [SerializeField] private float musicPitchPerZone = 0.025f;

        [Tooltip("Ceiling on the music pitch.")]
        [SerializeField] private float maxMusicPitch = 1.15f;

        [Tooltip("Road speed while the menu is up - a slow idle drift behind the logo.")]
        [SerializeField] private float menuSpeed = 10f;

        [Header("Gate rows")]
        [Tooltip("Z at which a new row is placed, well beyond the far clip of readability.")]
        [SerializeField] private float spawnDistance = 62f;

        [Tooltip("Z at which the row is judged. The kart sits at Z = 0.")]
        [SerializeField] private float judgeDistance = 0.6f;

        [Tooltip("Gap along Z between consecutive rows. Rows line up down the road; below ~40 (with " +
                 "spawnDistance 62 and the game camera) the next row's tops peek out above the arches " +
                 "of the one in front, which reads as a glitch.")]
        [SerializeField] private float rowSpacing = 40f;

        [Tooltip("Rows are pooled; this many cover the visible road.")]
        [SerializeField] private int rowPoolSize = 6;

        [Header("Difficulty: the Stroop twist")]
        [Tooltip("Below this score the word is always printed in its own colour.")]
        [SerializeField] private int mismatchFromScore = 3;

        [Tooltip("From mismatchFromScore up to this score, the word lies half the time.")]
        [SerializeField] private int mismatchAlwaysFromScore = 5;

        [Tooltip("Chance the printed colour lies, during the ramp between the two scores.")]
        [SerializeField, Range(0f, 1f)] private float mismatchRampChance = 0.5f;

        [Header("Difficulty: twists, one new one per zone")]
        [Tooltip("Rows that ask with the door's icon (emblem) instead of the colour word. Zone 2.")]
        [SerializeField] private TwistRamp iconPrompts = new TwistRamp(10, 0.35f, 25, 0.5f);

        [Tooltip("Rows whose doors swap places as they come down the road. The named door always " +
                 "moves, so a player who locked on early has to look again. Zone 3.")]
        [SerializeField] private TwistRamp shuffles = new TwistRamp(20, 0.35f, 40, 0.5f);

        [Tooltip("Rows that say AVOID: every door but the named one is safe. Flips the rule the " +
                 "player has drilled for thirty gates. Zone 4.")]
        [SerializeField] private TwistRamp avoidPrompts = new TwistRamp(30, 0.25f, 50, 0.35f);

        [Tooltip("Z at which a shuffling row starts to swap its doors. Rows are rowSpacing apart, so " +
                 "just under that is the moment the row becomes the one being read.")]
        [SerializeField] private float shuffleStartZ = 37f;

        [Tooltip("Z by which the swap has finished. Everything after is reaction time.")]
        [SerializeField] private float shuffleEndZ = 25f;

        [Tooltip("Height of the hop the doors make as they swap, in world units.")]
        [SerializeField] private float shuffleHop = 0.6f;

        [Header("Kart")]
        [Tooltip("How quickly the kart settles into the lane it was steered to.")]
        [SerializeField] private float laneChangeSharpness = 14f;

        [Tooltip("Maximum body roll in degrees while sliding between lanes.")]
        [SerializeField] private float maxTiltDegrees = 20f;

        [Tooltip("Seconds the kart is stunned - the hit, then the daze - before the game " +
                 "over card comes up. Long enough that the player sees what they hit.")]
        [SerializeField] private float crashDuration = 1.6f;

        [Tooltip("Fraction of the stun spent on the impact itself. The rest is the daze, " +
                 "where the kart sits slumped and the stars circle.")]
        [SerializeField, Range(0.1f, 0.8f)] private float crashImpactFraction = 0.35f;

        [Header("Resuming from pause")]
        [Tooltip("Numbers counted down before the road lets go again. 3 gives 3, 2, 1.")]
        [SerializeField, Range(0f, 5f)] private float resumeCountdownSeconds = 3f;

        [Tooltip("Seconds the GO! holds after the last number, before the run restarts.")]
        [SerializeField] private float resumeGoSeconds = 0.45f;

        [Header("Scoring and coins")]
        [Tooltip("Coins for a clean gate before the streak bonus is applied.")]
        [SerializeField] private int coinsPerGate = 1;

        [Tooltip("Every N gates the coin payout goes up by one.")]
        [SerializeField] private int coinBonusEveryGates = 5;

        [Tooltip("Gates cleared in a row before the streak chip starts showing a multiplier.")]
        [SerializeField] private int streakChipFromGates = 2;

        [Header("Sweet Timing: reading fast pays")]
        [Tooltip("A row's decision window runs from the moment it becomes the one to read (or, " +
                 "for a shuffle, from the moment its doors stop moving) to the judge line. A gate " +
                 "is PERFECT when the kart settled in the right lane with at least this fraction " +
                 "of the window still to go.")]
        [SerializeField, Range(0f, 1f)] private float perfectWindowLeft = 0.55f;

        [Tooltip("GREAT from this fraction of the window left; anything later is SWEET.")]
        [SerializeField, Range(0f, 1f)] private float greatWindowLeft = 0.25f;

        [Tooltip("A SWEET settled with less than this left is shouted as PHEW! (same points).")]
        [SerializeField, Range(0f, 1f)] private float phewWindowLeft = 0.08f;

        [SerializeField] private int perfectPoints = 30;
        [SerializeField] private int greatPoints = 20;
        [SerializeField] private int sweetPoints = 10;

        [Tooltip("Consecutive PERFECT or GREAT gates per step of the multiplier. A SWEET holds the " +
                 "combo; a crash (or a revive) clears it.")]
        [SerializeField, Min(1)] private int comboPerMultiplier = 3;

        [SerializeField, Range(1, 16)] private int maxMultiplier = 8;

        [Header("Revive")]
        [Tooltip("Coins a revive costs. The offer is skipped when the player can afford none of it " +
                 "and there is no rewarded ad to offer instead.")]
        [SerializeField, Min(0)] private int reviveCostCoins = 50;

        [SerializeField, Min(0)] private int revivesPerRun = 1;

        [Tooltip("Seconds the CONTINUE? offer waits before the run ends on its own.")]
        [SerializeField, Min(1f)] private float reviveOfferSeconds = 5f;

        [Tooltip("No offer for a run that ended before this many gates: there is nothing to save.")]
        [SerializeField, Min(0)] private int reviveMinGates = 3;

        [Header("New players")]
        [Tooltip("The first this-many runs on a profile use the gentler lie ramp below.")]
        [SerializeField, Min(0)] private int newPlayerRuns = 3;

        [Tooltip("New players: the ink starts lying from this many gates (instead of mismatchFromScore).")]
        [SerializeField] private int newPlayerMismatchFromScore = 6;

        [Tooltip("New players: the ink always lies from this many gates.")]
        [SerializeField] private int newPlayerMismatchAlwaysFromScore = 9;

        [Tooltip("Road speed multiplier while the first lying sign a player ever meets is the one " +
                 "to read, so the THE INK LIES! tip has time to land.")]
        [SerializeField, Range(0.2f, 1f)] private float firstLieSpeedScale = 0.6f;

        [Header("Progression")]
        [Tooltip("Player level from lifetime XP, and the XP a run earns.")]
        [SerializeField] private LevelCurve levelCurve = new LevelCurve();

        [Header("Zones")]
        [Tooltip("Gates cleared before the run moves to the next zone.")]
        [SerializeField] private int gatesPerZone = 10;

        [Header("Camera framing")]
        [Tooltip("Vertical field of view used when the screen is at least as wide as the reference aspect.")]
        [SerializeField] private float referenceVerticalFov = 42f;

        [Tooltip("Aspect the reference FOV was authored for (16:9).")]
        [SerializeField] private float referenceAspect = 1.7777f;

        [Tooltip("Half width in world units that must stay on screen at the read plane.")]
        [SerializeField] private float requiredHalfWidth = 5.6f;

        [Tooltip("Where the kart sits below the centre of the screen, as a fraction of " +
                 "half the frame height. The camera's field of view is solved for this, so " +
                 "the kart is framed the same on a phone held upright and on a desktop.")]
        [Range(0.5f, 0.98f)]
        [SerializeField] private float kartScreenAnchor = 0.85f;

        [Tooltip("Z at which requiredHalfWidth is measured - roughly where the player reads the sign.")]
        [SerializeField] private float readPlaneZ = 14f;

        [Tooltip("Hard ceiling on the widened FOV so very tall screens do not fish-eye.")]
        [SerializeField] private float maxVerticalFov = 74f;

        [Header("Road width across screen shapes")]
        [Tooltip("Aspect of the portrait artboard (390 x 844). The road, the lanes and the " +
                 "gates are authored 1:1 for this shape.")]
        [SerializeField] private float portraitAspect = 0.462f;

        [Tooltip("World X/Y scale at the portrait aspect. The artboard's road is 125% of the phone " +
                 "wide at the kart, so a kart in an outer lane was half off screen. At 0.78 the " +
                 "outer-lane kart (lane centre 183 px + half a kart 65 px, scaled) just fits 390 px.")]
        [SerializeField, Range(0.5f, 1.5f)] private float portraitWidthScale = 0.78f;

        [Tooltip("How much wider the world is built at the landscape reference aspect. " +
                 "A wide window sees roughly four times as much world across, so without " +
                 "this the road shrinks to a ribbon down the middle. The landscape artboard " +
                 "draws it across 53% of a 1280-wide frame where portrait fills the frame, " +
                 "which is where 1.36 comes from.")]
        [SerializeField, Range(1f, 3f)] private float landscapeWidthScale = 1.36f;

        public int LaneCount => laneCount;
        public float LaneSpacing => laneSpacing;
        public float RoadHalfWidth => roadHalfWidth;
        public float SegmentLength => segmentLength;
        public int SegmentCount => segmentCount;
        public float StartSpeed => startSpeed;
        public float MaxSpeed => maxSpeed;
        public float SpeedPerGate => speedPerGate;
        public float MenuSpeed => menuSpeed;
        public float ZoneSpeedStep => zoneSpeedStep;
        public float Acceleration => acceleration;
        public float ZoneBoostSpeed => zoneBoostSpeed;
        public float ZoneBoostSeconds => zoneBoostSeconds;
        public float SpeedFovBoost => speedFovBoost;
        public float SurgeFovBoost => surgeFovBoost;
        public float MusicPitchPerZone => musicPitchPerZone;
        public float MaxMusicPitch => maxMusicPitch;
        public float ShuffleStartZ => shuffleStartZ;
        public float ShuffleEndZ => shuffleEndZ;
        public float ShuffleHop => shuffleHop;
        public float SpawnDistance => spawnDistance;
        public float JudgeDistance => judgeDistance;
        public float RowSpacing => rowSpacing;
        public int RowPoolSize => rowPoolSize;
        public int MismatchFromScore => mismatchFromScore;
        public int MismatchAlwaysFromScore => mismatchAlwaysFromScore;
        public float MismatchRampChance => mismatchRampChance;
        public float LaneChangeSharpness => laneChangeSharpness;
        public float MaxTiltDegrees => maxTiltDegrees;
        public float CrashDuration => crashDuration;
        public float CrashImpactFraction => crashImpactFraction;
        public float ResumeCountdownSeconds => resumeCountdownSeconds;
        public float ResumeGoSeconds => resumeGoSeconds;
        public int CoinsPerGate => coinsPerGate;
        public int CoinBonusEveryGates => coinBonusEveryGates;
        public int StreakChipFromGates => streakChipFromGates;
        public int GatesPerZone => gatesPerZone;
        public float PerfectWindowLeft => perfectWindowLeft;
        public float GreatWindowLeft => greatWindowLeft;
        public float PhewWindowLeft => phewWindowLeft;
        public int ComboPerMultiplier => comboPerMultiplier;
        public int MaxMultiplier => maxMultiplier;
        public int ReviveCostCoins => reviveCostCoins;
        public int RevivesPerRun => revivesPerRun;
        public float ReviveOfferSeconds => reviveOfferSeconds;
        public int ReviveMinGates => reviveMinGates;
        public int NewPlayerRuns => newPlayerRuns;
        public LevelCurve Levels => levelCurve ??= new LevelCurve();
        public float FirstLieSpeedScale => firstLieSpeedScale;
        public float ReferenceVerticalFov => referenceVerticalFov;
        public float ReferenceAspect => referenceAspect;
        public float RequiredHalfWidth => requiredHalfWidth;
        public float KartScreenAnchor => kartScreenAnchor;
        public float ReadPlaneZ => readPlaneZ;
        public float MaxVerticalFov => maxVerticalFov;
        public float PortraitAspect => portraitAspect;
        public float LandscapeWidthScale => landscapeWidthScale;
        public float PortraitWidthScale => portraitWidthScale;

        /// <summary>
        /// Target road speed once <paramref name="score"/> gates have been cleared: a step up for
        /// every zone reached plus a gentle climb inside the zone. The GameManager eases toward it.
        /// </summary>
        public float SpeedForScore(int score)
        {
            int zone = gatesPerZone <= 0 ? 0 : score / gatesPerZone;
            int inZone = gatesPerZone <= 0 ? score : score % gatesPerZone;
            return Mathf.Min(maxSpeed, startSpeed + zone * zoneSpeedStep + inZone * speedPerGate);
        }

        /// <summary>0 at the start speed, 1 at the top speed.</summary>
        public float SpeedFraction(float speed) => Mathf.InverseLerp(startSpeed, maxSpeed, speed);

        /// <summary>Coins awarded for clearing the gate that took the score to <paramref name="score"/>.</summary>
        public int CoinsForGate(int score)
        {
            int step = coinBonusEveryGates <= 0 ? 0 : score / coinBonusEveryGates;
            return coinsPerGate + step;
        }

        /// <summary>
        /// Whether the sign for this gate should print the word in a lying colour.
        /// Easy at first, then ramping, then always - this is the whole difficulty curve.
        /// </summary>
        public bool ShouldMismatch(int score, System.Random rng, bool newPlayer = false,
                                   Modes.TwistOverrides overrides = null)
        {
            int from = overrides?.lieFrom ?? (newPlayer ? newPlayerMismatchFromScore : mismatchFromScore);
            int always = overrides?.lieAlwaysFrom ?? (newPlayer ? newPlayerMismatchAlwaysFromScore : mismatchAlwaysFromScore);
            if (score >= always) return true;
            if (score >= from) return rng.NextDouble() < mismatchRampChance;
            return false;
        }

        /// <summary>
        /// Grades a cleared gate from the fraction of its decision window that was still to go
        /// when the kart settled in the right lane (1 = settled the instant it could be read).
        /// </summary>
        public Core.GateGrade GradeFor(float windowLeft)
        {
            if (windowLeft >= perfectWindowLeft) return Core.GateGrade.Perfect;
            if (windowLeft >= greatWindowLeft) return Core.GateGrade.Great;
            return windowLeft < phewWindowLeft ? Core.GateGrade.Phew : Core.GateGrade.Sweet;
        }

        /// <summary>Points for a grade before the multiplier.</summary>
        public int PointsFor(Core.GateGrade grade) => grade switch
        {
            Core.GateGrade.Perfect => perfectPoints,
            Core.GateGrade.Great => greatPoints,
            _ => sweetPoints,
        };

        /// <summary>Whether a grade adds to the combo. SWEET and PHEW hold it where it is.</summary>
        public static bool GrowsCombo(Core.GateGrade grade) =>
            grade == Core.GateGrade.Perfect || grade == Core.GateGrade.Great;

        /// <summary>The multiplier for a combo of this many consecutive PERFECT/GREAT gates.</summary>
        public int MultiplierFor(int combo) =>
            Mathf.Clamp(1 + Mathf.Max(0, combo) / Mathf.Max(1, comboPerMultiplier), 1, Mathf.Max(1, maxMultiplier));

        /// <summary>Whether this row asks with the door icon instead of the colour word.</summary>
        public bool ShouldShowIcon(int score, System.Random rng, Modes.TwistOverrides overrides = null) =>
            (overrides?.icon ?? iconPrompts).Roll(score, rng);

        /// <summary>Whether this row's doors swap places on the way in.</summary>
        public bool ShouldShuffle(int score, System.Random rng, Modes.TwistOverrides overrides = null) =>
            (overrides?.shuffle ?? shuffles).Roll(score, rng);

        /// <summary>Whether this row asks the player to avoid the named door.</summary>
        public bool ShouldAvoid(int score, System.Random rng, Modes.TwistOverrides overrides = null) =>
            (overrides?.avoid ?? avoidPrompts).Roll(score, rng);

#if UNITY_EDITOR
        private void OnValidate()
        {
            iconPrompts.Validate();
            shuffles.Validate();
            avoidPrompts.Validate();
            shuffleEndZ = Mathf.Clamp(shuffleEndZ, judgeDistance + 1f, shuffleStartZ - 1f);
            segmentCount = Mathf.Max(segmentCount, Mathf.CeilToInt(spawnDistance / Mathf.Max(0.1f, segmentLength)) + 2);
            rowPoolSize = Mathf.Max(rowPoolSize, Mathf.CeilToInt(spawnDistance / Mathf.Max(1f, rowSpacing)) + 2);
            mismatchAlwaysFromScore = Mathf.Max(mismatchAlwaysFromScore, mismatchFromScore);
            newPlayerMismatchAlwaysFromScore = Mathf.Max(newPlayerMismatchAlwaysFromScore, newPlayerMismatchFromScore);
            greatWindowLeft = Mathf.Min(greatWindowLeft, perfectWindowLeft);
            phewWindowLeft = Mathf.Min(phewWindowLeft, greatWindowLeft);
        }
#endif
    }

    /// <summary>
    /// When a twist starts turning up and how often: off below <see cref="fromScore"/>, then
    /// <see cref="chance"/> of rows, rising to <see cref="lateChance"/> from <see cref="lateFromScore"/>.
    /// </summary>
    [System.Serializable]
    public struct TwistRamp
    {
        public int fromScore;
        [Range(0f, 1f)] public float chance;
        public int lateFromScore;
        [Range(0f, 1f)] public float lateChance;

        public TwistRamp(int fromScore, float chance, int lateFromScore, float lateChance)
        {
            this.fromScore = fromScore;
            this.chance = chance;
            this.lateFromScore = lateFromScore;
            this.lateChance = lateChance;
        }

        public bool Roll(int score, System.Random rng)
        {
            if (score < fromScore) return false;
            return rng.NextDouble() < (score >= lateFromScore ? lateChance : chance);
        }

        public void Validate() => lateFromScore = Mathf.Max(lateFromScore, fromScore);
    }
}
