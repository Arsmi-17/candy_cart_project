using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// CONTINUE? - the second chance offered after the stun (SCREENS.md 4). A countdown ring,
    /// a coin revive, a rewarded-ad revive and NO THANKS.
    ///
    /// The screen decides nothing. The price, the timer and whether an offer is allowed at all
    /// live in the GameManager; this only draws them and passes the presses on. The ad button
    /// exists only where there is an ad behind it (Arsmi Games), so itch and Android builds show
    /// the coin offer alone, and a player who cannot afford it there is never asked at all.
    /// </summary>
    public sealed class ReviveScreen : UIScreen
    {
        [Header("Timer")]
        [SerializeField] private TMP_Text secondsLabel;
        [Tooltip("Radial fill that drains with the offer. Optional.")]
        [SerializeField] private Image timerFill;

        [Header("Offers")]
        [SerializeField] private Button coinsButton;
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private GameObject adRow;
        [SerializeField] private Button adButton;
        [SerializeField] private TMP_Text adLabel;
        [SerializeField] private Button declineButton;

        [Header("Wallet")]
        [SerializeField] private TMP_Text walletLabel;

        [Header("Copy")]
        [SerializeField] private string coinsCopy = "REVIVE {0}";
        [SerializeField] private string adCopy = "WATCH VIDEO";
        [SerializeField] private string adWaitingCopy = "LOADING...";

        private int _shownSeconds = -1;

        protected override void Awake()
        {
            base.Awake();
            if (coinsButton != null) coinsButton.onClick.AddListener(OnCoins);
            if (adButton != null) adButton.onClick.AddListener(OnAd);
            if (declineButton != null) declineButton.onClick.AddListener(OnDecline);
        }

        protected override void OnShown()
        {
            _shownSeconds = -1;
            Refresh();
        }

        private void Update()
        {
            if (!IsOpen) return;
            Refresh();
        }

        private void Refresh()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;

            float left = game.ReviveTimeLeft;
            float total = Mathf.Max(0.01f, game.Config.ReviveOfferSeconds);
            if (timerFill != null) timerFill.fillAmount = Mathf.Clamp01(left / total);

            int seconds = Mathf.CeilToInt(left);
            if (seconds != _shownSeconds && secondsLabel != null)
            {
                _shownSeconds = seconds;
                secondsLabel.text = seconds.ToString();
            }

            bool waiting = game.ReviveAdPending;
            if (coinsButton != null) coinsButton.interactable = game.CanAffordRevive && !waiting;
            if (coinsLabel != null) coinsLabel.text = string.Format(coinsCopy, game.ReviveCost);
            if (walletLabel != null) walletLabel.text = SaveSystem.Profile.Coins.ToString();

            bool adOffered = waiting || ArsmiPlatform.CanShowRewardedAd;
            if (adRow != null && adRow.activeSelf != adOffered) adRow.SetActive(adOffered);
            if (adButton != null) adButton.interactable = !waiting;
            if (adLabel != null) adLabel.text = waiting ? adWaitingCopy : adCopy;
            if (declineButton != null) declineButton.interactable = !waiting;
        }

        private void OnCoins()
        {
            GameManager game = GameManager.Instance;
            if (game == null) return;
            if (game.TryReviveWithCoins())
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCoin();
            }
        }

        private void OnAd()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiPress();
            GameManager.Instance?.TryReviveWithAd();
        }

        private void OnDecline()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            GameManager.Instance?.DeclineRevive();
        }
    }
}
