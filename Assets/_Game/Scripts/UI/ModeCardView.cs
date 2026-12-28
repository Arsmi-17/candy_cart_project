using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Data;

namespace CandyKart.UI
{
    /// <summary>
    /// One mode on the Modes screen: icon disc in the mode's colour, title, rules line, a status
    /// pill (selected, best, today's twist, LEVEL N) and a NEW badge. Built by UIKitBuilder; the
    /// screen fills it.
    /// </summary>
    public sealed class ModeCardView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image disc;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text rulesLabel;
        [SerializeField] private Image pillFace;
        [SerializeField] private Image pillIcon;
        [SerializeField] private TMP_Text pillLabel;
        [SerializeField] private GameObject newBadge;
        [SerializeField] private GameObject selectedRing;

        [SerializeField] private UITheme theme;
        [SerializeField] private Sprite lockIcon;
        [SerializeField] private Sprite checkIcon;
        [SerializeField] private Sprite starIcon;

        public ModeDef Mode { get; private set; }
        public bool Unlocked { get; private set; }
        public event Action<ModeCardView> Clicked;

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        /// <param name="status">The pill's text when unlocked (best, today's twist...).</param>
        public void Show(ModeDef mode, bool unlocked, bool selected, bool isNew, string status)
        {
            Mode = mode;
            Unlocked = unlocked;
            if (disc != null) disc.color = mode.colour;
            if (icon != null) icon.sprite = mode.icon;
            if (titleLabel != null) titleLabel.text = mode.title;
            if (rulesLabel != null) rulesLabel.text = mode.rulesLine;
            if (group != null) group.alpha = unlocked ? 1f : 0.62f;
            if (newBadge != null) newBadge.SetActive(unlocked && isNew);
            if (selectedRing != null) selectedRing.SetActive(unlocked && selected);

            if (!unlocked) Pill($"LEVEL {mode.unlockLevel}", lockIcon, theme.Disabled);
            else if (selected) Pill(string.IsNullOrEmpty(status) ? "SELECTED" : status, checkIcon, theme.Mint);
            else Pill(string.IsNullOrEmpty(status) ? "PLAY" : status, starIcon, theme.Lemon);
        }

        private void Pill(string text, Sprite sprite, Color face)
        {
            if (pillLabel != null) pillLabel.text = text;
            if (pillFace != null) pillFace.color = face;
            if (pillIcon != null)
            {
                pillIcon.sprite = sprite;
                pillIcon.color = theme != null ? theme.Ink : Color.black;
            }
        }
    }
}
