using System;
using System.Collections.Generic;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.InputLayer;
using CandyKart.Systems;
using CandyKart.UI;

namespace CandyKart.Gameplay
{
    /// <summary>One local road, one gate deal, and a separate camera and kart for each phone.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PartyRace : MonoBehaviour, IPartyRound
    {
        private sealed class Seat
        {
            public KartController Kart;
            public Camera Camera;
            public bool Alive;
            public int Gates;
            /// <summary>Away when the race began (see <see cref="SitOut"/>); moves with the seat on a leave.</summary>
            public bool SatOut;
        }

        public static PartyRace Active { get; private set; }
        public event Action Changed;
        public event Action<int> SeatEliminated;

        /// <summary>Seconds a round counts down before the karts may steer.</summary>
        public const float CountdownSeconds = 3f;

        public bool IsRunning { get; private set; }
        public bool IsCountingDown { get; private set; }
        public float CountdownLeft { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsOver { get; private set; }
        /// <summary>The winning seat, or 0 while racing or after a draw.</summary>
        public int WinnerSlot => _standings.Winner;
        public int GatesCleared { get; private set; }
        public int EffectLane { get; private set; }
        public int PlayerCount { get; private set; }
        public System.Random Rng { get; private set; }
        /// <summary>The gate row the players are reading now (null before the first).</summary>
        public GateRow Prompt => _prompt;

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
        private PartyStandings _standings = new PartyStandings(0);
        private int _viewCount;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private bool _restored;

        /// <summary>Starts a Party with one seat per look (1-4); each kart wears its seat's look.</summary>
        public static PartyRace Begin(KartLookData[] looks)
        {
            if (looks == null || looks.Length == 0) return null;
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Menu) return null;
            if (Active != null) return Active;
            GameObject host = new GameObject("Party Race");
            PartyRace party = host.AddComponent<PartyRace>();
            if (!party.Setup(game, looks, Mathf.Clamp(looks.Length, 1, 4)))
            {
                Destroy(host);
                return null;
            }
            Active = party;
            return party;
        }

        private bool Setup(GameManager game, KartLookData[] looks, int players)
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
                KartLook look = kartObject.GetComponentInChildren<KartLook>(true);
                if (look != null) look.ShowSeat(looks[i]);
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
            IsOver = false;
            IsPaused = false;
            IsRunning = false;
            IsCountingDown = true;
            CountdownLeft = CountdownSeconds;
            _standings = new PartyStandings(PlayerCount);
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
            _track.Speed = 0f;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (_track == null) return;
            if (IsCountingDown && !IsPaused)
            {
                CountdownLeft -= Time.unscaledDeltaTime;
                if (CountdownLeft <= 0f)
                {
                    CountdownLeft = 0f;
                    IsCountingDown = false;
                    IsRunning = true;
                    Changed?.Invoke();
                }
            }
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
            if (!IsRunning && !IsCountingDown) return;
            IsPaused = !IsPaused;
            Changed?.Invoke();
        }

        public bool IsSeatAlive(int slot) => slot >= 1 && slot <= PlayerCount && _seats[slot - 1] != null && _seats[slot - 1].Alive;

        /// <summary>Gates this seat has cleared this round (0 for an unknown seat).</summary>
        public int Gates(int slot) => slot >= 1 && slot <= PlayerCount && _seats[slot - 1] != null ? _seats[slot - 1].Gates : 0;

        public bool SatOut(int slot) => slot >= 1 && slot <= PlayerCount && _seats[slot - 1] != null && _seats[slot - 1].SatOut;

        /// <summary>
        /// A seat whose phone is away when the race begins: it keeps its number (the lobby's seats and
        /// the race's are the same), goes out at once as a one-seat row and earns nothing.
        /// </summary>
        public bool SitOut(int slot)
        {
            if (slot < 1 || slot > PlayerCount || _seats[slot - 1] == null) return false;
            _seats[slot - 1].SatOut = true;
            return Forfeit(slot);
        }

        /// <summary>This seat's place this round, 0 until decided (and for an unknown seat).</summary>
        public int PlaceOf(int slot) => _standings.PlaceOf(slot);

        /// <summary>The seat's camera viewport (0-1), or Rect.zero for an unknown seat.</summary>
        public Rect PaneRect(int slot)
        {
            if (slot < 1 || slot > PlayerCount) return Rect.zero;
            Camera camera = _seats[slot - 1]?.Camera;
            return camera != null ? camera.rect : Rect.zero;
        }

        public void LeaveSeat(int slot)
        {
            if (slot < 1 || slot > PlayerCount) return;
            Seat leaving = _seats[slot - 1];
            if (leaving != null && leaving.Alive && !IsOver)
            {
                // A leaver is a one-seat row: placed before the seats (and places) compact.
                KnockOut(leaving);
                _standings.RowJudged(new[] { slot }, AliveCount());
                SeatEliminated?.Invoke(slot);
            }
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
            _standings.Leave(slot);
            _viewCount = PlayerCount;
            LayoutCameras();
            if ((IsRunning || IsCountingDown) && AliveCount() <= 1) Finish();
            Changed?.Invoke();
        }

        /// <summary>
        /// The seat gives up (its phone pressed LEAVE): it is out now, as a one-seat row, and keeps
        /// its place in the round until its phone actually leaves. False when it was not racing.
        /// </summary>
        public bool Forfeit(int slot)
        {
            if ((!IsRunning && !IsCountingDown) || !IsSeatAlive(slot)) return false;
            KnockOut(_seats[slot - 1]);
            int aliveAfter = AliveCount();
            _standings.RowJudged(new[] { slot }, aliveAfter);
            bool over = aliveAfter <= (PlayerCount == 1 ? 0 : 1);
            if (over) _standings.Finish(AliveSlots());
            SeatEliminated?.Invoke(slot);
            if (over) Finish();
            else Changed?.Invoke();
            return true;
        }

        public bool JudgeRow(GateRow row)
        {
            bool anyPass = false;
            EffectLane = 0;
            int firstLane = -1;
            var failed = new List<int>();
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
                else failed.Add(i + 1);
            }
            if (!anyPass && firstLane >= 0) EffectLane = firstLane;
            if (anyPass) GatesCleared++;

            // Decide the places first, so a SeatEliminated handler reads its final place.
            for (int f = 0; f < failed.Count; f++) KnockOut(_seats[failed[f] - 1]);
            int aliveAfter = AliveCount();
            if (failed.Count > 0) _standings.RowJudged(failed, aliveAfter);
            bool over = aliveAfter <= (PlayerCount == 1 ? 0 : 1);
            if (over) _standings.Finish(AliveSlots());
            for (int f = 0; f < failed.Count; f++) SeatEliminated?.Invoke(failed[f]);
            if (over) Finish();
            // A passing seat's gate count went up: the phones show it live, so that is a change too.
            else if (failed.Count > 0 || anyPass) Changed?.Invoke();
            return anyPass;
        }

        private static void KnockOut(Seat seat)
        {
            seat.Alive = false;
            seat.Kart.PartyDriving = false;
            seat.Kart.PlayCrash();
        }

        private List<int> AliveSlots()
        {
            var alive = new List<int>();
            for (int i = 0; i < PlayerCount; i++) if (_seats[i] != null && _seats[i].Alive) alive.Add(i + 1);
            return alive;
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
            IsCountingDown = false;
            CountdownLeft = 0f;
            IsOver = true;
            _standings.Finish(AliveSlots());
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
            IsCountingDown = false;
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
