using System;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// One colour dot in the shop's KART and DRIVER rows: the paint or helmet colour, an ink ring
    /// when the preview is showing it, and a small badge for its state (tick = equipped, coin = for
    /// sale, padlock = locked). Built by UIKitBuilder as Button_Swatch; the shop screen fills it.
    /// </summary>
    public sealed class SwatchView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image face;
        [SerializeField] private GameObject chosenRing;
        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private Image badge;
        [SerializeField] private Image badgeIcon;
        [SerializeField] private UITheme theme;
        [SerializeField] private Sprite checkIcon;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite lockIcon;

        public ShopCatalog.ItemDef Item { get; private set; }
        public event Action<SwatchView> Clicked;

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Show(ShopCatalog.ItemDef item, ItemState state)
        {
            Item = item;
            face.color = item.primary;
            Sprite icon = state switch
            {
                ItemState.Equipped => checkIcon,
                ItemState.Owned => null,
                ItemState.LockedByLevel or ItemState.LockedBySource => lockIcon,
                _ => coinIcon,
            };
            // The whole sticker, border included: hiding only the face leaves a dark ring.
            (badgeRoot != null ? badgeRoot : badge.gameObject).SetActive(icon != null);
            if (icon == null) return;
            badgeIcon.sprite = icon;
            badgeIcon.color = icon == coinIcon ? Color.white : theme.Ink;
            badge.color = state == ItemState.Equipped ? theme.Mint : icon == lockIcon ? theme.Disabled : theme.Lemon;
        }

        public void SetChosen(bool chosen)
        {
            if (chosenRing != null) chosenRing.SetActive(chosen);
        }
    }
}
