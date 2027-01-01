using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.UI
{
    /// <summary>One sticker on the Daily screen's calendar strip: "DAY n", its reward, claimed / today / later.</summary>
    public sealed class CalendarDayView : MonoBehaviour
    {
        public enum State { Claimed, Today, Later }

        [SerializeField] private Image face;
        [SerializeField] private TMP_Text dayLabel;
        [SerializeField] private TMP_Text rewardLabel;
        [SerializeField] private Image icon;
        [Tooltip("Shown in place of the reward once the day is claimed.")]
        [SerializeField] private Sprite checkIcon;
        [SerializeField] private Color ink = Color.black;
        [SerializeField] private GameObject todayRing;
        [SerializeField] private CanvasGroup group;

        public void Show(int day, string reward, Sprite rewardIcon, Color iconTint, Color colour, State state)
        {
            if (dayLabel != null) dayLabel.text = "DAY " + day;
            if (rewardLabel != null) rewardLabel.text = reward;
            bool claimed = state == State.Claimed;
            if (icon != null)
            {
                icon.sprite = claimed ? checkIcon : rewardIcon;
                icon.color = claimed ? ink : iconTint;
                icon.enabled = icon.sprite != null;
            }
            if (face != null) face.color = colour;
            if (todayRing != null) todayRing.SetActive(state == State.Today);
            if (group != null) group.alpha = state == State.Later ? 0.8f : 1f;
        }
    }
}
