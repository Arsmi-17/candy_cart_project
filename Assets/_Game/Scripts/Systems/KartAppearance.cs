using System;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>What the kart looks like right now: body (shape), paint colour, helmet colour and trail.</summary>
    public readonly struct KartLookData
    {
        /// <summary>False when no catalog is bound: renderers then keep their material's own colours.</summary>
        public readonly bool Known;
        /// <summary>The kart body item (its id picks the art, e.g. body_scooter). Null = the starter tub.</summary>
        public readonly ShopCatalog.ItemDef Body;
        public readonly Color Kart;
        public readonly Color Helmet;
        public readonly ShopCatalog.ItemDef Trail;

        public KartLookData(ShopCatalog.ItemDef body, Color kart, Color helmet, ShopCatalog.ItemDef trail)
        {
            Known = true;
            Body = body;
            Kart = kart;
            Helmet = helmet;
            Trail = trail;
        }

        public string BodyId => Body != null ? Body.id : StarterItems.Kart;
    }

    /// <summary>
    /// The one place every kart renderer asks what to look like: the in-game kart, the menu and
    /// game-over heroes, and the shop's live preview. The look is the profile's equipped items,
    /// unless the shop is previewing one. Renderers listen to <see cref="Changed"/>.
    /// </summary>
    public static class KartAppearance
    {
        private static ShopCatalog _catalog;
        private static ShopCatalog.ItemDef _previewBody, _previewPaint, _previewDriver, _previewTrail;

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
                return Look(_previewBody ?? Resolve(profile, ShopCategory.Kart),
                            _previewPaint ?? Resolve(profile, ShopCategory.Paint),
                            _previewDriver ?? Resolve(profile, ShopCategory.Driver),
                            _previewTrail ?? Resolve(profile, ShopCategory.Trail));
            }
        }

        /// <summary>The look a single item would give, on top of what is equipped (shop cards).</summary>
        public static KartLookData With(ShopCatalog.ItemDef item)
        {
            if (_catalog == null || item == null) return Current;
            PlayerProfile profile = SaveSystem.Profile;
            ShopCatalog.ItemDef Pick(ShopCategory c) => item.category == c ? item : Resolve(profile, c);
            return Look(Pick(ShopCategory.Kart), Pick(ShopCategory.Paint), Pick(ShopCategory.Driver), Pick(ShopCategory.Trail));
        }

        /// <summary>
        /// A Party seat's look: the body it picked, the profile's equipped paint and trail, and the
        /// seat's helmet colour. Unknown (default) until a catalog is bound.
        /// </summary>
        public static KartLookData For(PlayerProfile profile, string bodyId, Color helmet)
        {
            if (_catalog == null) return default;
            profile ??= new PlayerProfile();
            ShopCatalog.ItemDef paint = Resolve(profile, ShopCategory.Paint);
            return new KartLookData(_catalog.Find(bodyId), paint != null ? paint.primary : Color.white, helmet,
                                    Resolve(profile, ShopCategory.Trail));
        }

        /// <summary>The equipped body: the perk a run plays with (never the shop's preview).</summary>
        public static ShopCatalog.ItemDef EquippedBody =>
            _catalog == null ? null : Resolve(SaveSystem.Profile, ShopCategory.Kart);

        private static KartLookData Look(ShopCatalog.ItemDef body, ShopCatalog.ItemDef paint,
                                         ShopCatalog.ItemDef driver, ShopCatalog.ItemDef trail)
        {
            if (paint == null || driver == null) return default;
            return new KartLookData(body, paint.primary, driver.primary, trail);
        }

        /// <summary>Shows an item on the kart without equipping it. Pass null to stop.</summary>
        public static void Preview(ShopCatalog.ItemDef item)
        {
            if (item == null) { ClearPreview(); return; }
            switch (item.category)
            {
                case ShopCategory.Kart: _previewBody = item; break;
                case ShopCategory.Paint: _previewPaint = item; break;
                case ShopCategory.Driver: _previewDriver = item; break;
                default: _previewTrail = item; break;
            }
            Refresh();
        }

        public static void ClearPreview()
        {
            if (_previewBody == null && _previewPaint == null && _previewDriver == null && _previewTrail == null) return;
            _previewBody = _previewPaint = _previewDriver = _previewTrail = null;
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
            _previewBody = _previewPaint = _previewDriver = _previewTrail = null;
            Changed = null;
        }
    }
}
