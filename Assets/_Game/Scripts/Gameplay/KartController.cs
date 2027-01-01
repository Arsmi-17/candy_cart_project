using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// The kart. It never moves along Z - the world does that - so all this owns is
    /// which lane the player asked for, the slide toward it, the body roll that sells
    /// the slide, and the crash tumble.
    ///
    /// Steering is a lane index, not a velocity: a tap always lands exactly one lane
    /// over, which is what makes a reaction game feel fair.
    /// </summary>
    public sealed class KartController : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private GameConfig config;

        [Header("Pieces")]
        [Tooltip("Child that carries the tilt and the bob, so the root X stays clean.")]
        [SerializeField] private Transform body;

        [Tooltip("Flattened shadow under the kart; it slides but does not tilt.")]
        [SerializeField] private Transform shadow;

        [Tooltip("Exhaust puffs, shown only while the kart is actually driving.")]
        [SerializeField] private GameObject exhaustPuffs;

        [Tooltip("The body's rendered drive loop (rolling wheels, rider bob). Runs while driving.")]
        [SerializeField] private SpriteFrameAnimator bodyFrames;

        [Tooltip("Bubble round the kart while a Sprinkle Shield is held.")]
        [SerializeField] private GameObject shieldBubble;

        [Header("Feel")]
        [Tooltip("Height and rate of the idle bob while driving.")]
        [SerializeField] private float bobHeight = 0.06f;
        [SerializeField] private float bobRate = 13f;

        [Tooltip("How hard the kart leans out of a lane change.")]
        [SerializeField] private float tiltFromSlide = 2.4f;

        private int _lane;
        private float _x;
        private float _crashTime = -1f;
        private System.Random _rng;
        private Vector3 _bubbleScale = Vector3.one;

        /// <summary>The lane the player has steered to. Gates are judged against this.</summary>
        public int CurrentLane => _lane;

        /// <summary>True while the crash tumble is playing.</summary>
        public bool IsCrashing => _crashTime >= 0f;
        public bool PartyDriving { get; set; }

        /// <summary>The menu hides the solo kart's art; a Party copy needs its own visible body.</summary>
        public void ShowPartyVisuals()
        {
            if (body != null) body.gameObject.SetActive(true);
            if (shadow != null) shadow.gameObject.SetActive(true);
        }

        private void Awake()
        {
            if (config == null)
            {
                Debug.LogError($"{nameof(KartController)} needs a {nameof(GameConfig)}.", this);
                enabled = false;
                return;
            }

            _rng = new System.Random(System.Environment.TickCount * 17);
            if (shieldBubble != null)
            {
                _bubbleScale = shieldBubble.transform.localScale;
                shieldBubble.SetActive(false);
            }
            ResetToStartLane();
        }

        /// <summary>Drops the kart back into a starting lane and clears any crash.</summary>
        public void ResetToStartLane(System.Random rng = null)
        {
            _lane = LaneMath.StartLane(config, rng ?? (_rng ??= new System.Random(1)));
            _x = LaneX(_lane);
            _crashTime = -1f;

            Vector3 p = transform.localPosition;
            transform.localPosition = new Vector3(_x, p.y, p.z);

            if (body != null)
            {
                body.localRotation = Quaternion.identity;
                body.localPosition = Vector3.zero;
            }
        }

        /// <summary>Moves one lane left (-1) or right (+1), clamped to the road.</summary>
        public void Steer(int direction)
        {
            if (IsCrashing || direction == 0) return;

            int wanted = LaneMath.Clamp(config, _lane + (direction > 0 ? 1 : -1));
            if (wanted == _lane) return;

            _lane = wanted;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayLaneChange();
        }

        /// <summary>
        /// X of a lane in the frame the kart actually lives in. The kart sits beside the
        /// scaled world roots rather than inside one, so it applies the width itself.
        /// </summary>
        private float LaneX(int lane) => LaneMath.LaneToX(config, lane) * WorldWidth.Scale;

        /// <summary>Starts the crash tumble. The GameManager times the state change.</summary>
        /// <summary>
        /// Back on four wheels after a revive: the stun is cut short, the body is set
        /// straight, and the kart keeps the lane it crashed in.
        /// </summary>
        public void Recover()
        {
            _crashTime = -1f;
            _x = LaneX(_lane);
            Vector3 p = transform.localPosition;
            transform.localPosition = new Vector3(_x, p.y, p.z);
            if (body != null)
            {
                body.localRotation = Quaternion.identity;
                body.localPosition = Vector3.zero;
            }
        }

        public void PlayCrash()
        {
            _crashTime = 0f;
            if (exhaustPuffs != null) exhaustPuffs.SetActive(false);
            if (shieldBubble != null) shieldBubble.SetActive(false);
            if (bodyFrames != null) bodyFrames.Playing = false;
        }

        private void Update()
        {
            GameManager game = GameManager.Instance;
            GameState state = game != null ? game.State : GameState.Menu;

            float targetX = LaneX(_lane);
            float previousX = _x;
            _x = Mathf.Lerp(_x, targetX, 1f - Mathf.Exp(-config.LaneChangeSharpness * Time.deltaTime));

            Vector3 position = transform.localPosition;
            transform.localPosition = new Vector3(_x, position.y, position.z);
            if (shadow != null) shadow.localPosition = new Vector3(0f, shadow.localPosition.y, shadow.localPosition.z);

            if (IsCrashing) { TickCrash(); return; }

            bool driving = PartyDriving || state.IsRunActive() || state.IsMenuish();
            if (bodyFrames != null)
            {
                bodyFrames.Playing = driving;
                // Wheels and engine shake quicken with the road, so a faster run looks faster.
                if (game != null) bodyFrames.SpeedScale = Mathf.Clamp(game.CurrentSpeed / Mathf.Max(1f, config.StartSpeed), 0.5f, 1.8f);
            }
            if (body != null)
            {
                // Lean away from the direction of travel, like a kart on its outside wheels.
                // Measured in authored lanes, not world units, so the lean feels the
                // same on a wide window where the lanes themselves are further apart.
                float slide = (_x - previousX) / (Mathf.Max(Time.deltaTime, 0.0001f) * Mathf.Max(0.01f, WorldWidth.Scale));
                float tilt = Mathf.Clamp(-slide * tiltFromSlide, -config.MaxTiltDegrees, config.MaxTiltDegrees);
                body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(0f, 0f, tilt), 1f - Mathf.Exp(-12f * Time.deltaTime));

                float bob = driving ? Mathf.Sin(Time.time * bobRate) * bobHeight : 0f;
                body.localPosition = new Vector3(0f, bob, 0f);
            }

            if (shieldBubble != null)
            {
                bool shielded = !PartyDriving && game != null && game.PowerUps.HasShield && state.IsDuringRun();
                if (shieldBubble.activeSelf != shielded) shieldBubble.SetActive(shielded);
                if (shielded)
                {
                    float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.035f;
                    shieldBubble.transform.localScale = _bubbleScale * pulse;
                }
            }

            if (exhaustPuffs != null)
            {
                bool shouldPuff = PartyDriving || state == GameState.Playing;
                if (exhaustPuffs.activeSelf != shouldPuff) exhaustPuffs.SetActive(shouldPuff);
            }
        }

        /// <summary>
        /// The crash plays in two beats, because one continuous tumble reads as a glitch
        /// rather than as a hit. First the impact - a hop and a full spin - then the daze,
        /// where the kart comes down slumped on its side and rocks to a stop while the
        /// stun stars circle over it. The game over card waits for both.
        /// </summary>
        private void TickCrash()
        {
            _crashTime += Time.deltaTime;
            float t = Mathf.Clamp01(_crashTime / Mathf.Max(0.01f, config.CrashDuration));

            if (body == null) return;

            float impact = Mathf.Clamp(config.CrashImpactFraction, 0.1f, 0.8f);

            if (t < impact)
            {
                float k = t / impact;
                body.localPosition = new Vector3(0f, Mathf.Sin(k * Mathf.PI) * 1.1f, 0f);
                // 420 degrees leaves the kart a sixth of a turn over as it lands.
                body.localRotation = Quaternion.Euler(0f, 0f, k * 420f);
                return;
            }

            float settle = 1f - Mathf.Pow(1f - (t - impact) / (1f - impact), 3f);
            float rock = Mathf.Sin(settle * 26f) * 7f * (1f - settle);
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(60f, -16f, settle) + rock);
        }
    }
}
