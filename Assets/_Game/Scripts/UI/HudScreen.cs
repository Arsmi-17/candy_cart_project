using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI
{
    /// <summary>
    /// The in-run overlay: score badge, coin chip, streak chip, the echo of the sign
    /// at the top of the screen, the zone progress bar, pause, and the two on-screen
    /// steering buttons for touch.
    ///
    /// Every number here comes from a <see cref="GameEvents"/> callback. The HUD never
    /// polls the GameManager, so a field added to the run cannot silently go unshown.
    /// </summary>
    public sealed class HudScreen : UIScreen
    {
        [Header("Score")]
        [SerializeField] private TMP_Text scoreLabel;
        [SerializeField] private RectTransform scoreBadge;
        [Tooltip("The bubble's caption: SCORE, or GATES in Zen (which scores nothing).")]
        [SerializeField] private TMP_Text scoreCaption;

        [Header("Mode")]
        [Tooltip("Time Attack's clock pill.")]
        [SerializeField] private GameObject timerChip;
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private Image timerFace;
        [SerializeField] private Color timerColour = new Color(0.18f, 0.77f, 1f);
        [SerializeField] private Color timerLowColour = new Color(0.93f, 0.2f, 0.22f);
        [Tooltip("Seconds left at which the clock turns red.")]
        [SerializeField] private float timerLowSeconds = 10f;
        [Tooltip("+1 / -3 popping off the clock.")]
        [SerializeField] private ScorePopLabel timePop;

        [Header("Wallet and streak")]
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private GameObject streakChip;
        [SerializeField] private TMP_Text streakLabel;

        [Header("The prompt")]
        [Tooltip("Echo of the road sign, so the word is readable even at the far end of the track.")]
        [SerializeField] private GameObject promptPanel;
        [SerializeField] private TMP_Text promptLabel;
        [Tooltip("Shown instead of the word when the row asks with the door's icon.")]
        [SerializeField] private Image promptIcon;
        [SerializeField] private TMP_Text promptCaption;
        [SerializeField] private string captionWord = "FIND THE COLOR";
        [SerializeField] private string captionIcon = "FIND THE ICON";
        [Tooltip("Doors swap places on the way in: same task, but keep your eyes on it.")]
        [SerializeField] private string captionShuffleWord = "FOLLOW THE COLOR";
        [SerializeField] private string captionShuffleIcon = "FOLLOW THE ICON";
        [Tooltip("Avoid rows: every door but the named one is safe.")]
        [SerializeField] private string captionAvoidWord = "AVOID THE COLOR";
        [SerializeField] private string captionAvoidIcon = "AVOID THE ICON";
        [Tooltip("Red slash over the word or icon on AVOID rows.")]
        [SerializeField] private GameObject avoidMark;
        [Tooltip("Face of the caption pill, recoloured so a change of rule is seen before it is read.")]
        [SerializeField] private Image captionFace;
        [SerializeField] private Color captionColour = new Color(1f, 0.42f, 0.7f);
        [SerializeField] private Color captionShuffleColour = new Color(0.55f, 0.36f, 0.96f);
        [SerializeField] private Color captionAvoidColour = new Color(0.93f, 0.2f, 0.22f);
        [Tooltip("Plays the kit's promptIn each time a new word comes up.")]
        [SerializeField] private StickerPop promptPop;

        [Header("Zone progress (legacy fill image, optional)")]
        [SerializeField] private Image zoneProgressFill;

        [Header("Speed")]
        [Tooltip("The kit's speed ProgressBar (SCREENS.md 2): current speed over the top speed, so it " +
                 "is never an empty strip and visibly climbs as the run ramps up.")]
        [SerializeField] private ProgressBarView speedBar;

        [Header("Controls")]
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button soundButton;
        [SerializeField] private GameObject mutedSlash;
        [SerializeField] private Button steerLeftButton;
        [SerializeField] private Button steerRightButton;
        [Tooltip("Parent of the two lane arrows; shown only when the player switched them on.")]
        [SerializeField] private GameObject steerArrows;

        [Header("Hint")]
        [Tooltip("Steering hint shown on the first run only.")]
        [SerializeField] private GameObject steerHint;
        [SerializeField] private float steerHintSeconds = 4.5f;

        [Header("Feel")]
        [Tooltip("How much the score badge punches when it goes up.")]
        [SerializeField] private float scorePunchScale = 1.3f;
        [SerializeField] private float scorePunchSeconds = 0.3f;

        [Tooltip("Floating +points spawned at the score badge on a clean gate.")]
        [SerializeField] private ScorePopLabel scorePop;

        [Header("Sweet Timing")]
        [Tooltip("The grade shout (PERFECT! / GREAT! / SWEET / PHEW!) between the kart and the sign.")]
        [SerializeField] private ScorePopLabel gradePop;
        [SerializeField] private string perfectText = "PERFECT!";
        [SerializeField] private string greatText = "GREAT!";
        [SerializeField] private string sweetText = "SWEET";
        [SerializeField] private string phewText = "PHEW!";
        [SerializeField] private Color perfectColour = new Color(1f, 0.83f, 0.23f);
        [SerializeField] private Color greatColour = new Color(0.26f, 0.85f, 0.68f);
        [SerializeField] private Color sweetColour = Color.white;
        [SerializeField] private Color phewColour = new Color(1f, 0.56f, 0.75f);

        [Header("Power-ups")]
        [Tooltip("Shout when the shield takes a wrong gate.")]
        [SerializeField] private string shieldSavedText = "SAVED!";
        [SerializeField] private Color shieldSavedColour = new Color(1f, 0.56f, 0.75f);

        [Header("First lying sign")]
        [Tooltip("THE INK LIES! tip, shown while the first lying sign a player ever meets is the one to read.")]
        [SerializeField] private GameObject lieHint;

        private Coroutine _punch;
        private int _streakChipFrom = 2;

        protected override void Awake()
        {
            base.Awake();

            if (pauseButton != null) pauseButton.onClick.AddListener(() => GameManager.Instance?.PauseRun());
            if (steerLeftButton != null) steerLeftButton.onClick.AddListener(() => { if (!PocketConsoleController.PhonesOnly) GameManager.Instance?.Steer(-1); });
            if (steerRightButton != null) steerRightButton.onClick.AddListener(() => { if (!PocketConsoleController.PhonesOnly) GameManager.Instance?.Steer(1); });
            if (soundButton != null) soundButton.onClick.AddListener(OnToggleSound);
        }

        private void OnToggleSound()
        {
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.Muted = !AudioManager.Instance.Muted;
            if (mutedSlash != null) mutedSlash.SetActive(AudioManager.Instance.Muted);
        }

        /// <summary>Re-reads the arrows option; the pause screen calls this when it changes.</summary>
        public void RefreshOptions()
        {
            if (steerArrows != null) steerArrows.SetActive(SaveSystem.Profile.ShowArrows);
            if (mutedSlash != null) mutedSlash.SetActive(SaveSystem.Profile.Muted);
        }

        private void OnEnable()
        {
            GameEvents.GateCleared += OnGateCleared;
            GameEvents.GateGraded += OnGateGraded;
            GameEvents.GateMissed += OnGateMissed;
            GameEvents.PowerUpCollected += OnPowerUpCollected;
            GameEvents.ShieldSaved += OnShieldSaved;
            GameEvents.CoinsChanged += OnCoinsChanged;
            GameEvents.PromptChanged += OnPromptChanged;
            GameEvents.ZoneProgressChanged += OnZoneProgress;
            GameEvents.TimeChanged += OnTimeChanged;
            GameEvents.ZoneEntered += OnZoneEntered;
        }

        private void OnDisable()
        {
            GameEvents.GateCleared -= OnGateCleared;
            GameEvents.GateGraded -= OnGateGraded;
            GameEvents.GateMissed -= OnGateMissed;
            GameEvents.PowerUpCollected -= OnPowerUpCollected;
            GameEvents.ShieldSaved -= OnShieldSaved;
            GameEvents.CoinsChanged -= OnCoinsChanged;
            GameEvents.PromptChanged -= OnPromptChanged;
            GameEvents.ZoneProgressChanged -= OnZoneProgress;
            GameEvents.TimeChanged -= OnTimeChanged;
            GameEvents.ZoneEntered -= OnZoneEntered;
        }

        protected override void OnShown()
        {
            GameManager game = GameManager.Instance;
            if (game != null && game.Config != null) _streakChipFrom = game.Config.StreakChipFromGates;

            if (scoreCaption != null) scoreCaption.text = IsZen ? "GATES" : "SCORE";
            SetScore(game != null ? (IsZen ? game.Gates : game.Points) : 0, punch: false);
            if (timerChip != null) timerChip.SetActive(game != null && game.Rules.Kind == Modes.ModeKind.TimeAttack);
            UpdateTimer();
            SetCombo(game != null ? game.Multiplier : 1);
            if (lieHint != null) lieHint.SetActive(false);
            if (coinsLabel != null) coinsLabel.text = Systems.SaveSystem.Profile.Coins.ToString();
            if (zoneProgressFill != null) zoneProgressFill.fillAmount = 0f;
            SetZoneProgress(game);

            RefreshOptions();
            TryShowSteerHint();
        }

        private void TryShowSteerHint()
        {
            if (steerHint == null) return;

            if (Systems.SaveSystem.Profile.HasSeenSteerHint)
            {
                steerHint.SetActive(false);
                return;
            }

            steerHint.SetActive(true);
            StartCoroutine(DismissHint());
        }

        private IEnumerator DismissHint()
        {
            yield return new WaitForSecondsRealtime(steerHintSeconds);
            if (steerHint != null) steerHint.SetActive(false);
            Systems.SaveSystem.Profile.HasSeenSteerHint = true;
            Systems.SaveSystem.Save();
        }

        // --- event handlers ---------------------------------------------------

        private static bool IsZen =>
            GameManager.Instance != null && GameManager.Instance.Rules.Kind == Modes.ModeKind.Zen;

        private void Update() => UpdateTimer();

        private void UpdateTimer()
        {
            if (timerChip == null || !timerChip.activeSelf || timerLabel == null) return;
            GameManager game = GameManager.Instance;
            float left = game != null ? game.Rules.TimeLeft : 0f;
            if (float.IsNaN(left)) return;
            int whole = Mathf.CeilToInt(Mathf.Max(0f, left));
            timerLabel.text = $"{whole / 60}:{whole % 60:00}";
            if (timerFace != null) timerFace.color = left <= timerLowSeconds ? timerLowColour : timerColour;
        }

        private void OnTimeChanged(float delta, float left)
        {
            if (timePop == null || timerChip == null) return;
            string text = delta > 0f ? $"+{Mathf.RoundToInt(delta)}" : $"-{Mathf.RoundToInt(-delta)}";
            // From the pill's middle: its pivot is its right edge, which sits on the screen edge.
            var rect = (RectTransform)timerChip.transform;
            timePop.Play(text, rect.TransformPoint(rect.rect.center));
        }

        /// <summary>The run's first zone: name the mode (the Daily, its twist of the day).</summary>
        private void OnZoneEntered(int index, ZoneDef zone)
        {
            GameManager game = GameManager.Instance;
            if (index != 0 || game == null || gradePop == null || game.Rules.Kind == Modes.ModeKind.Classic) return;
            string shout = game.Rules.Twists != null ? game.Rules.Twists.title + "!"
                : game.CurrentMode != null ? game.CurrentMode.title : "";
            Color colour = game.CurrentMode != null ? game.CurrentMode.colour : Color.white;
            if (shout.Length > 0) gradePop.PlayInPlace(shout, colour);
        }

        private void OnGateCleared(int gates, int streak)
        {
            if (IsZen) SetScore(gates, punch: true);
            if (lieHint != null) lieHint.SetActive(false);

            // Hitting one gate is proof enough that steering was understood.
            if (steerHint != null && steerHint.activeSelf)
            {
                steerHint.SetActive(false);
                Systems.SaveSystem.Profile.HasSeenSteerHint = true;
            }
        }

        private void OnGateGraded(GateScore score)
        {
            bool zen = IsZen;
            if (!zen) SetScore(score.TotalPoints, punch: true);
            GameManager game = GameManager.Instance;
            int next = game != null && game.Config != null ? game.Config.MultiplierFor(score.Combo) : 1;
            SetCombo(next);

            if (!zen && scorePop != null && scoreBadge != null) scorePop.Play($"+{score.Points}", scoreBadge.position);
            if (gradePop != null)
            {
                string shout = GradeText(score.Grade);
                if (score.Multiplier > 1) shout += $" x{score.Multiplier}";
                gradePop.PlayInPlace(shout, GradeColour(score.Grade));
            }
        }

        private void OnPowerUpCollected(PowerUpSet.PowerUpDef def)
        {
            if (gradePop != null && def != null) gradePop.PlayInPlace(def.shout, def.colour);
        }

        private void OnShieldSaved(int gates)
        {
            if (gradePop != null) gradePop.PlayInPlace(shieldSavedText, shieldSavedColour);
        }

        private string GradeText(GateGrade grade) => grade switch
        {
            GateGrade.Perfect => perfectText,
            GateGrade.Great => greatText,
            GateGrade.Phew => phewText,
            _ => sweetText,
        };

        private Color GradeColour(GateGrade grade) => grade switch
        {
            GateGrade.Perfect => perfectColour,
            GateGrade.Great => greatColour,
            GateGrade.Phew => phewColour,
            _ => sweetColour,
        };

        private void OnGateMissed(CandyColorDef sign, CandyColorDef hit)
        {
            SetCombo(1);
            if (lieHint != null) lieHint.SetActive(false);
            if (promptPanel != null) promptPanel.SetActive(false);
        }

        private void OnCoinsChanged(int total, int delta)
        {
            if (coinsLabel != null) coinsLabel.text = total.ToString();
        }

        private void OnPromptChanged(CandyColorDef word, CandyColorDef ink, PromptStyle style)
        {
            bool icon = (style & PromptStyle.Icon) != 0;
            bool avoid = (style & PromptStyle.Avoid) != 0;
            bool shuffle = (style & PromptStyle.Shuffle) != 0;
            if (promptPanel == null) return;

            bool show = word != null;
            if (lieHint != null)
                lieHint.SetActive(show && !icon && ink != null && ink != word && !SaveSystem.Profile.HasSeenLieTip);
            promptPanel.SetActive(show);
            if (!show || promptLabel == null) return;

            icon &= promptIcon != null && word.Emblem != null;
            promptLabel.gameObject.SetActive(!icon);
            if (promptIcon != null)
            {
                promptIcon.gameObject.SetActive(icon);
                if (icon) promptIcon.sprite = word.Emblem;
            }
            if (promptCaption != null)
                promptCaption.text = avoid ? (icon ? captionAvoidIcon : captionAvoidWord)
                                   : shuffle ? (icon ? captionShuffleIcon : captionShuffleWord)
                                   : (icon ? captionIcon : captionWord);
            if (avoidMark != null) avoidMark.SetActive(avoid);
            if (captionFace != null)
                captionFace.color = avoid ? captionAvoidColour : shuffle ? captionShuffleColour : captionColour;
            if (icon)
            {
                if (promptPop != null) promptPop.Play();
                return;
            }

            // The echo lies in exactly the same way the road sign does; softening it
            // here would hand the player a free answer.
            promptLabel.text = word.DisplayWord;
            promptLabel.color = ink != null ? ink.InkOnSign : word.InkOnSign;
            if (promptPop != null) promptPop.Play();
        }

        private void OnZoneProgress(float t)
        {
            if (zoneProgressFill != null) zoneProgressFill.fillAmount = Mathf.Clamp01(t);
            // The bottom candy bar counts the gates to the next zone. (It used to show speed, which
            // barely moves inside a run, so it read as broken.)
            if (speedBar != null) speedBar.Value = t;
        }

        // --- helpers -----------------------------------------------------------

        /// <summary>Re-reads zone progress from the score, for when the HUD (re)opens mid-run.</summary>
        private void SetZoneProgress(GameManager game)
        {
            float t = 0f;
            if (game != null && game.Config != null && game.Config.GatesPerZone > 0)
                t = (game.Gates % game.Config.GatesPerZone) / (float)game.Config.GatesPerZone;
            OnZoneProgress(t);
        }

        private void SetScore(int score, bool punch)
        {
            if (scoreLabel != null) scoreLabel.text = score.ToString();
            if (!punch || scoreBadge == null) return;

            if (_punch != null) StopCoroutine(_punch);
            _punch = StartCoroutine(PunchBadge());
        }

        private IEnumerator PunchBadge()
        {
            Vector3 rest = Vector3.one;
            float elapsed = 0f;
            while (elapsed < scorePunchSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / scorePunchSeconds);
                float curve = Mathf.Sin(t * Mathf.PI);
                scoreBadge.localScale = rest * (1f + (scorePunchScale - 1f) * curve);
                yield return null;
            }
            scoreBadge.localScale = rest;
            _punch = null;
        }

        /// <summary>
        /// The chip under the HUD row shows the combo multiplier the next gate will pay, from
        /// x2 up. (It used to count the streak, which is now just the gate count again.)
        /// </summary>
        private void SetCombo(int multiplier)
        {
            bool show = multiplier >= _streakChipFrom;
            if (streakChip != null) streakChip.SetActive(show);
            if (show && streakLabel != null) streakLabel.text = $"COMBO x{multiplier}";
        }
    }
}
