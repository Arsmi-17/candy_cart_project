using System;
using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.UI
{
    /// <summary>
    /// Decides whether the interface is in its portrait or its landscape composition
    /// and keeps the canvas scaler honest for whichever it picked.
    ///
    /// The two mockups are not the same layout at two sizes - they are composed
    /// differently - so rather than scaling one into the other, this flips a flag that
    /// every <see cref="ResponsiveRect"/> listens to. Scaling alone would leave the
    /// portrait menu's stacked buttons stranded in the middle of a 16:9 window.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    [DefaultExecutionOrder(-80)]
    [ExecuteAlways]
    public sealed class ResponsiveSwitcher : MonoBehaviour
    {
        public static ResponsiveSwitcher Instance { get; private set; }

        [Header("Reference resolutions")]
        [Tooltip("Reference the portrait artboards were drawn at.")]
        [SerializeField] private Vector2 portraitReference = new Vector2(390f, 844f);

        [Tooltip("Reference the landscape artboards were drawn at.")]
        [SerializeField] private Vector2 landscapeReference = new Vector2(1280f, 720f);

        [Header("Switch point")]
        [Tooltip("Aspect (width / height) at or above which the landscape composition is used.")]
        [SerializeField] private float landscapeFromAspect = 1f;

        private CanvasScaler _scaler;
        private int _lastWidth;
        private int _lastHeight;
        private Rect _lastSafeArea;

        /// <summary>Raised whenever the composition flips.</summary>
        public static event Action<ScreenOrientationMode> OrientationChanged;

        /// <summary>The composition in force right now.</summary>
        public ScreenOrientationMode Mode { get; private set; } = ScreenOrientationMode.Portrait;

        /// <summary>Static read for components that come alive before this one has run.</summary>
        public static ScreenOrientationMode CurrentMode =>
            Instance != null ? Instance.Mode : MeasureFromScreen(1f);

        private void OnEnable()
        {
            Instance = this;
            _scaler = GetComponent<CanvasScaler>();
            _lastWidth = 0;
            Refresh(force: true);
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Screen.width == _lastWidth && Screen.height == _lastHeight && Screen.safeArea == _lastSafeArea) return;
            Refresh(force: false);
        }

        /// <summary>
        /// Re-measures the screen and re-composes now instead of on the next frame's poll.
        /// The platform calls this when it resizes the frame around us.
        /// </summary>
        public void ForceRefresh() => Refresh(force: true);

        private void Refresh(bool force)
        {
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            _lastSafeArea = Screen.safeArea;

            ScreenOrientationMode next = MeasureFromScreen(landscapeFromAspect);
            bool changed = next != Mode || force;
            Mode = next;

            if (_scaler != null)
            {
                // Fit the whole artboard inside the safe area, on BOTH axes. Matching one axis only
                // (the old behaviour) pushed the bottom of the portrait layout off any phone shorter
                // than 390x844 - every 16:9 / 18:9 phone - and blew it up past the edges on tablets.
                // With the smaller of the two ratios, the safe area is never smaller than the
                // artboard in canvas units: a taller phone gets more road, a wider one more sky,
                // and nothing is ever cut off.
                Vector2 reference = Mode == ScreenOrientationMode.Portrait ? portraitReference : landscapeReference;
                Rect safe = _lastSafeArea.width > 0f && _lastSafeArea.height > 0f
                    ? _lastSafeArea
                    : new Rect(0f, 0f, Screen.width, Screen.height);
                float scale = Mathf.Min(safe.width / reference.x, safe.height / reference.y);

                _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                _scaler.referenceResolution = reference;
                _scaler.scaleFactor = Mathf.Max(0.01f, scale);
            }

            if (changed) OrientationChanged?.Invoke(Mode);
        }

        private static ScreenOrientationMode MeasureFromScreen(float threshold)
        {
            float aspect = Screen.height <= 0 ? 1f : Screen.width / (float)Screen.height;
            return aspect >= threshold ? ScreenOrientationMode.Landscape : ScreenOrientationMode.Portrait;
        }
    }
}
