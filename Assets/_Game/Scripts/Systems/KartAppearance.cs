using System;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>What the kart looks like right now: body colour, helmet colour and trail.</summary>
    public readonly struct KartLookData
    {
        /// <summary>False when no catalog is bound: renderers then keep their material's own colours.</summary>
        public readonly bool Known;
        public readonly Color Kart;
        public readonly Color Helmet;
        public readonly ShopCatalog.ItemDef Trail;

        public KartLookData(Color kart, Color helmet, ShopCatalog.ItemDef trail)
        {
            Known = true;
            Kart = kart;
            Helmet = helmet;
            Trail = trail;
        }
    }

    /// <summary>
    /// The one place every kart renderer asks what to look like: the in-game kart, the menu and
    /// game-over heroes, and the shop's live preview. The look is the profile's equipped items,
    /// unless the shop is previewing one. Renderers listen to <see cref="Changed"/>.
    /// </summary>
    public static class KartAppearance
    {
        private static ShopCatalog _catalog;
        private static ShopCatalog.ItemDef _previewKart, _previewDriver, _previewTrail;

        /// <summary>The look changed: something was equipped or previewed, or the save reloaded.</summary>
        public static event Action Changed;

        public static ShopCatalog Catalog => _catalog;

        /// <summary>Called by the GameManager as the scene starts.</summary>
        public static void Bind(ShopCatalog catalog)
        {
            _catalog = catalog;
            SaveSystem.Reloaded -= Refresh;
            SaveSystem.Reloaded += Refresh;
            Refresh();
        }

        /// <summary>The equipped look, with any preview laid over it.</summary>
        public static KartLookData Current
        {
            get
            {
                if (_catalog == null) return default;
                PlayerProfile profile = SaveSystem.Profile;
                ShopCatalog.ItemDef kart = _previewKart ?? Resolve(profile, ShopCategory.Kart);
                ShopCatalog.ItemDef driver = _previewDriver ?? Resolve(profile, ShopCategory.Driver);
                ShopCatalog.ItemDef trail = _previewTrail ?? Resolve(profile, ShopCategory.Trail);
                if (kart == null || driver == null) return default;
                return new KartLookData(kart.primary, driver.primary, trail);
            }
        }

        /// <summary>The look a single item would give, on top of what is equipped (shop cards).</summary>
        public static KartLookData With(ShopCatalog.ItemDef item)
        {
            if (_catalog == null || item == null) return Current;
            PlayerProfile profile = SaveSystem.Profile;
            ShopCatalog.ItemDef kart = item.category == ShopCategory.Kart ? item : Resolve(profile, ShopCategory.Kart);
            ShopCatalog.ItemDef driver = item.category == ShopCategory.Driver ? item : Resolve(profile, ShopCategory.Driver);
            ShopCatalog.ItemDef trail = item.category == ShopCategory.Trail ? item : Resolve(profile, ShopCategory.Trail);
            if (kart == null || driver == null) return default;
            return new KartLookData(kart.primary, driver.primary, trail);
        }

        /// <summary>Shows an item on the kart without equipping it. Pass null to stop.</summary>
        public static void Preview(ShopCatalog.ItemDef item)
        {
            if (item == null) { ClearPreview(); return; }
            switch (item.category)
            {
                case ShopCategory.Kart: _previewKart = item; break;
                case ShopCategory.Driver: _previewDriver = item; break;
                default: _previewTrail = item; break;
            }
            Refresh();
        }

        public static void ClearPreview()
        {
            if (_previewKart == null && _previewDriver == null && _previewTrail == null) return;
            _previewKart = _previewDriver = _previewTrail = null;
            Refresh();
        }

        /// <summary>Tells every renderer to re-read the look (after buying or equipping).</summary>
        public static void Refresh() => Changed?.Invoke();

        private static ShopCatalog.ItemDef Resolve(PlayerProfile profile, ShopCategory category) =>
            _catalog.Find(profile.EquippedId(category)) ?? _catalog.Find(StarterItems.For(category));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _catalog = null;
            _previewKart = _previewDriver = _previewTrail = null;
            Changed = null;
        }
    }
}
