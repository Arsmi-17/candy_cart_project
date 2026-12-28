using UnityEngine;

namespace CandyKart.UI
{
    /// <summary>
    /// Holds two authored placements for one element - portrait and landscape - and
    /// applies whichever the <see cref="ResponsiveSwitcher"/> is asking for.
    ///
    /// This is how the same screen serves both mockups without a duplicate hierarchy:
    /// the element exists once, and only its anchors and offsets differ.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [ExecuteAlways]
    public sealed class ResponsiveRect : MonoBehaviour
    {
        [System.Serializable]
        public struct Placement
        {
            public Vector2 anchorMin;
            public Vector2 anchorMax;
            public Vector2 pivot;
            [Tooltip("Left/bottom inset when stretched, or position when anchored.")]
            public Vector2 offsetMin;
            [Tooltip("Right/top inset, negated, when stretched. Size when anchored.")]
            public Vector2 offsetMax;
            public Vector3 localScale;
            [Tooltip("Z rotation in degrees. The sticker look leans things a few degrees.")]
            public float rotation;
            public bool active;

            public static Placement Default => new Placement
            {
                anchorMin = new Vector2(0.5f, 0.5f),
                anchorMax = new Vector2(0.5f, 0.5f),
                pivot = new Vector2(0.5f, 0.5f),
                offsetMin = Vector2.zero,
                offsetMax = Vector2.zero,
                localScale = Vector3.one,
                rotation = 0f,
                active = true
            };
        }

        [SerializeField] private Placement portrait = Placement.Default;
        [SerializeField] private Placement landscape = Placement.Default;

        [Tooltip("Leave on to let this component drive the rect. Switch off to hand-place it.")]
        [SerializeField] private bool driveRect = true;

        private RectTransform _rect;

        private void OnEnable()
        {
            _rect = GetComponent<RectTransform>();
            ResponsiveSwitcher.OrientationChanged += Apply;
            Apply(ResponsiveSwitcher.CurrentMode);
        }

        private void OnDisable()
        {
            ResponsiveSwitcher.OrientationChanged -= Apply;
        }

        private void Apply(ScreenOrientationMode mode)
        {
            Placement p = mode == ScreenOrientationMode.Landscape ? landscape : portrait;
            _rect = _rect != null ? _rect : GetComponent<RectTransform>();
            if (!driveRect || _rect == null)
            {
                // Still honour the per-orientation visibility: a label shown only in landscape
                // inside a layout row has its rect driven by the row, not by this component.
                SetShown(p.active);
                return;
            }

            _rect.anchorMin = p.anchorMin;
            _rect.anchorMax = p.anchorMax;
            _rect.pivot = p.pivot;
            _rect.offsetMin = p.offsetMin;
            _rect.offsetMax = p.offsetMax;
            _rect.localScale = p.localScale == Vector3.zero ? Vector3.one : p.localScale;
            _rect.localRotation = Quaternion.Euler(0f, 0f, p.rotation);

            SetShown(p.active);
        }

        /// <summary>
        /// Hides through a CanvasGroup rather than SetActive. A deactivated object stops hearing
        /// <see cref="ResponsiveSwitcher.OrientationChanged"/>, so an element switched off for one
        /// orientation could never come back on a resize; and screens toggle some of these objects
        /// themselves (streak chip, prompt), which SetActive here would fight.
        /// </summary>
        private void SetShown(bool shown)
        {
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                if (shown) return;
                group = gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = shown ? 1f : 0f;
            group.interactable = shown;
            group.blocksRaycasts = shown;

            // Inside a layout row a hidden child must also give its space back, or the visible
            // ones sit off-centre (an icon-only button in portrait, icon + label in landscape).
            if (transform.parent != null && transform.parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null)
            {
                var element = GetComponent<UnityEngine.UI.LayoutElement>();
                if (element == null) element = gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                element.ignoreLayout = !shown;
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(transform.parent as RectTransform);
            }
        }

#if UNITY_EDITOR
        /// <summary>Copies the rect as it sits now into the portrait slot.</summary>
        [ContextMenu("Capture current as Portrait")]
        private void CapturePortrait() => portrait = Capture();

        /// <summary>Copies the rect as it sits now into the landscape slot.</summary>
        [ContextMenu("Capture current as Landscape")]
        private void CaptureLandscape() => landscape = Capture();

        private Placement Capture()
        {
            RectTransform r = GetComponent<RectTransform>();
            return new Placement
            {
                anchorMin = r.anchorMin,
                anchorMax = r.anchorMax,
                pivot = r.pivot,
                offsetMin = r.offsetMin,
                offsetMax = r.offsetMax,
                localScale = r.localScale,
                rotation = r.localEulerAngles.z,
                active = r.gameObject.activeSelf
            };
        }
#endif
    }
}
