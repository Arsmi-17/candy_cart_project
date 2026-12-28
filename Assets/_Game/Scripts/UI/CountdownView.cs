using TMPro;
using UnityEngine;
using CandyKart.Core;

namespace CandyKart.UI
{
    /// <summary>
    /// The 3 - 2 - 1 - GO! that plays over the frozen road after the pause screen closes.
    ///
    /// It is driven entirely by <see cref="GameEvents.ResumeCountdown"/>, so the timing
    /// lives with the run in the GameManager and this only has to draw it. The panel is
    /// a plain child of the HUD rather than a screen of its own: it must never take input,
    /// and it must not fight the HUD's own show and hide.
    /// </summary>
    public sealed class CountdownView : MonoBehaviour
    {
        [Header("Pieces")]
        [Tooltip("The badge itself - a child, never this object. Switched off between " +
                 "countdowns, and this script has to keep running to switch it back on.")]
        [SerializeField] private GameObject panel;

        [SerializeField] private RectTransform badge;
        [SerializeField] private TMP_Text label;

        [Header("Wording")]
        [Tooltip("Shown on the last beat, once the numbers have run out.")]
        [SerializeField] private string goWord = "GO!";

        [Header("Feel")]
        [Tooltip("Scale each number pops in from, settling to 1 before the next one.")]
        [SerializeField] private float popFromScale = 1.75f;

        [SerializeField] private float popSeconds = 0.34f;

        private float _popTime = -1f;

        private void Awake()
        {
            if (panel == null && badge != null) panel = badge.gameObject;
            if (panel == null || panel == gameObject)
            {
                Debug.LogError($"{nameof(CountdownView)} needs its badge to be a child object, " +
                               "so that switching the badge off does not switch this script off with it.", this);
                enabled = false;
                return;
            }

            if (badge == null) badge = panel.transform as RectTransform;
            SetVisible(false);
        }

        private void OnEnable()
        {
            GameEvents.ResumeCountdown += OnCountdown;
            GameEvents.StateChanged += OnStateChanged;

            // The HUD can be switched on mid-countdown; pick up where the run is.
            GameManager game = GameManager.Instance;
            SetVisible(game != null && game.State == GameState.Resuming);
        }

        private void OnDisable()
        {
            GameEvents.ResumeCountdown -= OnCountdown;
            GameEvents.StateChanged -= OnStateChanged;
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            if (to != GameState.Resuming) SetVisible(false);
        }

        private void OnCountdown(int secondsLeft)
        {
            SetVisible(true);
            if (label != null) label.text = secondsLeft > 0 ? secondsLeft.ToString() : goWord;
            _popTime = 0f;
        }

        private void Update()
        {
            if (_popTime < 0f || badge == null) return;

            _popTime += Time.unscaledDeltaTime;
            float t = popSeconds <= 0f ? 1f : Mathf.Clamp01(_popTime / popSeconds);

            // Drops in from oversized and lands on 1, which reads as a stamp rather
            // than a fade and stays legible on a small phone.
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            badge.localScale = Vector3.one * Mathf.Lerp(popFromScale, 1f, eased);

            if (t >= 1f) _popTime = -1f;
        }

        private void SetVisible(bool visible)
        {
            if (panel == null) return;
            if (panel.activeSelf != visible) panel.SetActive(visible);
            if (!visible) _popTime = -1f;
        }
    }
}
