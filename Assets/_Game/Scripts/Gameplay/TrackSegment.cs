using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// One recycled tile of road: the tarmac quad, the two kerb stripes and the lane
    /// dashes. It knows its index in the ring so the checker keeps alternating when
    /// the tile is lifted back to the far end.
    /// </summary>
    public sealed class TrackSegment : MonoBehaviour
    {
        [Header("Pieces")]
        [SerializeField] private SpriteRenderer tarmac;
        [SerializeField] private SpriteRenderer kerbLeft;
        [SerializeField] private SpriteRenderer kerbRight;

        [Tooltip("Dashes painted between the lanes. One fewer than the lane count.")]
        [SerializeField] private SpriteRenderer[] laneDashes = new SpriteRenderer[0];

        [Header("Candy-stripe dashes (optional)")]
        [Tooltip("White stripes tiled over each kerb, so the kerb reads as the mockup's short " +
                 "pink-and-white dashes rather than one colour per tile.")]
        [SerializeField] private SpriteRenderer kerbStripeLeft;
        [SerializeField] private SpriteRenderer kerbStripeRight;

        [Header("Grass (optional)")]
        [Tooltip("Tiled grass strips either side of the kerbs. They ride with the tile, so the ground " +
                 "visibly scrolls; the flat Ground sprite only fills the far distance.")]
        [SerializeField] private SpriteRenderer grassLeft;
        [SerializeField] private SpriteRenderer grassRight;
        [Tooltip("Width of each grass strip, in the track's local units.")]
        [SerializeField] private float grassWidth = 80f;

        [Tooltip("Half-white, half-clear tile, one dash per world unit. When set, lane lines are " +
                 "drawn as a run of short dashes along the whole tile.")]
        [SerializeField] private Sprite dashPattern;

        private int _index;

        /// <summary>Position in the ring. Even tiles take the dark shade, odd the light one.</summary>
        public int Index => _index;

        /// <summary>
        /// Sizes and positions the pieces from the config. Called once when the ring
        /// is built so that changing the road width in the asset reshapes the scene.
        /// </summary>
        public void Place(GameConfig config, int index)
        {
            _index = index;

            float length = config.SegmentLength;
            float halfWidth = config.RoadHalfWidth;

            if (tarmac != null)
            {
                tarmac.transform.localPosition = new Vector3(0f, 0f, length * 0.5f);
                tarmac.size = new Vector2(halfWidth * 2f, length);
            }

            // Kerbs sit just outside the tarmac and alternate white / zone colour,
            // which reads as the dashed pink-and-white edge in the mockup.
            // 10px on the mockup's 352px-wide road at that depth, i.e. 2.8% of the
            // road. At 0.45 on a 6-unit road the two kerbs ate the tarmac.
            const float kerbWidth = 0.18f;
            if (kerbLeft != null)
            {
                kerbLeft.transform.localPosition = new Vector3(-halfWidth - kerbWidth * 0.5f, 0.01f, length * 0.5f);
                kerbLeft.size = new Vector2(kerbWidth, length);
            }
            if (kerbRight != null)
            {
                kerbRight.transform.localPosition = new Vector3(halfWidth + kerbWidth * 0.5f, 0.01f, length * 0.5f);
                kerbRight.size = new Vector2(kerbWidth, length);
            }
            float grassX = halfWidth + kerbWidth + grassWidth * 0.5f;
            PlaceGrass(grassLeft, -grassX, length);
            PlaceGrass(grassRight, grassX, length);
            PlaceStripe(kerbStripeLeft, -halfWidth - kerbWidth * 0.5f, kerbWidth, length);
            PlaceStripe(kerbStripeRight, halfWidth + kerbWidth * 0.5f, kerbWidth, length);

            // Dashes go on the lines between lanes: lane count minus one of them.
            int wanted = Mathf.Max(0, config.LaneCount - 1);
            for (int i = 0; i < laneDashes.Length; i++)
            {
                SpriteRenderer dash = laneDashes[i];
                if (dash == null) continue;

                bool used = i < wanted;
                dash.gameObject.SetActive(used);
                if (!used) continue;

                float x = LaneMath.LaneToX(config, i) + config.LaneSpacing * 0.5f;
                dash.transform.localPosition = new Vector3(x, 0.02f, length * 0.5f);
                if (dashPattern != null)
                {
                    dash.sprite = dashPattern;
                    dash.drawMode = SpriteDrawMode.Tiled;
                    dash.size = new Vector2(0.09f, length);
                }
                else
                {
                    dash.size = new Vector2(0.09f, length * 0.45f);
                }
            }
        }

        private void PlaceGrass(SpriteRenderer grass, float x, float length)
        {
            if (grass == null) return;
            grass.transform.localPosition = new Vector3(x, -0.005f, length * 0.5f);
            grass.size = new Vector2(grassWidth, length);
        }

        private static void PlaceStripe(SpriteRenderer stripe, float x, float width, float length)
        {
            if (stripe == null) return;
            stripe.transform.localPosition = new Vector3(x, 0.015f, length * 0.5f);
            stripe.size = new Vector2(width, length);
        }

        public void SetGrass(Color colour)
        {
            if (grassLeft != null) grassLeft.color = colour;
            if (grassRight != null) grassRight.color = colour;
        }

        /// <summary>Moves the tile's index on by a whole ring when it is recycled.</summary>
        public void Advance(int ringSize) => _index += ringSize;

        /// <summary>Applies the current zone's paint to every piece.</summary>
        public void Repaint(ZoneDef zone)
        {
            if (zone == null) return;

            bool odd = (_index & 1) == 1;

            if (tarmac != null) tarmac.color = zone.RoadShade(odd);
            SetGrass(zone.Ground);

            // With stripes the kerb is the zone's accent under white dashes; without them it
            // flips between white and the accent every tile.
            bool striped = kerbStripeLeft != null || kerbStripeRight != null;
            Color kerbColour = striped || !odd ? zone.Kerb : Color.white;
            if (kerbLeft != null) kerbLeft.color = kerbColour;
            if (kerbRight != null) kerbRight.color = kerbColour;

            // One dash per tile, shorter than the tile, which gives the broken centre line.
            // Skipping every other tile made the gaps far too long once tiles grew to 8 units.
            for (int i = 0; i < laneDashes.Length; i++)
            {
                if (laneDashes[i] == null) continue;
                laneDashes[i].color = zone.LaneDash;
            }
        }
    }
}
