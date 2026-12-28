using System.Collections;
using System.IO;
using CandyKart.Core;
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

        public void Begin(string folder)
        {
            _folder = folder;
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
            string mode = CaptureDirector.Argument("-candymode");
            if (!string.IsNullOrEmpty(mode)) profile.SelectedModeId = mode;
            Systems.KartAppearance.Refresh();
            yield return new WaitForSecondsRealtime(0.3f);

            yield return Shoot("menu");
            LogAudio("menu");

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

            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("[capture] done");
            Application.Quit(0);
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
