using System;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Gameplay;
using CandyKart.Modes;
using CandyKart.Systems;

namespace CandyKart.Core
{
    /// <summary>
    /// Owns the run: the state machine, the points, the combo, the streak, the zone counter
    /// and the verdict on every gate row. It drives the gameplay objects it is wired to
    /// and announces what happened through <see cref="GameEvents"/>. Nothing reaches
    /// back into it except through the handful of public verbs below.
    ///
    /// Two counts matter and they are kept apart:
    /// <list type="bullet">
    /// <item><see cref="Gates"/> - rows cleared. Distance. It drives the zones, the speed and
    /// every twist, so difficulty never depends on how well the player is scoring.</item>
    /// <item><see cref="Points"/> - the score. Each gate is graded on how early the kart
    /// settled in the right lane (Sweet Timing) and multiplied by the combo.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Data")]
        [SerializeField] private GameConfig config;
        [SerializeField] private CandyColorPalette palette;
        [SerializeField] private ZoneSet zones;
        [Tooltip("Power-ups and gumdrops. Optional: without it the road carries neither.")]
        [SerializeField] private PowerUpSet powerUpSet;
        [Tooltip("Shop catalog: power-up upgrades lengthen pickups. Optional: without it there are none.")]
        [SerializeField] private ShopCatalog shopCatalog;
        [Tooltip("Every mode, Classic first. Optional: without it every run is Classic.")]
        [SerializeField] private ModeSet modes;

        [Header("Scene wiring")]
        [SerializeField] private TrackScroller track;
        [SerializeField] private GateRowSpawner rowSpawner;
        [SerializeField] private KartController kart;
        [SerializeField] private ZoneDresser dresser;

        private GameState _state = GameState.Booting;
        private System.Random _rng;
        private float _crashTimer;
        private float _resumeTimer;
        private int _resumeShown = int.MinValue;
        private float _runSpeed;
        private float _surgeLeft;     // seconds of zone surge remaining
        private float _speedAtCrash;
        private int _bestAtRunStart;
        private bool _newBestRaised;
        private bool _newPlayer;      // gentler lie ramp for the first few runs on a profile
        private GateRow _lieLessonRow;  // the first lying sign this player has met, while it is the one to read
        private float _lessonScale = 1f;
        private float _reviveLeft;
        private bool _reviveAdPending;
        private float _runStartedAt;
        private float _taffyScale = 1f;
        private readonly PowerUpState _powerUps = new PowerUpState();
        /// <summary>The kart body this run plays with: its perk (PerkRules). Read at StartRun.</summary>
        private ShopCatalog.ItemDef _body;
        /// <summary>Coins awarded this run before perks: Treasure Hunter pays its tenth on this total.</summary>
        private int _runBaseCoins;
        /// <summary>Coins awarded this run before the mode's rate (Zen pays half of the run's total).</summary>
        private int _runModeCoins;

        private ModeDef _mode;
        private IRunRules _rules = new ClassicRules();
        private bool _ranked;
        /// <summary>A Zen or Time Attack wrong gate: a short stun inside the Crashing state, then on.</summary>
        private bool _bumping;
        private const float BumpSeconds = 0.6f;

        // --- run state -------------------------------------------------------

        /// <summary>Gate rows cleared this run. Distance: drives zones, speed and twists.</summary>
        public int Gates { get; private set; }

        /// <summary>The run's score: graded gates times the combo multiplier.</summary>
        public int Points { get; private set; }

        /// <summary>Consecutive PERFECT or GREAT gates. A SWEET holds it; a crash clears it.</summary>
        public int Combo { get; private set; }

        /// <summary>The multiplier the next gate will be scored at.</summary>
        public int Multiplier => config.MultiplierFor(Combo);

        public int BestMultiplierThisRun { get; private set; } = 1;
        public int Streak { get; private set; }
        public int BestStreakThisRun { get; private set; }
        public int CoinsThisRun { get; private set; }
        public int ZoneIndex { get; private set; }
        public int RevivesUsed { get; private set; }

        /// <summary>Which power-ups are running, and for how long. Read by the HUD, the kart and the road items.</summary>
        public PowerUpState PowerUps => _powerUps;

        public PowerUpSet PowerUpSet => powerUpSet;

        public ModeSet Modes => modes;

        /// <summary>The mode of the run being played (or last played).</summary>
        public ModeDef CurrentMode => _mode;

        /// <summary>The rules of the run being played. Classic outside a run.</summary>
        public IRunRules Rules => _rules;

