using System.Collections;
using System.IO;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.Gameplay;
using CandyKart.UI;
using UnityEngine;

namespace CandyKart.Dev
{
    /// <summary>
    /// Drives a built player through the game and writes a PNG of each screen, so the result can be
    /// compared against the design without a person having to sit and press buttons.
    ///
    /// Dormant unless the player is launched with "-candyshots &lt;folder&gt;", so it costs a shipping
    /// build nothing but the few bytes of this class.
    /// </summary>
    public static class CaptureDirector
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string folder = ReadArgument("-candyshots");
            if (string.IsNullOrEmpty(folder)) return;

            var host = new GameObject("~CaptureDirector");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<CaptureRunner>().Begin(folder);
        }

        internal static string Argument(string key) => ReadArgument(key);

        private static string ReadArgument(string key)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == key) return args[i + 1];
            return null;
        }
    }

    /// <summary>The coroutine half of <see cref="CaptureDirector"/>.</summary>
    public sealed class CaptureRunner : MonoBehaviour
    {
        private string _folder;
        private int _shot;
        private bool _autopilot;
        private GateRowSpawner _spawner;
        private GameHubBridge _partyHub;
        private int _partyFail;
        private readonly KartController[] _partyKarts = new KartController[4];

        public void Begin(string folder)
        {
            _folder = folder;
            GateRowSpawner.LogDealHash = true;
            Directory.CreateDirectory(folder);
            StartCoroutine(Sequence());
        }

        /// <summary>
        /// Reads the sign and steers to the matching gate, so the harness can bank a score
        /// and some coins instead of ending on whichever row first disagrees with the lane
        /// it started in. Switched on only for the stretch of the sequence that needs a run
        /// with something in it.
        /// </summary>
        private void Update()
        {
            DriveParty();
            if (!_autopilot) return;

            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Playing) return;

            if (_spawner == null) _spawner = FindFirstObjectByType<GateRowSpawner>();
            GateRow row = _spawner != null ? _spawner.CurrentPrompt : null;
            if (row == null || row.Resolved) return;

            int wanted = row.TargetLane;
            if (game.CurrentLane != wanted) game.Steer(wanted > game.CurrentLane ? 1 : -1);
        }

        /// <summary>Which sources are sounding, so a headless capture can prove the synth audio runs.</summary>
        private static void LogAudio(string moment)
        {
            var playing = new System.Text.StringBuilder();
            foreach (AudioSource src in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (src.isPlaying && src.clip != null)
                    playing.Append($" {src.clip.name}@{src.volume:0.00}");
            Debug.Log($"[capture] audio at {moment}:{(playing.Length == 0 ? " (silence)" : playing.ToString())}");
        }

        private IEnumerator Shoot(string name)
        {
            yield return new WaitForEndOfFrame();
            string file = Path.Combine(_folder, $"{++_shot:00}_{name}_{Screen.width}x{Screen.height}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log($"[capture] {file}");
            // CaptureScreenshot finishes on a later frame; give it room before the next change.
            for (int i = 0; i < 8; i++) yield return null;
        }

        private IEnumerator Sequence()
        {
            // Let Boot hand over to Game and let every Awake/Start settle.
            yield return new WaitForSecondsRealtime(2.0f);

            GameManager game = GameManager.Instance;
            if (game == null)
            {
                Debug.LogError("[capture] no GameManager - is the Game scene loaded?");
                Application.Quit(1);
                yield break;
            }

            // "-candybody body_buggy" (and "-candypaint kart_sky"): play the whole sequence in that
            // kart, so every body can be seen on the road and on the screens. Memory only: unsaved.
            string body = CaptureDirector.Argument("-candybody");
            string paint = CaptureDirector.Argument("-candypaint");
            Systems.PlayerProfile profile = Systems.SaveSystem.Profile;
            if (!string.IsNullOrEmpty(body)) { profile.OwnedItemIds.Add(body); profile.EquippedKartId = body; }
            if (!string.IsNullOrEmpty(paint)) { profile.OwnedItemIds.Add(paint); profile.EquippedPaintId = paint; }
            // "-candymode zen": PLAY starts that mode (if the profile's level has unlocked it). Memory only.
            // Without it, Classic: a save left by an earlier mode capture must not change this sequence.
            string mode = CaptureDirector.Argument("-candymode");
            bool dailyScreen = mode == "dailyscreen";
            bool party = mode == "party";
            if (dailyScreen || party) mode = null;
            profile.SelectedModeId = string.IsNullOrEmpty(mode) ? "classic" : mode;
            if (dailyScreen)
            {
                // A fresh calendar and fresh missions; the challenge unplayed.
                profile.CalendarDay = 1;
                profile.LastClaimDayNumber = -1;
                profile.FreezeUsedThisCycle = false;
                profile.MissionDayNumber = -1;
                profile.RerollUsedDay = -1;
                profile.ChallengeDayNumber = -1;
                Core.GameEvents.RaiseDailyChanged();
            }
            Systems.KartAppearance.Refresh();
            yield return new WaitForSecondsRealtime(0.3f);

            if (party)
            {
                yield return PartySequence(game);
                yield break;
            }

            yield return Shoot("menu");
            LogAudio("menu");

            if (dailyScreen)
            {
                yield return DailySequence(game);
                yield break;
            }
            if (!string.IsNullOrEmpty(mode))
            {
                yield return ModeSequence(game);
                yield break;
            }

            game.StartRun();
            yield return new WaitForSecondsRealtime(1.3f);
            yield return Shoot("gameplay_early");

            yield return new WaitForSecondsRealtime(1.1f);
            yield return Shoot("gameplay_gate");

            // Nothing here steers, so a run ends at the first row whose sign does not
            // happen to match the lane the kart started in. Whether that has happened
            // yet is down to the dice, so every shot below re-arms the run first rather
            // than assuming the last one left it playing. Without this the pause, the
            // countdown and the stun quietly become three more pictures of game over.
            yield return Restart(game);
            game.PauseRun();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shoot("pause");

            game.ResumeRun();

            // Caught mid-count, while the road is still held and the badge is up.
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shoot("countdown");

            yield return Restart(game);

            // Play properly for a few rows before letting it end, so the game-over card has
            // a real score, real coins and a real mistake on it. Left unsteered the run dies
            // at the first gate that disagrees with the starting lane, and the card is a
            // picture of nothing but zeroes.
            _autopilot = true;
            yield return new WaitForSecondsRealtime(6f);
            // Mid-run, steering well: the streak chip, the zone-progress bar and a live prompt.
            yield return Shoot("streak");
            LogAudio("streak");
            // Keep driving into zone 2 and catch the banner mid-hold, next to a live prompt plate,
            // so the shot proves the two never overlap.
            float zoneDeadline = Time.realtimeSinceStartup + 40f;
            while (game.ZoneIndex < 1 && game.State == GameState.Playing && Time.realtimeSinceStartup < zoneDeadline)
                yield return null;
            if (game.ZoneIndex >= 1)
            {
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shoot("zone");
            }
            // Later in the run some rows ask with the door's icon instead of the word.
            yield return WaitForRow(game, r => r.AsksWithIcon, 40f);
            if (Current(r => r.AsksWithIcon))
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Shoot("icon");
            }
            // Zone 3: a row whose doors swap, caught mid-hop.
            yield return WaitForRow(game, r => r.Shuffles && r.DistanceZ < 33f && r.DistanceZ > 29f, 60f);
            if (Current(r => r.Shuffles)) yield return Shoot("shuffle");
            // Zone 4: AVOID rows.
            yield return WaitForRow(game, r => r.AsksToAvoid, 60f);
            if (Current(r => r.AsksToAvoid))
            {
                yield return new WaitForSecondsRealtime(0.35f);
                yield return Shoot("avoid");
            }
            Debug.Log($"[capture] reached score {game.Gates}, zone {game.ZoneIndex + 1}, speed {game.CurrentSpeed:0.0}");
            yield return new WaitForSecondsRealtime(1f);
            _autopilot = false;

            yield return WaitForState(game, GameState.Crashing, 40f);

            // Partway through the stun: past the impact, into the daze with the stars up.
            if (game.State == GameState.Crashing)
            {
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shoot("stun");
            }
            else
            {
                Debug.LogError("[capture] the run never crashed - no stun shot");
            }

            yield return WaitForState(game, GameState.GameOver, 20f);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shoot("gameover");
            LogAudio("gameover");

            game.QuitToMenu();
            yield return new WaitForSecondsRealtime(1.0f);
            if (UIRoot.Instance != null) UIRoot.Instance.OpenShop();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("shop");

            // A body card, then a paint and a driver colour: the preview stacks all three.
            yield return Press("Card 2", "shop_body");
            yield return Press("Swatch kart_minty", "shop_paint");
            yield return Press("Swatch driver_sunny", "shop_driver");

            // Every other tab, pressed the way a player would.
            foreach (string tab in new[] { "TRAILS", "BOOSTS" })
            {
                GameObject button = GameObject.Find("Tab " + tab);
                if (button == null) { Debug.LogError("[capture] no tab " + tab); continue; }
                button.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shoot("shop_" + tab.ToLowerInvariant());
            }

            game.QuitToMenu();
            yield return new WaitForSecondsRealtime(0.8f);
            if (UIRoot.Instance != null) UIRoot.Instance.OpenModes();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("modes");

            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("[capture] done");
            Application.Quit(0);
        }

        /// <summary>
        /// "-candymode zen|time_attack|daily": the Modes screen, then a run of that mode from its
        /// card: driving, a wrong gate (a bump or the crash), and the game-over card. Zen is
        /// finished from the pause card, the way a player banks a Zen run.
        /// </summary>
        private IEnumerator ModeSequence(GameManager game)
        {
            if (UIRoot.Instance != null) UIRoot.Instance.OpenModes();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("modes");

            ModeDef selected = game.SelectedMode;
            yield return Press("Card " + System.Array.IndexOf(game.Modes.modes, selected), "mode_start");
            yield return new WaitForSecondsRealtime(0.4f);
            _autopilot = true;
            yield return new WaitForSecondsRealtime(6f);
            yield return Shoot("mode_run");
            _autopilot = false;

            yield return WaitForState(game, GameState.Crashing, 40f);
            if (game.State == GameState.Crashing)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                yield return Shoot("mode_wrong_gate");
            }
            else Debug.LogError("[capture] no wrong gate");

            if (game.Rules.Kind == ModeKind.Zen)
            {
                yield return WaitForState(game, GameState.Playing, 5f);
                yield return new WaitForSecondsRealtime(1f);
                game.PauseRun();
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shoot("mode_pause");
                yield return Press("Quit", "mode_finish_pressed");
            }

            yield return WaitForState(game, GameState.GameOver, 90f);
            if (game.State != GameState.GameOver) Debug.LogError("[capture] the mode run never ended");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shoot("mode_gameover");

            game.QuitToMenu();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("mode_menu");
            if (UIRoot.Instance != null) UIRoot.Instance.OpenModes();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("modes_after");

            Debug.Log("[capture] done");
            Application.Quit(0);
        }

        /// <summary>
        /// "-candymode dailyscreen": the Daily screen from a fresh calendar: a claim, the Day-7 chest
        /// reveal, a finished mission claimed, a reroll, the challenge card, and the menu badge after.
        /// </summary>
        private IEnumerator DailySequence(GameManager game)
        {
            Systems.PlayerProfile profile = Systems.SaveSystem.Profile;
            if (UIRoot.Instance != null) UIRoot.Instance.OpenMissions();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("daily_open");
            yield return Press("Claim", "daily_claimed");

            // Six days later, on day 7: the mystery chest.
            profile.CalendarDay = 7;
            profile.LastClaimDayNumber = Modes.GameClock.Today - 1;
            Core.GameEvents.RaiseDailyChanged();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shoot("daily_day7");
            yield return Press("Claim", "daily_chest");
            yield return Press("Chest Reveal", "daily_after_chest");

            // The easy mission done: CLAIM, then a reroll of the medium one.
            Daily.MissionTracker tracker = Object.FindFirstObjectByType<Daily.MissionTracker>();
            Daily.MissionTemplate easy = tracker != null ? Daily.MissionBook.TemplateAt(profile, tracker.Missions, 0) : null;
            if (easy != null) profile.Missions[0].Progress = easy.target;
            else Debug.LogError("[capture] no mission in slot 0");
            Core.GameEvents.RaiseDailyChanged();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shoot("daily_mission_done");
            yield return Press("Claim Mission 0", "daily_mission_claimed");
            yield return Press("Reroll Mission 1", "daily_rerolled");

            var scroll = GameObject.Find("Daily Scroll")?.GetComponent<UnityEngine.UI.ScrollRect>();
            if (scroll != null) scroll.verticalNormalizedPosition = 0f;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shoot("daily_bottom");

            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("daily_menu_after");
            Debug.Log("[capture] done");
            Application.Quit(0);
        }

        /// <summary>
        /// "-candymode party": the Pocket Console Party big screen, with four named phones faked through
        /// the GameHub bridge (the same calls the platform makes): the lobby (three seats, then four),
        /// the garage with three of four ready, the countdown, the race, P3 knocked out, the results.
        /// </summary>
        private IEnumerator PartySequence(GameManager game)
        {
            GameHubBridge hub = GameHubBridge.Instance;
            if (hub == null)
            {
                Debug.LogError("[capture] no GameHub bridge - no party");
                Application.Quit(1);
                yield break;
            }
            string[] names = { "Mira", "Jun", "Ada", "Theo" };
            for (int slot = 1; slot <= 4; slot++)
            {
                if (slot == 4)
                {
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return Shoot("party_lobby");
                }
                hub.OnGameHubPocketPlayerJoined($"{{\"playerSlot\":{slot},\"displayName\":\"{names[slot - 1]}\"}}");
                hub.OnGameHubPocketPlayerData($"{{\"playerSlot\":{slot},\"signedIn\":true,\"data\":{{}}}}");
            }
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shoot("party_lobby_full");

            // The garage: P2 and P3 on the scooter, P4 on the buggy; everyone but P3 ready.
            PartyPress(hub, 1, "start");
            PartyPress(hub, 2, "kart_next");
            PartyPress(hub, 3, "kart_next");
            PartyPress(hub, 4, "kart_next");
            PartyPress(hub, 4, "kart_next");
            PartyPress(hub, 1, "ready");
            PartyPress(hub, 2, "ready");
            PartyPress(hub, 4, "ready");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shoot("party_garage");

            PartyPress(hub, 3, "ready");
            PartyRace race = PartyRace.Active;
            if (race == null)
            {
                Debug.LogError("[capture] four ready phones did not start a Party race");
                Application.Quit(1);
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shoot("party_countdown");

            // Everyone drives well for a few gates, then P3 takes a wrong door.
            _partyHub = hub;
            _partyFail = 0;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (race != null && !race.IsOver && race.Gates(1) < 4 && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shoot("party_race");

            _partyFail = 1 << 3;
            deadline = Time.realtimeSinceStartup + 20f;
            while (race != null && race.IsSeatAlive(3) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shoot("party_out");

            // Then P4, then P1: P2 is the last kart standing.
            _partyFail |= 1 << 4;
            deadline = Time.realtimeSinceStartup + 20f;
            while (race != null && race.IsSeatAlive(4) && Time.realtimeSinceStartup < deadline) yield return null;
            _partyFail |= 1 << 1;
            deadline = Time.realtimeSinceStartup + 20f;
            while (race != null && !race.IsOver && Time.realtimeSinceStartup < deadline) yield return null;
            _partyHub = null;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shoot("party_results");

            Debug.Log($"[capture] party: winner P{(race != null ? race.WinnerSlot : 0)}");
            Debug.Log("[capture] done");
            Application.Quit(0);
        }

        private static void PartyPress(GameHubBridge hub, int slot, string control) =>
            hub.OnGameHubPocketInput($"{{\"playerSlot\":{slot},\"input\":{{\"control\":\"{control}\",\"pressed\":true}}}}");

        /// <summary>
        /// The party's autopilot, pressing LEFT / RIGHT the way a phone does: each seat heads for a
        /// door that passes the row being read, or one that fails it if its bit is set in _partyFail.
        /// </summary>
        private void DriveParty()
        {
            PartyRace race = PartyRace.Active;
            if (_partyHub == null || race == null || !race.IsRunning || race.IsPaused) return;
            if (_spawner == null) _spawner = FindFirstObjectByType<GateRowSpawner>();
            GateRow row = _spawner != null ? _spawner.CurrentPrompt : null;
            if (row == null || row.Resolved) return;
            GameManager game = GameManager.Instance;
            int lanes = game != null && game.Config != null ? game.Config.LaneCount : 4;
            for (int slot = 1; slot <= race.PlayerCount; slot++)
            {
                if (!race.IsSeatAlive(slot)) continue;
                if (_partyKarts[slot - 1] == null)
                    _partyKarts[slot - 1] = GameObject.Find($"Party Kart P{slot}")?.GetComponent<KartController>();
                KartController kart = _partyKarts[slot - 1];
                if (kart == null) continue;
                bool fail = (_partyFail & (1 << slot)) != 0;
                int wanted = -1;
                for (int lane = 0; lane < lanes && wanted < 0; lane++)
                    if (row.IsCorrectLane(lane) != fail) wanted = lane;
                if (wanted < 0 || kart.CurrentLane == wanted) continue;
                PartyPress(_partyHub, slot, wanted < kart.CurrentLane ? "left" : "right");
            }
        }

        /// <summary>Puts a live, playing run on screen whatever state the last shot left.</summary>
        private IEnumerator Press(string objectName, string shot)
        {
            GameObject target = GameObject.Find(objectName);
            if (target == null) { Debug.LogError("[capture] nothing called " + objectName); yield break; }
            target.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shoot(shot);
        }

        private IEnumerator Restart(GameManager game)
        {
            if (game.State == GameState.Playing) yield break;

            game.StartRun();
            yield return new WaitForSecondsRealtime(0.6f);
        }

        private bool Current(System.Func<GateRow, bool> test) =>
            _spawner != null && _spawner.CurrentPrompt != null && test(_spawner.CurrentPrompt);

        /// <summary>Drives on until the row being read passes <paramref name="test"/>, the run ends or time is up.</summary>
        private IEnumerator WaitForRow(GameManager game, System.Func<GateRow, bool> test, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (game.State == GameState.Playing && Time.realtimeSinceStartup < deadline && !Current(test))
                yield return null;
        }

        private IEnumerator WaitForState(GameManager game, GameState wanted, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (game.State != wanted && Time.realtimeSinceStartup < deadline) yield return null;
        }
    }
}
