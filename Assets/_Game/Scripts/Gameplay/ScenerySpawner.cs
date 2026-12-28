using System;
using System.Collections.Generic;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// Lollipop trees down both verges. Same trick as the road: a fixed ring of
    /// pooled props pushed down -Z and lifted back to the far end, re-tinted and
    /// re-jittered each time so the roadside never looks like a repeating strip.
    /// </summary>
    public sealed class ScenerySpawner : MonoBehaviour
    {
        public enum TintSource
        {
            /// <summary>The zone's lollipop colours (trees).</summary>
            Lollipop,
            /// <summary>A darker shade of the zone's ground (grass, bushes, leaves).</summary>
            GroundShade,
        }

        [Header("Data")]
        [SerializeField] private GameConfig config;

        [Header("Props")]
        [SerializeField] private GameObject lollipopPrefab;
        [SerializeField] private Transform holder;
        [SerializeField] private TrackScroller track;

        [Header("Placement")]
        [Tooltip("How many lollipops are alive at once, split between the two verges.")]
        [SerializeField, Range(4, 160)] private int count = 16;

        [Tooltip("Gap along Z between one lollipop and the next.")]
        [SerializeField] private float spacing = 7.5f;

        [Tooltip("How far outside the kerb the lollipops stand, as a random range.")]
        [SerializeField] private Vector2 sideOffsetRange = new Vector2(1.6f, 5.5f);

        [Tooltip("Random scale range, so the verge has big and small lollipops.")]
        [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.35f);

        [Header("Clusters")]
        [Tooltip("Props per group. 1 = every prop on its own (the trees). Above 1, props gather in " +
                 "little patches around a shared spot, which reads far more natural than an even sprinkle.")]
        [SerializeField, Range(1, 12)] private int clusterSize = 1;

        [Tooltip("How far a group's members stray from its centre: X across, Y along the road.")]
        [SerializeField] private Vector2 clusterRadius = new Vector2(1.6f, 1.4f);

        [Tooltip("Chance a member is the group's own kind (a patch of tufts, a bed of flowers); " +
                 "otherwise it is any kind.")]
        [SerializeField, Range(0f, 1f)] private float sameVariantChance = 0.7f;

        [Header("Colour")]
        [Tooltip("Where the tinted part of each prop takes its colour from.")]
        [SerializeField] private TintSource tintSource = TintSource.Lollipop;

        [Tooltip("GroundShade: multiplier on the zone's ground colour, plus or minus the jitter.")]
        [SerializeField, Range(0f, 1.5f)] private float groundShade = 0.8f;
        [SerializeField, Range(0f, 0.3f)] private float groundShadeJitter = 0.08f;

        [Tooltip("A prop is recycled once it is this far behind the kart.")]
        [SerializeField] private float recycleBehind = 14f;

        private readonly List<SceneryItem> _items = new List<SceneryItem>();
        private PrefabPool _pool;
        private System.Random _rng;
        private float _ringLength;
        private ZoneDef _zone;

        // Group state: centre across the road, side, centre along the road, generation, kind.
        private float[] _groupX, _groupZ;
        private int[] _groupSide, _groupGen, _groupVariant, _itemGen;

        private void Awake()
        {
            if (config == null || lollipopPrefab == null || holder == null || track == null)
            {
                Debug.LogError($"{nameof(ScenerySpawner)} is missing a reference.", this);
                enabled = false;
                return;
            }

            _rng = new System.Random(Environment.TickCount * 7);
            _ringLength = count * spacing;
            _pool = new PrefabPool(lollipopPrefab, holder, count);

            int groups = Mathf.CeilToInt(count / (float)clusterSize);
            _groupX = new float[groups];
            _groupZ = new float[groups];
            _groupSide = new int[groups];
            _groupGen = new int[groups];
            _groupVariant = new int[groups];
            _itemGen = new int[count];
            for (int g = 0; g < groups; g++)
            {
                _groupZ[g] = g * clusterSize * spacing - recycleBehind;
                _groupSide[g] = g % 2 == 0 ? -1 : 1;
            }

            for (int i = 0; i < count; i++)
            {
                SceneryItem item = _pool.Take<SceneryItem>();
                item.transform.SetParent(holder, false);
                _items.Add(item);
                if (i % clusterSize == 0) RerollGroup(i / clusterSize, item);
                Dress(item, i);
            }
        }

        private void Update()
        {
            float delta = track.DeltaThisFrame;
            if (delta <= 0f) return;

            for (int g = 0; g < _groupZ.Length; g++) _groupZ[g] -= delta;

            for (int i = 0; i < _items.Count; i++)
            {
                SceneryItem item = _items[i];
                Vector3 p = item.transform.localPosition;
                p.z -= delta;

                if (p.z < -recycleBehind)
                {
                    // The first member of a group to fall behind moves the whole group a ring ahead,
                    // to the other verge, with a new spot and kind; the rest follow as they arrive.
                    int g = i / clusterSize;
                    if (_itemGen[i] == _groupGen[g])
                    {
                        _groupGen[g]++;
                        _groupZ[g] += _ringLength;
                        _groupSide[g] = -_groupSide[g];
                        RerollGroup(g, item);
                    }
                    Dress(item, i);
                    continue;
                }

                item.transform.localPosition = p;
            }
        }

        private float Rand(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());

        private void RerollGroup(int g, SceneryItem sample)
        {
            _groupX[g] = _groupSide[g] * (config.RoadHalfWidth + Rand(sideOffsetRange.x, sideOffsetRange.y));
            _groupVariant[g] = sample.VariantCount > 0 ? _rng.Next(sample.VariantCount) : 0;
        }

        /// <summary>Places item <paramref name="i"/> in its group with a fresh size, kind and colour.</summary>
        private void Dress(SceneryItem item, int i)
        {
            int g = i / clusterSize;
            _itemGen[i] = _groupGen[g];
            int side = _groupSide[g];
            float x = _groupX[g], z = _groupZ[g];
            bool single = clusterSize <= 1;
            if (!single)
            {
                // A point in an ellipse round the centre, kept off the road.
                float a = Rand(0f, Mathf.PI * 2f), r = Mathf.Sqrt((float)_rng.NextDouble());
                x += Mathf.Cos(a) * r * clusterRadius.x;
                z += Mathf.Sin(a) * r * clusterRadius.y;
                float minAbs = config.RoadHalfWidth + sideOffsetRange.x;
                if (Mathf.Abs(x) < minAbs || Mathf.Sign(x) != side) x = side * (minAbs + Rand(0f, 0.4f));
            }
            item.transform.localPosition = new Vector3(x, 0f, z);

            float scale = Rand(scaleRange.x, scaleRange.y);
            item.transform.localScale = Vector3.one * scale;
            item.SetFlipped(single ? side > 0 : _rng.NextDouble() < 0.5);
            if (item.VariantCount > 0)
            {
                bool own = !single && _rng.NextDouble() < sameVariantChance;
                item.SetVariant(own ? _groupVariant[g] : _rng.Next(item.VariantCount));
            }

            if (_zone != null) item.Tint(TintFor(_zone));
        }

        private Color TintFor(ZoneDef zone)
        {
            if (tintSource == TintSource.Lollipop) return zone.RandomLollipop(_rng);
            float k = groundShade + groundShadeJitter * (2f * (float)_rng.NextDouble() - 1f);
            Color c = zone.Ground * k;
            c.a = 1f;
            return c;
        }

        /// <summary>Re-tints every live prop for a new zone.</summary>
        public void Repaint(ZoneDef zone)
        {
            _zone = zone;
            if (zone == null) return;

            _rng ??= new System.Random(1);
            for (int i = 0; i < _items.Count; i++) _items[i].Tint(TintFor(zone));
        }
    }
}
