using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;

namespace CandyKart.Gameplay
{
    /// <summary>
    /// One row of gates across the road, plus the sign that tells the player which of
    /// them to take. A row is dealt once, judged once, then recycled.
    /// </summary>
    public sealed class GateRow : MonoBehaviour
    {
        [SerializeField] private Gate[] gates = new Gate[0];
        [SerializeField] private GateSignView sign;

        [Tooltip("Point above the arches, centred, where the HUD's prompt plate is pinned while " +
                 "this row is the one being asked about.")]
        [SerializeField] private Transform signAnchor;

        [Tooltip("How long the row takes to collapse once the kart has gone through it.")]
        [SerializeField] private float dismissSeconds = 0.22f;

        private int _targetLane = -1;   // lane of the named door; follows it through a shuffle
        private GameConfig _config;
        private bool _avoid;
        private bool _shuffling;
        private int _swapWith = -1;
        private int _swapFrom = -1;
        private CandyColorDef _signColour;
        private CandyColorDef _inkColour;
        private float _resolvedAt = -1f;
        private float _windowStartZ = -1f;  // where this row became the one to read; -1 until then
        private float _settledAtZ = -1f;    // where the kart last settled in the right lane; -1 if it is not there
        private readonly System.Collections.Generic.List<SpriteRenderer> _gateRenderers =
            new System.Collections.Generic.List<SpriteRenderer>(32);

        private void Awake()
        {
            foreach (Gate g in gates)
                if (g != null) g.GetComponentsInChildren(true, _gateRenderers);
        }

        /// <summary>World point centred over the row at the top of its tallest door (emblem included).</summary>
        public Vector3 TopCentreWorld
        {
            get
            {
                float top = transform.position.y;
                for (int i = 0; i < _gateRenderers.Count; i++)
                {
                    SpriteRenderer r = _gateRenderers[i];
                    if (r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y);
                }
                Vector3 p = transform.position;
                return new Vector3(p.x, top, p.z);
            }
        }

        /// <summary>The colour named on the sign - the one the player must drive through.</summary>
        public CandyColorDef SignColour => _signColour;

        /// <summary>The colour the word is printed in. Often a lie.</summary>
        public CandyColorDef InkColour => _inkColour;

        /// <summary>True when the prompt shows the target door's icon rather than its colour word.</summary>
        public bool AsksWithIcon { get; private set; }

        /// <summary>True when the named door is the one to stay out of.</summary>
        public bool AsksToAvoid => _avoid;

        /// <summary>True when this row's doors swap places on the way in.</summary>
        public bool Shuffles { get; private set; }

        /// <summary>How the HUD should ask this row's question.</summary>
        public PromptStyle Style =>
            PromptStyle.Shown
            | (AsksWithIcon ? PromptStyle.Icon : 0)
            | (_avoid ? PromptStyle.Avoid : 0)
            | (Shuffles ? PromptStyle.Shuffle : 0);

        /// <summary>
        /// A lane that passes: the named door, or on an avoid row its neighbour. Used for effects
        /// and by the capture autopilot; judging goes through <see cref="IsCorrectLane"/>.
        /// </summary>
        public int TargetLane => !_avoid ? _targetLane : (_targetLane == 0 ? 1 : _targetLane - 1);

        /// <summary>True once the row has crossed the judging plane.</summary>
        public bool Resolved { get; private set; }

        public float DistanceZ => transform.localPosition.z;

