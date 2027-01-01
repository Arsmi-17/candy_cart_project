using System;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.InputLayer;
using CandyKart.UI;

namespace CandyKart.Gameplay
{
    /// <summary>One local road, one gate deal, and a separate camera and kart for each phone.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PartyRace : MonoBehaviour
    {
        private sealed class Seat
        {
            public KartController Kart;
            public Camera Camera;
            public bool Alive;
            public int Gates;
        }

        public static PartyRace Active { get; private set; }
        public event Action Changed;
        public event Action<int> SeatEliminated;

        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsOver { get; private set; }
        public int WinnerSlot { get; private set; }
        public int GatesCleared { get; private set; }
        public int EffectLane { get; private set; }
        public int PlayerCount { get; private set; }
        public System.Random Rng { get; private set; }

        private readonly Seat[] _seats = new Seat[4];
        private readonly Seat[] _views = new Seat[4];
        private GameManager _solo;
        private GameConfig _config;
        private TrackScroller _track;
        private GateRowSpawner _rows;
        private RoadItemSpawner _items;
        private InputRouter _input;
        private UIRoot _ui;
        private KartController _soloKart;
        private Camera _mainCamera;
        private CameraFramer _framer;
        private GateRow _prompt;
        private int _viewCount;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private bool _restored;

        public static PartyRace Begin(int players)
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Menu) return null;
            if (Active != null) return Active;
            GameObject host = new GameObject("Party Race");
            PartyRace party = host.AddComponent<PartyRace>();
            if (!party.Setup(game, Mathf.Clamp(players, 1, 4)))
            {
                Destroy(host);
                return null;
            }
            Active = party;
            return party;
        }

        private bool Setup(GameManager game, int players)
        {
            _solo = game;
            _config = game.Config;
            _track = FindFirstObjectByType<TrackScroller>();
            _rows = FindFirstObjectByType<GateRowSpawner>();
            _items = FindFirstObjectByType<RoadItemSpawner>();
            _input = FindFirstObjectByType<InputRouter>();
            _ui = UIRoot.Instance;
            _soloKart = FindFirstObjectByType<KartController>();
            _mainCamera = Camera.main;
            if (_config == null || _track == null || _rows == null || _soloKart == null || _mainCamera == null)
            {
                Debug.LogError("Party Race needs the Game scene, kart, track, gates and main camera.");
                return false;
            }

            _framer = _mainCamera.GetComponent<CameraFramer>();
            if (_framer != null) _framer.enabled = false;
            _solo.enabled = false;
            if (_items != null) { _items.Clear(); _items.enabled = false; }
            if (_input != null) _input.enabled = false;
            if (_ui != null) _ui.gameObject.SetActive(false);

            PlayerCount = players;
            _viewCount = players;
            for (int i = 0; i < players; i++)
            {
                GameObject kartObject = Instantiate(_soloKart.gameObject, _soloKart.transform.parent);
                kartObject.name = $"Party Kart P{i + 1}";
                kartObject.SetActive(true);
                SetLayer(kartObject.transform, 8 + i);
                KartController kart = kartObject.GetComponent<KartController>();
                kart.PartyDriving = true;
                kart.ShowPartyVisuals();
                Tint(kartObject, i);
                Camera camera = i == 0 ? _mainCamera : Instantiate(_mainCamera, _mainCamera.transform.parent);
                camera.name = $"Party Camera P{i + 1}";
                if (i > 0)
                {
                    CameraFramer cloneFramer = camera.GetComponent<CameraFramer>();
                    if (cloneFramer != null) cloneFramer.enabled = false;
                    AudioListener listener = camera.GetComponent<AudioListener>();
                    if (listener != null) listener.enabled = false;
                }
                camera.cullingMask = (camera.cullingMask & ~((1 << 8) | (1 << 9) | (1 << 10) | (1 << 11))) | (1 << (8 + i));
                camera.depth = i;
                _seats[i] = new Seat { Kart = kart, Camera = camera, Alive = true };
                _views[i] = _seats[i];
            }
            _soloKart.gameObject.SetActive(false);
            _rows.BeginParty(this);
            StartRound();
            return true;
        }

        public void StartRound()
        {
            if (PlayerCount == 0) return;
            Rng = new System.Random(Environment.TickCount);
            GatesCleared = 0;
            WinnerSlot = 0;
            IsOver = false;
            IsPaused = false;
            IsRunning = true;
            for (int i = 0; i < PlayerCount; i++)
            {
                Seat seat = _seats[i];
                if (seat == null) continue;
                seat.Alive = true;
                seat.Gates = 0;
                seat.Kart.gameObject.SetActive(true);
                seat.Kart.PartyDriving = true;
                seat.Kart.ResetToStartLane(Rng);
            }
            _rows.ResetRows();
            _track.Speed = _config.StartSpeed;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (_track == null) return;
            _track.Speed = IsRunning && !IsPaused ? _config.SpeedForScore(GatesCleared) : 0f;
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight) LayoutCameras();
        }

        public void Steer(int slot, int direction)
        {
            if (!IsRunning || IsPaused || slot < 1 || slot > PlayerCount) return;
            Seat seat = _seats[slot - 1];
            if (seat != null && seat.Alive) seat.Kart.Steer(direction);
        }

        public void TogglePause()
        {
            if (!IsRunning) return;
            IsPaused = !IsPaused;
            Changed?.Invoke();
        }

        public bool IsSeatAlive(int slot) => slot >= 1 && slot <= PlayerCount && _seats[slot - 1] != null && _seats[slot - 1].Alive;

        public void LeaveSeat(int slot)
        {
            if (slot < 1 || slot > PlayerCount) return;
            Seat leaving = _seats[slot - 1];
            if (leaving != null && leaving.Alive) Eliminate(slot);
            if (leaving?.Kart != null) { leaving.Kart.gameObject.SetActive(false); Destroy(leaving.Kart.gameObject); }
            if (leaving?.Camera != null)
            {
                leaving.Camera.enabled = false;
                if (leaving.Camera != _mainCamera) Destroy(leaving.Camera.gameObject);
            }
            // Pocket Console compacts the remaining slot numbers after a phone leaves.
            for (int i = slot - 1; i < PlayerCount - 1; i++)
            {
                _seats[i] = _seats[i + 1];
                _views[i] = _views[i + 1];
            }
            _seats[PlayerCount - 1] = null;
            _views[PlayerCount - 1] = null;
            PlayerCount--;
            _viewCount = PlayerCount;
            LayoutCameras();
            if (IsRunning && AliveCount() <= 1) Finish();
            Changed?.Invoke();
        }

        public bool JudgeRow(GateRow row)
        {
            bool anyPass = false;
            EffectLane = 0;
            int firstLane = -1;
            for (int i = 0; i < PlayerCount; i++)
            {
                Seat seat = _seats[i];
                if (seat == null || !seat.Alive) continue;
                int lane = seat.Kart.CurrentLane;
                if (firstLane < 0) firstLane = lane;
                if (row.IsCorrectLane(lane))
                {
                    if (!anyPass) EffectLane = lane;
                    seat.Gates++;
                    anyPass = true;
                }
                else Eliminate(i + 1);
            }
            if (!anyPass && firstLane >= 0) EffectLane = firstLane;
            if (anyPass) GatesCleared++;
            if (AliveCount() <= (PlayerCount == 1 ? 0 : 1)) Finish();
            return anyPass;
        }

        private void Eliminate(int slot)
        {
            Seat seat = _seats[slot - 1];
            if (seat == null || !seat.Alive) return;
            seat.Alive = false;
            seat.Kart.PartyDriving = false;
            seat.Kart.PlayCrash();
            SeatEliminated?.Invoke(slot);
            Changed?.Invoke();
        }

        private int AliveCount()
        {
            int count = 0;
            for (int i = 0; i < PlayerCount; i++) if (_seats[i] != null && _seats[i].Alive) count++;
            return count;
        }

        private void Finish()
        {
            IsRunning = false;
            IsOver = true;
            WinnerSlot = 0;
            for (int i = 0; i < PlayerCount; i++) if (_seats[i] != null && _seats[i].Alive) WinnerSlot = i + 1;
            Changed?.Invoke();
        }

        public void OnPrompt(GateRow row) => _prompt = row;

        private void LayoutCameras()
        {
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            if (_viewCount == 0) return;
            Rect[] rects = _viewCount switch
            {
                1 => new[] { new Rect(0f, 0f, 1f, 1f) },
                2 => new[] { new Rect(0f, 0f, .5f, 1f), new Rect(.5f, 0f, .5f, 1f) },
                3 => new[] { new Rect(0f, 0f, 1f / 3f, 1f), new Rect(1f / 3f, 0f, 1f / 3f, 1f), new Rect(2f / 3f, 0f, 1f / 3f, 1f) },
                _ => new[] { new Rect(0f, .5f, .5f, .5f), new Rect(.5f, .5f, .5f, .5f), new Rect(0f, 0f, .5f, .5f), new Rect(.5f, 0f, .5f, .5f) }
            };
            float aspect = Mathf.Max(.25f, (float)Screen.width / Mathf.Max(1, Screen.height) * rects[0].width / rects[0].height);
            WorldWidth.Solve(_config, aspect);
            for (int i = 0; i < _viewCount; i++)
            {
                Camera camera = _views[i]?.Camera;
                if (camera == null) continue;
                camera.rect = rects[i];
                float distance = Mathf.Abs(_config.ReadPlaneZ - camera.transform.position.z);
                float needed = 2f * Mathf.Atan(_config.RequiredHalfWidth * WorldWidth.Scale / Mathf.Max(0.1f, distance * aspect)) * Mathf.Rad2Deg;
                // Keep the kart at the same lower-screen anchor as the solo camera.
                Vector3 toKart = -camera.transform.position;
                float kartDepth = Vector3.Dot(toKart, camera.transform.forward);
                float kartDrop = -Vector3.Dot(toKart, camera.transform.up);
                float anchorFov = kartDepth > .01f && kartDrop > .001f && _config.KartScreenAnchor > .01f
                    ? 2f * Mathf.Atan(kartDrop / (kartDepth * _config.KartScreenAnchor)) * Mathf.Rad2Deg
                    : _config.ReferenceVerticalFov;
                camera.fieldOfView = Mathf.Clamp(Mathf.Max(_config.ReferenceVerticalFov, needed, anchorFov), 1f, 120f);
            }
        }

        private static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root) SetLayer(child, layer);
        }

        private static void Tint(GameObject kart, int index)
        {
            Color[] tints = { new Color(1f, .75f, .75f), new Color(1f, .84f, .55f), new Color(1f, .96f, .58f), new Color(.65f, 1f, .7f) };
            foreach (SpriteRenderer renderer in kart.GetComponentsInChildren<SpriteRenderer>(true))
                renderer.color *= tints[index];
        }

        private void OnGUI()
        {
            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(14, Screen.height / 40), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            label.normal.textColor = Color.white;
            float pane = Screen.width / (float)(_viewCount == 3 ? 3 : _viewCount == 2 || _viewCount == 4 ? 2 : 1);
            for (int i = 0; i < _viewCount; i++)
            {
                float x = _viewCount == 4 ? (i % 2) * pane : i * pane;
                float y = _viewCount == 4 ? (i / 2) * Screen.height * .5f : 0f;
                float h = _viewCount == 4 ? Screen.height * .5f : Screen.height;
                Seat seat = _views[i];
                int currentSlot = 0;
                for (int s = 0; s < PlayerCount; s++) if (_seats[s] == seat) currentSlot = s + 1;
                string status = currentSlot == 0 ? "LEFT" : !seat.Alive ? "OUT" : IsOver && WinnerSlot == currentSlot ? "WINNER" : IsPaused ? "PAUSED" : "IN";
                GUI.Box(new Rect(x + 8, y + 8, pane - 16, 40), $"P{(currentSlot == 0 ? i + 1 : currentSlot)}  {status}  |  GATES {seat?.Gates ?? 0}");
                if (_prompt != null && IsRunning)
                {
                    string instruction = _prompt.AsksToAvoid ? "AVOID " : "TAKE ";
                    instruction += _prompt.SignColour != null ? _prompt.SignColour.DisplayWord : "?";
                    if (_prompt.Shuffles) instruction += "  ↔";
                    GUI.Label(new Rect(x + 8, y + 50, pane - 16, 42), instruction, label);
                }
                if (i > 0 && _viewCount <= 3) GUI.Box(new Rect(x, y, 2, h), GUIContent.none);
            }
            if (IsOver)
            {
                string result = WinnerSlot > 0 ? $"PLAYER {WinnerSlot} WINS" : PlayerCount == 1 ? $"{GatesCleared} GATES CLEARED" : "DRAW";
                GUI.Box(new Rect(Screen.width * .3f, Screen.height * .38f, Screen.width * .4f, 150), result);
                if (PlayerCount > 0 && GUI.Button(new Rect(Screen.width * .32f, Screen.height * .48f, Screen.width * .17f, 55), "PLAY AGAIN")) StartRound();
                if (GUI.Button(new Rect(Screen.width * .51f, Screen.height * .48f, Screen.width * .17f, 55), "MENU")) ReturnToMenu();
            }
        }

        public void ReturnToMenu()
        {
            Restore();
            Destroy(gameObject);
        }

        private void OnDestroy() => Restore();

        private void Restore()
        {
            if (_restored) return;
            _restored = true;
            IsRunning = false;
            if (_rows != null) _rows.EndParty();
            for (int i = 0; i < _viewCount; i++)
            {
                if (_views[i]?.Kart != null) Destroy(_views[i].Kart.gameObject);
                if (_views[i]?.Camera != null && _views[i].Camera != _mainCamera) Destroy(_views[i].Camera.gameObject);
            }
            if (_mainCamera != null) { _mainCamera.enabled = true; _mainCamera.rect = new Rect(0f, 0f, 1f, 1f); _mainCamera.cullingMask = -1; }
            if (_framer != null) _framer.enabled = true;
            if (_soloKart != null) _soloKart.gameObject.SetActive(true);
            if (_items != null) _items.enabled = true;
            if (_input != null) _input.enabled = true;
            if (_ui != null) _ui.gameObject.SetActive(true);
            if (_solo != null) _solo.enabled = true;
            if (Active == this) Active = null;
            Changed?.Invoke();
        }
    }
}
