using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// A meta screen that is wired up and navigable but has no content yet: shop,
    /// modes, daily missions, leaderboard. It carries the header, the wallet chip and
    /// a working back button, so the shell is complete and filling one in later means
    /// replacing the body, not building the plumbing.
    /// </summary>
    public sealed class StubScreen : UIScreen
    {
        [Header("Header")]
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private Button backButton;

        [Header("Body")]
        [Tooltip("Placeholder line shown where the screen's content will go.")]
        [SerializeField] private TMP_Text placeholderLabel;

        [Header("Content")]
        [SerializeField] private string title = "SHOP";

        [SerializeField, TextArea]
        private string placeholder = "Coming soon";

        protected override void Awake()
        {
            base.Awake();
            if (backButton != null) backButton.onClick.AddListener(OnBack);
            if (titleLabel != null) titleLabel.text = title;
            if (placeholderLabel != null) placeholderLabel.text = placeholder;
        }

        protected override void OnShown()
        {
            if (coinsLabel != null) coinsLabel.text = SaveSystem.Profile.Coins.ToString();
        }

        private void OnBack()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
        }
    }
}
