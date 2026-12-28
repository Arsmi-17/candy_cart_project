using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Systems;
using CandyKart.UI.Kit;

namespace CandyKart.UI
{
    /// <summary>
    /// SHOP (SCREENS.md 8, Docs/PRODUCTION_PLAN.md 5): tabs KARTS / TRAILS / BOOSTS, a grid of cards,
    /// and a preview of the chosen card with one action button (buy, equip, upgrade). On KARTS the
    /// cards are the kart bodies (shape + perk) and the preview has two rows of colour swatches,
    /// KART (paints) and DRIVER (helmet colours), both shared by every body; the action button
    /// acts on whatever was tapped last: a body, a paint or a driver colour.
    /// The rules live in <see cref="ShopRules"/>; this screen only shows them and saves.
    ///
    /// Cards are instances of the Panel_ShopCard kit prefab, one per catalog entry, made when a
    /// tab opens: the catalog is data, so a new item needs no rebuild of the screen.
    /// </summary>
    public sealed class ShopScreen : UIScreen
    {
        private enum Tab { Karts, Trails, Boosts }

        /// <summary>Card key for the head-start shield consumable.</summary>
        private sealed class HeadStartKey { }
        private static readonly HeadStartKey HeadStart = new HeadStartKey();

        [SerializeField] private UITheme theme;

        [Header("Header")]
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private TMP_Text levelLabel;

        [Header("Tabs (KARTS, TRAILS, BOOSTS)")]
        [SerializeField] private Button[] tabButtons = new Button[3];
        [SerializeField] private Image[] tabFaces = new Image[3];
        [SerializeField] private GameObject[] tabRings = new GameObject[3];

        [Header("Grid")]
        [SerializeField] private ShopCardView cardPrefab;
        [SerializeField] private GridLayoutGroup grid;
        [SerializeField] private ScrollRect scroll;
        [Tooltip("Narrowest a card may get before the grid drops a column.")]
        [SerializeField] private float minCardWidth = 150f;
        [SerializeField] private float cardAspect = 1.18f;

        [Header("Preview")]
        [Tooltip("Follows the equipped look with the shop's previews laid over it.")]
        [SerializeField] private KartHeroView previewKart;
        [SerializeField] private Image previewIcon;
        [SerializeField] private Image previewIconSecond;
        [Tooltip("Trail puffs sit behind the kart, at these points (fractions of the art area), this much smaller.")]
        [SerializeField] private Vector2 trailPuffAt = new Vector2(-0.44f, -0.26f);
        [SerializeField] private Vector2 trailPuffSecondAt = new Vector2(0.45f, -0.33f);
        [SerializeField, Range(0.2f, 1f)] private float trailPuffScale = 0.75f;
        [SerializeField] private TMP_Text previewName;
        [SerializeField] private TMP_Text previewText;
        [SerializeField] private StickerButton actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private Image actionIcon;
        [SerializeField] private Sprite coinIcon;

        [Header("Colour swatches (KARTS tab)")]
        [Tooltip("Shown on the KARTS tab only.")]
        [SerializeField] private GameObject swatches;
        [SerializeField] private SwatchView swatchPrefab;
        [SerializeField] private Transform paintRow;
        [SerializeField] private Transform driverRow;

        [Header("Copy")]
        [SerializeField] private string headStartTitle = "HEAD START";
        [SerializeField, TextArea] private string headStartText =
            "Start your next run with a Sprinkle Shield already up. One is used per run.";
        [SerializeField] private string boostTextFormat = "{0} lasts {1}s now. Next level: {2}s.";
        [SerializeField] private string boostMaxedFormat = "{0} lasts {1}s. Fully upgraded!";

        private readonly List<ShopCardView> _cards = new List<ShopCardView>();
        private readonly List<SwatchView> _swatches = new List<SwatchView>();
        private readonly List<ShopCatalog.ItemDef> _items = new List<ShopCatalog.ItemDef>();
        private Tab _tab;
        private object _chosen;
        private float _gridWidth = -1f;

        private static ShopCatalog Catalog => KartAppearance.Catalog;
        private static int Level => GameManager.Instance != null ? GameManager.Instance.PlayerLevel : 1;
        private static PowerUpSet PowerUps => GameManager.Instance != null ? GameManager.Instance.PowerUpSet : null;

        protected override void Awake()
        {
            base.Awake();
            if (backButton != null) backButton.onClick.AddListener(OnBack);
            for (int i = 0; i < tabButtons.Length; i++)
            {
                Tab tab = (Tab)i;
                if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => OpenTab(tab));
            }
            if (actionButton != null) actionButton.onClick.AddListener(OnAction);
        }

