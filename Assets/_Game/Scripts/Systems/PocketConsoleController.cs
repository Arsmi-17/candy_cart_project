using System;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.UI;
using CandyKart.UI.Party;
using CandyKart.Gameplay;

namespace CandyKart.Systems
{
    /// <summary>
    /// Pocket Console: phones control the solo kart (one phone) or a local Party (two to four).
    /// The Party round flow lives in <see cref="PocketPartyFlow"/>; this routes phone events and
    /// pushes every seat's screen.
    /// </summary>
    public sealed class PocketConsoleController : MonoBehaviour
    {
        [Serializable] private sealed class PressMessage { public int playerSlot; public PressBody input; }
        [Serializable] private sealed class PressBody { public string control; public bool pressed; }
        [Serializable] private sealed class SeatMessage { public int playerSlot; }

        private const int Seats = 4;

        private GameHubBridge _hub;
        private PocketPartyFlow _party;
        private float _screenControlsReturnAt;
        private string _lastScreen;

        // The platform keeps screen controls disabled for two minutes after the last phone leaves.
        public static bool PhonesOnly => Instance != null &&
            (Instance.PhoneJoined || Time.unscaledTime < Instance._screenControlsReturnAt);

        private static PocketConsoleController Instance { get; set; }

        /// <summary>The running party flow, for the party smoke test and dev tools; null outside play.</summary>
        public static PocketPartyFlow Party => Instance != null ? Instance._party : null;

        private bool PhoneJoined => _party != null && _party.Lobby.Seated > 0;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            _hub = GetComponent<GameHubBridge>();
            if (_hub == null) _hub = GameHubBridge.Instance;
            if (_hub == null) return;

            _party = new PocketPartyFlow(new HubSeatSaveStore());
            _party.Changed += OnPartyChanged;
            PartyScreen.Bind(_party.Lobby, () => _party.Race);

            // These listeners must exist before PocketReady and the SDK's first wiring report.
            _hub.OnPocketInput += OnInput;
            _hub.OnPocketPlayerJoined += OnJoined;
            _hub.OnPocketPlayerReconnected += OnReconnected;
            _hub.OnPocketPlayerLeft += OnLeft;
            _hub.OnPocketPlayerData += OnPlayerData;
            _hub.OnPauseRequested += OnPauseRequested;
            _hub.OnPocketRoom += OnRoom;
            if (_hub.PocketRoom != null) OnRoom(_hub.PocketRoom);
            GameEvents.StateChanged += OnStateChanged;
            GameEvents.RunEnded += OnRunEnded;
            GameEvents.ModeChanged += OnModeChanged;

            _hub.PocketReady(Seats);
            _hub.PocketSchema(PocketScreens.Schema());
            _hub.SetPlaying(false);
        }

        private void Start() => SyncState(force: true);

        private void OnDestroy()
        {
            if (_hub != null)
            {
                _hub.OnPocketInput -= OnInput;
                _hub.OnPocketPlayerJoined -= OnJoined;
                _hub.OnPocketPlayerReconnected -= OnReconnected;
                _hub.OnPocketPlayerLeft -= OnLeft;
                _hub.OnPocketPlayerData -= OnPlayerData;
                _hub.OnPauseRequested -= OnPauseRequested;
                _hub.OnPocketRoom -= OnRoom;
            }
            GameEvents.StateChanged -= OnStateChanged;
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.ModeChanged -= OnModeChanged;
            if (_party != null) { _party.Changed -= OnPartyChanged; _party.Dispose(); PartyScreen.Bind(null, null); }
            if (Instance == this) Instance = null;
        }

        // ---- Phone events ------------------------------------------------------------------

        private void OnJoined(string json)
        {
            int slot = SlotOf(json);
            if (slot == 0) return;
            _screenControlsReturnAt = 0f;
            _party.Join(slot, json);
        }

        private void OnReconnected(string json)
        {
            int slot = SlotOf(json);
            if (slot == 0) return;
            _screenControlsReturnAt = 0f;
            _party.Reconnect(slot, json);
        }

