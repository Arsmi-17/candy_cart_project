using System;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.UI;

namespace CandyKart.Systems
{
    /// <summary>One Pocket Console phone controls the existing kart. Party mode will own multiple seats later.</summary>
    public sealed class PocketConsoleController : MonoBehaviour
    {
        [Serializable] private sealed class PressMessage { public int playerSlot; public PressBody input; }
        [Serializable] private sealed class PressBody { public string control; public bool pressed; }
        [Serializable] private sealed class SeatMessage { public int playerSlot; }
        [Serializable] private sealed class ScreenData
        {
            public string mode;
            public int points;
            public int coins;
            public int reviveCost;
            public bool canRevive;
            public bool canWatchAd;
        }

        private GameHubBridge _hub;
        private bool _phoneJoined;
        private float _screenControlsReturnAt;
        private string _lastScreen;

        // The platform keeps screen controls disabled for two minutes after the last phone leaves.
        public static bool PhonesOnly => Instance != null &&
            (Instance._phoneJoined || Time.unscaledTime < Instance._screenControlsReturnAt);

        private static PocketConsoleController Instance { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            _hub = GetComponent<GameHubBridge>();
            if (_hub == null) _hub = GameHubBridge.Instance;
            if (_hub == null) return;

            // These listeners must exist before PocketReady and the SDK's first wiring report.
            _hub.OnPocketInput += OnInput;
            _hub.OnPocketPlayerJoined += OnJoined;
            _hub.OnPocketPlayerReconnected += OnJoined;
            _hub.OnPocketPlayerLeft += OnLeft;
            _hub.OnPauseRequested += OnPauseRequested;
            GameEvents.StateChanged += OnStateChanged;
            GameEvents.RunEnded += OnRunEnded;
            GameEvents.ModeChanged += OnModeChanged;

            _hub.PocketReady(1);
            Show("lobby", force: true);
            _hub.SetPlaying(false);
        }

        private void Start() => SyncState();

        private void OnDestroy()
        {
            if (_hub != null)
            {
                _hub.OnPocketInput -= OnInput;
                _hub.OnPocketPlayerJoined -= OnJoined;
                _hub.OnPocketPlayerReconnected -= OnJoined;
                _hub.OnPocketPlayerLeft -= OnLeft;
                _hub.OnPauseRequested -= OnPauseRequested;
            }
            GameEvents.StateChanged -= OnStateChanged;
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.ModeChanged -= OnModeChanged;
            if (Instance == this) Instance = null;
        }

        private void OnJoined(string json)
        {
            SeatMessage seat = Parse<SeatMessage>(json);
            if (seat == null || seat.playerSlot != 1) return;
            _phoneJoined = true;
            _screenControlsReturnAt = 0f;
            SyncState(force: true);
        }

        private void OnLeft(string json)
        {
            SeatMessage seat = Parse<SeatMessage>(json);
            if (seat == null || seat.playerSlot != 1) return;
            _phoneJoined = false;
            _screenControlsReturnAt = Time.unscaledTime + 120f;
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                GameManager.Instance.PauseRun();
        }

        private void OnInput(string json)
        {
            PressMessage message = Parse<PressMessage>(json);
            if (message == null || message.playerSlot != 1 || message.input == null ||
                !message.input.pressed || string.IsNullOrEmpty(message.input.control)) return;
            HandleControl(message.input.control);
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        private void HandleControl(string control)
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            switch (game.State)
            {
                case GameState.Menu:
                    if (control == "start") game.StartRun();
                    else if (control == "mode") NextMode(game);
                    break;
                case GameState.Browsing:
                    if (control == "start")
                    {
                        UIRoot.Instance?.CloseSubScreen();
                        game.StartRun();
                    }
                    else if (control == "mode")
                    {
                        UIRoot.Instance?.CloseSubScreen();
                        NextMode(game);
                    }
                    break;
                case GameState.Playing:
                    if (control == "left") game.Steer(-1);
                    else if (control == "right") game.Steer(1);
                    else if (control == "pause") game.PauseRun();
                    break;
                case GameState.Paused:
                    if (control == "resume") game.ResumeRun();
                    else if (control == "home")
                    {
                        if (game.Rules.Kind == ModeKind.Zen) game.FinishZenRun();
                        else game.QuitToMenu();
                    }
                    break;
                case GameState.ReviveOffer:
                    if (control == "revive")
                    {
                        if (!game.TryReviveWithCoins()) game.TryReviveWithAd();
                    }
                    else if (control == "decline") game.DeclineRevive();
                    break;
                case GameState.GameOver:
                    if (control == "again") game.StartRun();
                    else if (control == "home") game.QuitToMenu();
                    break;
            }
        }

        private void NextMode(GameManager game)
        {
            ModeDef[] modes = game.Modes != null ? game.Modes.modes : null;
            if (modes == null || modes.Length == 0) return;
            int index = Array.IndexOf(modes, game.SelectedMode);
            for (int i = 1; i <= modes.Length; i++)
            {
                ModeDef next = modes[(index + i + modes.Length) % modes.Length];
                if (next == null || !next.IsUnlocked(game.PlayerLevel)) continue;
                game.SelectMode(next);
                return;
            }
        }

        private void OnPauseRequested(string reason)
        {
            if (GameManager.Instance != null) GameManager.Instance.PauseRun();
        }

        private void OnStateChanged(GameState previous, GameState current) => SyncState();
        private void OnRunEnded(RunResult result) => SyncState(force: true);
        private void OnModeChanged(ModeDef mode) => SyncState(force: true);

        private void SyncState(bool force = false)
        {
            GameManager game = GameManager.Instance;
            if (_hub == null || game == null) return;
            bool playing = game.State == GameState.Playing;
            if (_hub.IsPlaying != playing) _hub.SetPlaying(playing, pauseOnBlur: false);

            string screen = game.State switch
            {
                GameState.Menu => "lobby",
                GameState.Browsing => "lobby",
                GameState.Playing => "playing",
                GameState.Paused => "paused",
                GameState.ReviveOffer => "revive",
                GameState.GameOver => "over",
                _ => "wait",
            };
            Show(screen, force);
        }

        private void Show(string screen, bool force = false)
        {
            if (_hub == null || (!force && _lastScreen == screen)) return;
            _lastScreen = screen;
            GameManager game = GameManager.Instance;
            var data = new ScreenData
            {
                mode = game != null && game.SelectedMode != null ? game.SelectedMode.title : "CLASSIC",
                points = game != null ? game.Points : 0,
                coins = SaveSystem.Profile.Coins,
                reviveCost = game != null ? game.ReviveCost : 0,
                canRevive = game != null && game.CanAffordRevive,
                canWatchAd = ArsmiPlatform.CanShowRewardedAd,
            };
            _hub.PocketState(screen, JsonUtility.ToJson(data));
        }
    }
}
