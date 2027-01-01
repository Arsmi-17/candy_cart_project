using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// The score card. It also explains the mistake - which colour the sign named and
    /// which gate was actually taken - because in a Stroop game the player often has
    /// no idea what went wrong, and "you read the ink, not the word" is the lesson the
    /// whole game is teaching.
    /// </summary>
    public sealed class GameOverScreen : UIScreen
    {
        [Header("Headline")]
        [SerializeField] private TMP_Text headlineLabel;
        [SerializeField] private TMP_Text scoreLabel;
        [Tooltip("\"YOUR SCORE\", or \"GATES\" after a Zen run.")]
        [SerializeField] private TMP_Text scoreCaption;

        [Header("Chips")]
        [SerializeField] private TMP_Text bestLabel;
        [Tooltip("The BEST pill: hidden after a Zen run, which has no best.")]
        [SerializeField] private GameObject bestChip;
        [SerializeField] private TMP_Text coinsLabel;

        [Tooltip("\"+12 XP\", or the new level when the run levelled the player up.")]
        [SerializeField] private TMP_Text xpLabel;
        [SerializeField] private string xpFormat = "+{0} XP";
        [SerializeField] private string levelUpFormat = "LEVEL {0}!";

        [Header("The mistake")]
        [Tooltip("Row that reads: sign said X, you hit Y.")]
        [SerializeField] private GameObject mistakeRow;
        [SerializeField] private Image signSwatch;
        [SerializeField] private Image hitSwatch;
        [SerializeField] private TMP_Text mistakeLabel;
        [Tooltip("Optional second half of the line (\"You hit YELLOW\"). Without it the whole " +
                 "sentence goes in the first label.")]
        [SerializeField] private TMP_Text mistakeHitLabel;

        [Header("Buttons")]
        [SerializeField] private Button retryButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button shopButton;

        [Header("Watch an ad to double the coins")]
        [Tooltip("Root of the offer. Switched off unless the game is running inside Arsmi " +
                 "Games, because there is no ad to show anywhere else.")]
        [SerializeField] private GameObject watchAdRow;
        [SerializeField] private Button watchAdButton;
        [SerializeField] private TMP_Text watchAdLabel;

        [Header("Copy")]
        [SerializeField] private string headlineNormal = "OOPS!";
        [SerializeField] private string headlineNewBest = "NEW BEST!";
        [SerializeField] private string headlineTime = "TIME!";
        [SerializeField] private string headlineZen = "ZEN RUN";
        [SerializeField] private string watchAdCopy = "DOUBLE COINS";
        [Tooltip("Shown while the ad is on screen, in case the overlay does not cover us.")]
        [SerializeField] private string watchAdWaitingCopy = "LOADING...";

        [Header("Feel")]
        [Tooltip("Count-up speed (design-tokens motion.scoreCountUpMsPerPoint).")]
        [SerializeField] private float countUpMsPerPoint = 35f;

        [Tooltip("Longest the count-up may take, so a big score does not keep the player waiting.")]
        [SerializeField] private float countUpMaxSeconds = 1.6f;

        private int _pendingScore;
        private int _pendingBest;
        private bool _pendingNewBest;
        private int _pendingCoins;
        private int _pendingXp;
        private int _pendingLevelUp;   // the new level, or 0 when the run did not level up
        private RunResult _result;
        private CandyColorDef _signColour;
        private CandyColorDef _hitColour;
        private Coroutine _countUp;
        private bool _adTakenThisRun;
        private bool _adRequested;

        protected override void Awake()
        {
            base.Awake();
            if (retryButton != null) retryButton.onClick.AddListener(() => GameManager.Instance?.StartRun());
            if (homeButton != null) homeButton.onClick.AddListener(OnHome);
            if (shopButton != null) shopButton.onClick.AddListener(() => UIRoot.Instance?.OpenShop());
            if (watchAdButton != null) watchAdButton.onClick.AddListener(OnWatchAd);

            // Hidden from the first frame, so the offer never flashes up on a build that
            // has no platform behind it.
            if (watchAdRow != null) watchAdRow.SetActive(false);

            // Subscribed for the object's whole life rather than in OnEnable, because a
            // closed screen is a deactivated one: both of the events below land while this
            // card is still down, and an OnEnable subscription would simply not be there to
            // hear them. The crash reports the mistake, and FinishRun switches the state -
            // which opens this card - before it raises RunEnded.
            GameEvents.RunEnded += OnRunEnded;
            GameEvents.GateMissed += OnGateMissed;
            ArsmiPlatform.AdFinished += OnAdFinished;
            ArsmiPlatform.PlatformChanged += OnPlatformChanged;
        }

        private void OnDestroy()
        {
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.GateMissed -= OnGateMissed;
            ArsmiPlatform.AdFinished -= OnAdFinished;
            ArsmiPlatform.PlatformChanged -= OnPlatformChanged;
        }

        /// <summary>
        /// The crash fires well before this screen opens, so the colours are stashed
        /// here and read when the card is painted.
        /// </summary>
        private void OnGateMissed(CandyColorDef sign, CandyColorDef hit)
        {
            _signColour = sign;
            _hitColour = hit;
        }

        private void OnRunEnded(RunResult result)
        {
            _result = result;
            // Zen scores nothing: the big number is the gates driven.
            _pendingScore = result.ModeId == "zen" ? result.Gates : result.Points;
            _pendingBest = result.BestPoints;
            _pendingNewBest = result.NewBest;
            _pendingCoins = result.Coins;
            _pendingXp = result.Xp;
            _pendingLevelUp = result.LeveledUp ? result.LevelAfter : 0;
            _adTakenThisRun = false;
            _adRequested = false;

            // This arrives a beat after the card has already opened and painted itself with
            // whatever the last run left behind, so paint it again now the figures are the
            // right ones. Same frame, so nothing is seen to change.
            if (IsOpen) Paint();
        }

        protected override void OnShown() => Paint();

        private void Paint()
        {
            string mode = _result.ModeId ?? "classic";
            if (headlineLabel != null)
                headlineLabel.text = _pendingNewBest ? headlineNewBest
                    : mode == "zen" ? headlineZen
                    : mode == "time_attack" ? headlineTime
                    : headlineNormal;
            if (bestChip != null) bestChip.SetActive(mode != "zen");
            if (scoreCaption != null) scoreCaption.text = mode == "zen" ? "GATES" : "YOUR SCORE";
            if (bestLabel != null)
            {
                bestLabel.text = mode == "daily" ? DailyLine(_result) : $"BEST {_pendingBest}";
            }
            if (coinsLabel != null) coinsLabel.text = $"+{_pendingCoins} COINS";

            if (xpLabel != null)
                xpLabel.text = _pendingLevelUp > 0
                    ? string.Format(levelUpFormat, _pendingLevelUp)
                    : string.Format(xpFormat, _pendingXp);

            ShowMistake();
            RefreshAdOffer();

            if (_countUp != null) StopCoroutine(_countUp);
            if (scoreLabel != null) _countUp = StartCoroutine(CountUp(_pendingScore));
        }

        /// <summary>The Daily's pill: the tier the ranked try reached and its chest, or PRACTICE.</summary>
        private static string DailyLine(RunResult r)
        {
            if (!r.Ranked) return "PRACTICE";
            if (r.Tier == Modes.DailyTier.None) return "RANKED";
            return $"{r.Tier.ToString().ToUpperInvariant()} +{r.ChestCoins}";
        }

        // --- the rewarded ad offer -------------------------------------------

        /// <summary>
        /// Shows the offer only when there is really an ad behind it and really something
        /// to double. Off the platform the row stays switched off, so a standalone build
        /// never shows a button that could do nothing.
        /// </summary>
        private void RefreshAdOffer()
        {
            if (watchAdRow == null) return;

            bool offer = ArsmiPlatform.CanShowRewardedAd && _pendingCoins > 0 && !_adTakenThisRun;
            watchAdRow.SetActive(offer);
            if (!offer) return;

            if (watchAdButton != null) watchAdButton.interactable = true;
            if (watchAdLabel != null) watchAdLabel.text = watchAdCopy;
        }

        /// <summary>
        /// The platform can answer after this card has already been built - the handshake
        /// does not wait for us - so the offer is re-tested when the answer lands.
        /// </summary>
        private void OnPlatformChanged(bool onPlatform)
        {
            if (IsOpen) RefreshAdOffer();
        }

        private void OnWatchAd()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiPress();

            if (!ArsmiPlatform.TryShowRewardedAd("game-over-double-coins"))
            {
                // Nothing to show after all. Take the offer away rather than leaving a
                // button that does nothing when pressed.
                if (watchAdRow != null) watchAdRow.SetActive(false);
                return;
            }

            _adRequested = true;
            if (watchAdButton != null) watchAdButton.interactable = false;
            if (watchAdLabel != null) watchAdLabel.text = watchAdWaitingCopy;
        }

        /// <summary>
        /// Pays out in Candy Karts' own coins, and only on a true answer. A player who
        /// closed the ad early gets the offer back rather than the reward.
        /// </summary>
        private void OnAdFinished(bool rewarded)
        {
            // Only our own offer pays out here. Any other ad in the game would finish
            // through the same event, and must not quietly hand over coins.
            if (!_adRequested) return;
            _adRequested = false;

            if (!rewarded)
            {
                RefreshAdOffer();
                return;
            }

            _adTakenThisRun = true;

            // The run's coins were already banked gate by gate, so doubling is one more
            // helping of the same amount.
            SaveSystem.Profile.AddCoins(_pendingCoins);
            SaveSystem.Save();
            GameEvents.RaiseCoinsChanged(SaveSystem.Profile.Coins, _pendingCoins);

            _pendingCoins *= 2;
            if (coinsLabel != null) coinsLabel.text = $"+{_pendingCoins} COINS";
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCoin();

            RefreshAdOffer();
        }

        private void ShowMistake()
        {
            bool known = _signColour != null && _hitColour != null;
            if (mistakeRow != null) mistakeRow.SetActive(known);
            if (!known) return;

            PaintSwatch(signSwatch, _signColour);
            PaintSwatch(hitSwatch, _hitColour);

            // Name both colours in words as well as showing their emblems, so the screen does
            // not rely on telling two hues apart. Hitting the very colour named only happens on
            // an AVOID row, so say so rather than print a line that reads as no mistake at all.
            string said = _signColour == _hitColour ? $"Sign said AVOID {_signColour.DisplayWord}" : $"Sign said {_signColour.DisplayWord}";
            if (mistakeHitLabel != null)
            {
                if (mistakeLabel != null) mistakeLabel.text = said;
                mistakeHitLabel.text = $"You hit {_hitColour.DisplayWord}";
            }
            else if (mistakeLabel != null)
            {
                mistakeLabel.text = $"{said} - you hit {_hitColour.DisplayWord}";
            }
        }

        /// <summary>The gate's emblem when it has one, so colour is never the only cue.</summary>
        private static void PaintSwatch(Image swatch, CandyColorDef colour)
        {
            if (swatch == null) return;
            if (colour.Emblem != null)
            {
                swatch.sprite = colour.Emblem;
                swatch.color = Color.white;
                swatch.preserveAspect = true;
            }
            else
            {
                swatch.color = colour.Paint;
            }
        }

        private IEnumerator CountUp(int target)
        {
            if (target <= 0)
            {
                scoreLabel.text = "0";
                _countUp = null;
                yield break;
            }

            float seconds = Mathf.Min(target * countUpMsPerPoint / 1000f, countUpMaxSeconds);
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                scoreLabel.text = Mathf.RoundToInt(Mathf.Lerp(0f, target, t)).ToString();
                yield return null;
            }

            scoreLabel.text = target.ToString();
            _countUp = null;
        }

        private void OnHome()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            if (GameManager.Instance != null) GameManager.Instance.QuitToMenu();
        }
    }
}
