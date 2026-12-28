using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI
{
    /// <summary>
    /// The front screen: logo, wallet, best score and the way into the run and the
    /// four meta screens. It reads the profile when it comes up rather than caching,
    /// so coins earned in the last run are already there.
    /// </summary>
    public sealed class MainMenuScreen : UIScreen
    {
        [Header("Readouts")]
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private TMP_Text bestLabel;

        [Tooltip("\"LV 3\" on the level chip.")]
        [SerializeField] private TMP_Text levelLabel;
        [Tooltip("Progress through the current level.")]
        [SerializeField] private ProgressBarView xpBar;

        [Header("Buttons")]
        [SerializeField] private Button playButton;

        // The menu's meta row (SCREENS.md 1): SHOP / MODES / DAILY tiles, plus the
        // leaderboard as a round icon button beside sound.
        [SerializeField] private Button shopButton;
        [SerializeField] private Button modesButton;
        [SerializeField] private Button missionsButton;
        [SerializeField] private Button leaderboardButton;

        [SerializeField] private Button soundButton;

        [Header("Sound toggle")]
        [Tooltip("Shown over the speaker icon when sound is off.")]
        [SerializeField] private GameObject mutedSlash;

        [Header("Daily badge")]
        [Tooltip("Red dot on the daily button. Shown while there is something to collect.")]
        [SerializeField] private GameObject dailyBadge;
        [Tooltip("Decides the daily badge: calendar claimable, a mission or chest waiting, challenge unplayed.")]
        [SerializeField] private Daily.MissionTracker missionTracker;

        [Header("Modes")]
        [Tooltip("NEW badge on the MODES tile: an unlocked mode not yet seen on the Modes screen.")]
        [SerializeField] private GameObject modesBadge;
        [Tooltip("Small tag on PLAY naming the mode it starts.")]
        [SerializeField] private TMP_Text playModeLabel;

        protected override void Awake()
        {
            base.Awake();

            if (playButton != null) playButton.onClick.AddListener(OnPlay);
            if (shopButton != null) shopButton.onClick.AddListener(() => UIRoot.Instance?.OpenShop());
            if (modesButton != null) modesButton.onClick.AddListener(() => UIRoot.Instance?.OpenModes());
            if (missionsButton != null) missionsButton.onClick.AddListener(() => UIRoot.Instance?.OpenMissions());
            if (leaderboardButton != null) leaderboardButton.onClick.AddListener(() => UIRoot.Instance?.OpenLeaderboard());
            if (soundButton != null) soundButton.onClick.AddListener(OnToggleSound);
        }

        private void OnEnable()
        {
            GameEvents.CoinsChanged += OnCoinsChanged;
            GameEvents.ModeChanged += OnModeChanged;
            GameEvents.DailyChanged += Refresh;
            SaveSystem.Reloaded += Refresh;   // the platform mirror brought newer progress
        }

        private void OnDisable()
        {
            GameEvents.CoinsChanged -= OnCoinsChanged;
            GameEvents.ModeChanged -= OnModeChanged;
            GameEvents.DailyChanged -= Refresh;
            SaveSystem.Reloaded -= Refresh;
        }

        protected override void OnShown()
        {
            Refresh();
        }

        private void Refresh()
        {
            PlayerProfile profile = SaveSystem.Profile;
            if (coinsLabel != null) coinsLabel.text = profile.Coins.ToString();
            if (bestLabel != null) bestLabel.text = $"BEST {profile.BestPoints}";
            GameManager game = GameManager.Instance;
            if (game != null)
            {
                if (levelLabel != null) levelLabel.text = $"LV {game.PlayerLevel}";
                if (xpBar != null) xpBar.Value = game.Config.Levels.FractionIntoLevel(profile.TotalXp);
            }
            if (mutedSlash != null) mutedSlash.SetActive(profile.Muted);
            if (dailyBadge != null) dailyBadge.SetActive(missionTracker != null && missionTracker.ShowBadge);
            if (modesBadge != null) modesBadge.SetActive(ModesScreen.HasNewMode(game));
            if (playModeLabel != null)
            {
                Data.ModeDef mode = game != null ? game.SelectedMode : null;
                playModeLabel.text = mode != null ? mode.title : "CLASSIC";
            }
        }

        private void OnModeChanged(Data.ModeDef mode) => Refresh();

        private void OnCoinsChanged(int total, int delta)
        {
            if (coinsLabel != null) coinsLabel.text = total.ToString();
        }

        private void OnPlay()
        {
            if (GameManager.Instance != null) GameManager.Instance.StartRun();
        }

        private void OnToggleSound()
        {
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.Muted = !AudioManager.Instance.Muted;
            if (mutedSlash != null) mutedSlash.SetActive(AudioManager.Instance.Muted);
        }
    }
}
