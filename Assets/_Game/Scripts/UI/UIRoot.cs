using UnityEngine;
using CandyKart.Core;

namespace CandyKart.UI
{
    /// <summary>
    /// Maps the game state onto which screens are up. This is the only place that
    /// decides what the player is looking at, which is why no screen ever has to
    /// hide another one.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class UIRoot : MonoBehaviour
    {
        public static UIRoot Instance { get; private set; }

        [Header("Screens")]
        [SerializeField] private MainMenuScreen mainMenu;
        [SerializeField] private HudScreen hud;
        [SerializeField] private PauseScreen pause;
        [SerializeField] private GameOverScreen gameOver;
        [Tooltip("CONTINUE? after the stun. Optional: without it a crash goes straight to game over " +
                 "the moment the offer times out.")]
        [SerializeField] private ReviveScreen revive;

        [Header("Sub-screens reached from the menu")]
        [SerializeField] private StubScreen shop;
        [SerializeField] private StubScreen modes;
        [SerializeField] private StubScreen missions;
        [SerializeField] private StubScreen leaderboard;

        [Header("Overlays")]
        [Tooltip("Zone banner; it lives above everything and is driven by events, not by state.")]
        [SerializeField] private ZoneBannerView zoneBanner;

        private StubScreen _openSubScreen;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            GameEvents.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= OnStateChanged;
        }

        private void Start()
        {
            // The GameManager raises its first state change in Start as well, so apply
            // the current state here in case this ran second.
            GameManager game = GameManager.Instance;
            if (game != null) ApplyState(game.State, instant: true);
        }

        private void OnStateChanged(GameState from, GameState to) => ApplyState(to, instant: false);

        private void ApplyState(GameState state, bool instant)
        {
            bool menuish = state.IsMenuish();

            SetScreen(mainMenu, state == GameState.Menu, instant);
            SetScreen(hud, state.IsDuringRun(), instant);
            SetScreen(pause, state == GameState.Paused, instant);
            SetScreen(revive, state == GameState.ReviveOffer, instant);
            SetScreen(gameOver, state == GameState.GameOver, instant);

            // Leaving the browsing state closes whichever sub-screen was up.
            if (!menuish || state == GameState.Menu) CloseSubScreen(instant);
        }

        private static void SetScreen(UIScreen screen, bool wanted, bool instant)
        {
            if (screen == null) return;
            if (wanted) screen.Show(instant);
            else screen.Hide(instant);
        }

        // --- navigation called by the menu's buttons -------------------------

        public void OpenShop() => OpenSubScreen(shop);
        public void OpenModes() => OpenSubScreen(modes);
        public void OpenMissions() => OpenSubScreen(missions);
        public void OpenLeaderboard() => OpenSubScreen(leaderboard);

        /// <summary>Closes the open sub-screen and goes back to the menu.</summary>
        public void CloseSubScreen() => CloseSubScreen(instant: false);

        private void OpenSubScreen(StubScreen screen)
        {
            if (screen == null) return;

            CloseSubScreen(instant: true);
            _openSubScreen = screen;
            screen.Show();

            if (mainMenu != null) mainMenu.Hide();
            if (GameManager.Instance != null) GameManager.Instance.EnterBrowsing();
        }

        private void CloseSubScreen(bool instant)
        {
            if (_openSubScreen == null) return;

            _openSubScreen.Hide(instant);
            _openSubScreen = null;

            if (GameManager.Instance != null) GameManager.Instance.ReturnFromBrowsing();
            if (mainMenu != null && GameManager.Instance != null && GameManager.Instance.State == GameState.Menu)
                mainMenu.Show(instant);
        }
    }
}