        private void OnEnable()
        {
            GameEvents.CoinsChanged += OnCoinsChanged;
            SaveSystem.Reloaded += RefreshAll;
        }

        private void OnDisable()
        {
            GameEvents.CoinsChanged -= OnCoinsChanged;
            SaveSystem.Reloaded -= RefreshAll;
        }

        protected override void OnShown()
        {
            _gridWidth = -1f;
            OpenTab(Tab.Karts);
        }

        protected override void OnHidden()
        {
            KartAppearance.ClearPreview();
        }

        private void LateUpdate() => FitGrid();

        // --- tabs and cards --------------------------------------------------------------------

        private void OpenTab(Tab tab)
        {
            _tab = tab;
            for (int i = 0; i < tabFaces.Length; i++)
            {
                bool on = i == (int)tab;
                if (tabFaces[i] != null) tabFaces[i].color = on ? theme.Sunshine : Color.white;
                if (tabRings[i] != null) tabRings[i].SetActive(on);
            }

            _chosen = null;
            KartAppearance.ClearPreview();
            BuildCards();
            BuildSwatches();
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;

            // Start on what is equipped, so the preview shows the kart as it is.
            if (_tab != Tab.Boosts && Catalog != null)
                _chosen = Catalog.Find(SaveSystem.Profile.EquippedId(CategoryOf(_tab)));
            if (_chosen == null && _cards.Count > 0) _chosen = _cards[0].Key;
            RefreshAll();
        }

        private void BuildCards()
        {
            foreach (ShopCardView card in _cards) if (card != null) Destroy(card.gameObject);
            _cards.Clear();
            if (Catalog == null || cardPrefab == null || grid == null) return;

            if (_tab == Tab.Boosts)
            {
                foreach (ShopCatalog.BoostDef boost in Catalog.Boosts) AddCard(boost);
                AddCard(HeadStart);
            }
            else
            {
                foreach (ShopCatalog.ItemDef item in Catalog.ItemsIn(CategoryOf(_tab), _items)) AddCard(item);
            }
        }

        private void BuildSwatches()
        {
            foreach (SwatchView s in _swatches) if (s != null) Destroy(s.gameObject);
            _swatches.Clear();
            bool karts = _tab == Tab.Karts && Catalog != null && swatchPrefab != null;
            if (swatches != null) swatches.SetActive(karts);
            if (!karts) return;
            foreach (ShopCatalog.ItemDef paint in Catalog.ItemsIn(ShopCategory.Paint, _items)) AddSwatch(paint, paintRow);
            foreach (ShopCatalog.ItemDef helmet in Catalog.ItemsIn(ShopCategory.Driver, _items)) AddSwatch(helmet, driverRow);
        }

        private void AddSwatch(ShopCatalog.ItemDef item, Transform row)
        {
            if (row == null) return;
            SwatchView s = Instantiate(swatchPrefab, row);
            s.name = "Swatch " + item.id;
            s.Clicked += OnSwatchClicked;
            _swatches.Add(s);
            s.Show(item, ShopRules.StateOf(SaveSystem.Profile, item, Level));
        }

        private void OnSwatchClicked(SwatchView swatch)
        {
            _chosen = swatch.Item;
            foreach (ShopCardView c in _cards) c.SetChosen(false);
            foreach (SwatchView s in _swatches) s.SetChosen(s == swatch);
            ShowPreview();
        }

        private void AddCard(object key)
        {
            ShopCardView card = Instantiate(cardPrefab, grid.transform);
            card.name = "Card " + _cards.Count;
            card.Clicked += OnCardClicked;
            _cards.Add(card);
            Fill(card, key);
        }

        private void RefreshAll()
        {
            if (!IsOpen) return;
            PlayerProfile profile = SaveSystem.Profile;
            if (coinsLabel != null) coinsLabel.text = profile.Coins.ToString();
            if (levelLabel != null) levelLabel.text = $"LV {Level}";
            foreach (ShopCardView card in _cards)
            {
                Fill(card, card.Key);
                card.SetChosen(card.Key == _chosen);
            }
            foreach (SwatchView s in _swatches)
            {
                s.Show(s.Item, ShopRules.StateOf(profile, s.Item, Level));
                s.SetChosen(s.Item == _chosen);
            }
            ShowPreview();
        }

