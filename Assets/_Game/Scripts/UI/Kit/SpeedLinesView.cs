using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Anime speed lines streaming out from the vanishing point toward the screen edges.
    /// Invisible at the start of a run, faint once the pace picks up, and strong during the
    /// SPEED UP! surge that opens every zone - so a step up in speed is seen, not just read.
    ///
    /// The streaks are built once in Awake (one small tapered texture, a fixed set of Images)
    /// and only moved afterwards, so nothing is allocated per frame.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SpeedLinesView : MonoBehaviour
    {
        [SerializeField, Range(4, 64)] private int lineCount = 40;

        [Tooltip("Where the lines radiate from, in viewport units (0..1). Roughly the end of the road.")]
        [SerializeField] private Vector2 vanishingPoint = new Vector2(0.5f, 0.56f);

        [Tooltip("Lines live between these fractions of the distance from the vanishing point to the " +
                 "visible screen edge, measured along each line's own direction - so a narrow phone and " +
                 "a wide window both get lines streaming to every edge.")]
        [SerializeField] private Vector2 radiusRange = new Vector2(0.42f, 1.35f);

        [Tooltip("Streak length and thickness in canvas units.")]
        [SerializeField] private Vector2 lengthRange = new Vector2(160f, 380f);
        [SerializeField] private Vector2 thicknessRange = new Vector2(5f, 11f);

        [Tooltip("Outward travel per second, as a fraction of the distance to the screen edge.")]
        [SerializeField] private float travelSpeed = 2.2f;

        [SerializeField] private Color colour = new Color(1f, 1f, 1f, 1f);

        [Tooltip("Speed fraction (0 = start, 1 = top) at which faint lines begin.")]
        [SerializeField, Range(0f, 1f)] private float paceThreshold = 0.35f;

        [Tooltip("Strength of the lines from pace alone at top speed. The zone surge drives them to 1.")]
        [SerializeField, Range(0f, 1f)] private float paceStrength = 0.55f;

        private RectTransform _rect;
        private Image[] _lines;
        private float[] _angle, _radius, _length, _speed;
        private float _strength;
        private System.Random _rng;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _rng = new System.Random(1234);
            Sprite streak = MakeStreakSprite();

            _lines = new Image[lineCount];
            _angle = new float[lineCount];
            _radius = new float[lineCount];
            _length = new float[lineCount];
            _speed = new float[lineCount];
            for (int i = 0; i < lineCount; i++)
            {
                var go = new GameObject("Line", typeof(RectTransform), typeof(Image)) { layer = gameObject.layer };
                var rt = (RectTransform)go.transform;
                rt.SetParent(_rect, false);
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0f, 0.5f);
                Image img = go.GetComponent<Image>();
                img.sprite = streak;
                img.raycastTarget = false;
                img.color = Color.clear;
                _lines[i] = img;
                Respawn(i, Range(radiusRange.x, radiusRange.y));
            }
        }

        private void Respawn(int i, float radius)
        {
            _angle[i] = Range(0f, Mathf.PI * 2f);
            _radius[i] = radius;
            _length[i] = Range(lengthRange.x, lengthRange.y);
            _speed[i] = travelSpeed * Range(0.7f, 1.3f);
            ((RectTransform)_lines[i].transform).sizeDelta = new Vector2(_length[i], Range(thicknessRange.x, thicknessRange.y));
        }

        private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private void Update()
        {
            GameManager game = GameManager.Instance;
            float target = 0f;
            if (game != null && game.State == GameState.Playing)
            {
                float pace = Mathf.InverseLerp(paceThreshold, 1f, game.SpeedFraction) * paceStrength;
                target = Mathf.Max(pace, game.Surge);
            }
            _strength = Mathf.MoveTowards(_strength, target, Time.unscaledDeltaTime * 3f);

            if (_strength <= 0.001f)
            {
                for (int i = 0; i < _lines.Length; i++) if (_lines[i].enabled) _lines[i].enabled = false;
                return;
            }

            // This rect overhangs the screen; the parent is what is actually visible.
            Rect r = _rect.rect;
            Rect visible = _rect.parent is RectTransform pr ? pr.rect : r;
            Vector2 margin = (r.size - visible.size) * 0.5f;
            Vector2 toRight = new Vector2(visible.width * (1f - vanishingPoint.x), visible.height * (1f - vanishingPoint.y));
            Vector2 toLeft = new Vector2(visible.width * vanishingPoint.x, visible.height * vanishingPoint.y);
            Vector2 origin = margin + toLeft;
            float dt = Time.deltaTime * (1f + _strength);

            for (int i = 0; i < _lines.Length; i++)
            {
                _radius[i] += _speed[i] * dt * 0.5f;
                if (_radius[i] > radiusRange.y) Respawn(i, radiusRange.x);

                Vector2 dir = new Vector2(Mathf.Cos(_angle[i]), Mathf.Sin(_angle[i]));
                float edgeX = Mathf.Abs(dir.x) < 1e-4f ? float.MaxValue : (dir.x > 0f ? toRight.x : toLeft.x) / Mathf.Abs(dir.x);
                float edgeY = Mathf.Abs(dir.y) < 1e-4f ? float.MaxValue : (dir.y > 0f ? toRight.y : toLeft.y) / Mathf.Abs(dir.y);
                float edge = Mathf.Min(edgeX, edgeY);
                RectTransform rt = (RectTransform)_lines[i].transform;
                rt.anchoredPosition = origin + dir * (_radius[i] * edge);
                rt.localRotation = Quaternion.Euler(0f, 0f, _angle[i] * Mathf.Rad2Deg);

                // Fade in from the inner radius so lines never pop into existence.
                float life = Mathf.InverseLerp(radiusRange.x, radiusRange.x + 0.15f, _radius[i]);
                Color c = colour;
                c.a *= _strength * life;
                _lines[i].color = c;
                if (!_lines[i].enabled) _lines[i].enabled = true;
            }
        }

        /// <summary>A soft streak: fades in along its length to a bright head, soft top and bottom.</summary>
        private static Sprite MakeStreakSprite()
        {
            const int w = 64, h = 8;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SpeedStreak" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float along = Mathf.SmoothStep(0f, 1f, u * 2.2f) * Mathf.SmoothStep(0f, 1f, (1f - u) * 8f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(255f * along * Mathf.SmoothStep(0f, 1f, v * 1.6f)));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), 100f);
        }
    }
}
