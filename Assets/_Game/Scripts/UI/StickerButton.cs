using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// The Sticker Pop button. It extends UGUI's Button rather than reimplementing it,
    /// so keyboard navigation, the submit key and screen readers all still work, and
    /// only the look of the state change is replaced.
    ///
    /// A sticker at rest floats above a hard offset shadow. Hovering lifts it and the
    /// shadow stretches; pressing sinks it and the shadow collapses to nothing. The
    /// shadow is a sibling image, which is how the mockup's `box-shadow` reads.
    /// </summary>
    [AddComponentMenu("Candy Kart/Sticker Button")]
    public sealed class StickerButton : Button
    {
        [Header("Sticker pieces")]
        [Tooltip("Everything that moves when the button is pressed: face, label, icon.")]
        [SerializeField] private RectTransform content;

        [Tooltip("The hard drop shadow behind the face.")]
        [SerializeField] private RectTransform shadow;

        [Tooltip("4px ink ring shown in the selected state. Keyboard and gamepad focus reuse it: " +
                 "the kit has no separate focus look.")]
        [SerializeField] private GameObject selectedRing;

        [Header("Disabled look (components.json buttonStates.disabled)")]
        [SerializeField] private Graphic border;
        [SerializeField] private Graphic face;
        [SerializeField] private Graphic[] labels = new Graphic[0];
        [SerializeField] private Color disabledFill = new Color32(0xD9, 0xD3, 0xC3, 0xFF);
        [SerializeField] private Color disabledText = new Color32(0x7A, 0x74, 0x68, 0xFF);
        [SerializeField] private Color disabledBorder = new Color32(0xF3, 0xEE, 0xE0, 0xFF);

        [Header("Offsets, in reference pixels")]
        [SerializeField] private Vector2 restShadow = new Vector2(3f, -5f);
        [SerializeField] private Vector2 hoverShadow = new Vector2(3f, -11f);
        [SerializeField] private Vector2 pressedShadow = new Vector2(0f, -1f);

        [SerializeField] private float hoverLift = 4f;
        [SerializeField] private float pressSink = 4f;
        [SerializeField] private float pressedScale = 0.97f;

        [Tooltip("A few degrees of lean on hover, which is what makes it feel like a sticker.")]
        [SerializeField] private float hoverTiltDegrees = -1.5f;

        [Header("Feel")]
        [SerializeField] private float smoothing = 18f;

        [Tooltip("Plays the interface click. Switch off for buttons that make their own sound.")]
        [SerializeField] private bool playClickSound = true;

        private Vector2 _targetContentOffset;
        private Vector2 _targetShadowOffset;
        private float _targetScale = 1f;
        private float _targetTilt;
        private float _baseRotation;
        private Color _faceColour, _borderColour;
        private Color[] _labelColours;
        private bool _coloursCaptured;
        private bool _showingDisabled;

        /// <summary>Changes the face colour, and remembers it for when a disabled button comes back.</summary>
        public void SetFaceColour(Color colour)
        {
            CaptureColours();
            _faceColour = colour;
            if (face != null && !_showingDisabled) face.color = colour;
        }

        private void CaptureColours()
        {
            if (_coloursCaptured) return;
            _coloursCaptured = true;
            if (face != null) _faceColour = face.color;
            if (border != null) _borderColour = border.color;
            _labelColours = new Color[labels.Length];
            for (int i = 0; i < labels.Length; i++) if (labels[i] != null) _labelColours[i] = labels[i].color;
        }

        private void ApplyDisabledLook(bool disabled)
        {
            CaptureColours();
            if (_showingDisabled == disabled) return;
            _showingDisabled = disabled;

            if (face != null) face.color = disabled ? disabledFill : _faceColour;
            if (border != null) border.color = disabled ? disabledBorder : _borderColour;
            for (int i = 0; i < labels.Length; i++)
                if (labels[i] != null) labels[i].color = disabled ? disabledText : _labelColours[i];
            if (shadow != null) shadow.gameObject.SetActive(!disabled);
        }

        protected override void Awake()
        {
            base.Awake();
            if (content != null) _baseRotation = content.localEulerAngles.z;
            SetTargetsFor(SelectionState.Normal);
            SnapToTargets();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SetTargetsFor(currentSelectionState);
            SnapToTargets();
        }

        /// <summary>
        /// UGUI calls this on every state change. The base transition is left alone so
        /// a colour tint or sprite swap still applies if an artist wants one.
        /// </summary>
        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            SetTargetsFor(state);
            ApplyDisabledLook(state == SelectionState.Disabled);
            if (selectedRing != null) selectedRing.SetActive(state == SelectionState.Selected);
            if (instant || !Application.isPlaying) SnapToTargets();
        }

        private void SetTargetsFor(SelectionState state)
        {
            switch (state)
            {
                case SelectionState.Pressed:
                    _targetContentOffset = new Vector2(0f, -pressSink);
                    _targetShadowOffset = pressedShadow;
                    _targetScale = pressedScale;
                    _targetTilt = 0f;
                    break;

                case SelectionState.Highlighted:
                    _targetContentOffset = new Vector2(0f, hoverLift);
                    _targetShadowOffset = hoverShadow;
                    _targetScale = 1f;
                    _targetTilt = hoverTiltDegrees;
                    break;

                case SelectionState.Selected:
                    _targetContentOffset = Vector2.zero;
                    _targetShadowOffset = restShadow;
                    _targetScale = 1f;
                    _targetTilt = 0f;
                    break;

                case SelectionState.Disabled:
                    _targetContentOffset = Vector2.zero;
                    _targetShadowOffset = Vector2.zero;
                    _targetScale = 1f;
                    _targetTilt = 0f;
                    break;

                default:
                    _targetContentOffset = Vector2.zero;
                    _targetShadowOffset = restShadow;
                    _targetScale = 1f;
                    _targetTilt = 0f;
                    break;
            }
        }

        private void Update()
        {
            // Unscaled, so buttons still animate on the pause screen.
            float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);

            if (content != null)
            {
                content.anchoredPosition = Vector2.Lerp(content.anchoredPosition, _targetContentOffset, k);
                content.localScale = Vector3.Lerp(content.localScale, Vector3.one * _targetScale, k);
                float z = Mathf.LerpAngle(content.localEulerAngles.z, _baseRotation + _targetTilt, k);
                content.localRotation = Quaternion.Euler(0f, 0f, z);
            }

            if (shadow != null)
            {
                shadow.anchoredPosition = Vector2.Lerp(shadow.anchoredPosition, _targetShadowOffset, k);
            }
        }

        private void SnapToTargets()
        {
            if (content != null)
            {
                content.anchoredPosition = _targetContentOffset;
                content.localScale = Vector3.one * _targetScale;
                content.localRotation = Quaternion.Euler(0f, 0f, _baseRotation + _targetTilt);
            }
            if (shadow != null) shadow.anchoredPosition = _targetShadowOffset;
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            base.OnPointerClick(eventData);
            if (playClickSound && IsActive() && IsInteractable() && AudioManager.Instance != null)
                AudioManager.Instance.PlayUiPress();
        }

        public override void OnSubmit(BaseEventData eventData)
        {
            base.OnSubmit(eventData);
            if (playClickSound && IsActive() && IsInteractable() && AudioManager.Instance != null)
                AudioManager.Instance.PlayUiPress();
        }
    }
}
