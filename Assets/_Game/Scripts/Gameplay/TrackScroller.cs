using System.Collections.Generic;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// The road itself, and the clock everything else moves by.
    ///
    /// The kart never moves forward: the world moves back past it. A fixed ring of
    /// pooled road tiles is pushed down -Z and any tile that falls behind the camera
    /// is lifted back to the far end and repainted. Nothing is created or destroyed
    /// once the scene is loaded.
    ///
    /// <see cref="DeltaThisFrame"/> is the amount the world moved, and the gate
    /// spawner and the scenery read it instead of each keeping their own speed.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class TrackScroller : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private GameConfig config;
        [SerializeField] private ZoneDresser dresser;

        [Header("Tiles")]
        [SerializeField] private GameObject segmentPrefab;
        [SerializeField] private Transform segmentHolder;

        [Tooltip("A tile is recycled once it is this far behind the kart.")]
        [SerializeField] private float recycleBehind = 16f;

        private readonly List<TrackSegment> _segments = new List<TrackSegment>();
        private PrefabPool _pool;
        private float _ringLength;

        /// <summary>Set once a frame by the GameManager. Units per second.</summary>
        public float Speed { get; set; }

        /// <summary>How far the world moved this frame. Read by anything that scrolls.</summary>
        public float DeltaThisFrame { get; private set; }

        /// <summary>Total distance covered since the scene loaded, for odometer-style effects.</summary>
        public float TotalDistance { get; private set; }

        private void Awake()
        {
            if (config == null || segmentPrefab == null || segmentHolder == null)
            {
                Debug.LogError($"{nameof(TrackScroller)} is missing a reference.", this);
                enabled = false;
                return;
            }

            _ringLength = config.SegmentCount * config.SegmentLength;
            _pool = new PrefabPool(segmentPrefab, segmentHolder, config.SegmentCount);
            BuildRing();
        }

        private void BuildRing()
        {
            _segments.Clear();
            for (int i = 0; i < config.SegmentCount; i++)
            {
                TrackSegment segment = _pool.Take<TrackSegment>();
                segment.transform.SetParent(segmentHolder, false);
                // Start one tile behind the kart so there is never a gap at Z = 0.
                segment.transform.localPosition = new Vector3(0f, 0f, i * config.SegmentLength - config.SegmentLength);
                segment.Place(config, i);
                segment.Repaint(dresser != null ? dresser.Current : null);
                _segments.Add(segment);
            }
        }

        private void Update()
        {
            DeltaThisFrame = Speed * Time.deltaTime;
            if (DeltaThisFrame <= 0f) return;

            TotalDistance += DeltaThisFrame;

            ZoneDef zone = dresser != null ? dresser.Current : null;
            for (int i = 0; i < _segments.Count; i++)
            {
                TrackSegment segment = _segments[i];
                Vector3 position = segment.transform.localPosition;
                position.z -= DeltaThisFrame;

                if (position.z < -recycleBehind)
                {
                    position.z += _ringLength;
                    segment.Advance(config.SegmentCount);
                    segment.Repaint(zone);
                }

                segment.transform.localPosition = position;
            }
        }

        /// <summary>Repaints every live tile. Called when the zone changes.</summary>
        public void RepaintAll(ZoneDef zone)
        {
            for (int i = 0; i < _segments.Count; i++) _segments[i].Repaint(zone);
        }

        /// <summary>Tints only the grass strips: called every frame of a zone cross-fade.</summary>
        public void SetGrass(Color colour)
        {
            for (int i = 0; i < _segments.Count; i++) _segments[i].SetGrass(colour);
        }
    }
}
