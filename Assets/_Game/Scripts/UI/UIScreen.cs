using System.Collections;
using UnityEngine;

namespace CandyKart.UI
{
    /// <summary>
    /// Base class for every full-screen panel. It owns the CanvasGroup, the pop-in
    /// animation and the raycast blocking, so a screen only has to care about its own
    /// content. Everything animates on unscaled time because the pause screen comes up
    /// while the game clock is stopped.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UIScreen : MonoBehaviour
    {
        [Header("Screen")]
        [Tooltip("Scaled and faded on show. Leave empty to animate this rect.")]
        [SerializeField] private RectTransform animatedRoot;

        [Tooltip("Seconds the pop-in takes.")]
        [SerializeField] private float showSeconds = 0.28f;

        [Tooltip("Scale the panel pops in from.")]
        [SerializeField] private float fromScale = 0.72f;

        [Tooltip("Overshoot on the pop, which gives the sticker bounce.")]
        [SerializeField] private float overshoot = 1.05f;

        [Tooltip("World objects hidden while this screen is up - e.g. the rear-view kart, when the " +
                 "screen shows its own front-facing hero instead.")]
        [SerializeField] private GameObject[] hideWhileOpen = new GameObject[0];

        private CanvasGroup _group;
        private Coroutine _animation;

        /// <summary>True once <see cref="Show"/> has been called and not yet undone.</summary>
        public bool IsOpen { get; private set; }

        protected CanvasGroup Group => _group;

        protected virtual void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            if (animatedRoot == null) animatedRoot = transform as RectTransform;
            ApplyClosedImmediate();
        }

        /// <summary>Brings the screen up. Idempotent.</summary>
        public void Show(bool instant = false)
        {
            if (IsOpen && !instant) return;
            bool wasOpen = IsOpen;
            IsOpen = true;

            gameObject.SetActive(true);
            _group.blocksRaycasts = true;
            _group.interactable = true;

            if (!wasOpen) SetHidden(true);
            OnShown();

            if (_animation != null) StopCoroutine(_animation);
            if (instant || showSeconds <= 0f)
            {
                _group.alpha = 1f;
                if (animatedRoot != null) animatedRoot.localScale = Vector3.one;
            }
            else
            {
                _animation = StartCoroutine(PopIn());
            }
        }

        /// <summary>Takes the screen down.</summary>
        public void Hide(bool instant = true)
        {
            if (!IsOpen && !instant) return;
            bool wasOpen = IsOpen;
            IsOpen = false;

            if (_animation != null) { StopCoroutine(_animation); _animation = null; }

            OnHidden();
            if (wasOpen) SetHidden(false);
            ApplyClosedImmediate();
        }

        // Counted, because two screens can ask for the same object at once: going home from the
        // game-over card opens the menu (hide) before it closes the card (unhide).
        private static readonly System.Collections.Generic.Dictionary<GameObject, int> HideCounts =
            new System.Collections.Generic.Dictionary<GameObject, int>();

        private void SetHidden(bool hidden)
        {
            foreach (GameObject go in hideWhileOpen)
            {
                if (go == null) continue;
                HideCounts.TryGetValue(go, out int count);
                count = Mathf.Max(0, count + (hidden ? 1 : -1));
                HideCounts[go] = count;
                bool visible = count == 0;
                if (go.activeSelf != visible) go.SetActive(visible);
            }
        }

        private void ApplyClosedImmediate()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            gameObject.SetActive(false);
        }

        private IEnumerator PopIn()
        {
            float elapsed = 0f;
            while (elapsed < showSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / showSeconds);

                _group.alpha = Mathf.Clamp01(t * 2f);

                if (animatedRoot != null)
                {
                    // Ease out past 1 and settle back, so it lands like a sticker slapped down.
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    float scale = Mathf.LerpUnclamped(fromScale, 1f, eased);
                    if (t > 0.6f) scale = Mathf.Lerp(overshoot, 1f, (t - 0.6f) / 0.4f);
                    animatedRoot.localScale = Vector3.one * scale;
                }

                yield return null;
            }

            _group.alpha = 1f;
            if (animatedRoot != null) animatedRoot.localScale = Vector3.one;
            _animation = null;
        }

        /// <summary>Called as the screen comes up, before the animation starts.</summary>
        protected virtual void OnShown() { }

        /// <summary>Called as the screen goes down.</summary>
        protected virtual void OnHidden() { }
    }
}
