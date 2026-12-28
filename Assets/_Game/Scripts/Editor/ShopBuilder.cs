using System;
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
    ///                                   (prices are tuned in the inspector after that)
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

        // Upgrade ladder shared by the four timed power-ups: price and the share of the base
        // duration each level adds (level 5 = +60%).
        private static readonly int[] UpgradePrices = { 250, 500, 1000, 2000, 4000 };
        private static readonly float[] UpgradeShare = { 0.10f, 0.20f, 0.30f, 0.45f, 0.60f };

        [MenuItem("Candy Kart/Rebuild Shop Data", priority = 33)]
        public static void Rebuild()
        {
            EnsureCatalog();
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
                // Karts: recolours of the classic body. Primary = body, secondary = trim.
                Kart(StarterItems.Kart, "CANDY CLASSIC", "The original. Bubblegum pink, built for speed.", 0, 1, "#FF4D8D", "#FF8FBE"),
                Kart("kart_sky", "SKY SCOOTER", "A breezy blue scooter with a lemon trim.", 500, 1, "#2EC5FF", "#FFC53D"),
                Kart("kart_minty", "MINT RACER", "Cool as a fresh mint, quick as a sneeze.", 500, 1, "#43D9AD", "#FF4D8D"),
                Kart("kart_berry", "BERRY BUGGY", "Sunny yellow with a strawberry stripe.", 800, 2, "#FFC53D", "#FF4D8D"),
                Kart("kart_mochi", "MOCHI MAX", "Soft lilac, squishy bumpers, serious attitude.", 1000, 5, "#A592FF", "#FF8FBE"),
                Kart("kart_plum", "PLUM POD", "Deep plum with a gold streak. Fancy.", 1500, 8, "#7B61FF", "#FFD43B"),
                Kart("kart_licorice", "LICORICE LUXE", "Black licorice and cherry. For the pros.", 2500, 12, "#2B2540", "#FF4D8D"),
                new ShopCatalog.ItemDef
                {
                    id = "kart_sugarstar", displayName = "SUGAR STAR", category = ShopCategory.Kart,
                    description = "Spun from sugar glass. Only from the Day-7 calendar chest.",
                    source = UnlockSource.Calendar, unlockLevel = 1, primary = Hex("#FFF8EC"), secondary = Hex("#FFD43B"),
                },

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

            AssetDatabase.CreateAsset(catalog, CatalogPath);
            Debug.Log("[shop] created " + CatalogPath);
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

        private static ShopCatalog.ItemDef Kart(string id, string name, string text, int price, int level, string body, string trim) =>
            Item(id, name, text, ShopCategory.Kart, price, level, body, trim);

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
