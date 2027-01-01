using System;
using System.Linq;
using CandyKart.Core;
using CandyKart.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds what the shop needs outside its screen. Safe to re-run.
    ///
    ///   Data/Config/ShopCatalog.asset   created with the launch content if missing; never overwritten
    ///                                   (prices are tuned in the inspector after that). Trail
    ///                                   particles are filled into any trail that has none.
    ///   Art/Sprites/World/fx_trail_*.png  import settings (Tools/make_trail_sprites.py draws them)
    ///   Game.unity                      GameManager.shopCatalog
    ///
    /// Launch content (Docs/PRODUCTION_PLAN.md 5, Docs/ECONOMY.md): recolours only for now. New kart
    /// bodies, hats and the trail effects come with the tintable render pipeline (M2 part 2).
    /// </summary>
    public static class ShopBuilder
    {
        private const string Root = "Assets/_Game";
        private const string CatalogPath = Root + "/Data/Config/ShopCatalog.asset";
        private const string PowerUpSetPath = Root + "/Data/Config/PowerUpSet.asset";
        private const string ScenePath = Root + "/Scenes/Game.unity";
        private const string WorldSprites = Root + "/Art/Sprites/World";

        // Trail id -> particle sprite (fx_trail_<name>.png; "puff" is the starter's fx_puff.png).
        private static readonly (string id, string particle, bool rainbow)[] TrailParticles =
        {
            (StarterItems.Trail, "fx_puff", false),
            ("trail_sprinkles", "fx_trail_sprinkle", false),
            ("trail_bubbles", "fx_trail_bubble", false),
            ("trail_stars", "fx_trail_star", false),
            ("trail_hearts", "fx_trail_heart", false),
            ("trail_rainbow", "fx_trail_sprinkle", true),
            ("trail_licorice", "fx_puff", false),
            ("trail_goldsprinkles", "fx_trail_sprinkle", false),
            ("trail_heartcomet", "fx_trail_heart", false),
        };

        // Upgrade ladder shared by the four timed power-ups: price and the share of the base
        // duration each level adds (level 5 = +60%).
        private static readonly int[] UpgradePrices = { 250, 500, 1000, 2000, 4000 };
        private static readonly float[] UpgradeShare = { 0.10f, 0.20f, 0.30f, 0.45f, 0.60f };

        [MenuItem("Candy Kart/Rebuild Shop Data", priority = 33)]
        public static void Rebuild()
        {
            ImportParticles();
            EnsureCatalog();
            MigrateToBodies();
            AppendExclusives();
            FillTrailParticles();
            AssetDatabase.SaveAssets();
            WireScene();
        }

        public static void RunBatch()
        {
            try { Rebuild(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // --- data -------------------------------------------------------------------

        private static void EnsureCatalog()
        {
            if (AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath) != null) return;

            var catalog = ScriptableObject.CreateInstance<ShopCatalog>();
            catalog.SetContent(new[]
            {
                // Kart bodies (shape + perk) and paints (colours, shared by every body): Bodies() / Paints().
                // Drivers: helmet tints. Primary = helmet, secondary = stripe.
                Driver(StarterItems.Driver, "MINTY", "The mascot. Never seen without the mint helmet.", 0, 1, "#43D9AD"),
                Driver("driver_berry", "BERRY", "Strawberry helmet, strawberry mood.", 400, 1, "#FF4D8D"),
                Driver("driver_splash", "SPLASH", "Blue raspberry, cool head.", 600, 2, "#2EC5FF"),
                Driver("driver_sunny", "SUNNY", "Lemon drop helmet. Shines on sunny days.", 900, 3, "#FFD43B"),
                Driver("driver_grape", "GRAPE", "Grape soda helmet with extra fizz.", 1400, 6, "#A592FF"),
                Driver("driver_cocoa", "COCOA", "Hot chocolate helmet. Very cosy.", 2000, 10, "#8B5A3C"),

                // Trails: what the kart leaves behind. Primary / secondary = particle colours.
                Trail(StarterItems.Trail, "PUFFS", "Little clouds of candy floss.", 0, 1, "#FFF8EC", "#FFE3EE"),
                Trail("trail_sprinkles", "SPRINKLES", "A rainbow of sprinkles bouncing off the road.", 600, 1, "#FF4D8D", "#43D9AD"),
                Trail("trail_bubbles", "BUBBLES", "Bubblegum bubbles that pop behind you.", 900, 2, "#FF8FBE", "#FFFFFF"),
                Trail("trail_stars", "STARS", "Sparkly sugar stars.", 1200, 4, "#FFD43B", "#FFF8EC"),
                Trail("trail_hearts", "HEARTS", "Candy hearts. Lots of love.", 1600, 6, "#FF4D8D", "#FF8FBE"),
                Trail("trail_rainbow", "RAINBOW", "A ribbon of every flavour at once.", 2400, 10, "#2EC5FF", "#FFD43B"),
                Trail("trail_licorice", "LICORICE SMOKE", "Dark, swirly and a bit mysterious.", 3000, 15, "#2B2540", "#7B61FF"),
            }, Boosts());
            catalog.SetContent(Bodies().Concat(Paints()).Concat(catalog.Items).ToArray(), catalog.Boosts.ToArray());

            AssetDatabase.CreateAsset(catalog, CatalogPath);
            Debug.Log("[shop] created " + CatalogPath);
        }

        /// <summary>
        /// The kart bodies (Docs/superpowers/specs/2026-12-28-kart-bodies-design.md). Primary is the
        /// card's backdrop. Perks never touch points.
        /// </summary>
        private static ShopCatalog.ItemDef[] Bodies() => new[]
        {
            Body(StarterItems.Kart, "CANDY CLASSIC", "The original bath-toy tub. Easy to drive, easy to love.", 0, 1,
                KartPerk.None, 1f, "ALL-ROUNDER", "The original. No perk, no fuss.", "#FF8FBE"),
            Body("body_scooter", "SKY SCOOTER", "Slim, quick and a little bit wobbly.", 500, 1,
                KartPerk.MagnetLonger, 1.3f, "GUMDROP GRABBER", "Coin Magnet lasts 30% longer.", "#2EC5FF"),
            Body("body_buggy", "BERRY BUGGY", "Balloon tyres and roll bars. Built for treasure.", 800, 2,
                KartPerk.CoinBonus, 1.1f, "TREASURE HUNTER", "+10% coins from gates and gumdrops.", "#FFC53D"),
            Body("body_pod", "MOCHI POD", "A squishy egg on wheels, bumper all round.", 1000, 5,
                KartPerk.StartShield, 1f, "BUBBLE GUARD", "Every run starts with a Sprinkle Shield up.", "#A592FF"),
            Body("body_luxe", "LICORICE LUXE", "Long, low and winged. For the pros.", 2500, 12,
                KartPerk.PowerUpLonger, 1.2f, "SWEET TOOTH", "Every power-up lasts 20% longer.", "#7B61FF"),
        };

        /// <summary>Paints keep the old kart ids (and colours): saves that owned a kart own its paint.</summary>
        private static readonly (string id, string name, string text, int price, int level)[] PaintNames =
        {
            (StarterItems.Paint, "CANDY PINK", "Bubblegum pink. The classic.", 0, 1),
            ("kart_sky", "SKY BLUE", "A breezy blue with a lemon trim.", 300, 1),
            ("kart_minty", "MINT", "Cool as a fresh mint.", 300, 1),
            ("kart_berry", "SUNNY", "Sunny yellow with a strawberry stripe.", 400, 2),
            ("kart_mochi", "MOCHI LILAC", "Soft lilac, serious attitude.", 500, 5),
            ("kart_plum", "PLUM", "Deep plum with a gold streak. Fancy.", 700, 8),
            ("kart_licorice", "LICORICE", "Black licorice and cherry.", 1200, 12),
            ("kart_sugarstar", "SUGAR STAR", "Spun from sugar glass. Only from the Day-7 calendar chest.", 0, 1),
        };

        private static ShopCatalog.ItemDef[] Paints()
        {
            var colours = new System.Collections.Generic.Dictionary<string, (string, string)>
            {
                [StarterItems.Paint] = ("#FF4D8D", "#FF8FBE"), ["kart_sky"] = ("#2EC5FF", "#FFC53D"),
                ["kart_minty"] = ("#43D9AD", "#FF4D8D"), ["kart_berry"] = ("#FFC53D", "#FF4D8D"),
                ["kart_mochi"] = ("#A592FF", "#FF8FBE"), ["kart_plum"] = ("#7B61FF", "#FFD43B"),
                ["kart_licorice"] = ("#2B2540", "#FF4D8D"), ["kart_sugarstar"] = ("#FFE08A", "#FFD43B"),
            };
            return PaintNames.Select(p =>
            {
                ShopCatalog.ItemDef item = Item(p.id, p.name, p.text, ShopCategory.Paint, p.price, p.level,
                    colours[p.id].Item1, colours[p.id].Item2);
                if (p.id == "kart_sugarstar") item.source = UnlockSource.Calendar;
                return item;
            }).ToArray();
        }

        /// <summary>
        /// Catalogs made before kart bodies: the old kart items become paints (ids, colours and
        /// sources kept; names and prices from PaintNames) and the bodies are added in front.
        /// </summary>
        private static void MigrateToBodies()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null || catalog.Find(StarterItems.Kart) != null) return;
            foreach (var p in PaintNames)
            {
                ShopCatalog.ItemDef item = catalog.Find(p.id);
                if (item == null) continue;
                item.category = ShopCategory.Paint;
                item.displayName = p.name;
                item.description = p.text;
                item.price = p.price;
                item.unlockLevel = p.level;
            }
            catalog.SetContent(Bodies().Concat(catalog.Items).ToArray(), catalog.Boosts.ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[shop] catalog moved to kart bodies + paints");
        }

        /// <summary>
        /// The Day-7 chest's exclusives (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md).
        /// Appended to an existing catalog where missing; never sold for coins. Sugar Star is in Paints().
        /// </summary>
        private static ShopCatalog.ItemDef[] Exclusives()
        {
            const string only = " Only from the Day-7 calendar chest.";
            ShopCatalog.ItemDef[] items =
            {
                Item("kart_cottoncloud", "COTTON CLOUD", "Soft as spun sugar, cool as the sky." + only, ShopCategory.Paint, 0, 1, "#F4F1FF", "#9AD8FF"),
                Item("kart_midnightmint", "MIDNIGHT MINT", "Mint under moonlight." + only, ShopCategory.Paint, 0, 1, "#1F2A44", "#43D9AD"),
                Driver("driver_goldfoil", "GOLD FOIL", "Wrapped like the best chocolate in the box." + only, 0, 1, "#E8B931"),
                Driver("driver_bubblegum", "BUBBLEGUM POP", "Blows a bubble at every gate." + only, 0, 1, "#FF9ED2"),
                Driver("driver_starlight", "STARLIGHT", "A helmet full of night sky." + only, 0, 1, "#C9D7FF"),
                Trail("trail_goldsprinkles", "GOLDEN SPRINKLES", "Sprinkles dipped in gold." + only, 0, 1, "#FFD43B", "#E8B931"),
                Trail("trail_heartcomet", "HEART COMET", "A comet tail of candy hearts." + only, 0, 1, "#FF4D8D", "#FFD43B"),
            };
            foreach (ShopCatalog.ItemDef item in items) item.source = UnlockSource.Calendar;
            return items;
        }

        private static void AppendExclusives()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null) return;
            ShopCatalog.ItemDef[] missing = Exclusives().Where(e => catalog.Find(e.id) == null).ToArray();
            Debug.Log($"[shop] calendar exclusives added: {missing.Length}");
            if (missing.Length == 0) return;
            catalog.SetContent(catalog.Items.Concat(missing).ToArray(), catalog.Boosts.ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        private static ShopCatalog.ItemDef Body(string id, string name, string text, int price, int level,
            KartPerk perk, float value, string perkName, string perkLine, string backdrop)
        {
            ShopCatalog.ItemDef item = Item(id, name, text, ShopCategory.Kart, price, level, backdrop, "#FFF8EC");
            item.perk = perk;
            item.perkValue = value;
            item.perkName = perkName;
            item.perkLine = perkLine;
            return item;
        }

        private static void ImportParticles()
        {
            AssetDatabase.Refresh();
            foreach (var (_, particle, _) in TrailParticles)
            {
                string path = $"{WorldSprites}/{particle}.png";
                if (particle == "fx_puff" || !(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = 128f;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }

        /// <summary>Gives each launch trail its particle, where the catalog has none yet.</summary>
        private static void FillTrailParticles()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null) return;
            int filled = 0;
            foreach (var (id, particle, rainbow) in TrailParticles)
            {
                ShopCatalog.ItemDef item = catalog.Find(id);
                if (item == null || item.particle != null) continue;
                item.particle = AssetDatabase.LoadAssetAtPath<Sprite>($"{WorldSprites}/{particle}.png");
                if (item.particle == null) { Debug.LogWarning($"[shop] no {particle}.png for {id}"); continue; }
                item.rainbow = rainbow;
                filled++;
            }
            if (filled == 0) return;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[shop] trail particles filled in: {filled}");
        }

        private static ShopCatalog.BoostDef[] Boosts()
        {
            var set = AssetDatabase.LoadAssetAtPath<PowerUpSet>(PowerUpSetPath);
            ShopCatalog.BoostDef Boost(PowerUpKind kind, string name, float fallbackSeconds)
            {
                PowerUpSet.PowerUpDef def = set != null ? set.Find(kind) : null;
                float baseSeconds = def != null && def.duration > 0f ? def.duration : fallbackSeconds;
                var bonus = new float[UpgradeShare.Length];
                for (int i = 0; i < bonus.Length; i++)
                    bonus[i] = Mathf.Max(0.5f, Mathf.Round(baseSeconds * UpgradeShare[i] * 2f) / 2f);   // half seconds
                return new ShopCatalog.BoostDef
                {
                    kind = kind, displayName = name, prices = (int[])UpgradePrices.Clone(), bonusSeconds = bonus,
                };
            }

            return new[]
            {
                Boost(PowerUpKind.Taffy, "TAFFY TIME", 8f),
                Boost(PowerUpKind.Magnet, "COIN MAGNET", 10f),
                Boost(PowerUpKind.Double, "DOUBLE COINS", 15f),
                Boost(PowerUpKind.Specs, "TRUTH SPECS", 8f),
            };
        }

        private static ShopCatalog.ItemDef Driver(string id, string name, string text, int price, int level, string helmet) =>
            Item(id, name, text, ShopCategory.Driver, price, level, helmet, "#FFF8EC");

        private static ShopCatalog.ItemDef Trail(string id, string name, string text, int price, int level, string a, string b) =>
            Item(id, name, text, ShopCategory.Trail, price, level, a, b);

        private static ShopCatalog.ItemDef Item(string id, string name, string text, ShopCategory category,
            int price, int level, string primary, string secondary) => new ShopCatalog.ItemDef
        {
            id = id, displayName = name, description = text, category = category, source = UnlockSource.Shop,
            price = price, unlockLevel = level, primary = Hex(primary), secondary = Hex(secondary),
        };

        private static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        // --- scene ------------------------------------------------------------------

        private static void WireScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Load by path after the scene is open: an asset created earlier in this call can be
            // unloaded by OpenScene, and a reference to it would then save as empty (fileID 0).
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(CatalogPath);
            if (catalog == null) throw new Exception("[shop] ShopCatalog did not save");

            var game = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            if (game == null) throw new Exception("[shop] no GameManager in Game.unity");
            var gso = new SerializedObject(game);
            gso.FindProperty("shopCatalog").objectReferenceValue = catalog;
            gso.ApplyModifiedPropertiesWithoutUndo();
            if (new SerializedObject(game).FindProperty("shopCatalog").objectReferenceValue == null)
                throw new Exception("[shop] GameManager.shopCatalog did not stick");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[shop] scene wired: GameManager.shopCatalog");
        }
    }
}
