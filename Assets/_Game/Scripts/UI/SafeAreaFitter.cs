using UnityEngine;

namespace CandyKart.UI
{
    /// <summary>
    /// Insets a rect to the device's safe area, so the pause button and the score
    /// badge never sit under a notch or the home indicator. Re-measures whenever the
    /// screen changes, which covers rotation and split view on tablets.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [DefaultExecutionOrder(-70)]
    [ExecuteAlways]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        [Tooltip("Apply the inset on the left and right edges.")]
        [SerializeField] private bool fitHorizontal = true;

        [Tooltip("Apply the inset on the top and bottom edges.")]
        [SerializeField] private bool fitVertical = true;

        [Tooltip("Extra padding in reference pixels, on top of the safe area.")]
        [SerializeField] private Vector2 extraPadding = Vector2.zero;

        private RectTransform _rect;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;

        private void OnEnable()
        {
            _rect = GetComponent<RectTransform>();
            _lastScreen = Vector2Int.zero;
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea == _lastSafeArea &&
                _lastScreen.x == Screen.width && _lastScreen.y == Screen.height) return;
            Apply();
        }

        private void Apply()
        {
            if (_rect == null) return;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            _lastSafeArea = Screen.safeArea;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);

            Vector2 min = _lastSafeArea.position;
            Vector2 max = _lastSafeArea.position + _lastSafeArea.size;

            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;

            if (!fitHorizontal) { min.x = 0f; max.x = 1f; }
            if (!fitVertical) { min.y = 0f; max.y = 1f; }

            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = new Vector2(extraPadding.x, extraPadding.y);
            _rect.offsetMax = new Vector2(-extraPadding.x, -extraPadding.y);
        }
    }
}