        private void Fill(ShopCardView card, object key)
        {
            PlayerProfile profile = SaveSystem.Profile;
            switch (key)
            {
                case ShopCatalog.ItemDef item:
                    card.ShowItem(item, ShopRules.StateOf(profile, item, Level));
                    break;
                case ShopCatalog.BoostDef boost:
                {
                    int level = profile.BoostLevel(boost.kind);
                    int price = ShopRules.NextUpgradePrice(profile, boost);
                    PowerUpSet.PowerUpDef def = PowerUps != null ? PowerUps.Find(boost.kind) : null;
                    card.ShowBoost(boost, boost.displayName, $"LV {level} / {boost.MaxLevel}", def?.icon,
                        def != null ? def.colour : theme.Lilac, price, profile.Coins >= price, "MAXED");
                    break;
                }
                case HeadStartKey _:
                {
                    PowerUpSet.PowerUpDef def = PowerUps != null ? PowerUps.Find(PowerUpKind.Shield) : null;
                    bool full = profile.HeadStartShields >= Catalog.MaxHeadStartShields;
                    int price = full ? -1 : Catalog.HeadStartShieldPrice;
                    card.ShowBoost(HeadStart, headStartTitle, $"HELD {profile.HeadStartShields} / {Catalog.MaxHeadStartShields}",
                        def?.icon, def != null ? def.colour : theme.Bubblegum, price, profile.Coins >= price, "FULL");
                    break;
                }
            }
        }

        private void OnCardClicked(ShopCardView card)
        {
            _chosen = card.Key;
            foreach (ShopCardView c in _cards) c.SetChosen(c == card);
            foreach (SwatchView s in _swatches) s.SetChosen(false);
            ShowPreview();
        }

        // --- preview and the action button -------------------------------------------------------

        private void ShowPreview()
        {
            PlayerProfile profile = SaveSystem.Profile;
            switch (_chosen)
            {
                case ShopCatalog.ItemDef item:
                {
                    KartAppearance.Preview(item);   // previews stack: a body, a paint and a driver at once
                    bool trail = item.category == ShopCategory.Trail;
                    previewKart.gameObject.SetActive(true);
                    PreviewIcons(trail ? item.particle : null, item.primary, trail ? item.secondary : (Color?)null, behindKart: true);
                    previewName.text = item.displayName;
                    previewText.text = item.category == ShopCategory.Kart && !string.IsNullOrEmpty(item.perkLine)
                        ? item.perkLine
                        : item.description;

                    ItemState state = ShopRules.StateOf(profile, item, Level);
                    switch (state)
                    {
                        case ItemState.Equipped: Action("EQUIPPED", null, theme.Mint, false); break;
                        case ItemState.Owned: Action("EQUIP", null, theme.Mint, true); break;
                        case ItemState.LockedByLevel: Action($"LEVEL {item.unlockLevel}", null, theme.Disabled, false); break;
                        case ItemState.LockedBySource: Action("DAY-7 CHEST", null, theme.Disabled, false); break;
                        case ItemState.Affordable: Action($"BUY {item.price}", coinIcon, theme.Sunshine, true); break;
                        default: Action($"NEED {item.price}", coinIcon, theme.Sunshine, false); break;
                    }
                    break;
                }
                case ShopCatalog.BoostDef boost:
                {
                    KartAppearance.ClearPreview();
                    PowerUpSet.PowerUpDef def = PowerUps != null ? PowerUps.Find(boost.kind) : null;
                    previewKart.gameObject.SetActive(false);
                    PreviewIcons(def?.icon, Color.white, null);
                    previewName.text = boost.displayName;

                    float baseSeconds = def != null ? def.duration : 0f;
                    float now = baseSeconds + ShopRules.BonusSeconds(profile, Catalog, boost.kind);
                    int price = ShopRules.NextUpgradePrice(profile, boost);
                    if (price < 0)
                    {
                        previewText.text = string.Format(boostMaxedFormat, boost.displayName, now);
                        Action("MAXED", null, theme.Mint, false);
                    }
                    else
                    {
                        int level = profile.BoostLevel(boost.kind);
                        float next = baseSeconds + boost.bonusSeconds[level];
                        previewText.text = string.Format(boostTextFormat, boost.displayName, now, next);
                        bool can = profile.Coins >= price;
                        Action(can ? $"UPGRADE {price}" : $"NEED {price}", coinIcon, theme.Sunshine, can);
                    }
                    break;
                }
                case HeadStartKey _:
                {
                    KartAppearance.ClearPreview();
                    PowerUpSet.PowerUpDef def = PowerUps != null ? PowerUps.Find(PowerUpKind.Shield) : null;
                    previewKart.gameObject.SetActive(false);
                    PreviewIcons(def?.icon, Color.white, null);
                    previewName.text = headStartTitle;
                    previewText.text = headStartText;
                    int price = Catalog.HeadStartShieldPrice;
                    if (profile.HeadStartShields >= Catalog.MaxHeadStartShields) Action("FULL", null, theme.Mint, false);
                    else
                    {
                        bool can = profile.Coins >= price;
                        Action(can ? $"BUY {price}" : $"NEED {price}", coinIcon, theme.Sunshine, can);
                    }
                    break;
                }
                default:
                    previewName.text = "";
                    previewText.text = "";
                    Action("", null, theme.Disabled, false);
                    break;
            }
        }

