using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.UI.Kit;

namespace CandyKart.UI
{
    /// <summary>One of today's missions: what to do, a progress bar, CLAIM when done, a reroll button.</summary>
    public sealed class MissionRowView : MonoBehaviour
    {
        public enum State { Working, Claimable, Claimed }

        [SerializeField] private TMP_Text textLabel;
        [SerializeField] private TMP_Text countLabel;
        [SerializeField] private ProgressBarView bar;
        [SerializeField] private Button actionButton;
        [SerializeField] private Image actionFace;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private Image actionIcon;
        [SerializeField] private Button rerollButton;
        [SerializeField] private TMP_Text rerollLabel;
        [SerializeField] private Data.UITheme theme;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite checkIcon;

        public event Action<MissionRowView> ClaimClicked;
        public event Action<MissionRowView> RerollClicked;

        public int Slot { get; set; }

        private void Awake()
        {
            if (actionButton != null) actionButton.onClick.AddListener(() => ClaimClicked?.Invoke(this));
            if (rerollButton != null) rerollButton.onClick.AddListener(() => RerollClicked?.Invoke(this));
        }

        public void Show(string text, int progress, int target, int rewardCoins, State state, bool canReroll, bool rerollNeedsAd)
        {
            gameObject.SetActive(true);
            if (textLabel != null) textLabel.text = text;
            if (countLabel != null) countLabel.text = $"{Mathf.Min(progress, target):N0} / {target:N0}";
            if (bar != null) bar.Value = target <= 0 ? 0f : Mathf.Clamp01(progress / (float)target);

            if (actionButton != null) actionButton.interactable = state == State.Claimable;
            if (actionLabel != null)
                actionLabel.text = state == State.Claimable ? "CLAIM" : state == State.Claimed ? "DONE" : "+" + rewardCoins;
            if (actionIcon != null)
            {
                actionIcon.sprite = state == State.Claimed ? checkIcon : coinIcon;
                actionIcon.gameObject.SetActive(actionIcon.sprite != null);
            }
            if (actionFace != null && theme != null)
                actionFace.color = state == State.Claimable ? theme.Mint : state == State.Claimed ? theme.Lilac : theme.Card;

            if (rerollButton != null) rerollButton.gameObject.SetActive(canReroll && state == State.Working);
            if (rerollLabel != null) rerollLabel.text = rerollNeedsAd ? "AD" : "";
        }
    }
}
