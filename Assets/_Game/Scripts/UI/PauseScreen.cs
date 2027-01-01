using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// The PAUSED modal: resume, quit to the menu, and the two options that matter mid-run -
    /// sound, and the on-screen lane arrows (SCREENS.md 10 and 11).
    /// </summary>
    public sealed class PauseScreen : UIScreen
    {
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button homeButton;
        [Tooltip("The home button's label: QUIT, or FINISH in Zen (which banks the run).")]
        [SerializeField] private TMPro.TMP_Text homeLabel;

        [Header("Options")]
        [SerializeField] private Toggle soundToggle;
        [SerializeField] private Toggle arrowsToggle;

        [Tooltip("Told when the arrows option changes, so the buttons appear as soon as the run resumes.")]
        [SerializeField] private HudScreen hud;

        private bool _painting;

        protected override void Awake()
        {
            base.Awake();
            if (resumeButton != null) resumeButton.onClick.AddListener(OnResume);
            if (closeButton != null) closeButton.onClick.AddListener(OnResume);
            if (homeButton != null) homeButton.onClick.AddListener(OnHome);
            if (soundToggle != null) soundToggle.onValueChanged.AddListener(OnSoundChanged);
            if (arrowsToggle != null) arrowsToggle.onValueChanged.AddListener(OnArrowsChanged);
        }

        protected override void OnShown()
        {
            if (homeLabel != null) homeLabel.text = IsZen ? "FINISH" : "QUIT";
            _painting = true;
            if (soundToggle != null) soundToggle.SetIsOnWithoutNotify(!SaveSystem.Profile.Muted);
            if (arrowsToggle != null) arrowsToggle.SetIsOnWithoutNotify(SaveSystem.Profile.ShowArrows);
            _painting = false;
        }

        private void OnResume()
        {
            if (GameManager.Instance != null) GameManager.Instance.ResumeRun();
        }

        private static bool IsZen =>
            GameManager.Instance != null && GameManager.Instance.Rules.Kind == Modes.ModeKind.Zen;

        private void OnHome()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            if (GameManager.Instance == null) return;
            if (IsZen) GameManager.Instance.FinishZenRun();
            else GameManager.Instance.QuitToMenu();
        }

        private void OnSoundChanged(bool on)
        {
            if (_painting || AudioManager.Instance == null) return;
            AudioManager.Instance.Muted = !on;
            if (hud != null) hud.RefreshOptions();
        }

        private void OnArrowsChanged(bool on)
        {
            if (_painting) return;
            SaveSystem.Profile.ShowArrows = on;
            SaveSystem.Save();
            if (hud != null) hud.RefreshOptions();
        }
    }
}
