using System;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.UI;
using CandyKart.Gameplay;

namespace CandyKart.Systems
{
    /// <summary>Pocket Console controls the solo kart or a local Party seat.</summary>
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
            public int winner;
            public int players;
        }

        private GameHubBridge _hub;
        private bool _phoneJoined;
        private readonly bool[] _joined = new bool[5];
        private PartyRace _party;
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

            _hub.PocketReady(4);
            _hub.PocketSchema("{\"buttons\":[{\"id\":\"start\"},{\"id\":\"mode\"},{\"id\":\"party\"},{\"id\":\"left\"},{\"id\":\"right\"},{\"id\":\"pause\"},{\"id\":\"resume\"},{\"id\":\"home\"},{\"id\":\"revive\"},{\"id\":\"decline\"},{\"id\":\"again\"}]}");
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
            if (_party != null) { _party.Changed -= OnPartyChanged; _party.SeatEliminated -= OnPartySeatEliminated; }
        }

        private void OnJoined(string json)
        {
            SeatMessage seat = Parse<SeatMessage>(json);
            if (seat == null || seat.playerSlot < 1 || seat.playerSlot > 4) return;
            _joined[seat.playerSlot] = true;
            _phoneJoined = true;
            _screenControlsReturnAt = 0f;
            SyncState(force: true);
        }

        private void OnLeft(string json)
        {
            SeatMessage seat = Parse<SeatMessage>(json);
            if (seat == null || seat.playerSlot < 1 || seat.playerSlot > 4) return;
            _party?.LeaveSeat(seat.playerSlot);
            for (int i = seat.playerSlot; i < 4; i++) _joined[i] = _joined[i + 1];
            _joined[4] = false;
            _phoneJoined = ConnectedCount > 0;
            if (!_phoneJoined) _screenControlsReturnAt = Time.unscaledTime + 120f;
            if (_party != null) { SyncState(force: true); return; }
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                GameManager.Instance.PauseRun();
            SyncState(force: true);
        }

        private void OnInput(string json)
        {
            PressMessage message = Parse<PressMessage>(json);
            if (message == null || message.playerSlot < 1 || message.playerSlot > 4 || message.input == null ||
                !message.input.pressed || string.IsNullOrEmpty(message.input.control)) return;
            if (_party != null) HandlePartyControl(message.playerSlot, message.input.control);
            else if (message.playerSlot == 1) HandleControl(message.input.control);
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
                    else if (control == "party") StartParty();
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
            if (_party != null) _party.TogglePause();
            else if (GameManager.Instance != null) GameManager.Instance.PauseRun();
        }

        private int ConnectedCount
        {
            get
            {
                int count = 0;
                for (int i = 1; i <= 4; i++) if (_joined[i]) count++;
                return count;
            }
        }

        private void StartParty()
        {
            if (_party != null || ConnectedCount == 0) return;
            _party = PartyRace.Begin(DefaultSeatLooks(ConnectedCount));
            if (_party == null) return;
            _party.Changed += OnPartyChanged;
            _party.SeatEliminated += OnPartySeatEliminated;
            SyncState(force: true);
        }

        /// <summary>Interim seat looks: the equipped kart with each seat's helmet colour.</summary>
        private static KartLookData[] DefaultSeatLooks(int count)
        {
            KartLookData equipped = KartAppearance.Current;
            var looks = new KartLookData[count];
            for (int i = 0; i < count; i++)
                looks[i] = new KartLookData(equipped.Body, equipped.Known ? equipped.Kart : Color.white, SeatColors.For(i + 1), equipped.Trail);
            return looks;
        }

        private void HandlePartyControl(int slot, string control)
        {
            if (_party == null) return;
            if (control == "left") _party.Steer(slot, -1);
            else if (control == "right") _party.Steer(slot, 1);
            else if (slot == 1 && control == "pause") _party.TogglePause();
            else if (slot == 1 && control == "resume" && _party.IsPaused) _party.TogglePause();
            else if (slot == 1 && control == "again" && _party.IsOver) _party.StartRound();
            else if (slot == 1 && control == "home") _party.ReturnToMenu();
        }

        private void OnPartyChanged()
        {
            if (PartyRace.Active == null && _party != null)
            {
                _party.Changed -= OnPartyChanged;
                _party.SeatEliminated -= OnPartySeatEliminated;
                _party = null;
            }
            SyncState(force: true);
        }

        private void OnPartySeatEliminated(int slot)
        {
            if (_party != null && _hub != null) _hub.PocketSeatState(slot, "party_out", PartyData());
        }

        private string PartyData() => JsonUtility.ToJson(new ScreenData
        {
            winner = _party != null ? _party.WinnerSlot : 0,
            players = _party != null ? _party.PlayerCount : 0,
            points = _party != null ? _party.GatesCleared : 0,
        });

        private void OnStateChanged(GameState previous, GameState current) => SyncState();
        private void OnRunEnded(RunResult result) => SyncState(force: true);
        private void OnModeChanged(ModeDef mode) => SyncState(force: true);

        private void SyncState(bool force = false)
        {
            GameManager game = GameManager.Instance;
            if (_hub == null || game == null) return;
            if (_party != null)
            {
                bool playingParty = _party.IsRunning && !_party.IsPaused;
                if (_hub.IsPlaying != playingParty) _hub.SetPlaying(playingParty, pauseOnBlur: false);
                string partyScreen = _party.IsOver ? "party_over" : _party.IsPaused ? "party_paused" : "party_playing";
                string data = PartyData();
                for (int slot = 1; slot <= 4; slot++)
                {
                    if (!_joined[slot]) continue;
                    string seatScreen = slot > _party.PlayerCount ? "party_wait" :
                        _party.IsOver || _party.IsPaused ? partyScreen : _party.IsSeatAlive(slot) ? partyScreen : "party_out";
                    _hub.PocketSeatState(slot, seatScreen, data);
                }
                return;
            }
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
                players = ConnectedCount,
                coins = SaveSystem.Profile.Coins,
                reviveCost = game != null ? game.ReviveCost : 0,
                canRevive = game != null && game.CanAffordRevive,
                canWatchAd = ArsmiPlatform.CanShowRewardedAd,
            };
            _hub.PocketState(screen, JsonUtility.ToJson(data));
        }
    }
}