        private void OnLeft(string json)
        {
            int slot = SlotOf(json);
            if (slot == 0) return;
            bool party = _party.Active;
            bool host = slot == _party.Lobby.Host;
            _party.Leave(slot);
            if (!PhoneJoined) _screenControlsReturnAt = Time.unscaledTime + 120f;
            if (!party && host && GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
                GameManager.Instance.PauseRun();
            SyncState(force: true);
        }

        /// <summary>The room's code and QR (SDK 4.9.0), for the join card on the party lobby.</summary>
        private static void OnRoom(GameHubBridge.PocketRoomInfo room)
        {
            Texture2D qr = null;
            byte[] png = room?.QrPng();
            if (png != null)
            {
                qr = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Pocket join QR" };
                if (!qr.LoadImage(png)) { Destroy(qr); qr = null; }
            }
            PartyScreen.ShowRoom(room?.SpacedCode, qr);
        }

        private void OnPlayerData(int slot, bool signedIn)
        {
            if (slot < 1 || slot > Seats) return;
            _party.SaveArrived(slot);
        }

        private void OnInput(string json)
        {
            PressMessage message = Parse<PressMessage>(json);
            if (message == null || message.playerSlot < 1 || message.playerSlot > Seats || message.input == null ||
                !message.input.pressed || string.IsNullOrEmpty(message.input.control)) return;
            int slot = message.playerSlot;
            string control = message.input.control;
            // Pocket Console's own controls: the phone loaded the controls, or went back to its menu
            // (which keeps the seat: only the platform's Leave frees it).
            if (control == ControllerReady) { _party.Return(slot); SyncState(force: true); return; }
            if (control == BackToBrowse)
            {
                bool solo = !_party.Active && slot == _party.Lobby.Host && GameManager.Instance != null &&
                            GameManager.Instance.State == GameState.Playing;
                _party.RequestLeave(slot);
                if (solo) GameManager.Instance.PauseRun();
                SyncState(force: true);
                return;
            }
            if (_party.Active) _party.HandleControl(slot, control);
            else if (control == "leave") _party.RequestLeave(slot);
            else if (slot == _party.Lobby.Host && !_party.HasLeft(slot)) HandleControl(control);
        }

        private const string ControllerReady = "controller_ready";
        private const string BackToBrowse = "back_to_browse";

        private static int SlotOf(string json)
        {
            SeatMessage seat = Parse<SeatMessage>(json);
            return seat != null && seat.playerSlot >= 1 && seat.playerSlot <= Seats ? seat.playerSlot : 0;
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        // ---- Solo (the host's phone, no party on) -----------------------------------------

        private void HandleControl(string control)
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            switch (game.State)
            {
                case GameState.Menu:
                case GameState.Browsing:
                    if (control != "start") break;
                    if (game.State == GameState.Browsing) UIRoot.Instance?.CloseSubScreen();
                    // One phone plays the existing solo game; two or more open the Party garage.
                    if (_party.Lobby.Count >= 2) _party.OpenGarage();
                    else game.StartRun();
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

        private void OnPauseRequested(string reason)
        {
            if (!_party.Pause() && GameManager.Instance != null) GameManager.Instance.PauseRun();
        }

        // ---- Screens -----------------------------------------------------------------------

        private void OnPartyChanged() => SyncState(force: true);
        private void OnStateChanged(GameState previous, GameState current) => SyncState();
        private void OnRunEnded(RunResult result) => SyncState(force: true);
        private void OnModeChanged(ModeDef mode) => SyncState(force: true);

        /// <summary>Pushes every joined seat its screen: the party's, or the solo game's.</summary>
        private void SyncState(bool force = false)
        {
            GameManager game = GameManager.Instance;
            if (_hub == null || _party == null || game == null) return;

            PartyRace race = _party.Race;
            bool playing = _party.Active ? race != null && race.IsRunning && !race.IsPaused : game.State == GameState.Playing;
            if (_hub.IsPlaying != playing) _hub.SetPlaying(playing, pauseOnBlur: false);

            string solo = _party.Active ? null : SoloScreen(game.State);
            if (!force && solo != null && solo == _lastScreen) return;
            _lastScreen = solo;

            for (int slot = 1; slot <= Seats; slot++)
            {
                PartySeat seat = _party.Lobby.Seat(slot);
                if (seat == null || !seat.Joined) continue;
                if (_party.ScreenFor(slot, out string screen, out SeatScreen data))
                {
                    _hub.PocketSeatState(slot, screen, JsonUtility.ToJson(data));
                    continue;
                }
                data = _party.Build(slot);
                if (solo != "lobby") data.coins = SaveSystem.Profile.Coins; // a solo run plays on this computer's save
                data.mode = game.SelectedMode != null ? game.SelectedMode.title : "CLASSIC";
                data.points = game.Points;
                data.reviveCost = game.ReviveCost;
                data.canRevive = game.CanAffordRevive;
                data.canWatchAd = ArsmiPlatform.CanShowRewardedAd;
                _hub.PocketSeatState(slot, solo, JsonUtility.ToJson(data));
            }
        }

        private static string SoloScreen(GameState state) => state switch
        {
            GameState.Menu => "lobby",
            GameState.Browsing => "lobby",
            GameState.Playing => "playing",
            GameState.Paused => "paused",
            GameState.ReviveOffer => "revive",
            GameState.GameOver => "over",
            _ => "wait",
        };
    }
}