        /// <summary>
        /// Lays the gates out across the lanes. Called once when the row prefab is
        /// pooled, so the row geometry follows the config.
        /// </summary>
        public void Place(GameConfig config)
        {
            _config = config;
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i] == null) continue;
                bool used = i < config.LaneCount;
                gates[i].gameObject.SetActive(used);
                if (used)
                {
                    gates[i].transform.localPosition = new Vector3(LaneMath.LaneToX(config, i), 0f, 0f);
                }
            }
        }

        /// <summary>
        /// Deals a row: four distinct colours across the lanes, one of them chosen as
        /// the answer, and a sign that prints that colour's word - in its own ink or
        /// in a lying one.
        /// </summary>
        public void Deal(CandyColorPalette palette, System.Collections.Generic.IList<int> colourIndices, int targetLane, bool signLies, System.Random rng,
                         bool askWithIcon = false, bool avoid = false, bool shuffle = false)
        {
            SnapLayout();
            AsksWithIcon = askWithIcon;
            _avoid = avoid;
            Shuffles = shuffle && _config != null && _config.LaneCount > 1;
            _shuffling = Shuffles;
            _swapFrom = targetLane;
            _swapWith = -1;
            if (Shuffles)
            {
                // The named door always moves, or a player who locked on early would be fine.
                _swapWith = rng.Next(_config.LaneCount - 1);
                if (_swapWith >= targetLane) _swapWith++;
            }
            Resolved = false;
            _resolvedAt = -1f;
            _windowStartZ = -1f;
            _settledAtZ = -1f;
            transform.localScale = Vector3.one;
            _targetLane = targetLane;

            for (int i = 0; i < gates.Length && i < colourIndices.Count; i++)
            {
                if (gates[i] != null) gates[i].Paint(palette[colourIndices[i]]);
            }

            int signIndex = colourIndices[targetLane];
            _signColour = palette[signIndex];
            _inkColour = signLies ? palette[palette.PickOtherThan(signIndex, rng)] : _signColour;

            if (sign != null) sign.Show(_signColour, _inkColour);
        }

        /// <summary>World point the prompt plate sits on: centred, just above the gates.</summary>
        // --- Sweet Timing -----------------------------------------------------

        /// <summary>
        /// Starts this row's decision window. Called once, when it becomes the row to read. A
        /// shuffling row's window opens only when its doors stop, since nobody can settle in
        /// the right lane before they know where it ends up.
        /// </summary>
        public void OpenWindow()
        {
            if (_windowStartZ >= 0f) return;
            _windowStartZ = Shuffles && _config != null ? Mathf.Min(DistanceZ, _config.ShuffleEndZ) : DistanceZ;
        }

        /// <summary>
        /// Follows the kart through the window: remembers where it settled in a lane that
        /// passes, and forgets it again if the kart leaves. Wobbling off the right lane
        /// therefore costs the grade it had earned. Never mutates the row's answer.
        /// </summary>
        public void TrackSettle(int lane)
        {
            if (Resolved || _windowStartZ < 0f || _shuffling) return;
            bool passes = _avoid ? lane != _targetLane : lane == _targetLane;
            if (!passes) _settledAtZ = -1f;
            else if (_settledAtZ < 0f) _settledAtZ = Mathf.Min(DistanceZ, _windowStartZ);
        }

        /// <summary>
        /// Fraction of the window still to go when the kart settled for good: 1 means it was
        /// in the right lane the moment the row could be read, 0 means it arrived at the judge line.
        /// </summary>
        public float WindowLeftAtSettle(float judgeZ)
        {
            if (_settledAtZ < 0f || _windowStartZ < 0f) return 0f;
            float span = _windowStartZ - judgeZ;
            if (span <= 0.001f) return 1f;
            return Mathf.Clamp01((_settledAtZ - judgeZ) / span);
        }

        /// <summary>
        /// Truth Specs: if this sign lies about its ink, it stops. Icon rows have no ink to fix,
        /// and a row already judged is left alone.
        /// </summary>
        public void RevealTruth()
        {
            if (Resolved || AsksWithIcon || _inkColour == _signColour) return;
            _inkColour = _signColour;
            if (sign != null) sign.Show(_signColour, _inkColour);
        }

        public Vector3 SignAnchorWorld => signAnchor != null ? signAnchor.position : transform.position;

        /// <summary>Gates in use on this row.</summary>
        public int ActiveGateCount
        {
            get
            {
                int n = 0;
                foreach (Gate g in gates) if (g != null && g.gameObject.activeSelf) n++;
                return n;
            }
        }

        public bool IsCorrectLane(int lane)
        {
            FinishShuffle();
            return _avoid ? lane != _targetLane : lane == _targetLane;
        }

        public CandyColorDef ColourInLane(int lane)
        {
            if (lane < 0 || lane >= gates.Length || gates[lane] == null) return null;
            return gates[lane].Colour;
        }

        /// <summary>Marks the row judged and takes its sign down.</summary>
        public void MarkResolved()
        {
            Resolved = true;
            _resolvedAt = Time.time;
            if (sign != null) sign.Hide();
        }

        /// <summary>
        /// Collapses the row once the kart is through it. The camera sits well behind
        /// the kart, so a passed gate would otherwise keep growing until it swallowed
        /// the screen; shrinking it out reads as the gate being taken.
        /// </summary>
        private void LateUpdate()
        {
            TickShuffle();
            if (_resolvedAt < 0f || dismissSeconds <= 0f) return;
            float k = 1f - Mathf.Clamp01((Time.time - _resolvedAt) / dismissSeconds);
            transform.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>
        /// Slides the named door and its partner past each other with a little hop. Driven by
        /// distance down the road, not by time, so at any speed the swap is over by
        /// <see cref="GameConfig.ShuffleEndZ"/> and the rest of the approach is reaction time.
        /// </summary>
        private void TickShuffle()
        {
            if (!_shuffling || _config == null) return;
            float t = Mathf.InverseLerp(_config.ShuffleStartZ, _config.ShuffleEndZ, DistanceZ);
            if (t >= 1f) { FinishShuffle(); return; }

            float e = t * t * (3f - 2f * t);
            float xa = LaneMath.LaneToX(_config, _swapFrom);
            float xb = LaneMath.LaneToX(_config, _swapWith);
            float hop = Mathf.Sin(e * Mathf.PI) * _config.ShuffleHop;
            Move(gates[_swapFrom], Mathf.Lerp(xa, xb, e), hop);
            Move(gates[_swapWith], Mathf.Lerp(xb, xa, e), hop * 0.6f);
        }

        /// <summary>Completes a pending swap at once: lanes, answer and positions all agree after this.</summary>
        private void FinishShuffle()
        {
            if (!_shuffling) return;
            _shuffling = false;
            Gate a = gates[_swapFrom];
            gates[_swapFrom] = gates[_swapWith];
            gates[_swapWith] = a;
            if (_targetLane == _swapFrom) _targetLane = _swapWith;
            SnapLayout();
        }

        /// <summary>Puts every gate back on its lane's spot.</summary>
        private void SnapLayout()
        {
            _shuffling = false;
            if (_config == null) return;
            for (int i = 0; i < gates.Length && i < _config.LaneCount; i++)
                Move(gates[i], LaneMath.LaneToX(_config, i), 0f);
        }

        private static void Move(Gate g, float x, float y)
        {
            if (g != null) g.transform.localPosition = new Vector3(x, y, 0f);
        }

        /// <summary>True once the dismissal has played out and the row can be pooled.</summary>
        public bool Dismissed => _resolvedAt >= 0f && Time.time - _resolvedAt >= dismissSeconds;

        /// <summary>World position of the gate in <paramref name="lane"/>, for spawning effects.</summary>
        public Vector3 LaneWorldPosition(int lane)
        {
            if (lane < 0 || lane >= gates.Length || gates[lane] == null) return transform.position;
            return gates[lane].transform.position;
        }
    }
}
