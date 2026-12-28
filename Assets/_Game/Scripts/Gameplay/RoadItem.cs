using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// One thing riding the road between gate rows: a gumdrop (a coin) or a power-up badge.
    /// The prefab is authored once (RoadItemBuilder) and pooled; this only dresses it, bobs it,
    /// and plays the little hop into the kart when it is collected.
    ///
    /// The spawner owns where it is along the road and decides when it is collected. This owns
    /// how it looks, including the sideways slide toward the kart under Coin Magnet.
    /// </summary>
    public sealed class RoadItem : MonoBehaviour
    {
        [Tooltip("Body: tinted for a gumdrop, white for a power-up badge.")]
        [SerializeField] private SpriteRenderer body;
        [Tooltip("Untinted layer over the body (gumdrop sugar and rim). Hidden for a badge.")]
        [SerializeField] private SpriteRenderer top;
        [Tooltip("Soft shadow on the road under the floating item.")]
        [SerializeField] private SpriteRenderer shadow;
        [Tooltip("The part that floats and bobs; the shadow stays on the road.")]
        [SerializeField] private Transform floater;

        [SerializeField] private float collectSeconds = 0.22f;
        [SerializeField] private float collectRise = 1.1f;

        private float _bobPhase;
        private float _floatHeight;
        private float _bobHeight;
        private float _bobRate;
        private float _scale = 1f;
        private float _collectedAt = -1f;
        private float _x;
        private float _targetX;

        public bool IsPowerUp { get; private set; }
        public PowerUpSet.PowerUpDef PowerUp { get; private set; }
        public int Lane { get; set; }

        /// <summary>Judged at the kart already: collected or missed. Never judged twice.</summary>
        public bool Resolved { get; private set; }

        /// <summary>The hop into the kart has finished; the spawner may recycle it.</summary>
        public bool IsCollected => _collectedAt >= 0f;

        public bool Finished => _collectedAt >= 0f && Time.time - _collectedAt >= collectSeconds;

        public float DistanceZ => transform.localPosition.z;

        public void DressAsGumdrop(Sprite tint, Sprite sugar, Color colour, PowerUpSet look)
        {
            IsPowerUp = false;
            PowerUp = null;
            Dress(tint, colour, sugar, look, look.GumdropScale);
        }

        public void DressAsPowerUp(PowerUpSet.PowerUpDef def, PowerUpSet look)
        {
            IsPowerUp = true;
            PowerUp = def;
            Dress(def.icon, Color.white, null, look, look.PowerUpScale);
        }

        private void Dress(Sprite bodySprite, Color colour, Sprite topSprite, PowerUpSet look, float scale)
        {
            Resolved = false;
            _collectedAt = -1f;
            _floatHeight = look.FloatHeight;
            _bobHeight = look.BobHeight;
            _bobRate = look.BobRate;
            _scale = scale;
            _bobPhase = Random.value * Mathf.PI * 2f;   // cosmetic only; never affects play

            if (body != null) { body.sprite = bodySprite; body.color = colour; }
            if (top != null)
            {
                top.sprite = topSprite;
                top.gameObject.SetActive(topSprite != null);
            }
            if (shadow != null)
            {
                shadow.gameObject.SetActive(true);
                shadow.transform.localScale = Vector3.one * (_scale * 0.9f);
            }
            transform.localScale = Vector3.one;
            if (floater != null) floater.localScale = Vector3.one * _scale;
        }

        /// <summary>Puts it on the road at a lane's X. The spawner sets Z.</summary>
        public void PlaceInLane(int lane, float x)
        {
            Lane = lane;
            _x = x;
            _targetX = x;
            Vector3 p = transform.localPosition;
            transform.localPosition = new Vector3(x, 0f, p.z);
        }

        /// <summary>Coin Magnet: slide over to this X (the kart's lane) as it comes in.</summary>
        public void PullTo(float x) => _targetX = x;

        public void MarkMissed() => Resolved = true;

        public void PlayCollect()
        {
            Resolved = true;
            _collectedAt = Time.time;
            if (shadow != null) shadow.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (Mathf.Abs(_targetX - _x) > 0.0001f)
            {
                _x = Mathf.Lerp(_x, _targetX, 1f - Mathf.Exp(-10f * Time.deltaTime));
                Vector3 p = transform.localPosition;
                transform.localPosition = new Vector3(_x, p.y, p.z);
            }

            if (floater == null) return;

            if (_collectedAt >= 0f)
            {
                // Hop up and shrink into the kart.
                float t = Mathf.Clamp01((Time.time - _collectedAt) / Mathf.Max(0.01f, collectSeconds));
                floater.localPosition = new Vector3(0f, _floatHeight + collectRise * Mathf.Sin(t * Mathf.PI * 0.5f), 0f);
                floater.localScale = Vector3.one * (_scale * (1f + 0.4f * t) * (1f - t));
                return;
            }

            float bob = Mathf.Sin(Time.time * _bobRate + _bobPhase) * _bobHeight;
            floater.localPosition = new Vector3(0f, _floatHeight + bob, 0f);
        }
    }
}
