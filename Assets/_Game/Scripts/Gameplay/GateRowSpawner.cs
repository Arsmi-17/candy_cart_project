using System;
using System.Collections.Generic;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Deals gate rows down the road and hands each one to the referee when it
    /// arrives. Rows come from a pool, so a thirty-minute run allocates nothing.
    ///
    /// The GameManager plugs two delegates in: <see cref="Judge"/> decides whether the
    /// player took the right gate, and <see cref="PromptBecameCurrent"/> tells the HUD
    /// which sign to echo at the top of the screen.
    /// </summary>
    public sealed class GateRowSpawner : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private GameConfig config;
        [SerializeField] private CandyColorPalette palette;

        [Header("Rows")]
        [SerializeField] private GameObject rowPrefab;
        [SerializeField] private Transform rowHolder;

        [Header("Effects")]
        [Tooltip("Sprinkle burst played at the gate the player went through.")]
        [SerializeField] private SpriteBurst burstOnPass;
        [SerializeField] private SpriteBurst burstOnCrash;

        [SerializeField] private TrackScroller track;

        /// <summary>Returns true when the player was in the right lane. Set by the GameManager.</summary>
        public Func<GateRow, bool> Judge;

        /// <summary>Raised when a different row becomes the one to read.</summary>
        public Action<GateRow> PromptBecameCurrent;

        /// <summary>
        /// A row was dealt. (row, Z of the row in front of it, or -infinity if it is the first.)
        /// The road items fill the gap between the two from this.
        /// </summary>
        public event Action<GateRow, float> RowDealt;

        /// <summary>The road was cleared (run start, revive, quit).</summary>
        public event Action RowsReset;

        private readonly List<GateRow> _live = new List<GateRow>(8);
        private readonly List<int> _colourBuffer = new List<int>(8);
        private PrefabPool _pool;
        private GateRow _currentPrompt;
        private readonly DealCounter _deal = new DealCounter();
        private int _dealtThisRun;
        private int _dealHash;
        private PartyRace _party;
        private Func<GateRow, bool> _soloJudge;
        private Action<GateRow> _soloPrompt;

        public void BeginParty(PartyRace party)
        {
            _soloJudge = Judge;
            _soloPrompt = PromptBecameCurrent;
            _party = party;
            Judge = party.JudgeRow;
            PromptBecameCurrent = party.OnPrompt;
            ResetRows();
        }

        public void EndParty()
        {
            ResetRows();
            _party = null;
            Judge = _soloJudge;
            PromptBecameCurrent = _soloPrompt;
        }

        /// <summary>The score the most recently dealt row rolled its twists at (see <see cref="DealCounter"/>).</summary>
        public int DealScore { get; private set; }

        /// <summary>Logs the deal hash (development builds always; the capture harness turns it on too).</summary>
        public static bool LogDealHash;

        /// <summary>Rows hashed into the dev log line that proves two machines dealt the same road.</summary>
        private const int HashedRows = 40;

        /// <summary>
        /// The row the player is being asked to read right now, or null between rows.
        /// Public only so the screenshot harness can play well enough to reach the later
        /// screens; gameplay is judged through <see cref="Judge"/>, not through this.
        /// </summary>
        public GateRow CurrentPrompt => _currentPrompt;

        private void Awake()
        {
            if (config == null || palette == null || rowPrefab == null || rowHolder == null || track == null)
            {
                Debug.LogError($"{nameof(GateRowSpawner)} is missing a reference.", this);
                enabled = false;
                return;
            }

            _pool = new PrefabPool(rowPrefab, rowHolder, config.RowPoolSize);

            // Lay every pooled row out once, so lane geometry never costs anything later.
            foreach (GameObject instance in _pool.All)
            {
                if (instance.TryGetComponent(out GateRow row)) row.Place(config);
            }
        }

        private void OnEnable() => GameEvents.RunEnded += OnRunEnded;

        private void OnDisable() => GameEvents.RunEnded -= OnRunEnded;

        private void OnRunEnded(RunResult result)
        {
            if (Debug.isDebugBuild || LogDealHash)
                Debug.Log($"[deal] run end: seed={GameManager.Instance?.RunSeed} rows={_dealtThisRun} gates={result.Gates} hash={_dealHash:X8}");
        }

        private void Update()
        {
            if (_party != null)
            {
                MoveRows(track.DeltaThisFrame);
                if (_party.IsRunning && !_party.IsPaused)
                {
                    DealIfNeeded(null);
                    JudgeArrivals(null);
                }
                Recycle();
                UpdatePrompt(_party.IsRunning);
                return;
            }
            GameManager game = GameManager.Instance;
            if (game == null) return;

            bool running = game.State == GameState.Playing;

            // Rows keep drifting during the crash so the world does not freeze dead,
            // but nothing new is dealt and nothing else is judged.
            MoveRows(track.DeltaThisFrame);

            if (running)
            {
                DealIfNeeded(game);
                if (_currentPrompt != null) _currentPrompt.TrackSettle(game.CurrentLane);
                JudgeArrivals(game);
            }

            Recycle();
            UpdatePrompt(running);
            if (running && _currentPrompt != null) _currentPrompt.TrackSettle(game.CurrentLane);
        }

        private void MoveRows(float delta)
        {
            if (delta <= 0f) return;
            for (int i = 0; i < _live.Count; i++)
            {
                Transform t = _live[i].transform;
                Vector3 p = t.localPosition;
                p.z -= delta;
                t.localPosition = p;
            }
        }

        private void DealIfNeeded(GameManager game)
        {
            // Keep dealing until the furthest row is a full row-spacing short of the
            // spawn line. On the first frame of a run this fills the whole road.
            int guard = 0;
            while (FurthestZ() < config.SpawnDistance - config.RowSpacing && guard++ < config.RowPoolSize)
            {
                DealOne(game, Mathf.Max(FurthestZ() + config.RowSpacing, config.JudgeDistance + config.RowSpacing));
            }
            if (guard > 0) _deal.FillDone();
        }

        private float FurthestZ()
        {
            float furthest = float.NegativeInfinity;
            for (int i = 0; i < _live.Count; i++) furthest = Mathf.Max(furthest, _live[i].DistanceZ);
            return furthest;   // empty road: -infinity, so the first row is always dealt
        }

        private void DealOne(GameManager game, float atZ)
        {
            float previousZ = FurthestZ();
            GateRow row = _pool.Take<GateRow>();
            row.transform.SetParent(rowHolder, false);
            row.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(atZ, config.SpawnDistance));

            // Everything that decides what the player faces draws from the run's one seeded
            // stream, so the same seed deals the same road (the Daily Challenge relies on it).
            System.Random rng = _party != null ? _party.Rng : game.Rng;
            palette.PickDistinct(config.LaneCount, rng, _colourBuffer);
            if (_colourBuffer.Count < config.LaneCount)
            {
                Debug.LogError($"{nameof(GateRowSpawner)}: palette has fewer than {config.LaneCount} colours.", this);
                _pool.Return(row);
                enabled = false;
                return;
            }

            int targetLane = rng.Next(config.LaneCount);
            // Each twist arrives in its own zone (GameConfig), and late in a run they stack.
            DealScore = _deal.Next();
            bool icon = _party != null ? config.ShouldShowIcon(DealScore, rng, null) : game.ShouldShowIcon(DealScore);
            bool avoid = _party != null ? config.ShouldAvoid(DealScore, rng, null) : game.ShouldAvoid(DealScore);
            bool shuffle = _party != null ? config.ShouldShuffle(DealScore, rng, null) : game.ShouldShuffle(DealScore);
            bool lie = _party != null ? config.ShouldMismatch(DealScore, rng, false, null) : game.ShouldSignLie(DealScore);
            row.Deal(palette, _colourBuffer, targetLane, !icon && lie, rng, icon, avoid, shuffle);
            if (_party == null) HashDeal(game, targetLane, icon, avoid, shuffle);
            _live.Add(row);
            RowDealt?.Invoke(row, previousZ);
        }

        private void JudgeArrivals(GameManager game)
        {
            for (int i = 0; i < _live.Count; i++)
            {
                GateRow row = _live[i];
                if (row.Resolved || row.DistanceZ > config.JudgeDistance) continue;

                bool passed = Judge == null || Judge(row);
                int lane = _party != null ? _party.EffectLane : LaneOfKart(game);
                Vector3 where = row.LaneWorldPosition(lane);

                row.MarkResolved();

                SpriteBurst burst = passed ? burstOnPass : burstOnCrash;
                if (burst != null) burst.PlayAt(where, passed ? row.ColourInLane(lane) : null);

                // Only one row can be judged per frame; the rest wait their turn.
                break;
            }
        }

        private static int LaneOfKart(GameManager game) => game != null ? game.CurrentLane : 0;

        private void Recycle()
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                GateRow row = _live[i];
                // -10 put the retire line right on the camera (z = -10.5), so every
                // passed row swept through the lens at enormous size. Rows now go as
                // soon as they are behind the kart and their dismissal has played.
                if (row.DistanceZ > -2f && !row.Dismissed) continue;

                if (_currentPrompt == row) _currentPrompt = null;
                _live.RemoveAt(i);
                _pool.Return(row);
            }
        }

        private void UpdatePrompt(bool running)
        {
            GateRow next = null;
            if (running)
            {
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < _live.Count; i++)
                {
                    GateRow row = _live[i];
                    if (row.Resolved) continue;
                    if (row.DistanceZ < nearest) { nearest = row.DistanceZ; next = row; }
                }
            }

            if (next == _currentPrompt) return;
            _currentPrompt = next;
            if (next != null) next.OpenWindow();
            PromptBecameCurrent?.Invoke(next);
        }

        /// <summary>The next unjudged row further down the road than <paramref name="row"/>, or null.</summary>
        public GateRow RowBehind(GateRow row)
        {
            if (row == null) return null;
            GateRow behind = null;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < _live.Count; i++)
            {
                GateRow r = _live[i];
                if (r == row || r.Resolved || r.DistanceZ <= row.DistanceZ) continue;
                if (r.DistanceZ < nearest) { nearest = r.DistanceZ; behind = r; }
            }
            return behind;
        }

        /// <summary>Clears the road. Called when a run starts or is abandoned.</summary>
        public void ResetRows()
        {
            for (int i = 0; i < _live.Count; i++) _pool.Return(_live[i]);
            _live.Clear();
            _currentPrompt = null;
            int gates = _party != null ? _party.GatesCleared : GameManager.Instance != null ? GameManager.Instance.Gates : 0;
            _deal.Reset(gates);
            DealScore = gates;
            if (gates == 0) { _dealtThisRun = 0; _dealHash = 17; }
            PromptBecameCurrent?.Invoke(null);
            RowsReset?.Invoke();
        }

        /// <summary>
        /// Development builds and captures: folds the first rows of a run into one number and logs it, so two
        /// machines (or two window sizes) can prove they dealt the same seeded road.
        /// </summary>
        private void HashDeal(GameManager game, int targetLane, bool icon, bool avoid, bool shuffle)
        {
            if (!(Debug.isDebugBuild || LogDealHash)) return;
            unchecked
            {
                int h = _dealHash;
                for (int i = 0; i < _colourBuffer.Count; i++) h = h * 31 + _colourBuffer[i];
                h = h * 31 + targetLane;
                h = h * 31 + (icon ? 1 : 0) + (avoid ? 2 : 0) + (shuffle ? 4 : 0);
                h = h * 31 + DealScore;
                _dealHash = h;
            }
            if (++_dealtThisRun % 10 == 0 && _dealtThisRun <= HashedRows)
                Debug.Log($"[deal] seed={game.RunSeed} rows={_dealtThisRun} hash={_dealHash:X8}");
        }

        /// <summary>
        /// Truth Specs: every sign still on the road stops lying, the one being read included.
        /// </summary>
        public void RevealTruth()
        {
            for (int i = 0; i < _live.Count; i++) _live[i].RevealTruth();
        }
    }
}
