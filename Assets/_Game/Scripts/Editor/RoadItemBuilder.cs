using System.Linq;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds everything the power-ups need outside the HUD (the HUD column is built by
    /// UIKitBuilder with the rest of the screens). Safe to re-run.
    ///
    ///   Art/Sprites/Pickups/*.png      import settings (Tools/make_powerup_sprites.py draws them)
    ///   Data/Config/PowerUpSet.asset   created with the five power-ups if missing; never overwritten
    ///   Prefabs/Gameplay/RoadItem.prefab  shadow + floating body/top, under a SortingGroup
    ///   GateRow.prefab                 gets a SortingGroup, so rows and road items sort by distance
    ///   Game.unity                     Road Item Spawner beside the row spawner, its holder in the
    ///                                  Gates root, GameManager.powerUpSet, and the kart's Shield Bubble
    ///
    /// Order: Rebuild UI Kit + Screens, Rebuild Scenery, then this.
    /// </summary>
    public static class RoadItemBuilder
    {
        private const string Root = "Assets/_Game";
        private const string PickupDir = Root + "/Art/Sprites/Pickups";
        private const string SetPath = Root + "/Data/Config/PowerUpSet.asset";
        private const string ThemePath = Root + "/Data/Config/UITheme.asset";
        private const string PalettePath = Root + "/Data/Colors/CandyColorPalette.asset";
        private const string PrefabPath = Root + "/Prefabs/Gameplay/RoadItem.prefab";
        private const string GateRowPath = Root + "/Prefabs/Gameplay/GateRow.prefab";
        private const string ScenePath = Root + "/Scenes/Game.unity";

        // Sprites are drawn 256 px across; at 256 ppu a badge is one world unit before scaling.
        private const float PixelsPerUnit = 256f;
        private const int BubbleOrder = 21;   // just over the kart art (20), under the bursts (40)

        [MenuItem("Candy Kart/Rebuild Power-Ups + Road Items")]
        public static void Rebuild()
        {
            ImportSprites();
            EnsureSet();
            BuildPrefab();
            GroupGateRow();
            AssetDatabase.SaveAssets();
            WireScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[pickups] power-ups and road items rebuilt");
        }

        public static void RunBatch()
        {
            try { Rebuild(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // --- sprites ----------------------------------------------------------------

        private static void ImportSprites()
        {
            AssetDatabase.Refresh();
            foreach (string name in new[] { "powerup_shield", "powerup_taffy", "powerup_magnet", "powerup_double",
                         "powerup_specs", "gumdrop_tint", "gumdrop_top", "fx_shield_bubble", "fx_pickup_shadow" })
            {
                string path = $"{PickupDir}/{name}.png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) throw new System.Exception($"[pickups] missing {path} - run python Tools/make_powerup_sprites.py");
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = PixelsPerUnit;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;   // seen small and far down the road, and big on the HUD
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.maxTextureSize = 256;
                ti.SaveAndReimport();
            }
        }

        private static Sprite Spr(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{PickupDir}/{name}.png");
            if (s == null) throw new System.Exception("[pickups] no sprite " + name);
            return s;
        }

        // --- data -------------------------------------------------------------------

        private static PowerUpSet EnsureSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<PowerUpSet>(SetPath);
            if (set != null) return set;   // tuned in the inspector since: leave it alone

            var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            Color C(System.Func<UITheme, Color> pick, Color fallback) => theme != null ? pick(theme) : fallback;

            set = ScriptableObject.CreateInstance<PowerUpSet>();
            set.SetPowerUps(new[]
            {
                Def(PowerUpKind.Shield, "SHIELD!", "powerup_shield", C(t => t.Bubblegum, new Color(1f, 0.56f, 0.75f)), 0f, 1.2f, 0),
                Def(PowerUpKind.Taffy, "TAFFY TIME!", "powerup_taffy", C(t => t.Mint, new Color(0.26f, 0.85f, 0.68f)), 8f, 1f, 0),
                Def(PowerUpKind.Magnet, "MAGNET!", "powerup_magnet", C(t => t.Aqua, new Color(0.18f, 0.77f, 1f)), 10f, 1f, 0),
                Def(PowerUpKind.Double, "DOUBLE COINS!", "powerup_double", C(t => t.Sunshine, new Color(1f, 0.83f, 0.23f)), 15f, 1f, 0),
                // Truth Specs only helps once the ink lies, so it waits a little longer.
                Def(PowerUpKind.Specs, "TRUTH SPECS!", "powerup_specs", C(t => t.Lilac, new Color(0.65f, 0.57f, 1f)), 8f, 0.8f, 10),
            });
            AssetDatabase.CreateAsset(set, SetPath);
            Debug.Log("[pickups] created " + SetPath);
            return set;
        }

        private static PowerUpSet.PowerUpDef Def(PowerUpKind kind, string shout, string icon, Color colour,
            float seconds, float weight, int fromGates) => new PowerUpSet.PowerUpDef
        {
            kind = kind, shout = shout, icon = Spr(icon), colour = colour,
            duration = seconds, weight = weight, fromGates = fromGates,
        };

        // --- prefab -----------------------------------------------------------------

        private static GameObject BuildPrefab()
        {
            var root = new GameObject("RoadItem");
            try
            {
                var group = root.AddComponent<SortingGroup>();
                group.sortingOrder = 0;   // same as GateRow and the roadside props: sorted by distance

                // The shadow lies flat on the road; the floater stands up like every other prop.
                var shadow = Child(root.transform, "Shadow", Spr("fx_pickup_shadow"), 0);
                shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                shadow.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                shadow.transform.localScale = Vector3.one * 0.8f;

                var floater = new GameObject("Floater").transform;
                floater.SetParent(root.transform, false);
                var body = Child(floater, "Body", Spr("powerup_shield"), 1);
                var top = Child(floater, "Top", Spr("gumdrop_top"), 2);
                top.transform.localPosition = new Vector3(0f, 0f, -0.005f);

                var item = root.AddComponent<RoadItem>();
                var so = new SerializedObject(item);
                so.FindProperty("body").objectReferenceValue = body;
                so.FindProperty("top").objectReferenceValue = top;
                so.FindProperty("shadow").objectReferenceValue = shadow;
                so.FindProperty("floater").objectReferenceValue = floater;
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[pickups] " + PrefabPath);
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static SpriteRenderer Child(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private static void GroupGateRow()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(GateRowPath);
            try
            {
                if (!contents.TryGetComponent(out SortingGroup group)) group = contents.AddComponent<SortingGroup>();
                group.sortingOrder = 0;
                PrefabUtility.SaveAsPrefabAsset(contents, GateRowPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // --- scene ------------------------------------------------------------------

        private static void WireScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Load by path after the scene is open. Objects created earlier in this call can be
            // unloaded by OpenScene, and a reference to one then saves as empty (fileID 0).
            var set = AssetDatabase.LoadAssetAtPath<PowerUpSet>(SetPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (set == null || prefab == null) throw new System.Exception("[pickups] PowerUpSet or RoadItem prefab did not save");

            var rows = Object.FindFirstObjectByType<GateRowSpawner>(FindObjectsInactive.Include);
            if (rows == null) throw new System.Exception("[pickups] no GateRowSpawner in Game.unity");
            var rso = new SerializedObject(rows);
            var rowHolder = rso.FindProperty("rowHolder").objectReferenceValue as Transform;
            if (rowHolder == null) throw new System.Exception("[pickups] GateRowSpawner.rowHolder is empty");

            // The items live in the same widened root as the rows, so they line up with the lanes.
            Transform holder = rowHolder.Find("Road Items");
            if (holder == null)
            {
                holder = new GameObject("Road Items").transform;
                holder.SetParent(rowHolder, false);
            }

            RoadItemSpawner spawner = Object.FindFirstObjectByType<RoadItemSpawner>(FindObjectsInactive.Include);
            if (spawner == null)
            {
                var go = new GameObject("Road Item Spawner");
                go.transform.SetParent(rows.transform.parent, false);
                spawner = go.AddComponent<RoadItemSpawner>();
            }
            var so = new SerializedObject(spawner);
            so.FindProperty("config").objectReferenceValue = rso.FindProperty("config").objectReferenceValue;
            so.FindProperty("set").objectReferenceValue = set;
            so.FindProperty("palette").objectReferenceValue =
                rso.FindProperty("palette").objectReferenceValue ?? AssetDatabase.LoadAssetAtPath<CandyColorPalette>(PalettePath);
            so.FindProperty("rows").objectReferenceValue = rows;
            so.FindProperty("track").objectReferenceValue = rso.FindProperty("track").objectReferenceValue;
            so.FindProperty("itemPrefab").objectReferenceValue = prefab;
            so.FindProperty("holder").objectReferenceValue = holder;
            so.FindProperty("gumdropTint").objectReferenceValue = Spr("gumdrop_tint");
            so.FindProperty("gumdropTop").objectReferenceValue = Spr("gumdrop_top");
            so.ApplyModifiedPropertiesWithoutUndo();

            var game = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            if (game == null) throw new System.Exception("[pickups] no GameManager in Game.unity");
            var gso = new SerializedObject(game);
            gso.FindProperty("powerUpSet").objectReferenceValue = set;
            gso.ApplyModifiedPropertiesWithoutUndo();
            if (new SerializedObject(spawner).FindProperty("set").objectReferenceValue == null)
                throw new System.Exception("[pickups] spawner.set did not stick");

            WireShieldBubble();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[pickups] scene wired: spawner, holder under " + rowHolder.name + ", shield bubble");
        }

        /// <summary>A bubble sized from the kart's own art, so it fits whatever kart is drawn.</summary>
        private static void WireShieldBubble()
        {
            var kart = Object.FindFirstObjectByType<KartController>(FindObjectsInactive.Include);
            if (kart == null) throw new System.Exception("[pickups] no KartController in Game.unity");

            Transform bubble = kart.transform.Find("Shield Bubble");
            if (bubble == null)
            {
                bubble = new GameObject("Shield Bubble").transform;
                bubble.SetParent(kart.transform, false);
            }
            if (!bubble.TryGetComponent(out SpriteRenderer sr)) sr = bubble.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = Spr("fx_shield_bubble");
            sr.sortingOrder = BubbleOrder;

            // Measure the kart's art (not its road shadow, not this bubble, not the stun stars).
            var parts = kart.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r != sr && r.sprite != null && r.sortingOrder >= 0 && r.name != "Shadow" &&
                            !r.name.StartsWith("Star") && !r.name.StartsWith("Puff"))
                .ToArray();
            // The kart's body art is called "Art"; prefer it over everything else when it is there.
            SpriteRenderer[] art = parts.Where(r => r.name == "Art").ToArray();
            if (art.Length > 0) parts = art;
            Bounds b = parts.Length > 0 ? parts[0].bounds : new Bounds(kart.transform.position, Vector3.one * 2f);
            foreach (var r in parts) b.Encapsulate(r.bounds);

            float diameter = Mathf.Max(b.size.x, b.size.y) * 1.12f;
            float spriteSize = sr.sprite.bounds.size.x;
            Vector3 lossy = kart.transform.lossyScale;
            float scale = diameter / Mathf.Max(0.01f, spriteSize * Mathf.Max(0.0001f, lossy.x));
            bubble.localScale = Vector3.one * scale;
            Vector3 local = kart.transform.InverseTransformPoint(b.center);
            bubble.localPosition = new Vector3(0f, local.y, local.z - 0.05f);
            bubble.localRotation = Quaternion.identity;

            var kso = new SerializedObject(kart);
            kso.FindProperty("shieldBubble").objectReferenceValue = bubble.gameObject;
            kso.ApplyModifiedPropertiesWithoutUndo();
            bubble.gameObject.SetActive(false);
        }
    }
}
