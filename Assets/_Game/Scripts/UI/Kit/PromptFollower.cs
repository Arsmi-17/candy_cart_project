using CandyKart.Gameplay;
using UnityEngine;

namespace CandyKart.UI.Kit
{
    /// <summary>
    /// Pins the HUD prompt plate to the gate row it is asking about: centred over the doors and
    /// sitting just above them, as in the Gameplay mockup and the playable's drawRow. The plate grows
    /// with the row as it approaches, so it always spans about as wide as the four doors.
    ///
    /// Lives on an empty parent of the plate, so the plate's own pop-in (which scales the plate)
    /// and its responsive size never fight this component's position and scale.
    /// </summary>
    [AddComponentMenu("Candy Kart/Kit/Prompt Follower")]
    public sealed class PromptFollower : MonoBehaviour
    {
        [Tooltip("The plate, used for its width in reference pixels.")]
        [SerializeField] private RectTransform plate;

        [Tooltip("Plate width as a fraction of the row of doors (mockup: 210 px over 225 px of doors).")]
        [SerializeField] private float spanFraction = 0.93f;

        [Tooltip("Smallest scale, so a row far down the road still has a readable word.")]
        [SerializeField] private float minScale = 0.5f;

        [Tooltip("Largest scale, so a row about to be driven through does not fill the screen.")]
        [SerializeField] private float maxScale = 1.15f;

        [Tooltip("Keep the plate's bottom edge this far (reference px) above the next row down the road, " +
                 "so the plate never cuts that row into slivers between itself and the near arches.")]
        [SerializeField] private float clearRowBehindPx = 6f;

        [Tooltip("How quickly the plate eases up when a new row appears behind (1/s).")]
        [SerializeField] private float liftSharpness = 10f;

        private float _lift;
        private GateRow _row;
        private RectTransform _rect;
        private Canvas _canvas;
        private Camera _camera;
        private GateRowSpawner _spawner;

        private void Awake()
        {
            _rect = transform as RectTransform;
            _canvas = GetComponentInParent<Canvas>();
        }

        private void LateUpdate()
        {
            if (_spawner == null) _spawner = FindFirstObjectByType<GateRowSpawner>();
            if (_camera == null) _camera = Camera.main;
            if (_spawner == null || _camera == null || _rect == null || plate == null) return;

            GateRow row = _spawner.CurrentPrompt;
            if (row == null) return;

            Vector3 anchor = _camera.WorldToScreenPoint(row.SignAnchorWorld);
            if (anchor.z <= 0f) return;

            int gates = Mathf.Max(2, row.ActiveGateCount);
            Vector3 left = _camera.WorldToScreenPoint(row.LaneWorldPosition(0));
            Vector3 right = _camera.WorldToScreenPoint(row.LaneWorldPosition(gates - 1));
            float canvasScale = _canvas != null ? _canvas.scaleFactor : 1f;

            // Lane centres span (n - 1) lanes; the doors span n.
            float doorsWidth = Mathf.Abs(right.x - left.x) * gates / (gates - 1) / Mathf.Max(0.0001f, canvasScale);
            float width = Mathf.Max(1f, plate.rect.width);
            float scale = Mathf.Clamp(doorsWidth * spanFraction / width, minScale, maxScale);

            // The plate's bottom edge sits on the anchor. Lift it clear of the row behind.
            float target = 0f;
            GateRow behind = _spawner.RowBehind(row);
            if (behind != null)
            {
                Vector3 top = _camera.WorldToScreenPoint(behind.TopCentreWorld);
                if (top.z > 0f) target = Mathf.Max(0f, top.y + clearRowBehindPx * canvasScale - anchor.y);
            }
            if (row != _row) { _row = row; _lift = target; }   // new prompt: the plate pops in anyway
            else _lift = Mathf.Lerp(_lift, target, 1f - Mathf.Exp(-liftSharpness * Time.unscaledDeltaTime));

            // Screen Space - Overlay: a rect's world position is in screen pixels.
            _rect.position = new Vector3(anchor.x, anchor.y + _lift, 0f);
            _rect.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
