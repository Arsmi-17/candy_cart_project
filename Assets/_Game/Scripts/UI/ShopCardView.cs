using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Data;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI
{
    /// <summary>
    /// One card in the shop grid (components.json ShopCard: default, selected, locked; plus the
    /// owned / equipped / too-expensive status from Docs/PRODUCTION_PLAN.md 5). The screen fills
    /// it; it only knows how to show a state. Built by UIKitBuilder as Panel_ShopCard.
    /// </summary>
    public sealed class ShopCardView : MonoBehaviour
    {
        [SerializeField] private UITheme theme;
        [SerializeField] private Button button;

        [Tooltip("Ink ring round the card the preview is showing.")]
        [SerializeField] private GameObject chosenRing;

        [Header("Art")]
        [SerializeField] private Image backdrop;
        [Tooltip("Faded when the item is locked.")]
        [SerializeField] private CanvasGroup artGroup;
        [SerializeField] private KartHeroView kart;
        [SerializeField] private Image icon;
        [SerializeField] private Image iconSecond;

        [Header("Words")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text subLabel;

        [Header("Status pill")]
        [SerializeField] private Image statusFace;
        [SerializeField] private Image statusIcon;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite lockIcon;
        [SerializeField] private Sprite checkIcon;

        [Header("Look")]
        [Tooltip("How far an item's colour is washed toward white for the art backdrop.")]
        [SerializeField, Range(0f, 1f)] private float backdropWash = 0.72f;
        [SerializeField, Range(0f, 1f)] private float lockedArtAlpha = 0.45f;

        /// <summary>What the card shows: a ShopCatalog.ItemDef, a BoostDef or a consumable key.</summary>
        public object Key { get; private set; }

        public event Action<ShopCardView> Clicked;

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void SetChosen(bool chosen)
        {
            if (chosenRing != null) chosenRing.SetActive(chosen);
        }

        /// <summary>A cosmetic: kart cards show the body in the equipped colours, trail cards its particles.</summary>
        public void ShowItem(ShopCatalog.ItemDef item, ItemState state)
        {
            Key = item;
            nameLabel.text = item.displayName;
            SetSub(item.category == ShopCategory.Kart ? item.perkName : null);
            backdrop.color = Wash(state == ItemState.LockedByLevel || state == ItemState.LockedBySource
                ? theme.Disabled : item.primary);

            bool isTrail = item.category == ShopCategory.Trail;
            kart.gameObject.SetActive(!isTrail);
            if (!isTrail) kart.Show(KartAppearance.With(item));
            ShowIcons(isTrail ? item.particle : null, item.primary, isTrail ? item.secondary : (Color?)null);

            bool locked = state == ItemState.LockedByLevel || state == ItemState.LockedBySource;
            artGroup.alpha = locked ? lockedArtAlpha : 1f;

            switch (state)
            {
                case ItemState.Equipped: Status(theme.Mint, checkIcon, "EQUIPPED", theme.Ink); break;
                case ItemState.Owned: Status(Color.white, checkIcon, "OWNED", theme.Ink); break;
                case ItemState.LockedByLevel: Status(theme.Disabled, lockIcon, $"LEVEL {item.unlockLevel}", theme.Ink); break;
                case ItemState.LockedBySource: Status(theme.Disabled, lockIcon, "DAY-7 CHEST", theme.Ink); break;
                case ItemState.Affordable: Status(theme.Lemon, coinIcon, item.price.ToString(), theme.Ink); break;
                default: Status(theme.Lemon, coinIcon, item.price.ToString(), theme.Alert); break;
            }
        }

        /// <summary>A power-up upgrade or a consumable: its badge, a level line and a price.</summary>
        public void ShowBoost(object key, string title, string sub, Sprite badge, Color colour, int price, bool affordable,
            string doneText)
        {
            Key = key;
            nameLabel.text = title;
            SetSub(sub);
            backdrop.color = Wash(colour);
            kart.gameObject.SetActive(false);
            ShowIcons(badge, Color.white, null);
            artGroup.alpha = 1f;

            if (price < 0) Status(theme.Mint, checkIcon, doneText, theme.Ink);
            else Status(theme.Lemon, coinIcon, price.ToString(), affordable ? theme.Ink : theme.Alert);
        }

        private void ShowIcons(Sprite sprite, Color first, Color? second)
        {
            icon.gameObject.SetActive(sprite != null);
            iconSecond.gameObject.SetActive(sprite != null && second.HasValue);
            if (sprite == null) return;
            icon.sprite = sprite;
            icon.color = first;
            if (second.HasValue)
            {
                iconSecond.sprite = sprite;
                iconSecond.color = second.Value;
            }
        }

        private void SetSub(string text)
        {
            if (subLabel == null) return;
            subLabel.gameObject.SetActive(!string.IsNullOrEmpty(text));
            subLabel.text = text ?? "";
        }

        private void Status(Color face, Sprite sprite, string text, Color textColour)
        {
            statusFace.color = face;
            statusIcon.sprite = sprite;
            statusIcon.color = sprite == coinIcon ? Color.white : theme.Ink;
            statusLabel.text = text;
            statusLabel.color = textColour;
        }

        private Color Wash(Color c) => Color.Lerp(c, Color.white, backdropWash);
    }
}