        // Where the builder put each preview icon (the boost layout), recorded before the first move.
        private (Vector2 pos, Vector2 size)? _iconHome, _iconSecondHome;

        private void PlaceIcon(Image image, ref (Vector2 pos, Vector2 size)? home, bool behindKart, Vector2 at)
        {
            RectTransform rt = image.rectTransform;
            home ??= (rt.anchoredPosition, rt.sizeDelta);
            if (!behindKart)
            {
                rt.anchoredPosition = home.Value.pos;
                rt.sizeDelta = home.Value.size;
                return;
            }
            Vector2 area = rt.parent is RectTransform art ? art.rect.size : Vector2.zero;
            rt.anchoredPosition = Vector2.Scale(at, area);
            rt.sizeDelta = home.Value.size * trailPuffScale;
        }

        private void PreviewIcons(Sprite sprite, Color first, Color? second, bool behindKart = false)
        {
            PlaceIcon(previewIcon, ref _iconHome, behindKart, trailPuffAt);
            PlaceIcon(previewIconSecond, ref _iconSecondHome, behindKart, trailPuffSecondAt);
            previewIcon.gameObject.SetActive(sprite != null);
            previewIconSecond.gameObject.SetActive(sprite != null && second.HasValue);
            if (sprite == null) return;
            previewIcon.sprite = sprite;
            previewIcon.color = first;
            if (!second.HasValue) return;
            previewIconSecond.sprite = sprite;
            previewIconSecond.color = second.Value;
        }

        private void Action(string text, Sprite icon, Color face, bool enabled)
        {
            actionLabel.text = text;
            if (actionIcon != null)
            {
                actionIcon.gameObject.SetActive(icon != null);
                if (icon != null) actionIcon.sprite = icon;
            }
            actionButton.SetFaceColour(face);
            actionButton.interactable = enabled;
        }

        private void OnAction()
        {
            PlayerProfile profile = SaveSystem.Profile;
            int coinsBefore = profile.Coins;
            bool changed = false;
            string what = null;

            switch (_chosen)
            {
                case ShopCatalog.ItemDef item:
                    if (profile.Owns(item.id)) changed = ShopRules.TryEquip(profile, item);
                    else changed = ShopRules.TryBuy(profile, item, Level) == PurchaseResult.Bought;
                    what = item.id;
                    break;
                case ShopCatalog.BoostDef boost:
                    changed = ShopRules.TryUpgrade(profile, boost) == PurchaseResult.Bought;
                    what = "boost_" + boost.kind;
                    break;
                case HeadStartKey _:
                    changed = ShopRules.TryBuyHeadStartShield(profile, Catalog) == PurchaseResult.Bought;
                    what = "head_start";
                    break;
            }
            if (!changed) return;

            SaveSystem.Save();
            int spent = coinsBefore - profile.Coins;
            if (spent > 0)
            {
                GameEvents.RaiseCoinsChanged(profile.Coins, -spent);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCoin();
                Analytics.Track("shop_buy", $"{{\"item\":\"{what}\",\"price\":{spent},\"level\":{Level}}}");
            }
            KartAppearance.Refresh();
            RefreshAll();
        }

        // --- layout ------------------------------------------------------------------------------

        /// <summary>As many columns as fit at the minimum card width, never fewer than two.</summary>
        private void FitGrid()
        {
            if (grid == null) return;
            var area = (RectTransform)grid.transform.parent;
            float width = area.rect.width;
            if (Mathf.Approximately(width, _gridWidth) || width <= 0f) return;
            _gridWidth = width;

            float inner = width - grid.padding.left - grid.padding.right;
            float gap = grid.spacing.x;
            int columns = Mathf.Max(2, Mathf.FloorToInt((inner + gap) / (minCardWidth + gap)));
            float cell = (inner - gap * (columns - 1)) / columns;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.cellSize = new Vector2(cell, cell * cardAspect);
        }

        private static ShopCategory CategoryOf(Tab tab) => tab switch
        {
            Tab.Karts => ShopCategory.Kart,
            _ => ShopCategory.Trail,
        };

        private void OnCoinsChanged(int total, int delta)
        {
            if (coinsLabel != null) coinsLabel.text = total.ToString();
        }

        private void OnBack()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
        }
    }
}
