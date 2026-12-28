using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// A shower of sprinkles, played at the gate the kart just went through.
    ///
    /// The pieces are real child sprites authored in the prefab, not particles and
    /// not spawned at runtime: there is a fixed set, they are switched on when the
    /// burst fires and switched off as they fade. That keeps the look art-directable
    /// in the inspector and costs nothing per frame when nothing is bursting.
    /// </summary>
    public sealed class SpriteBurst : MonoBehaviour
    {
        [System.Serializable]
        private struct Piece
        {
            public SpriteRenderer renderer;
            [HideInInspector] public Vector3 velocity;
            [HideInInspector] public float spin;
            [HideInInspector] public float life;
        }

        [Header("Pieces")]
        [Tooltip("Sprinkle sprites authored as children. More pieces, fatter burst.")]
        [SerializeField] private Piece[] pieces = new Piece[0];

        [Header("Throw")]
        [SerializeField] private Vector2 speedRange = new Vector2(3.5f, 9f);

        [Tooltip("Upward kick added on top of the radial throw.")]
        [SerializeField] private float upwardBoost = 3.5f;

        [SerializeField] private float gravity = 16f;
        [SerializeField] private Vector2 lifeRange = new Vector2(0.45f, 0.85f);
        [SerializeField] private Vector2 spinRange = new Vector2(-540f, 540f);

        [Header("Colour")]
        [Tooltip("When on, the burst takes the candy colour of the gate that was cleared.")]
        [SerializeField] private bool tintToGateColour = true;

        [Tooltip("Used on a crash, or when no gate colour is supplied.")]
        [SerializeField] private Color fallbackColour = new Color(0.118f, 0.102f, 0.180f);

        [Tooltip("Every other piece takes this instead, which keeps the burst from reading as one blob.")]
        [SerializeField] private Color accentColour = Color.white;

        private bool _anyAlive;

        private void Awake() => StopAll();

        /// <summary>Throws every piece outward from <paramref name="worldPosition"/>.</summary>
        public void PlayAt(Vector3 worldPosition, CandyColorDef colour)
        {
            if (pieces.Length == 0) return;

            transform.position = worldPosition;
            Color main = tintToGateColour && colour != null ? colour.Paint : fallbackColour;

            for (int i = 0; i < pieces.Length; i++)
            {
                SpriteRenderer sr = pieces[i].renderer;
                if (sr == null) continue;

                float angle = (i / (float)pieces.Length) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                float speed = Random.Range(speedRange.x, speedRange.y);

                pieces[i].velocity = new Vector3(
                    Mathf.Cos(angle) * speed,
                    Mathf.Sin(angle) * speed + upwardBoost,
                    Random.Range(-1.5f, 1.5f));
                pieces[i].spin = Random.Range(spinRange.x, spinRange.y);
                pieces[i].life = Random.Range(lifeRange.x, lifeRange.y);

                sr.transform.localPosition = Vector3.zero;
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                sr.color = (i & 1) == 0 ? main : accentColour;
                sr.enabled = true;
            }

            _anyAlive = true;
        }

        private void Update()
        {
            if (!_anyAlive) return;

            bool stillAlive = false;
            float dt = Time.deltaTime;

            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].life <= 0f) continue;

                SpriteRenderer sr = pieces[i].renderer;
                if (sr == null) continue;

                pieces[i].life -= dt;
                if (pieces[i].life <= 0f)
                {
                    sr.enabled = false;
                    continue;
                }

                pieces[i].velocity += Vector3.down * (gravity * dt);

                Transform t = sr.transform;
                t.localPosition += pieces[i].velocity * dt;
                t.localRotation *= Quaternion.Euler(0f, 0f, pieces[i].spin * dt);

                Color c = sr.color;
                c.a = Mathf.Clamp01(pieces[i].life * 3f);
                sr.color = c;

                stillAlive = true;
            }

            _anyAlive = stillAlive;
        }

        /// <summary>Hides every piece. Called on Awake and when a run is reset.</summary>
        public void StopAll()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i].life = 0f;
                if (pieces[i].renderer != null) pieces[i].renderer.enabled = false;
            }
            _anyAlive = false;
        }
    }
}