        /// <summary>Whether this run is today's ranked Daily Challenge try.</summary>
        public bool IsRankedRun => _ranked;

        /// <summary>The mode PLAY starts: the saved choice, or Classic while it is locked.</summary>
        public ModeDef SelectedMode =>
            modes != null ? modes.Resolve(SaveSystem.Profile.SelectedModeId, PlayerLevel) : null;

        /// <summary>Makes <paramref name="mode"/> the one PLAY starts. Locked modes are ignored.</summary>
        public void SelectMode(ModeDef mode)
        {
            if (mode == null || !mode.IsUnlocked(PlayerLevel)) return;
            SaveSystem.Profile.SelectedModeId = mode.id;
            SaveSystem.Save();
            GameEvents.RaiseModeChanged(mode);
        }
        public ShopCatalog Catalog => shopCatalog;

        /// <summary>The player's level, from the saved lifetime XP.</summary>
        public int PlayerLevel => config.Levels.LevelFor(SaveSystem.Profile.TotalXp);

        /// <summary>Every coin is worth this many while Double Coins runs.</summary>
        public int CoinMultiplier =>
            powerUpSet != null && _powerUps.IsActive(PowerUpKind.Double) ? powerUpSet.DoubleCoinsMultiplier : 1;

        /// <summary>The seed this run's road was dealt from.</summary>
        public int RunSeed { get; private set; }

        /// <summary>
        /// The run's one random stream. Everything that decides what the player faces - the
        /// colours, the target door, the lies, the twists, the start lane - draws from it, so
        /// one seed deals one road. Scenery keeps its own stream: it never affects play.
        /// </summary>
        public System.Random Rng => _rng;

        public GameConfig Config => config;
        public CandyColorPalette Palette => palette;
        public ZoneSet Zones => zones;
        public GameState State => _state;

        /// <summary>Lane the kart is steering toward right now. Read by FX and the HUD.</summary>
        public int CurrentLane => kart != null ? kart.CurrentLane : 0;

        // --- revive offer ----------------------------------------------------

        /// <summary>Seconds left on the CONTINUE? offer.</summary>
        public float ReviveTimeLeft => _state == GameState.ReviveOffer ? Mathf.Max(0f, _reviveLeft) : 0f;

        public int ReviveCost => config.ReviveCostCoins;

        public bool CanAffordRevive => SaveSystem.Profile.Coins >= config.ReviveCostCoins;

        /// <summary>True while a rewarded ad asked for by the revive offer is on screen.</summary>
        public bool ReviveAdPending => _reviveAdPending;

        /// <summary>Road speed right now, in units per second.</summary>
        public float CurrentSpeed
        {
            get
            {
                if (_state.IsMenuish()) return config.MenuSpeed;
                if (_state == GameState.Playing) return RunSpeed;
                if (_state == GameState.Crashing && _bumping)
                {
                    // A bump: dip and come back, the road never stops.
                    float b = Mathf.Clamp01(_crashTimer / BumpSeconds);
                    return _speedAtCrash * (1f - 0.65f * Mathf.Sin(b * Mathf.PI));
                }
                if (_state == GameState.Crashing)
                {
                    // Bleed off speed over the impact so the stop reads as a skid. The
                    // daze that follows is spent at a standstill.
                    float impact = Mathf.Max(0.01f, config.CrashDuration * config.CrashImpactFraction);
                    float t = Mathf.Clamp01(_crashTimer / impact);
                    return _speedAtCrash * (1f - t);
                }

                // Paused, Resuming and the revive offer all hold the road still.
                return 0f;
            }
        }

        private float RunSpeed => (_runSpeed + config.ZoneBoostSpeed * Surge) * _lessonScale * _taffyScale;

        /// <summary>
        /// 0..1, how much of the zone surge is left, eased so it fades out smoothly.
        /// Read by the camera and the speed lines for the SPEED UP! moment.
        /// </summary>
        public float Surge
        {
            get
            {
                float s = config.ZoneBoostSeconds <= 0f ? 0f : Mathf.Clamp01(_surgeLeft / config.ZoneBoostSeconds);
                return s * s * (3f - 2f * s);
            }
        }

        /// <summary>0 at the start speed, 1 at the top speed. Zero outside a live run.</summary>
        public float SpeedFraction => _state == GameState.Playing ? config.SpeedFraction(_runSpeed) : 0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            KartAppearance.Bind(shopCatalog);   // before any kart renderer asks what to look like

