using System.Collections.Generic;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Deals gumdrop trails and power-up pickups into the gaps between gate rows, scrolls them
    /// with the road, and collects whatever reaches the kart in its lane.
    ///
    /// It never decides a gap by itself: it rides on <see cref="GateRowSpawner.RowDealt"/>, so
    /// items exist only between two real rows, and every roll comes from the run's seeded
    /// stream in the same order the rows are dealt. Going after a pickup in a far lane is the
    /// risk: the next sign is already up while the item is still coming.
    /// </summary>
    public sealed class RoadItemSpawner : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private GameConfig config;
        [SerializeField] private PowerUpSet set;
        [SerializeField] private CandyColorPalette palette;

        [Header("Scene")]
        [SerializeField] private GateRowSpawner rows;
        [SerializeField] private TrackScroller track;
        [SerializeField] private GameObject itemPrefab;
        [Tooltip("Parent of live items: inside the Gates root, so it is widened with the road.")]
        [SerializeField] private Transform holder;
        [SerializeField, Min(4)] private int poolSize = 28;

        [Header("Gumdrop art")]
        [SerializeField] private Sprite gumdropTint;
        [SerializeField] private Sprite gumdropTop;

        [Tooltip("Items behind the kart past this Z are recycled.")]
        [SerializeField] private float recycleBehind = -2f;

        private readonly List<RoadItem> _live = new List<RoadItem>(32);
        private PrefabPool _pool;
        private int _gapsSincePowerUp;

        public PowerUpSet Set => set;

        private void Awake()
        {
            if (config == null || set == null || palette == null || rows == null || track == null ||
                itemPrefab == null || holder == null)
            {
                Debug.LogError($"{nameof(RoadItemSpawner)} is missing a reference.", this);
                enabled = false;
                return;
            }
            _pool = new PrefabPool(itemPrefab, holder, poolSize);
        }

        private void OnEnable()
        {
            if (rows == null) return;
            rows.RowDealt += OnRowDealt;
            rows.RowsReset += Clear;
        }

        private void OnDisable()
        {
            if (rows == null) return;
            rows.RowDealt -= OnRowDealt;
            rows.RowsReset -= Clear;
        }

        // --- dealing ---------------------------------------------------------------

        private void OnRowDealt(GateRow row, float previousZ)
        {
            GameManager game = GameManager.Instance;
            if (game == null || float.IsInfinity(previousZ) || previousZ >= row.DistanceZ) return;

            System.Random rng = game.Rng;
            float farZ = row.DistanceZ;

            int score = rows.DealScore;
            if (score >= set.GumdropFromGates && rng.NextDouble() < set.TrailChancePerGap)
                DealTrail(rng, previousZ, farZ);

            _gapsSincePowerUp++;
            if (score >= set.PowerUpFromGates && _gapsSincePowerUp > set.MinGapsBetweenPowerUps &&
                rng.NextDouble() < set.PowerUpChancePerGap)
            {
                PowerUpSet.PowerUpDef def = set.Pick(score, rng);
                int lane = rng.Next(config.LaneCount);
                if (def != null && def.icon != null)
                {
                    float z = Mathf.Lerp(previousZ, farZ, set.PowerUpGapPosition);
                    RoadItem item = Take(z, lane);
                    item.DressAsPowerUp(def, set);
                    _gapsSincePowerUp = 0;
                }
            }
        }

        private void DealTrail(System.Random rng, float nearZ, float farZ)
        {
            int lane = rng.Next(config.LaneCount);
            bool weave = rng.NextDouble() < set.TrailWeaveChance;
            int other = lane == 0 ? 1 : lane == config.LaneCount - 1 ? lane - 1 : lane + (rng.Next(2) == 0 ? -1 : 1);
            Color colour = palette[rng.Next(palette.Count)].Paint;

            int half = set.TrailLength / 2;
            for (int i = 0; i < set.TrailLength; i++)
            {
                float z = nearZ + set.TrailStartOffset + i * set.TrailSpacing;
                // Keep clear of the far row's doors: a gumdrop inside an arch reads as a glitch.
                if (z > farZ - 4f) break;
                RoadItem item = Take(z, weave && i >= half ? other : lane);
                item.DressAsGumdrop(gumdropTint, gumdropTop, colour, set);
            }
        }

        private RoadItem Take(float z, int lane)
        {
            RoadItem item = _pool.Take<RoadItem>();
            item.transform.SetParent(holder, false);
            item.transform.localPosition = new Vector3(0f, 0f, z);
            item.PlaceInLane(lane, LaneMath.LaneToX(config, lane));
            _live.Add(item);
            return item;
        }

        // --- per frame ---------------------------------------------------------------

        private void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            float delta = track.DeltaThisFrame;
            if (delta > 0f)
            {
                for (int i = 0; i < _live.Count; i++)
                {
                    Transform t = _live[i].transform;
                    Vector3 p = t.localPosition;
                    p.z -= delta;
                    t.localPosition = p;
                }
            }

            if (game.State == GameState.Playing)
            {
                bool magnet = game.PowerUps.IsActive(PowerUpKind.Magnet);
                int kartLane = game.CurrentLane;
                float kartX = LaneMath.LaneToX(config, kartLane);

                for (int i = 0; i < _live.Count; i++)
                {
                    RoadItem item = _live[i];
                    if (item.Resolved) continue;

                    if (magnet && !item.IsPowerUp && item.DistanceZ < set.MagnetReach)
                    {
                        // Once pulled, it belongs to the kart's lane - even if the magnet runs out now.
                        item.PullTo(kartX);
                        item.Lane = kartLane;
                    }
                    if (item.DistanceZ > config.JudgeDistance) continue;

                    bool caught = item.Lane == kartLane || (magnet && !item.IsPowerUp);
                    if (!caught) { item.MarkMissed(); continue; }

                    item.PlayCollect();
                    if (item.IsPowerUp) game.CollectPowerUp(item.PowerUp);
                    else game.CollectGumdrop();
                }
            }

            for (int i = _live.Count - 1; i >= 0; i--)
            {
                RoadItem item = _live[i];
                // Collected: gone when its hop into the kart ends. Anything else: once behind the kart.
                bool gone = item.IsCollected ? item.Finished : item.DistanceZ < recycleBehind;
                if (!gone) continue;
                _live.RemoveAt(i);
                _pool.Return(item);
            }
        }

        /// <summary>Clears the road. Rides on the row spawner's reset (run start, revive, quit).</summary>
        public void Clear()
        {
            for (int i = 0; i < _live.Count; i++) _pool.Return(_live[i]);
            _live.Clear();
            _gapsSincePowerUp = 0;
        }
    }
}
