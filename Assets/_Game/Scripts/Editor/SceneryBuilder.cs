using System.Linq;
using CandyKart.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Wires the 3D-rendered scenery (Tools/world3d) into the game: the three backdrop mountain
    /// ranges in Game.unity and the roadside tree prefab with its variants. Safe to re-run.
    ///
    ///   mountain_i_tint -> Hill Far/Mid/Near fill (ZoneDresser tints it per zone)
    ///   mountain_i_top  -> its Outline child (frosting, sprinkles, white rim; never tinted)
    ///   tree_v_base/tint/top -> Lollipop.prefab Stick / Head / Swirl, one variant per v
    ///   sun, cloud / cloud_1 / cloud_2 -> Sun, Cloud A / B / C
    ///   road_tile, kerb_tile, kerb_stripe, grass_tile -> TrackSegment.prefab (tiled)
    ///   decor_* -> Decor.prefab variants, spawned by a second ScenerySpawner tinted from the ground
    ///   (the 3D gate sprites are rewritten in place by finish_props.py, so GateRow needs nothing)
    /// Run it after "Rebuild UI Kit + Screens": that builder re-creates the kerb stripes.
    /// </summary>
    public static class SceneryBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Game.unity";
        private const string PrefabPath = "Assets/_Game/Prefabs/Gameplay/Lollipop.prefab";
        private const string WorldDir = "Assets/_Game/Art/Sprites/World";
        private static readonly string[] HillNames = { "Hill Far", "Hill Mid", "Hill Near" };
        private const int MountainCount = 3;
        private const int TreeCount = 3;
        // Each range gets its own pair of orders, far first, so a far range's frosting never
        // draws over a nearer range's body (they overlap along X).
        private const int HillOrderBase = -906;
        private static readonly string[] CloudNames = { "Cloud A", "Cloud B", "Cloud C" };
        private static readonly string[] CloudSprites = { "cloud", "cloud_1", "cloud_2" };
        private const string TrackSegmentPath = "Assets/_Game/Prefabs/Gameplay/TrackSegment.prefab";
        private const string DecorPrefabPath = "Assets/_Game/Prefabs/Gameplay/Decor.prefab";
        private static readonly string[] TileSprites = { "road_tile", "kerb_tile", "kerb_stripe", "grass_tile" };
        private const int GrassOrder = -196;   // over the flat Ground (-200), under the road (-190)
        // Decor variants; repeats weight the mix (tufts and flowers most common).
        private static readonly string[] DecorVariants =
        {
            "decor_tuft_0", "decor_tuft_1", "decor_tuft_0", "decor_tuft_1", "decor_flowers_0", "decor_flowers_1",
            "decor_flowers_0", "decor_bush_0", "decor_bush_1", "decor_mushroom_0", "decor_gumdrops_0",
        };
        private const int DecorCount = 140;
        private const float DecorSpacing = 0.7f;       // 5 per group -> a patch every 3.5 m, verges alternating
        private const int DecorClusterSize = 5;
        private static readonly Vector2 DecorClusterRadius = new Vector2(1.7f, 1.5f);
        private const float DecorSameKind = 0.7f;
        private static readonly Vector2 DecorSideOffset = new Vector2(0.9f, 22f);
        private static readonly Vector2 DecorScale = new Vector2(0.75f, 1.3f);
        private const float DecorRecycleBehind = 6f;
        private const float DecorGroundShade = 0.8f;

        [MenuItem("Candy Kart/Rebuild Scenery (3D mountains + trees)")]
        public static void Rebuild()
        {
            ImportSettings();
            WireHills();
            WireTreePrefab();
            WireTrackPrefab();
            WireDecorPrefab();
            WireDecorScene();
        }

        public static void RunBatch()
        {
            try { Rebuild(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void ImportSettings()
        {
            AssetDatabase.Refresh();
            for (int i = 0; i < MountainCount; i++)
                foreach (string l in new[] { "tint", "top" }) Import($"{WorldDir}/mountain_{i}_{l}.png");
            for (int v = 0; v < TreeCount; v++)
                foreach (string l in new[] { "base", "tint", "top" }) Import($"{WorldDir}/tree_{v}_{l}.png");
            Import($"{WorldDir}/sun.png");
            foreach (string c in CloudSprites) Import($"{WorldDir}/{c}.png");
            foreach (string t in TileSprites) Import($"{WorldDir}/{t}.png", tiled: true);
            foreach (string d in DecorVariants.Distinct())
                foreach (string l in new[] { "base", "tint", "top" })
                    if (AssetImporter.GetAtPath($"{WorldDir}/{d}_{l}.png") != null) Import($"{WorldDir}/{d}_{l}.png");
            foreach (string g in new[] { "gate_fill", "gate_opening", "gate_stroke" })
                Import($"Assets/_Game/Art/Sprites/Gates/{g}.png");
        }

        /// <summary>Pixels-per-unit and pivot come from the .meta that finish_scenery.py writes.</summary>
        private static void Import(string path, bool tiled = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) throw new System.Exception("[scenery] missing " + path + " - run Tools/world3d/finish_scenery.py");
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;            // seen small and far away: mips keep them clean
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            if (tiled)
            {
                // SpriteRenderer tiling needs a full-rect mesh; the ground is seen at a grazing angle.
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
            }
            ti.SaveAndReimport();
        }

        private static Sprite Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{WorldDir}/{name}.png");
            if (s == null) throw new System.Exception("[scenery] no sprite " + name);
            return s;
        }

        private static void WireHills()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var all = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < HillNames.Length; i++)
            {
                SpriteRenderer fill = all.FirstOrDefault(r => r.name == HillNames[i]);
                if (fill == null) throw new System.Exception("[scenery] no " + HillNames[i] + " in Game.unity");
                Transform outline = fill.transform.Find("Outline");
                if (outline == null || !outline.TryGetComponent(out SpriteRenderer top))
                    throw new System.Exception("[scenery] " + HillNames[i] + " has no Outline renderer");

                int m = i % MountainCount;
                fill.sprite = Load($"mountain_{m}_tint");
                fill.sortingOrder = HillOrderBase + i * 2;
                top.sprite = Load($"mountain_{m}_top");
                top.color = Color.white;
                top.sortingOrder = HillOrderBase + i * 2 + 1;
                top.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                top.transform.localScale = Vector3.one;
                EditorUtility.SetDirty(fill);
                EditorUtility.SetDirty(top);
            }
            for (int i = 0; i < CloudNames.Length; i++)
            {
                SpriteRenderer cloud = all.FirstOrDefault(r => r.name == CloudNames[i]);
                if (cloud == null) throw new System.Exception("[scenery] no " + CloudNames[i] + " in Game.unity");
                cloud.sprite = Load(CloudSprites[i]);
                EditorUtility.SetDirty(cloud);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[scenery] hills -> mountain_0..2, clouds -> 3 shapes");
        }

        private static void WireTreePrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var item = root.GetComponent<SceneryItem>();
                if (item == null) throw new System.Exception("[scenery] Lollipop.prefab has no SceneryItem");
                var so = new SerializedObject(item);
                var stick = so.FindProperty("stick").objectReferenceValue as SpriteRenderer;
                var head = so.FindProperty("head").objectReferenceValue as SpriteRenderer;
                var swirl = so.FindProperty("swirl").objectReferenceValue as SpriteRenderer;
                if (stick == null || head == null || swirl == null)
                    throw new System.Exception("[scenery] SceneryItem renderers are not wired");

                // All three layers share one canvas and pivot (the trunk's foot): stack them at the root.
                Place(stick, 0, 0.02f);
                Place(head, 1, 0.01f);
                Place(swirl, 2, 0f);
                // One unit per tree: trees sort among themselves by distance, layers inside by order.
                if (!root.TryGetComponent(out SortingGroup group)) group = root.AddComponent<SortingGroup>();
                group.sortingLayerID = stick.sortingLayerID;
                group.sortingOrder = 0;
                Transform ring = root.transform.Find("Ring");
                if (ring != null) ring.gameObject.SetActive(false);   // the 3D canopy has its own rim

                var variants = so.FindProperty("variants");
                variants.arraySize = TreeCount;
                for (int v = 0; v < TreeCount; v++)
                {
                    var e = variants.GetArrayElementAtIndex(v);
                    e.FindPropertyRelative("trunk").objectReferenceValue = Load($"tree_{v}_base");
                    e.FindPropertyRelative("canopy").objectReferenceValue = Load($"tree_{v}_tint");
                    e.FindPropertyRelative("detail").objectReferenceValue = Load($"tree_{v}_top");
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                stick.sprite = Load("tree_0_base");
                head.sprite = Load("tree_0_tint");
                swirl.sprite = Load("tree_0_top");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[scenery] {PrefabPath}: {TreeCount} tree variants");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Sprite TryLoad(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{WorldDir}/{name}.png");

        private static void WireTrackPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(TrackSegmentPath);
            try
            {
                var seg = root.GetComponent<TrackSegment>();
                if (seg == null) throw new System.Exception("[scenery] TrackSegment.prefab has no TrackSegment");
                var so = new SerializedObject(seg);
                var tarmac = so.FindProperty("tarmac").objectReferenceValue as SpriteRenderer;
                if (tarmac == null) throw new System.Exception("[scenery] TrackSegment.tarmac is empty");
                Tile(tarmac, Load("road_tile"));
                foreach (string side in new[] { "Left", "Right" })
                {
                    if (so.FindProperty("kerb" + side).objectReferenceValue is SpriteRenderer kerb) Tile(kerb, Load("kerb_tile"));
                    if (so.FindProperty("kerbStripe" + side).objectReferenceValue is SpriteRenderer stripe)
                    {
                        Tile(stripe, Load("kerb_stripe"));
                        stripe.color = Color.white;
                    }

                    string name = "Grass " + side;
                    Transform existing = root.transform.Find(name);
                    GameObject grass = existing != null ? existing.gameObject : Object.Instantiate(tarmac.gameObject, root.transform);
                    grass.name = name;
                    var sr = grass.GetComponent<SpriteRenderer>();
                    Tile(sr, Load("grass_tile"));
                    sr.sortingOrder = GrassOrder;
                    so.FindProperty("grass" + side).objectReferenceValue = sr;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, TrackSegmentPath);
                Debug.Log("[scenery] TrackSegment: chocolate road, candy kerbs, grass strips");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Tile(SpriteRenderer r, Sprite s)
        {
            Vector2 size = r.size;
            r.sprite = s;
            r.drawMode = SpriteDrawMode.Tiled;
            r.tileMode = SpriteTileMode.Continuous;
            r.size = size;   // TrackSegment.Place sets the real size at run time
        }

        private static void WireDecorPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DecorPrefabPath) == null &&
                !AssetDatabase.CopyAsset(PrefabPath, DecorPrefabPath))
                throw new System.Exception("[scenery] could not create " + DecorPrefabPath);

            GameObject root = PrefabUtility.LoadPrefabContents(DecorPrefabPath);
            try
            {
                root.name = "Decor";
                var item = root.GetComponent<SceneryItem>();
                var so = new SerializedObject(item);
                var variants = so.FindProperty("variants");
                variants.arraySize = DecorVariants.Length;
                for (int v = 0; v < DecorVariants.Length; v++)
                {
                    var e = variants.GetArrayElementAtIndex(v);
                    e.FindPropertyRelative("trunk").objectReferenceValue = TryLoad(DecorVariants[v] + "_base");
                    e.FindPropertyRelative("canopy").objectReferenceValue = TryLoad(DecorVariants[v] + "_tint");
                    e.FindPropertyRelative("detail").objectReferenceValue = TryLoad(DecorVariants[v] + "_top");
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                item.SetVariant(0);
                PrefabUtility.SaveAsPrefabAsset(root, DecorPrefabPath);
                Debug.Log($"[scenery] {DecorPrefabPath}: {DecorVariants.Length} decor variants");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireDecorScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var decorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DecorPrefabPath);
            ScenerySpawner trees = null, decor = null;
            foreach (var sp in Object.FindObjectsByType<ScenerySpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var p = new SerializedObject(sp).FindProperty("lollipopPrefab").objectReferenceValue;
                if (p == treePrefab) trees = sp;
                else if (p == decorPrefab) decor = sp;
            }
            if (trees == null) throw new System.Exception("[scenery] no tree ScenerySpawner in Game.unity");
            var tso = new SerializedObject(trees);
            var treeHolder = tso.FindProperty("holder").objectReferenceValue as Transform;

            if (decor == null)
            {
                var go = new GameObject("Decor Spawner");
                go.transform.SetParent(trees.transform.parent, false);
                decor = go.AddComponent<ScenerySpawner>();
            }
            Transform holderParent = treeHolder != null ? treeHolder.parent : trees.transform;
            Transform holder = holderParent.Find("Decor");
            if (holder == null)
            {
                holder = new GameObject("Decor").transform;
                holder.SetParent(holderParent, false);
            }

            var so = new SerializedObject(decor);
            so.FindProperty("config").objectReferenceValue = tso.FindProperty("config").objectReferenceValue;
            so.FindProperty("track").objectReferenceValue = tso.FindProperty("track").objectReferenceValue;
            so.FindProperty("lollipopPrefab").objectReferenceValue = decorPrefab;
            so.FindProperty("holder").objectReferenceValue = holder;
            so.FindProperty("count").intValue = DecorCount;
            so.FindProperty("spacing").floatValue = DecorSpacing;
            so.FindProperty("sideOffsetRange").vector2Value = DecorSideOffset;
            so.FindProperty("scaleRange").vector2Value = DecorScale;
            so.FindProperty("recycleBehind").floatValue = DecorRecycleBehind;
            so.FindProperty("tintSource").enumValueIndex = (int)ScenerySpawner.TintSource.GroundShade;
            so.FindProperty("groundShade").floatValue = DecorGroundShade;
            so.FindProperty("clusterSize").intValue = DecorClusterSize;
            so.FindProperty("clusterRadius").vector2Value = DecorClusterRadius;
            so.FindProperty("sameVariantChance").floatValue = DecorSameKind;
            so.ApplyModifiedPropertiesWithoutUndo();

            var dresser = Object.FindFirstObjectByType<ZoneDresser>(FindObjectsInactive.Include);
            if (dresser == null) throw new System.Exception("[scenery] no ZoneDresser in Game.unity");
            var dso = new SerializedObject(dresser);
            dso.FindProperty("decor").objectReferenceValue = decor;
            dso.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[scenery] decor spawner: {DecorCount} props under {holder.name}");
        }

        private static void Place(SpriteRenderer r, int order, float z)
        {
            r.transform.localPosition = new Vector3(0f, 0f, z);
            r.transform.localRotation = Quaternion.identity;
            r.transform.localScale = Vector3.one;
            r.sortingOrder = order;
        }
    }
}