            if (!ValidateWiring()) { enabled = false; return; }

            NewRandom(null);
        }

        private void OnEnable() => ArsmiPlatform.AdFinished += OnAdFinished;

        private void OnDisable() => ArsmiPlatform.AdFinished -= OnAdFinished;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            rowSpawner.Judge = JudgeRow;
            rowSpawner.PromptBecameCurrent = OnPromptBecameCurrent;

            // Paint the world before the menu appears, or the first thing the player sees
            // is an undressed road in the prefab's default white.
            dresser.Apply(zones.At(0), instant: true);
            EnterMenu();
        }

        private void Update()
        {
            if (_state == GameState.Crashing && _bumping)
            {
                _crashTimer += Time.deltaTime;
                _rules.Tick(Time.deltaTime);
                if (_rules.IsOver) FinishRun();
                else if (_crashTimer >= BumpSeconds) EndBump();
            }
            else if (_state == GameState.Crashing)
            {
                _crashTimer += Time.deltaTime;
                if (_crashTimer >= config.CrashDuration)
                {
                    if (ShouldOfferRevive()) EnterReviveOffer();
                    else FinishRun();
                }
            }
            else if (_state == GameState.ReviveOffer)
            {
                // The clock stops while the ad the player asked for is on screen.
                if (!_reviveAdPending && !ArsmiPlatform.AdShowing)
                {
                    _reviveLeft -= Time.unscaledDeltaTime;
                    if (_reviveLeft <= 0f) FinishRun();
                }
            }
            else if (_state == GameState.Resuming)
            {
                TickResumeCountdown();
            }
            else if (_state == GameState.Playing)
            {
                // Ease toward the target instead of jumping to it: the climb is continuous
                // and each zone's step up is felt as an acceleration, not a jolt.
                _runSpeed = Mathf.MoveTowards(_runSpeed, config.SpeedForScore(Gates), config.Acceleration * Time.deltaTime);
                _surgeLeft = Mathf.Max(0f, _surgeLeft - Time.deltaTime);

                // The first lie a player meets comes in slow, so the tip has time to land.
                float lesson = _lieLessonRow != null ? config.FirstLieSpeedScale : 1f;
                _lessonScale = Mathf.MoveTowards(_lessonScale, lesson, Time.deltaTime * 1.5f);

                // Power-up clocks run in live play only: pause, the count-in and CONTINUE? hold them.
                _powerUps.Tick(Time.deltaTime, GameEvents.RaisePowerUpEnded);
                float taffy = powerUpSet != null && _powerUps.IsActive(PowerUpKind.Taffy) ? powerUpSet.TaffySpeedScale : 1f;
                _taffyScale = Mathf.MoveTowards(_taffyScale, taffy, Time.deltaTime * 1.2f);

                _rules.Tick(Time.deltaTime);
                if (_rules.IsOver) FinishRun();
            }

            // The scroller is the single source of "how far the world moved this
            // frame"; segments, rows and scenery all read it rather than each
            // keeping their own idea of speed.
            track.Speed = CurrentSpeed;
        }

        // --- public verbs ----------------------------------------------------

        /// <summary>Starts a run of the selected mode.</summary>
        public void StartRun() => StartRun(SelectedMode);

        /// <summary>Starts a run of the selected mode on a known road (tests, captures).</summary>
        public void StartRun(int? seed) => StartRun(SelectedMode, seed);

        /// <summary>
        /// Starts a run of <paramref name="mode"/> (null = Classic rules). The Daily Challenge
        /// always deals today's road; <paramref name="seed"/> picks the road for the others.
        /// </summary>
        public void StartRun(ModeDef mode, int? seed = null)
        {
            if (_rules != null) _rules.TimeChanged -= OnRulesTimeChanged;
            DateTime now = GameClock.UtcNow();
            _mode = mode;
            _rules = mode != null ? mode.CreateRules(now) : new ClassicRules();
            _rules.TimeChanged += OnRulesTimeChanged;
            _bumping = false;
            _ranked = false;
            if (_rules.Kind == ModeKind.Daily)
            {
                seed = DailyChallenge.Seed(now);
                _ranked = ModeRecords.BeginDaily(SaveSystem.Profile, GameClock.DayNumber(now));
                if (_ranked) SaveSystem.Save();
                GameEvents.RaiseDailyChanged();   // today's challenge is played: the DAILY badge may clear
            }

            Gates = 0;
            Points = 0;
            Combo = 0;
            BestMultiplierThisRun = 1;
            Streak = 0;
            BestStreakThisRun = 0;
            CoinsThisRun = 0;
            ZoneIndex = 0;
            RevivesUsed = 0;
            _crashTimer = 0f;
            _resumeShown = int.MinValue;
            _reviveAdPending = false;
            _lieLessonRow = null;
            _lessonScale = 1f;
            _taffyScale = 1f;
            _powerUps.Clear();
            _body = _rules.AllowsPerks ? KartAppearance.EquippedBody : null;
            _runBaseCoins = 0;
            _runModeCoins = 0;
            NewRandom(seed);
            _runSpeed = config.StartSpeed;
            _surgeLeft = 0f;
            // NEW BEST! is called against the mode's own record; Zen and the Daily have none to beat.
            _bestAtRunStart = _rules.Kind == ModeKind.TimeAttack ? SaveSystem.Profile.BestTimeAttack : SaveSystem.Profile.BestPoints;
            _newBestRaised = _rules.Kind == ModeKind.Zen || _rules.Kind == ModeKind.Daily;
            // The gentler first-runs lie ramp would make the Daily road differ between players.
            _newPlayer = _rules.Kind != ModeKind.Daily && SaveSystem.Profile.RunsPlayed < config.NewPlayerRuns;
            _runStartedAt = Time.unscaledTime;

            dresser.Apply(zones.At(0), instant: true);
            rowSpawner.ResetRows();
            kart.ResetToStartLane(_rng);

            SetState(GameState.Playing);
            GameEvents.RaiseZoneEntered(0, zones.At(0));
            GameEvents.RaiseZoneProgressChanged(0f);
            if (_rules.AllowsHeadStart) UseHeadStartShield();
            Analytics.Track("run_start",
                $"{{\"seed\":{RunSeed},\"runs\":{SaveSystem.Profile.RunsPlayed},\"mode\":\"{ModeId}\",\"ranked\":{(_ranked ? "true" : "false")}}}");
        }

        private string ModeId => _mode != null ? _mode.id : "classic";

        private void OnRulesTimeChanged(float delta) => GameEvents.RaiseTimeChanged(delta, _rules.TimeLeft);

        /// <summary>Zen never ends on its own: FINISH (in pause) banks the run.</summary>
        public void FinishZenRun()
        {
            if (_rules.Kind != ModeKind.Zen) return;
            if (_state != GameState.Playing && _state != GameState.Paused && _state != GameState.Crashing) return;
            Time.timeScale = 1f;
            _bumping = false;
            FinishRun();
        }

        /// <summary>Freezes the run. Ignored unless a run is actually playing.</summary>
        public void PauseRun()
        {
            if (_state != GameState.Playing) return;
            SetState(GameState.Paused);
            Time.timeScale = 0f;
        }

        /// <summary>
        /// Unfreezes the run, but not straight into play: the road is held while 3-2-1-GO
        /// counts down, so the player is never dropped into a gate they cannot react to.
        /// </summary>
        public void ResumeRun()
        {
            if (_state != GameState.Paused) return;

            Time.timeScale = 1f;
            BeginCountIn();
        }

        private void BeginCountIn()
        {
            if (config.ResumeCountdownSeconds <= 0f)
            {
                SetState(GameState.Playing);
                return;
            }

            _resumeTimer = config.ResumeCountdownSeconds;
            _resumeShown = int.MinValue;
            SetState(GameState.Resuming);
        }

        private void TickResumeCountdown()
        {
            _resumeTimer -= Time.deltaTime;

            // Ceiling gives 3, 2, 1 while the timer is positive and 0 once it has run
            // out, which is the GO! beat the road lets go on.
            int showing = Mathf.Max(0, Mathf.CeilToInt(_resumeTimer));
            if (showing != _resumeShown)
            {
                _resumeShown = showing;
                GameEvents.RaiseResumeCountdown(showing); // AudioManager beeps 3-2-1 and GO! off this
            }

            if (_resumeTimer <= -Mathf.Max(0f, config.ResumeGoSeconds)) SetState(GameState.Playing);
        }

        /// <summary>Abandons the run (from pause or the game over card) and goes to the menu.</summary>
        public void QuitToMenu()
        {
            Time.timeScale = 1f;
            _resumeShown = int.MinValue;
            _reviveAdPending = false;
            _powerUps.Clear();
            _taffyScale = 1f;
            rowSpawner.ResetRows();
            kart.ResetToStartLane(_rng);
            dresser.Apply(zones.At(0), instant: true);
            EnterMenu();
        }

        /// <summary>Menu -> a sub-screen (shop, modes...). The road keeps idling.</summary>
        public void EnterBrowsing() { if (_state == GameState.Menu) SetState(GameState.Browsing); }

        /// <summary>Sub-screen closed: back to the menu proper.</summary>
        public void ReturnFromBrowsing() { if (_state == GameState.Browsing) SetState(GameState.Menu); }

        /// <summary>Steer one lane left (-1) or right (+1).</summary>
        public void Steer(int direction)
        {
            if (!_state.AcceptsSteering()) return;
            kart.Steer(direction);
        }

        // --- revive ----------------------------------------------------------

        /// <summary>Pays the coin price and continues the run. False if it cannot.</summary>
        public bool TryReviveWithCoins()
        {
            if (_state != GameState.ReviveOffer || _reviveAdPending) return false;
            if (!SaveSystem.Profile.TrySpendCoins(config.ReviveCostCoins)) return false;

            SaveSystem.Save();
            GameEvents.RaiseCoinsChanged(SaveSystem.Profile.Coins, -config.ReviveCostCoins);
            Analytics.Track("revive", "{\"via\":\"coins\"}");
            Revive();
            return true;
        }

        /// <summary>Asks for a rewarded ad; the run continues only if it is watched to the end.</summary>
        public bool TryReviveWithAd()
        {
            if (_state != GameState.ReviveOffer || _reviveAdPending) return false;
            if (!ArsmiPlatform.TryShowRewardedAd("revive")) return false;
            _reviveAdPending = true;
            return true;
        }

        /// <summary>NO THANKS: the run ends now.</summary>
        public void DeclineRevive()
        {
            if (_state != GameState.ReviveOffer || _reviveAdPending) return;
            FinishRun();
        }

        private void OnAdFinished(bool rewarded)
        {
            // Only the ad this offer asked for can revive; any other ad finishes elsewhere.
            if (!_reviveAdPending) return;
            _reviveAdPending = false;
            if (!rewarded || _state != GameState.ReviveOffer) return;

            Analytics.Track("revive", "{\"via\":\"ad\"}");
            Revive();
        }

        private bool ShouldOfferRevive()
        {
            if (!_rules.AllowsRevive) return false;
            if (RevivesUsed >= config.RevivesPerRun) return false;
            if (Gates < config.ReviveMinGates) return false;
            return CanAffordRevive || ArsmiPlatform.CanShowRewardedAd;
        }

        private void EnterReviveOffer()
        {
            _reviveLeft = config.ReviveOfferSeconds;
            _reviveAdPending = false;
            SetState(GameState.ReviveOffer);
            GameEvents.RaiseReviveOffered();
            Analytics.Track("revive_offer", $"{{\"gates\":{Gates},\"coins\":{SaveSystem.Profile.Coins}}}");
        }

        private void Revive()
        {
            RevivesUsed++;
            // A second chance, not a free pass: the streak and the combo start again.
            Streak = 0;
            Combo = 0;
            _surgeLeft = 0f;
            _lieLessonRow = null;
            _lessonScale = 1f;

            rowSpawner.ResetRows();
            kart.Recover();
            BeginCountIn();
        }

        // --- internals -------------------------------------------------------

        private void NewRandom(int? seed)
        {
            RunSeed = seed ?? Environment.TickCount;
            _rng = new System.Random(RunSeed);
        }

        private void EnterMenu()
        {
            Time.timeScale = 1f;
            SetState(GameState.Menu);
        }

        private void SetState(GameState next)
        {
            if (_state == next) return;
            GameState previous = _state;
            _state = next;
            GameEvents.RaiseStateChanged(previous, next);
        }

        /// <summary>The referee: called by the spawner as each row reaches the kart.</summary>
        private bool JudgeRow(GateRow row)
        {
            int lane = kart.CurrentLane;
            if (row.IsCorrectLane(lane))
            {
                AwardGate(row, shielded: false);
                return true;
            }

            // Sprinkle Shield: the wrong door is forgiven once. The gate counts, the streak and
            // the combo survive, but it scores nothing and pays nothing.
            if (_powerUps.TryConsumeShield())
            {
                AwardGate(row, shielded: true);
                Analytics.Track("shield_saved", $"{{\"gates\":{Gates}}}");
                return true;
            }

            if (_rules.OnWrongGate() == WrongGateOutcome.Bump) Bump(row, lane);
            else Crash(row, lane);
            return false;
        }

        /// <summary>
        /// Zen and Time Attack: the wrong gate stuns the kart briefly and the run carries on a
        /// little slower. The streak and combo go; power-ups stay.
        /// </summary>
        private void Bump(GateRow row, int laneHit)
        {
            _speedAtCrash = RunSpeed;
            _surgeLeft = 0f;
            Streak = 0;
            Combo = 0;
            _crashTimer = 0f;
            _lieLessonRow = null;
            _bumping = true;
            _runSpeed = Mathf.Max(config.StartSpeed, _runSpeed - config.ZoneSpeedStep);
            kart.PlayCrash();
            SetState(GameState.Crashing);
            GameEvents.RaiseGateMissed(row.SignColour, row.ColourInLane(laneHit));
            Analytics.Track("gate_bumped", $"{{\"gates\":{Gates},\"mode\":\"{ModeId}\",\"twist\":\"{TwistName(row)}\"}}");
        }

        private void EndBump()
        {
            _bumping = false;
            kart.Recover();
            SetState(GameState.Playing);
        }

        private void AwardGate(GateRow row, bool shielded)
        {
            Gates++;
            Streak++;
            if (Streak > BestStreakThisRun) BestStreakThisRun = Streak;

            if (row == _lieLessonRow)
            {
                // They read the word through a lying ink: the lesson is learnt. (Not when the
                // shield took the hit - that was the wrong door.)
                _lieLessonRow = null;
                if (!shielded) SaveSystem.Profile.HasSeenLieTip = true;
            }

            int coins = 0;
            if (shielded)
            {
                GameEvents.RaiseGateCleared(Gates, Streak);
                GameEvents.RaiseGatePassed(Pass(row, GateGrade.Sweet, true));
                GameEvents.RaiseShieldSaved(Gates);
            }
            else
            {
                // Sweet Timing: grade on how early the kart settled, then apply the combo
                // the player had built going into this gate.
                GateGrade grade = config.GradeFor(row.WindowLeftAtSettle(config.JudgeDistance));
                int multiplier = Multiplier;
                int gained = _rules.ScoresPoints ? config.PointsFor(grade) * multiplier : 0;
                Points += gained;
                _rules.OnGraded(grade);
                if (GameConfig.GrowsCombo(grade)) Combo++;
                BestMultiplierThisRun = Mathf.Max(BestMultiplierThisRun, Multiplier);

                coins = PerkCoins(ModeCoins(config.CoinsForGate(Gates) * CoinMultiplier));
                CoinsThisRun += coins;
                SaveSystem.Profile.AddCoins(coins);

                GameEvents.RaiseGateCleared(Gates, Streak);
                GameEvents.RaiseGateGraded(new GateScore(grade, gained, Points, multiplier, Combo));
                GameEvents.RaiseGatePassed(Pass(row, grade, false));
            }

            // The chase for the record is the reason to play again; call the moment it falls.
            if (!_newBestRaised && _bestAtRunStart > 0 && Points > _bestAtRunStart)
            {
                _newBestRaised = true;
                GameEvents.RaiseNewBestReached(Points);
            }
            if (coins > 0) GameEvents.RaiseCoinsChanged(SaveSystem.Profile.Coins, coins);

            if (Streak > 0 && Streak % config.CoinBonusEveryGates == 0)
                GameEvents.RaiseStreakMilestone(Streak);

            int zoneForGates = config.GatesPerZone <= 0 ? 0 : Gates / config.GatesPerZone;
            if (zoneForGates != ZoneIndex)
            {
                ZoneIndex = zoneForGates;
                ZoneDef zone = zones.At(ZoneIndex);
                dresser.Apply(zone, instant: false);
                _surgeLeft = config.ZoneBoostSeconds;   // SPEED UP!
                GameEvents.RaiseZoneEntered(ZoneIndex, zone);
            }

            float progress = config.GatesPerZone <= 0
                ? 0f
                : (Gates % config.GatesPerZone) / (float)config.GatesPerZone;
            GameEvents.RaiseZoneProgressChanged(progress);
        }

        private static GatePass Pass(GateRow row, GateGrade grade, bool shielded) => new GatePass(
            row.SignColour, !row.AsksWithIcon && row.InkColour != row.SignColour, row.AsksToAvoid, grade, shielded);

        private void Crash(GateRow row, int laneHit)
        {
            _speedAtCrash = RunSpeed;
            _surgeLeft = 0f;
            Streak = 0;
            Combo = 0;
            _crashTimer = 0f;
            _lieLessonRow = null;
            _powerUps.Clear();
            _taffyScale = 1f;
            kart.PlayCrash();
            SetState(GameState.Crashing);
            GameEvents.RaiseGateMissed(row.SignColour, row.ColourInLane(laneHit));
            Analytics.Track("gate_missed", $"{{\"gates\":{Gates},\"twist\":\"{TwistName(row)}\"}}");
        }

        private static string TwistName(GateRow row)
        {
            if (row.AsksToAvoid) return "avoid";
            if (row.Shuffles) return "shuffle";
            if (row.AsksWithIcon) return "icon";
            return row.SignColour != row.InkColour ? "lie" : "plain";
        }

        private void FinishRun()
        {
            _reviveAdPending = false;
            _bumping = false;
            PlayerProfile profile = SaveSystem.Profile;
            ModeRecord record = ModeRecords.Finish(profile, _mode, Points, _ranked);
            // Most gates is a Classic record: Zen never ends and Time Attack runs on a clock.
            if (_rules.Kind == ModeKind.Classic && Gates > profile.BestScore) profile.BestScore = Gates;
            profile.RunsPlayed++;
            profile.TotalGatesCleared += Gates;
            if (BestStreakThisRun > profile.BestStreak) profile.BestStreak = BestStreakThisRun;
            if (BestMultiplierThisRun > profile.BestMultiplier) profile.BestMultiplier = BestMultiplierThisRun;

            LevelCurve levels = config.Levels;
            int xp = levels.XpForRun(Points);
            int levelBefore = levels.LevelFor(profile.TotalXp);
            profile.TotalXp = (int)Math.Min(int.MaxValue, (long)profile.TotalXp + xp);
            int levelAfter = levels.LevelFor(profile.TotalXp);
            SaveSystem.Save();
            SaveSystem.Flush();   // a new best reaches the player's account straight away

            SetState(GameState.GameOver);
            GameEvents.RaiseRunEnded(new RunResult(Points, record.Best, record.NewBest, Gates, CoinsThisRun,
                BestMultiplierThisRun, xp, levelBefore, levelAfter, ModeId, record.Ranked, record.Tier, record.ChestCoins));
            if (record.ChestCoins > 0) GameEvents.RaiseCoinsChanged(profile.Coins, record.ChestCoins);
            Analytics.Track("run_end",
                $"{{\"mode\":\"{ModeId}\",\"ranked\":{(record.Ranked ? "true" : "false")},\"tier\":\"{record.Tier}\",\"points\":{Points},\"gates\":{Gates},\"xp\":{xp},\"level\":{levelAfter},\"zone\":{ZoneIndex},\"coins\":{CoinsThisRun}," +
                $"\"revives\":{RevivesUsed},\"seconds\":{Mathf.RoundToInt(Time.unscaledTime - _runStartedAt)}}}");
        }

        private void OnPromptBecameCurrent(GateRow row)
        {
            if (row == null)
            {
                GameEvents.RaisePromptChanged(null, null, PromptStyle.None);
                return;
            }

            // The first lying sign of a player's life is the one to teach with.
            bool lies = !row.AsksWithIcon && row.InkColour != row.SignColour;
            _lieLessonRow = lies && !SaveSystem.Profile.HasSeenLieTip ? row : null;

            GameEvents.RaisePromptChanged(row.SignColour, row.InkColour, row.Style);
        }

        /// <summary>Rolls whether the next sign lies about its ink. Called by the spawner.</summary>
        /// <remarks>
        /// The roll is always made, Truth Specs or not, so a pickup never shifts the rest of the
        /// seeded road; Specs only throws the answer away.
        /// </remarks>
        public bool ShouldSignLie(int dealScore)
        {
            bool lie = config.ShouldMismatch(dealScore, _rng, _newPlayer, Twists);
            return lie && !_powerUps.IsActive(PowerUpKind.Specs);
        }

        // --- road items ------------------------------------------------------

        /// <summary>A coin award at the mode's rate, worked out on the run's total (ModeRecords.Coins).</summary>
        private int ModeCoins(int baseCoins)
        {
            int coins = ModeRecords.Coins(baseCoins, _rules.CoinRate, _runModeCoins);
            _runModeCoins += Mathf.Max(0, baseCoins);
            return coins;
        }

        /// <summary>A coin award after the body's perk, counted toward the run's base total.</summary>
        private int PerkCoins(int baseCoins)
        {
            int coins = PerkRules.Coins(baseCoins, _body, _runBaseCoins);
            _runBaseCoins += Mathf.Max(0, baseCoins);
            return coins;
        }

        /// <summary>A gumdrop reached the kart. Called by the road item spawner.</summary>
        public void CollectGumdrop()
        {
            if (_state != GameState.Playing || powerUpSet == null) return;
            int coins = PerkCoins(ModeCoins(powerUpSet.CoinsPerGumdrop * CoinMultiplier));
            CoinsThisRun += coins;
            SaveSystem.Profile.AddCoins(coins);
            GameEvents.RaiseGumdropCollected(coins);
            GameEvents.RaiseCoinsChanged(SaveSystem.Profile.Coins, coins);
        }

        /// <summary>A power-up badge reached the kart. Called by the road item spawner.</summary>
        public void CollectPowerUp(PowerUpSet.PowerUpDef def)
        {
            if (_state != GameState.Playing || def == null) return;
            // Boost upgrades are part of the Daily's equal terms: off there.
            float bonus = _rules.AllowsPerks ? ShopRules.BonusSeconds(SaveSystem.Profile, shopCatalog, def.kind) : 0f;
            _powerUps.Activate(def.kind, PerkRules.Duration(def.kind, def.duration + bonus, _body));

            if (def.kind == PowerUpKind.Specs)
            {
                // Put right every sign already on the road, the one being read included, and
                // tell the HUD so its echo of the sign stops lying too.
                rowSpawner.RevealTruth();
                GateRow current = rowSpawner.CurrentPrompt;
                if (current != null) GameEvents.RaisePromptChanged(current.SignColour, current.InkColour, current.Style);
                if (_lieLessonRow != null && current == _lieLessonRow) _lieLessonRow = null;
            }

            GameEvents.RaisePowerUpCollected(def);
            Analytics.Track("powerup", $"{{\"kind\":\"{def.kind}\",\"gates\":{Gates}}}");
        }

        /// <summary>
        /// Puts up a Sprinkle Shield as the run starts: free with the Bubble Pod's perk, otherwise
        /// one bought in the shop. A bought one is spent (and saved) the moment it goes up, so
        /// quitting the run does not hand it back; with the pod's own shield up, none is spent.
        /// </summary>
        private void UseHeadStartShield()
        {
            PlayerProfile profile = SaveSystem.Profile;
            PowerUpSet.PowerUpDef shield = powerUpSet != null ? powerUpSet.Find(PowerUpKind.Shield) : null;
            if (shield == null) return;
            if (PerkRules.StartsShielded(_body))
            {
                _powerUps.Activate(PowerUpKind.Shield, 0f);
                GameEvents.RaisePowerUpCollected(shield);
                return;
            }
            if (profile.HeadStartShields <= 0) return;

            profile.HeadStartShields--;
            SaveSystem.Save();
            _powerUps.Activate(PowerUpKind.Shield, 0f);
            GameEvents.RaisePowerUpCollected(shield);
            Analytics.Track("head_start", $"{{\"left\":{profile.HeadStartShields}}}");
        }

        /// <summary>Rolls whether the next row asks with an icon. Called by the spawner.</summary>
        public bool ShouldShowIcon(int dealScore) => config.ShouldShowIcon(dealScore, _rng, Twists);

        /// <summary>Rolls whether the next row's doors swap places. Called by the spawner.</summary>
        public bool ShouldShuffle(int dealScore) => config.ShouldShuffle(dealScore, _rng, Twists);

        /// <summary>Rolls whether the next row asks the player to avoid a colour. Called by the spawner.</summary>
        public bool ShouldAvoid(int dealScore) => config.ShouldAvoid(dealScore, _rng, Twists);

        /// <summary>The run's twist overrides (the Daily's modifier), or null for the config ramps.</summary>
        private TwistOverrides Twists => _rules?.Twists;

        private bool ValidateWiring()
        {
            bool ok = true;
            void Need(UnityEngine.Object o, string what)
            {
                if (o == null) { Debug.LogError($"{nameof(GameManager)} is missing its {what} reference.", this); ok = false; }
            }

            Need(config, nameof(config));
            Need(palette, nameof(palette));
            Need(zones, nameof(zones));
            Need(track, nameof(track));
            Need(rowSpawner, nameof(rowSpawner));
            Need(kart, nameof(kart));
            Need(dresser, nameof(dresser));
            return ok;
        }
    }
}
