using System.Collections.Generic;
using System.IO;
using CandyKart.Daily;
using CandyKart.Data;
using CandyKart.Gameplay;
using CandyKart.UI;
using CandyKart.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds the Sticker Pop component library as prefabs (Assets/_Game/Prefabs/UI) from
    /// <see cref="UIKitSpec"/> + <see cref="UITheme"/>, then rebuilds every screen in Game.unity
    /// out of instances of those prefabs and rewires the screen scripts.
    ///
    /// One library, used everywhere: a screen never draws its own button, pill or panel - it places
    /// a kit prefab and changes its words, icon and fill. Re-run after changing the spec asset:
    /// Candy Kart > Rebuild UI Kit + Screens, or in batchmode
    /// -executeMethod CandyKart.EditorTools.UIKitBuilder.RunBatch.
    /// </summary>
    public static partial class UIKitBuilder
    {
        private const string Root = "Assets/_Game";
        private const string PrefabDir = Root + "/Prefabs/UI";
        private const string GameScene = Root + "/Scenes/Game.unity";
        private const string SpecPath = Root + "/Data/Config/UIKitSpec.asset";
        private const string ThemePath = Root + "/Data/Config/UITheme.asset";
        private const string GateRowPath = Root + "/Prefabs/Gameplay/GateRow.prefab";
        private const string TrackSegmentPath = Root + "/Prefabs/Gameplay/TrackSegment.prefab";

        private static UITheme T;
        private static UIKitSpec S;
        private static TMP_FontAsset Font;
        private static Material MatOutline, MatShadow, MatShadowLarge;
        private static Sprite Round, RingSprite, Stripe, PaperSprite;
        private static readonly Dictionary<string, GameObject> Kit = new Dictionary<string, GameObject>();

        private static Color Ink => T.Ink;
        private static Color White => Color.white;

        // =====================================================================================
        // Entry points
        // =====================================================================================

        [MenuItem("Candy Kart/Rebuild UI Kit + Screens", priority = 40)]
        public static void RebuildAll()
        {
            Prepare();
            BuildKit();
            BuildScreens();
            PatchGateRow();
            PatchTrackSegment();
            AssetDatabase.SaveAssets();
            Debug.Log("[uikit] kit + screens rebuilt");
        }

        public static void RunBatch()
        {
            try
            {
                RebuildAll();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // =====================================================================================
        // Assets
        // =====================================================================================

        private static void Prepare()
        {
            FixImport("UI/ui_ring_38", new Vector4(38, 38, 38, 38), false, true);
            FixImport("UI/ui_candy_stripe", Vector4.zero, true, true);
            FixImport("UI/ui_candy_stripe_blue", Vector4.zero, true, true);
            FixImport("UI/ui_dotted_paper", Vector4.zero, true, true);
            FixImport("World/dash_pattern", Vector4.zero, true, true, 64f);
            // The hero layers (Kart/Hero) are imported by KartFxBuilder, which also builds KartBodySet.
            // icon_clock and icon_zen are imported by ModeBuilder, whose mode assets reference them.
            foreach (string icon in new[] { "icon_lock", "icon_check", "icon_boost" })
                FixImport("Icons/" + icon, Vector4.zero, false, true);   // Tools/make_shop_icons.py
            foreach (string f in Directory.GetFiles(Root + "/Art/Sprites/UI", "logo_*.png"))
                FixImport("UI/" + Path.GetFileNameWithoutExtension(f), Vector4.zero, false, false);

            T = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (T == null) throw new System.Exception("UITheme missing at " + ThemePath);

            S = AssetDatabase.LoadAssetAtPath<UIKitSpec>(SpecPath);
            if (S == null)
            {
                S = ScriptableObject.CreateInstance<UIKitSpec>();
                AssetDatabase.CreateAsset(S, SpecPath);
            }

            // design-tokens font.display: Lilita One. The theme used to point at LiberationSans,
            // which is why every label rendered in a generic sans.
            Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Root + "/Art/Fonts/LilitaOne SDF.asset");
            if (Font == null) throw new System.Exception("Lilita One SDF asset missing");
            if (T.DisplayFont != Font) Set(T, "displayFont", Font);

            Round = Spr("UI/ui_round_38");
            RingSprite = Spr("UI/ui_ring_38");
            Stripe = Spr("UI/ui_candy_stripe");
            PaperSprite = Spr("UI/ui_dotted_paper");

            // TMP presets. Offsets are in SDF units: 1.0 = (padding + 1) * fontSize / samplingSize px.
            MatOutline = FontMaterial("LilitaOne SDF - Ink Outline", m =>
            {
                m.EnableKeyword("OUTLINE_ON");
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
                m.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
                m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.12f);
            });
            MatShadow = FontMaterial("LilitaOne SDF - Ink Shadow", m => Underlay(m, 0.7f, -0.7f));
            MatShadowLarge = FontMaterial("LilitaOne SDF - Ink Shadow Large", m => Underlay(m, 0.27f, -0.36f));

            if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder(Root + "/Prefabs", "UI");
            PrepareParty();
        }

        private static void Underlay(Material m, float x, float y)
        {
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", Ink);
            m.SetFloat("_UnderlayOffsetX", x);
            m.SetFloat("_UnderlayOffsetY", y);
            m.SetFloat("_UnderlaySoftness", 0f);
            m.SetFloat("_UnderlayDilate", 0f);
        }

        private static Material FontMaterial(string name, System.Action<Material> setup)
        {
            string path = $"{Root}/Art/Fonts/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Font.material) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = Font.material.shader;
                m.CopyPropertiesFromMaterial(Font.material);
            }
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private const string BodySetPath = Root + "/Data/Config/KartBodySet.asset";

        /// <summary>
        /// A kart hero (KartHeroView) filling <paramref name="host"/>: Rig (the artboard's aspect,
        /// fitted in the host) > Motion (pivot = the old camera centre; hops and rolls) > Border,
        /// Back, Driver, Front. Every layer is a 576x528 artboard, so they stack exactly.
        /// </summary>
        private static KartHeroView Hero(RectTransform host, bool dizzy, bool followEquipped, bool animate)
        {
            var set = AssetDatabase.LoadAssetAtPath<KartBodySet>(BodySetPath);
            if (set == null) throw new System.Exception("[uikit] no KartBodySet - run KartFxBuilder first");
            KartBodySet.BodyArt tub = set.Find(StarterItems.Kart);
            Sprite[] loop = set.Driver(dizzy);

            RectTransform rig = Stretch(UI("Rig", host));
            var fit = rig.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = set.HeroCanvas.x / set.HeroCanvas.y;
            RectTransform motion = Stretch(UI("Motion", rig));
            motion.pivot = set.HeroPivot;

            Image Layer(string name, Sprite sprite)
            {
                RectTransform rt = Stretch(UI(name, motion));
                return Img(rt, sprite, White);
            }
            Image border = Layer("Border", loop.Length > 0 ? loop[0] : null);
            border.material = KartTintAssets.OutlineMaterial();
            Image back = Layer("Back", tub?.heroBack);
            Image driver = Layer("Driver", loop.Length > 0 ? loop[0] : null);
            Image front = Layer("Front", tub?.heroFront);
            foreach (Image layer in new[] { back, driver, front })
            {
                KartTintAssets.AddTo(layer.gameObject);
                Set(layer.GetComponent<KartLookImage>(), "followEquipped", false);
            }
            var anim = driver.gameObject.AddComponent<ImageFrameAnimator>();
            Set(anim, "frames", loop);
            Set(anim, "fps", S.heroFps);

            var view = host.gameObject.AddComponent<KartHeroView>();
            Set(view, "bodies", set);
            Set(view, "dizzy", dizzy);
            Set(view, "followEquipped", followEquipped);
            Set(view, "animate", animate);
            Set(view, "motion", motion);
            Set(view, "border", border);
            Set(view, "back", back);
            Set(view, "driver", driver);
            Set(view, "front", front);
            Set(view, "driverFrames", anim);
            Set(view, "backLook", back.GetComponent<KartLookImage>());
            Set(view, "driverLook", driver.GetComponent<KartLookImage>());
            Set(view, "frontLook", front.GetComponent<KartLookImage>());
            return view;
        }

        private static Sprite Spr(string rel)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/Sprites/{rel}.png");
            if (s == null) Debug.LogError("[uikit] missing sprite " + rel);
            return s;
        }

        private static void FixImport(string rel, Vector4 border, bool repeat, bool uncompressed, float ppu = 100f,
            bool compressedHQ = false)
        {
            string path = $"{Root}/Art/Sprites/{rel}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.spritePixelsPerUnit = ppu;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.spriteBorder = border;
            if (uncompressed) ti.textureCompression = TextureImporterCompression.Uncompressed;
            else if (compressedHQ) ti.textureCompression = TextureImporterCompression.CompressedHQ;
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(st);
            ti.SaveAndReimport();
        }

        // =====================================================================================
        // Low-level UI helpers
        // =====================================================================================

        private static RectTransform UI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        private static RectTransform Point(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        private static Image Img(RectTransform rt, Sprite s, Color c, bool raycast = false)
        {
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = s;
            i.color = c;
            i.raycastTarget = raycast;
            return i;
        }

        /// <summary>A sliced rounded layer with an exact radius (<= 0 = pill).</summary>
        private static Image Shape(string name, Transform parent, Color c, float radius, float radiusOffset, Sprite sprite = null)
        {
            RectTransform rt = Stretch(UI(name, parent));
            Image i = Img(rt, sprite != null ? sprite : Round, c);
            i.type = Image.Type.Sliced;
            var shape = rt.gameObject.AddComponent<StickerShape>();
            Set(shape, "radius", radius);
            Set(shape, "radiusOffset", radiusOffset);
            return i;
        }

        private static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
            Material mat = null, float trackingPx = 0f)
        {
            RectTransform rt = UI(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Font;
            if (mat != null) t.fontSharedMaterial = mat;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.characterSpacing = size > 0 ? trackingPx / size * 100f : 0f;
            rt.sizeDelta = new Vector2(200f, size * 1.2f);
            return t;
        }

        private static void Responsive(TMP_Text t, Vector2 sizes)
        {
            // Never "GetComponent() ?? Add": in the editor a missing component comes back as a fake null.
            var r = t.gameObject.GetComponent<ResponsiveText>();
            if (r == null) r = t.gameObject.AddComponent<ResponsiveText>();
            Set(r, "portraitSize", sizes.x);
            Set(r, "landscapeSize", sizes.y);
            t.fontSize = sizes.x;
        }

        private static RectTransform Row(Transform parent, float spacing, string name = "Row")
        {
            RectTransform rt = Stretch(UI(name, parent));
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return rt;
        }

        private static RectTransform Column(Transform parent, float spacing, string name = "Column")
        {
            RectTransform rt = Stretch(UI(name, parent));
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childAlignment = TextAnchor.MiddleCenter;
            v.spacing = spacing;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = false;
            v.childForceExpandHeight = false;
            return rt;
        }

        private static Image Icon(Transform parent, Sprite sprite, float size, Color tint, string name = "Icon")
        {
            RectTransform rt = UI(name, parent);
            rt.sizeDelta = new Vector2(size, size);
            Image i = Img(rt, sprite, tint);
            i.preserveAspect = true;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            return i;
        }

        private static void IconSize(RectTransform icon, float size)
        {
            icon.sizeDelta = new Vector2(size, size);
            var le = icon.GetComponent<LayoutElement>();
            if (le == null) return;
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
        }

        /// <summary>Writes any serialized field, private ones included.</summary>
        private static void Set(Object o, string field, object value)
        {
            var so = new SerializedObject(o);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[uikit] {o.GetType().Name}.{field} not found"); return; }
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case Object obj: p.objectReferenceValue = obj; break;
                case float f: p.floatValue = f; break;
                case int i: p.intValue = i; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Color c: p.colorValue = c; break;
                case Vector2 v2: p.vector2Value = v2; break;
                case Vector3 v3: p.vector3Value = v3; break;
                case Object[] arr:
                    p.arraySize = arr.Length;
                    for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
                    break;
                default: Debug.LogError($"[uikit] unsupported value for {field}"); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================================
        // The sticker anatomy: Shadow, Content { Border, Face, Ring, ... }
        // =====================================================================================

        private sealed class Stk
        {
            public RectTransform root, content;
            public Image shadow, border, face, ring;
        }

        private static Stk Sticker(string name, Transform parent, Vector2 size, Color fill, float outline, float radius,
            UIKitSpec.Shadow? shadow, Color? borderColour = null, bool withRing = false)
        {
            var s = new Stk { root = UI(name, parent) };
            s.root.sizeDelta = size;

            if (shadow.HasValue)
            {
                UIKitSpec.Shadow sh = shadow.Value;
                s.shadow = Shape("Shadow", s.root, new Color(Ink.r, Ink.g, Ink.b, sh.alpha), radius, 0f);
                s.shadow.rectTransform.anchoredPosition = sh.offset;
            }

            s.content = Stretch(UI("Content", s.root));

            if (withRing)
            {
                float grow = S.selectedRingOffset + S.selectedRingWidth;
                s.ring = Shape("Ring", s.content, Ink, radius, grow, RingSprite);
                Stretch(s.ring.rectTransform, -grow, -grow, -grow, -grow);
                s.ring.gameObject.SetActive(false);
            }

            s.border = Shape("Border", s.content, borderColour ?? White, radius, 0f);
            s.face = Shape("Face", s.content, fill, radius, -outline);
            Stretch(s.face.rectTransform, outline, outline, outline, outline);
            return s;
        }

        private static void SetRadius(Transform instance, float radius, float landscapeRadius = float.NaN)
        {
            foreach (StickerShape shape in instance.GetComponentsInChildren<StickerShape>(true))
            {
                // Only the instance's own sticker layers, not nested stickers (badges, keycaps).
                if (shape.transform.parent != instance && shape.transform.parent?.parent != instance) continue;
                Set(shape, "radius", radius);
                Set(shape, "landscapeRadius", landscapeRadius);
            }
        }

        // =====================================================================================
        // Kit prefabs
        // =====================================================================================

        private static GameObject Save(GameObject go, string name)
        {
            string path = $"{PrefabDir}/{name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            Kit[name] = prefab;
            return prefab;
        }

        /// <summary>Saves a modified instance of a kit prefab as a prefab variant of it.</summary>
        private static GameObject SaveVariant(RectTransform instance, string name) => Save(instance.gameObject, name);

        private static RectTransform Use(string kit, Transform parent, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Kit[kit], parent);
            if (name != null) go.name = name;
            return (RectTransform)go.transform;
        }

        private static T Part<T>(Transform root, string path) where T : Component
        {
            Transform t = root.Find(path);
            if (t == null) { Debug.LogError($"[uikit] {root.name}/{path} missing"); return null; }
            return t.GetComponent<T>();
        }

        private static void BuildKit()
        {
            Kit.Clear();

            // --- buttons -----------------------------------------------------------------------
            Button("Button_PrimaryLarge", new Vector2(320, S.primaryLargeHeight.x), T.Sunshine, S.outlineLarge, -1,
                S.shadowLarge, S.primaryLargeFont, "PLAY", Spr("Icons/icon_play"), 34, T.CandyPink, 12);
            Button("Button_Primary", new Vector2(S.primaryMinWidth + 40, S.primaryHeight), T.Sunshine, S.outline, -1,
                S.shadowRest, new Vector2(S.primaryFont, S.primaryFont), "RESUME", Spr("Icons/icon_play"), 22, Ink, 8);
            Button("Button_Secondary", new Vector2(S.secondaryMinWidth, S.secondaryHeight), T.Aqua, S.outline, -1,
                S.shadowRest, new Vector2(S.secondaryFont, S.secondaryFont), "QUIT", Spr("Icons/icon_home"), 20, Ink, 8, iconOn: false);
            Button("Button_Reward", new Vector2(S.secondaryMinWidth + 60, S.secondaryHeight), T.Bubblegum, S.outline, -1,
                S.shadowRest, new Vector2(S.secondaryFont, S.secondaryFont), "DOUBLE COINS", Spr("Icons/icon_play"), 20, Ink, 8);
            Button("Button_IconRound", Vector2.one * S.iconRoundSize.x, T.Lilac, S.outline, -1, S.shadowRest,
                Vector2.zero, null, Spr("Icons/icon_sound"), S.iconSize, Ink, 0);
            Button("Button_IconSquare", Vector2.one * S.iconRoundSize.x, T.Aqua, S.outline, S.radiusSm, S.shadowRest,
                new Vector2(22, 22), "HOME", Spr("Icons/icon_pause"), S.iconSize, Ink, 8, labelOn: false);
            Button("Button_Arrow", Vector2.one * S.arrowSize, T.Sunshine, S.outline, -1, S.shadowRest,
                Vector2.zero, null, Spr("Icons/icon_chevron_left"), S.arrowChevron + 6, Ink, 0);

            // Badge before the tile, which nests it.
            BuildBadge();
            BuildIconTile();
            BuildLink();

            // --- chips -------------------------------------------------------------------------
            GameObject pill = BuildPill("Chip_Pill", S.pillHeight, White, null, "BEST 18");
            RectTransform coin = Use("Chip_Pill", null);
            ConfigurePill(coin, T.Lemon, Spr("Icons/icon_coin"), Color.white, "240");
            SaveVariant(coin, "Chip_Coin");
            RectTransform streak = Use("Chip_Pill", null);
            ConfigurePill(streak, T.Lemon, Spr("Icons/icon_streak"), Color.white, "STREAK x4");
            SaveVariant(streak, "Chip_Streak");

            BuildScoreBubble();
            BuildKeyCap();

            // --- panels ------------------------------------------------------------------------
            Stk card = Sticker("Panel_Card", null, new Vector2(S.modalWidth, 330), T.Card, S.outlineLarge, S.radiusModal, S.shadowModal);
            Save(card.root.gameObject, "Panel_Card");
            BuildRibbon();
            BuildDim();
            BuildPaper();

            // --- controls ----------------------------------------------------------------------
            BuildToggle();
            BuildProgressBar();
            BuildSignPlate();
            BuildTutorialTip();
            BuildZoneBanner();
            BuildCountdownRing();
            BuildTab();
            BuildShopCard();
            BuildSwatch();
            _ = pill;
        }

        /// <summary>
        /// The four-way tab of the shop (SCREENS.md 8 TabBar). White when idle; the screen paints the
        /// open tab Sunshine and shows its ink ring. The ring is the screen's, not the focus ring.
        /// </summary>
        private static void BuildTab()
        {
            Stk s = Sticker("Button_Tab", null, new Vector2(96, 44), White, S.outlineSmall, -1, S.shadowChip, withRing: true);
            s.face.raycastTarget = true;
            TextMeshProUGUI l = Label("Label", s.content, "KARTS", 17f, Ink);
            Stretch(l.rectTransform, 4, 0, 4, 0);
            l.enableAutoSizing = true;
            l.fontSizeMin = 11f;
            l.fontSizeMax = 17f;
            WireStickerButton(s, S.shadowChip, l);
            Save(s.root.gameObject, "Button_Tab");
        }

        /// <summary>
        /// A colour dot for the shop's KART / DRIVER rows: a round sticker in the item's colour, the
        /// screen's ink ring when chosen, and a small state badge (tick, coin, padlock).
        /// </summary>
        private static void BuildSwatch()
        {
            const float size = 30f;
            Stk s = Sticker("Button_Swatch", null, new Vector2(size, size), White, S.outlineSmall, -1, S.shadowChip,
                withRing: true);
            s.face.raycastTarget = true;

            Stk badge = Sticker("Badge", s.content, new Vector2(16, 16), T.Lemon, 1.5f, -1, null, borderColour: Ink);
            Point(badge.root, new Vector2(1f, 0f), new Vector2(4f, -4f), new Vector2(16, 16), new Vector2(1f, 0f));
            Image badgeIcon = Icon(badge.content, Spr("Icons/icon_check"), 10, Ink);
            Point(badgeIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));

            var le = s.root.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;

            WireStickerButton(s, S.shadowChip, badgeIcon);
            var view = s.root.gameObject.AddComponent<SwatchView>();
            Set(view, "button", s.root.GetComponent<StickerButton>());
            Set(view, "face", s.face);
            Set(view, "chosenRing", s.ring.gameObject);
            Set(view, "badgeRoot", badge.root.gameObject);
            Set(view, "badge", badge.face);
            Set(view, "badgeIcon", badgeIcon);
            Set(view, "theme", T);
            Set(view, "checkIcon", Spr("Icons/icon_check"));
            Set(view, "coinIcon", Spr("Icons/icon_coin"));
            Set(view, "lockIcon", Spr("Icons/icon_lock"));
            Save(s.root.gameObject, "Button_Swatch");
        }

        /// <summary>
        /// Shop card (components.json ShopCard): art on a tinted backdrop, name, a level line for
        /// boosts, and a status pill (price, EQUIPPED, OWNED, LEVEL N). ShopCardView fills it.
        /// </summary>
        private static void BuildShopCard()
        {
            Stk s = Sticker("Panel_ShopCard", null, new Vector2(160, 190), T.Card, S.outline, S.radiusMd, S.shadowRest,
                withRing: true);
            s.face.raycastTarget = true;

            RectTransform art = UI("Art", s.content);
            art.anchorMin = new Vector2(0f, 0.40f);
            art.anchorMax = Vector2.one;
            art.offsetMin = new Vector2(10f, 0f);
            art.offsetMax = new Vector2(-10f, -10f);
            Image backdrop = Shape("Backdrop", art, T.Ice, S.radiusSm, 0f);
            var artGroup = art.gameObject.AddComponent<CanvasGroup>();
            artGroup.blocksRaycasts = false;

            RectTransform kart = Stretch(UI("Kart", art), 4, 2, 4, 2);
            Hero(kart, dizzy: false, followEquipped: false, animate: false);

            Image icon = Icon(art, Spr("World/fx_puff"), 58, White);
            Point(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-10, 6), new Vector2(58, 58));
            Image icon2 = Icon(art, Spr("World/fx_puff"), 42, White, "Icon Second");
            Point(icon2.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(18, -10), new Vector2(42, 42));

            TextMeshProUGUI name = Label("Name", s.content, "SKY SCOOTER", 17f, Ink);
            name.rectTransform.anchorMin = new Vector2(0f, 0.255f);
            name.rectTransform.anchorMax = new Vector2(1f, 0.40f);
            name.rectTransform.offsetMin = new Vector2(8f, 0f);
            name.rectTransform.offsetMax = new Vector2(-8f, 0f);
            name.enableAutoSizing = true;
            name.fontSizeMin = 11f;
            name.fontSizeMax = 17f;

            TextMeshProUGUI sub = Label("Sub", s.content, "LV 0 / 5", 13f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            sub.rectTransform.anchorMin = new Vector2(0f, 0.19f);
            sub.rectTransform.anchorMax = new Vector2(1f, 0.27f);
            sub.rectTransform.offsetMin = new Vector2(8f, 0f);
            sub.rectTransform.offsetMax = new Vector2(-8f, 0f);

            RectTransform pill = Use("Chip_Pill", s.content, "Status");
            ConfigurePill(pill, T.Lemon, Spr("Icons/icon_coin"), White, "500");
            Point(pill, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(100f, 32f));

            WireStickerButton(s, S.shadowRest, name);
            var view = s.root.gameObject.AddComponent<ShopCardView>();
            Set(view, "theme", T);
            Set(view, "button", s.root.GetComponent<StickerButton>());
            Set(view, "chosenRing", s.ring.gameObject);
            Set(view, "backdrop", backdrop);
            Set(view, "artGroup", artGroup);
            Set(view, "kart", kart.GetComponent<KartHeroView>());
            Set(view, "icon", icon);
            Set(view, "iconSecond", icon2);
            Set(view, "nameLabel", name);
            Set(view, "subLabel", sub);
            Set(view, "statusFace", Part<Image>(pill, "Content/Face"));
            Set(view, "statusIcon", Part<Image>(pill, "Content/Row/Icon"));
            Set(view, "statusLabel", Part<TMP_Text>(pill, "Content/Row/Label"));
            Set(view, "coinIcon", Spr("Icons/icon_coin"));
            Set(view, "lockIcon", Spr("Icons/icon_lock"));
            Set(view, "checkIcon", Spr("Icons/icon_check"));
            Save(s.root.gameObject, "Panel_ShopCard");
        }

        /// <summary>
        /// A StickerButton on a sticker whose ring belongs to a screen (tabs, cards): the press and
        /// hover feel of the kit, without tying the ring to keyboard focus.
        /// </summary>
        private static void WireStickerButton(Stk s, UIKitSpec.Shadow shadow, Graphic label)
        {
            var b = s.root.gameObject.AddComponent<StickerButton>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = s.face;
            Set(b, "content", s.content);
            Set(b, "shadow", s.shadow != null ? s.shadow.rectTransform : null);
            Set(b, "border", s.border);
            Set(b, "face", s.face);
            Set(b, "labels", new Object[] { label });
            Set(b, "restShadow", shadow.offset);
        }

        private static GameObject Button(string id, Vector2 size, Color fill, float outline, float radius,
            UIKitSpec.Shadow shadow, Vector2 fontPL, string text, Sprite icon, float iconSize, Color iconTint, float spacing,
            bool iconOn = true, bool labelOn = true)
        {
            Stk s = Sticker(id, null, size, fill, outline, radius, shadow, withRing: true);
            s.face.raycastTarget = true;

            RectTransform row = Row(s.content, spacing);
            var graphics = new List<Graphic>();
            if (icon != null)
            {
                Image ic = Icon(row, icon, iconSize, iconTint);
                ic.gameObject.SetActive(iconOn);
                graphics.Add(ic);
            }
            if (text != null)
            {
                TextMeshProUGUI l = Label("Label", row, text, fontPL.x, Ink);
                Responsive(l, fontPL);
                l.gameObject.SetActive(labelOn);
                graphics.Add(l);
            }

            var b = s.root.gameObject.AddComponent<StickerButton>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = s.face;
            Set(b, "content", s.content);
            Set(b, "shadow", s.shadow.rectTransform);
            Set(b, "selectedRing", s.ring.gameObject);
            Set(b, "border", s.border);
            Set(b, "face", s.face);
            Set(b, "labels", graphics.ToArray());
            Set(b, "restShadow", shadow.offset);
            return Save(s.root.gameObject, id);
        }

        private static void BuildIconTile()
        {
            Stk s = Sticker("Button_IconTile", null, new Vector2(100, S.iconTileHeight.x), T.Aqua, S.outline, S.radiusMd,
                S.shadowRest, withRing: true);
            s.face.raycastTarget = true;
            RectTransform col = Column(s.content, 2);
            Image ic = Icon(col, Spr("Icons/icon_shop"), S.iconSize, Ink);
            TextMeshProUGUI l = Label("Label", col, "SHOP", S.iconTileFont.x, Ink);
            Responsive(l, S.iconTileFont);

            RectTransform badge = Use("Chip_Badge", s.root, "Badge");
            Point(badge, Vector2.one, new Vector2(8, 10), Vector2.one * S.badgeSize, Vector2.one);
            badge.gameObject.SetActive(false);

            var b = s.root.gameObject.AddComponent<StickerButton>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = s.face;
            Set(b, "content", s.content);
            Set(b, "shadow", s.shadow.rectTransform);
            Set(b, "selectedRing", s.ring.gameObject);
            Set(b, "border", s.border);
            Set(b, "face", s.face);
            Set(b, "labels", new Graphic[] { ic, l });
            Save(s.root.gameObject, "Button_IconTile");
        }

        private static void BuildLink()
        {
            RectTransform rt = UI("Button_Link", null);
            rt.sizeDelta = new Vector2(160, 44);
            Image hit = Img(rt, null, new Color(1, 1, 1, 0), raycast: true);
            TextMeshProUGUI l = Label("Label", rt, "NO THANKS", S.linkFont.x, Ink);
            l.fontStyle = FontStyles.Underline;
            Responsive(l, S.linkFont);
            Stretch(l.rectTransform);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            Save(rt.gameObject, "Button_Link");
        }

        private static void BuildBadge()
        {
            Stk s = Sticker("Chip_Badge", null, Vector2.one * S.badgeSize, T.Alert, S.outlineSmall, -1, null);
            TextMeshProUGUI l = Label("Count", s.content, "1", S.badgeFont, White);
            Stretch(l.rectTransform);
            Save(s.root.gameObject, "Chip_Badge");
        }

        private static GameObject BuildPill(string id, float height, Color fill, Sprite icon, string text)
        {
            Stk s = Sticker(id, null, new Vector2(110, height), fill, 4f, S.radiusSm, S.shadowChip);
            RectTransform row = Row(s.content, 8);
            Image ic = Icon(row, icon != null ? icon : Spr("Icons/icon_coin"), 22, Color.white);
            ic.gameObject.SetActive(icon != null);
            TextMeshProUGUI l = Label("Label", row, text, S.pillFont, Ink);
            var fit = s.root.gameObject.AddComponent<StickerAutoWidth>();
            Set(fit, "label", l);
            Set(fit, "icon", ic.rectTransform);
            Set(fit, "padding", S.pillHPadding);
            Set(fit, "spacing", 8f);
            return Save(s.root.gameObject, id);
        }

        private static void ConfigurePill(RectTransform pill, Color fill, Sprite icon, Color iconTint, string text)
        {
            Part<Image>(pill, "Content/Face").color = fill;
            Image ic = Part<Image>(pill, "Content/Row/Icon");
            ic.sprite = icon;
            ic.color = iconTint;
            ic.gameObject.SetActive(icon != null);
            Part<TMP_Text>(pill, "Content/Row/Label").text = text;
        }

        private static void BuildScoreBubble()
        {
            Stk s = Sticker("Chip_ScoreBubble", null, Vector2.one * S.scoreBubbleSize.x, White, S.outline, -1, S.shadowRest,
                borderColour: T.CandyPink);
            TextMeshProUGUI cap = Label("Caption", s.content, "SCORE", S.scoreBubbleCaption.x, Ink, null, 1f);
            Responsive(cap, S.scoreBubbleCaption);
            Point(cap.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 17), new Vector2(70, 16));
            TextMeshProUGUI num = Label("Value", s.content, "0", S.scoreBubbleNumber.x, Ink);
            Responsive(num, S.scoreBubbleNumber);
            Point(num.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -6), new Vector2(80, 44));
            Save(s.root.gameObject, "Chip_ScoreBubble");
        }

        private static void BuildKeyCap()
        {
            Stk s = Sticker("Chip_KeyCap", null, Vector2.one * S.keyCapHeight, White, S.outlineSmall, S.keyCapRadius,
                new UIKitSpec.Shadow(0, -4, 1f), borderColour: Ink);
            RectTransform row = Row(s.content, 0);
            Image ic = Icon(row, Spr("Icons/icon_chevron_left"), 14, Ink);
            ic.gameObject.SetActive(false);
            TextMeshProUGUI l = Label("Label", row, "A", S.keyCapFont, Ink);
            var fit = s.root.gameObject.AddComponent<StickerAutoWidth>();
            Set(fit, "label", l);
            Set(fit, "icon", ic.rectTransform);
            Set(fit, "padding", 9f);
            Set(fit, "minWidth", S.keyCapHeight);
            Save(s.root.gameObject, "Chip_KeyCap");
        }

        private static void BuildRibbon()
        {
            Stk s = Sticker("Panel_Ribbon", null, new Vector2(180, S.ribbonHeight.x), T.CandyPink, 4f, -1, S.shadowChip);
            TextMeshProUGUI l = Label("Label", s.content, "OOPS!", S.ribbonFont.x, White, MatShadow, 3f);
            Responsive(l, S.ribbonFont);
            Stretch(l.rectTransform);
            Save(s.root.gameObject, "Panel_Ribbon");
        }

        private static void BuildDim()
        {
            RectTransform rt = Stretch(UI("Panel_Dim", null));
            Img(rt, Spr("UI/ui_solid"), new Color(Ink.r, Ink.g, Ink.b, 0.5f), raycast: true);
            Save(rt.gameObject, "Panel_Dim");
        }

        private static void BuildPaper()
        {
            RectTransform rt = Stretch(UI("Panel_Paper", null));
            Image i = Img(rt, PaperSprite, Color.white, raycast: true);
            i.type = Image.Type.Tiled;
            Save(rt.gameObject, "Panel_Paper");
        }

        private static void BuildToggle()
        {
            RectTransform rt = UI("Control_Toggle", null);
            rt.sizeDelta = S.toggleSize;
            Stk track = Sticker("Track", rt, S.toggleSize, T.Disabled, 4f, -1, S.shadowChip);
            Stretch(track.root);
            track.face.raycastTarget = true;

            Stk knob = Sticker("Knob", track.content, Vector2.one * S.toggleKnob, White, 3f, -1, null, borderColour: Ink);
            Point(knob.root, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * S.toggleKnob);

            var toggle = rt.gameObject.AddComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            toggle.targetGraphic = track.face;
            toggle.isOn = true;
            var view = rt.gameObject.AddComponent<ToggleSwitchView>();
            Set(view, "track", track.face);
            Set(view, "knob", knob.root);
            Set(view, "onColour", T.Mint);
            Set(view, "offColour", T.Disabled);
            Set(view, "knobTravel", (S.toggleSize.x - S.toggleKnob) * 0.5f - 7f);
            Set(view, "seconds", S.buttonTransitionSec);
            Save(rt.gameObject, "Control_Toggle");
        }

        private static void BuildProgressBar()
        {
            Stk s = Sticker("Control_ProgressBar", null, new Vector2(300, S.progressHeight.x), White, S.outline, -1, S.shadowRest);
            RectTransform fill = UI("Fill", s.face.transform);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0.6f, 1f);
            fill.offsetMin = new Vector2(2, 2);
            fill.offsetMax = new Vector2(-2, -2);
            Image mask = Img(fill, Round, White);
            mask.type = Image.Type.Sliced;
            fill.gameObject.AddComponent<StickerShape>();
            fill.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            RectTransform stripes = UI("Stripes", fill);
            stripes.anchorMin = Vector2.zero;
            stripes.anchorMax = new Vector2(0f, 1f);
            stripes.pivot = new Vector2(0f, 0.5f);
            stripes.offsetMin = Vector2.zero;
            stripes.offsetMax = new Vector2(1400f, 0f);
            Image st = Img(stripes, Stripe, White);
            st.type = Image.Type.Tiled;

            var view = s.root.gameObject.AddComponent<ProgressBarView>();
            Set(view, "fill", fill);
            Save(s.root.gameObject, "Control_ProgressBar");
        }

        private static void BuildSignPlate()
        {
            Stk s = Sticker("Control_SignPlate", null, new Vector2(S.signPlateWidth.x, S.signPlateHeight.x), T.Lemon,
                S.outline, S.signPlateRadius.x, S.shadowRest);
            foreach (StickerShape shape in s.root.GetComponentsInChildren<StickerShape>(true))
                Set(shape, "landscapeRadius", S.signPlateRadius.y);

            TextMeshProUGUI word = Label("Word", s.content, "MINT", S.signPlateFont.x, T.Mint, MatOutline, 3f);
            Responsive(word, S.signPlateFont);
            Stretch(word.rectTransform);

            // Icon prompts (later in a run) show the target door's emblem in place of the word.
            Image icon = Icon(s.content, Spr("Gates/emblem_mint"), S.signPlateHeight.x, White, "Icon");
            Stretch(icon.rectTransform);
            // Inside the plate: below the caption pill that overlaps the top edge, clear of the bottom.
            icon.rectTransform.offsetMin = new Vector2(0f, S.signIconInset.y);
            icon.rectTransform.offsetMax = new Vector2(0f, -S.signIconInset.x);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.gameObject.SetActive(false);

            // AVOID rows: a red slash struck through the word or icon, so the flipped rule is seen
            // at a glance and not only read off the caption.
            RectTransform slash = UI("AvoidMark", s.content);
            slash.anchorMin = slash.anchorMax = slash.pivot = new Vector2(0.5f, 0.5f);
            slash.sizeDelta = new Vector2(S.signPlateWidth.x * 0.62f, 6f);
            slash.localRotation = Quaternion.Euler(0f, 0f, -14f);
            Image slashImg = Img(slash, null, T.Alert);
            slashImg.raycastTarget = false;
            var slashOutline = slash.gameObject.AddComponent<Outline>();
            slashOutline.effectColor = Color.white;
            slashOutline.effectDistance = new Vector2(1.5f, -1.5f);
            slash.gameObject.SetActive(false);

            RectTransform cap = Use("Chip_Pill", s.root, "Caption");
            ConfigurePill(cap, T.Bubblegum, null, White, "FIND THE COLOR");
            TMP_Text capLabel = Part<TMP_Text>(cap, "Content/Row/Label");
            capLabel.characterSpacing = 1f / S.signCaptionFont.x * 100f;
            Responsive(capLabel, S.signCaptionFont);
            Set(cap.GetComponent<StickerAutoWidth>(), "padding", 10f);
            Place(cap,
                At(0.5f, 1f, 0, 2, 130, S.signCaptionHeight.x, py: 0f),
                At(0.5f, 1f, 0, 0, 150, S.signCaptionHeight.y, py: 0f));

            var pop = s.root.gameObject.AddComponent<StickerPop>();
            Set(pop, "seconds", S.promptInSec);
            Set(pop, "playOnEnable", true);
            Save(s.root.gameObject, "Control_SignPlate");
        }

        private static void BuildTutorialTip()
        {
            Stk s = Sticker("Control_TutorialTip", null, new Vector2(270, 56), White, 4f, 22f, S.shadowRest, borderColour: Ink);
            TextMeshProUGUI l = Label("Label", s.content, "TAP LEFT OR RIGHT TO STEER", 17f, Ink);
            Stretch(l.rectTransform, 12, 0, 12, 0);
            var nudge = s.root.gameObject.AddComponent<NudgeX>();
            Set(nudge, "periodSeconds", S.tutorialNudgePeriod);
            Set(nudge, "pixels", S.tutorialNudgePx);
            Save(s.root.gameObject, "Control_TutorialTip");
        }

        private static void BuildZoneBanner()
        {
            Stk s = Sticker("Control_ZoneBanner", null, new Vector2(460, S.zoneBannerHeight.x), T.Berry,
                S.zoneBannerOutline, S.zoneBannerRadius, S.shadowModal);

            // Chocolate drips hanging under the banner.
            RectTransform drips = UI("Drips", s.root);
            drips.SetSiblingIndex(0);
            Stretch(drips);
            float[] xs = { 0.12f, 0.27f, 0.41f, 0.58f, 0.73f, 0.88f };
            float[] hs = { 26f, 18f, 30f, 20f, 28f, 16f };
            for (int i = 0; i < xs.Length; i++)
            {
                // design-tokens colors.chocolate
                Stk d = Sticker("Drip", drips, new Vector2(18, hs[i] + 20), new Color32(0x6B, 0x3A, 0x2A, 0xFF), 4f, -1, null);
                Point(d.root, new Vector2(xs[i], 0f), new Vector2(0, 10), new Vector2(18, hs[i] + 20), new Vector2(0.5f, 1f));
            }

            TextMeshProUGUI title = Label("Title", s.content, "CHOCOLATE RIVER", S.zoneBannerTitle.x, White, MatShadow, 2f);
            Responsive(title, S.zoneBannerTitle);
            Stretch(title.rectTransform, 20, 0, 20, 6);

            RectTransform chip = Use("Chip_Pill", s.root, "Chip");
            ConfigurePill(chip, T.Lemon, null, White, "ZONE 2");
            Point(chip, new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(110, 38), new Vector2(0.5f, 0.5f));
            Save(s.root.gameObject, "Control_ZoneBanner");
        }

        private static void BuildCountdownRing()
        {
            Stk s = Sticker("Control_CountdownRing", null, Vector2.one * S.countdownSize.x, White, 6f, -1, S.shadowModal);
            RectTransform ring = Stretch(UI("Arc", s.face.transform), 4, 4, 4, 4);
            Img(ring, Spr("UI/ui_circle_ring"), T.CandyPink);
            TextMeshProUGUI n = Label("Number", s.content, "3", S.countdownNumber.x, Ink);
            Responsive(n, S.countdownNumber);
            Stretch(n.rectTransform);
            Save(s.root.gameObject, "Control_CountdownRing");
        }

        // =====================================================================================
        // Placement: two authored rects per element, through ResponsiveRect
        // =====================================================================================

        private struct Pl
        {
            public Vector2 aMin, aMax, pivot, oMin, oMax;
            public float rot;
            public bool on;
            public float scale;
        }

        /// <summary>Point-anchored placement. (x, y) is the pivot's position from the anchor, y up.</summary>
        private static Pl At(float ax, float ay, float x, float y, float w, float h, float rot = 0f,
            float px = 0.5f, float py = 0.5f, bool on = true) => new Pl
        {
            aMin = new Vector2(ax, ay), aMax = new Vector2(ax, ay), pivot = new Vector2(px, py),
            oMin = new Vector2(x - w * px, y - h * py), oMax = new Vector2(x + w * (1 - px), y + h * (1 - py)),
            rot = rot, on = on, scale = 1f
        };

        private static Pl Scaled(Pl p, float scale) { p.scale = scale; return p; }

        /// <summary>Top-left design coordinates (CSS style: left, top, width, height), pivot centred.</summary>
        private static Pl TL(float left, float top, float w, float h, float rot = 0f, bool on = true) =>
            At(0, 1, left + w / 2, -(top + h / 2), w, h, rot, on: on);

        private static Pl TR(float right, float top, float w, float h, float rot = 0f, bool on = true) =>
            At(1, 1, -(right + w / 2), -(top + h / 2), w, h, rot, on: on);

        private static Pl Band(float ayMin, float ayMax, float l, float b, float r, float t, float rot = 0f, bool on = true) => new Pl
        {
            aMin = new Vector2(0, ayMin), aMax = new Vector2(1, ayMax), pivot = new Vector2(0.5f, 0.5f),
            oMin = new Vector2(l, b), oMax = new Vector2(-r, -t), rot = rot, on = on, scale = 1f
        };

        private static Pl Off(Pl p) { p.on = false; return p; }

        private static void Place(RectTransform rt, Pl p, Pl l)
        {
            var rr = rt.GetComponent<ResponsiveRect>();
            if (rr == null) rr = rt.gameObject.AddComponent<ResponsiveRect>();
            var so = new SerializedObject(rr);
            Write(so.FindProperty("portrait"), p);
            Write(so.FindProperty("landscape"), l);
            so.ApplyModifiedPropertiesWithoutUndo();

            rt.anchorMin = p.aMin; rt.anchorMax = p.aMax; rt.pivot = p.pivot;
            rt.offsetMin = p.oMin; rt.offsetMax = p.oMax;
            rt.localRotation = Quaternion.Euler(0, 0, p.rot);
            rt.localScale = Vector3.one * (p.scale <= 0f ? 1f : p.scale);
        }

        private static void Same(RectTransform rt, Pl p) => Place(rt, p, p);

        private static void Write(SerializedProperty prop, Pl p)
        {
            prop.FindPropertyRelative("anchorMin").vector2Value = p.aMin;
            prop.FindPropertyRelative("anchorMax").vector2Value = p.aMax;
            prop.FindPropertyRelative("pivot").vector2Value = p.pivot;
            prop.FindPropertyRelative("offsetMin").vector2Value = p.oMin;
            prop.FindPropertyRelative("offsetMax").vector2Value = p.oMax;
            prop.FindPropertyRelative("localScale").vector3Value = Vector3.one * (p.scale <= 0f ? 1f : p.scale);
            prop.FindPropertyRelative("rotation").floatValue = p.rot;
            prop.FindPropertyRelative("active").boolValue = p.on;
        }

        // =====================================================================================
        // Screens
        // =====================================================================================

        private static void BuildScreens()
        {
            EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);

            UIRoot uiRoot = Object.FindFirstObjectByType<UIRoot>(FindObjectsInactive.Include);
            if (uiRoot == null) throw new System.Exception("UIRoot not found in Game.unity");
            Transform canvas = uiRoot.transform;
            Transform safe = canvas.Find("Safe Area");
            if (safe == null) throw new System.Exception("Safe Area not found under " + canvas.name);

            // Out with the hand-built screens: everything under the canvas but the safe area itself.
            for (int i = safe.childCount - 1; i >= 0; i--) Object.DestroyImmediate(safe.GetChild(i).gameObject);
            for (int i = canvas.childCount - 1; i >= 0; i--)
                if (canvas.GetChild(i) != safe) Object.DestroyImmediate(canvas.GetChild(i).gameObject);

            MainMenuScreen menu = BuildMainMenu(safe);
            HudScreen hud = BuildHud(safe);
            ShopScreen shop = BuildShop(safe);
            ModesScreen modes = BuildModes(safe);
            DailyScreen missions = BuildDaily(safe);
            StubScreen ranks = BuildStub(safe, "Screen Leaderboard", "RANKS", "Your best runs will be\nranked here.");
            PauseScreen pause = BuildPause(safe, hud);
            ReviveScreen revive = BuildRevive(safe);
            GameOverScreen over = BuildGameOver(safe);
            ZoneBannerView banner = BuildZoneBannerOverlay(safe);

            Set(uiRoot, "mainMenu", menu);
            Set(uiRoot, "hud", hud);
            Set(uiRoot, "pause", pause);
            Set(uiRoot, "gameOver", over);
            Set(uiRoot, "revive", revive);
            Set(uiRoot, "shop", shop);
            Set(uiRoot, "modes", modes);
            Set(uiRoot, "missions", missions);
            Set(uiRoot, "leaderboard", ranks);
            Set(uiRoot, "zoneBanner", banner);

            // The Pocket Console Party big screen, on its own canvas above this one.
            BuildPartyCanvas();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        private static RectTransform NewScreen<TScreen>(Transform parent, string name, out TScreen screen) where TScreen : UIScreen
        {
            RectTransform rt = Stretch(UI(name, parent));
            screen = rt.gameObject.AddComponent<TScreen>();
            Set(screen, "showSeconds", S.popInSec * 0.6f);
            return rt;
        }

        private static void Text(RectTransform instance, string path, string text) => Part<TMP_Text>(instance, path).text = text;

        private static void Face(RectTransform instance, Color c)
        {
            Part<Image>(instance, "Content/Face").color = c;
        }

        private static Image SetIcon(RectTransform button, string sprite, Color? tint = null, float size = -1f)
        {
            Transform t = button.Find("Content/Row/Icon");
            if (t == null) t = button.Find("Content/Column/Icon");
            Image ic = t.GetComponent<Image>();
            ic.sprite = Spr("Icons/" + sprite);
            ic.color = tint ?? Ink;
            ic.gameObject.SetActive(true);
            if (size > 0f) IconSize(ic.rectTransform, size);
            return ic;
        }

        /// <summary>
        /// A fullscreen button (Arsmi SDK RequestFullscreen on the platform, the window elsewhere).
        /// Hides itself when there is nothing to do; see <see cref="CandyKart.UI.Kit.FullscreenButton"/>.
        /// </summary>
        private static RectTransform FullscreenButton(RectTransform parent, string kind, Color face, float iconSize, Pl portrait, Pl landscape)
        {
            RectTransform b = Use(kind, parent, "Fullscreen");
            Face(b, face);
            SetIcon(b, "icon_fullscreen", null, iconSize);
            Place(b, portrait, landscape);
            b.gameObject.AddComponent<CandyKart.UI.Kit.FullscreenButton>();
            return b;
        }

        private static GameObject MutedSlash(RectTransform soundButton)
        {
            Transform icon = soundButton.Find("Content/Row/Icon");
            RectTransform slash = Stretch(UI("Muted Slash", icon));
            Img(slash, Spr("Icons/icon_sound_slash"), T.Alert).preserveAspect = true;
            slash.gameObject.SetActive(false);
            return slash.gameObject;
        }

        // --- 1. Main menu ------------------------------------------------------------------------
        private static MainMenuScreen BuildMainMenu(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen Main Menu", out MainMenuScreen screen);

            // Hero first so everything else draws over it.
            RectTransform hero = UI("Hero", root);
            Hero(hero, dizzy: false, followEquipped: true, animate: true);
            Place(hero,
                At(0, 1, 195, -540, 331, 304, px: 0.486f, py: 0.439f),
                At(0, 1, 900, -470, 450, 412, px: 0.486f, py: 0.439f));

            RectTransform logo = BuildLogo(root);
            Place(logo, Scaled(At(0.5f, 1, 0, -172, 320, 180, 4f), 0.92f), Scaled(At(0, 1, 305, -212, 320, 180, 4f), 1.3f));

            RectTransform coins = Use("Chip_Coin", root, "Coins");
            Place(coins, At(0, 1, 18, -45, 100, S.hudChipHeight.x, S.tiltCoin, px: 0f),
                At(1, 1, -196, -51, 110, S.hudChipHeight.y, S.tiltCoin, px: 1f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), S.hudChipFont);

            RectTransform best = Use("Chip_Pill", root, "Best");
            Place(best, At(1, 1, -18, -45, 100, S.hudChipHeight.x, -2f, px: 1f),
                At(1, 1, -40, -51, 130, S.hudChipHeight.y, -2f, px: 1f));
            Responsive(Part<TMP_Text>(best, "Content/Row/Label"), S.hudChipFont);

            // Level chip and XP bar: under the logo in portrait, under BEST in landscape.
            RectTransform level = Use("Chip_Pill", root, "Level");
            ConfigurePill(level, T.Lilac, Spr("Icons/icon_star"), White, "LV 1");
            Place(level, At(0.5f, 1, 0, -290, 90, 36, -2f), At(1, 1, -40, -104, 90, 40, -2f, px: 1f));
            RectTransform xp = Use("Control_ProgressBar", root, "XP Bar");
            Place(xp, At(0.5f, 1, 0, -326, 120, 18), At(1, 1, -40, -140, 130, 20, px: 1f));

            RectTransform ranks = Use("Button_IconRound", root, "Leaderboard");
            Face(ranks, T.Aqua);
            SetIcon(ranks, "icon_leaderboard", null, 22);
            Place(ranks, TL(124, 23, 44, 44), TL(114, 26, S.iconRoundSize.y, S.iconRoundSize.y, -3f));

            RectTransform sound = Use("Button_IconRound", root, "Sound");
            SetIcon(sound, "icon_sound", null, 22);
            GameObject slash = MutedSlash(sound);
            Place(sound, TR(124, 23, 44, 44), TL(40, 26, S.iconRoundSize.y, S.iconRoundSize.y, 4f));

            FullscreenButton(root, "Button_IconRound", T.Mint, 20,
                TR(22, 72, 40, 40, 3f), TL(188, 26, S.iconRoundSize.y, S.iconRoundSize.y, 3f));

            RectTransform play = Use("Button_PrimaryLarge", root, "Play");
            Place(play, Band(1, 1, 40, -726, 40, 650), At(0, 1, 305, -406, 470, S.primaryLargeHeight.y));
            var pulse = play.gameObject.AddComponent<IdlePulse>();
            Set(pulse, "periodSeconds", S.playPulsePeriod);
            Set(pulse, "peakScale", S.playPulseScale);
            RectTransform space = Use("Chip_KeyCap", Part<RectTransform>(play, "Content"), "Key Space");
            Text(space, "Content/Row/Label", "SPACE");
            Place(space, Off(At(1, 0.5f, -36, 0, 70, 30, px: 1f)), At(1, 0.5f, -36, 0, 70, 30, px: 1f));

            RectTransform tiles = UI("Tiles", root);
            Place(tiles, Band(1, 1, 28, -814, 28, 742), At(0, 1, 305, -508, 470, S.iconTileHeight.y));
            var h = tiles.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14; h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;

            RectTransform shop = Tile(tiles, "Shop", "SHOP", "icon_shop", T.Aqua, S.tiltMenuTiles.x);
            RectTransform modes = Tile(tiles, "Modes", "MODES", "icon_modes", T.Lilac, S.tiltMenuTiles.y);
            RectTransform daily = Tile(tiles, "Daily", "DAILY", "icon_daily", T.Bubblegum, S.tiltMenuTiles.z);
            RectTransform badge = daily.Find("Badge") as RectTransform;
            Place(badge, At(1, 1, 8, 10, 22, 22, px: 1f, py: 1f), At(1, 1, 8, 12, 28, 28, px: 1f, py: 1f));
            RectTransform modesBadge = modes.Find("Badge") as RectTransform;
            Place(modesBadge, At(1, 1, 8, 10, 22, 22, px: 1f, py: 1f), At(1, 1, 8, 12, 28, 28, px: 1f, py: 1f));

            // The mode PLAY starts, on a tag pinned to the button's top edge.
            RectTransform modeTag = Use("Chip_Pill", play, "Mode Tag");
            ConfigurePill(modeTag, T.Lilac, null, White, "CLASSIC");
            Part<TMP_Text>(modeTag, "Content/Row/Label").color = White;
            Place(modeTag, At(0.5f, 1, 0, 4, 150, 30, -3f), At(0.5f, 1, 0, 6, 170, 32, -3f));

            RectTransform hint = KeyHint(root, "Steer Hint", 300f, 44f, new[] { "A", "D", "or", "<", ">", "TO STEER" });
            Place(hint, Off(At(0, 1, 70, -586, 300, 44, px: 0f)), At(0, 1, 70, -608, 300, 44, px: 0f));

            Set(screen, "hideWhileOpen", WorldKartArt());

            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "bestLabel", Part<TMP_Text>(best, "Content/Row/Label"));
            Set(screen, "levelLabel", Part<TMP_Text>(level, "Content/Row/Label"));
            Set(screen, "xpBar", xp.GetComponent<ProgressBarView>());
            Set(screen, "playButton", play.GetComponent<Button>());
            Set(screen, "shopButton", shop.GetComponent<Button>());
            Set(screen, "modesButton", modes.GetComponent<Button>());
            Set(screen, "missionsButton", daily.GetComponent<Button>());
            Set(screen, "leaderboardButton", ranks.GetComponent<Button>());
            Set(screen, "soundButton", sound.GetComponent<Button>());
            Set(screen, "mutedSlash", slash);
            Set(screen, "dailyBadge", badge.gameObject);
            MissionTracker tracker = Object.FindFirstObjectByType<MissionTracker>(FindObjectsInactive.Include);
            if (tracker == null) throw new System.Exception("[uikit] no MissionTracker in Game.unity: run DailyBuilder first");
            Set(screen, "missionTracker", tracker);
            Set(screen, "modesBadge", modesBadge.gameObject);
            Set(screen, "playModeLabel", Part<TMP_Text>(modeTag, "Content/Row/Label"));
            return screen;
        }

        /// <summary>The world kart's visible parts; screens with a front-facing hero hide them.</summary>
        private static Object[] WorldKartArt()
        {
            KartController kart = Object.FindFirstObjectByType<KartController>(FindObjectsInactive.Include);
            var art = new List<Object>();
            if (kart == null) return art.ToArray();
            foreach (string n in new[] { "Body", "Shadow" })
            {
                Transform t = kart.transform.Find(n);
                if (t != null) art.Add(t.gameObject);
            }
            return art.ToArray();
        }

        private static RectTransform Tile(Transform parent, string name, string label, string icon, Color fill, float tilt)
        {
            RectTransform t = Use("Button_IconTile", parent, name);
            Face(t, fill);
            Text(t, "Content/Column/Label", label);
            SetIcon(t, icon);
            t.localRotation = Quaternion.Euler(0, 0, tilt);
            return t;
        }

        private static RectTransform BuildLogo(Transform parent)
        {
            RectTransform logo = UI("Logo", parent);
            var letters = new List<RectTransform>();
            string[] lines = { "CANDY", "KARTS" };
            int index = 0;
            for (int line = 0; line < 2; line++)
            {
                var sprites = new List<Sprite>();
                for (int c = 0; c < 5; c++, index++)
                    sprites.Add(Spr($"UI/logo_{index:00}_{lines[line][c]}"));

                const float overlap = 16f; // white strokes and shadows of neighbours overlap
                float width = 0f;
                foreach (Sprite s in sprites) width += s.rect.width - overlap;
                width += overlap;

                float x = -width / 2f;
                foreach (Sprite s in sprites)
                {
                    RectTransform l = UI(s.name, logo);
                    Img(l, s, White);
                    Point(l, new Vector2(0.5f, 0.5f), new Vector2(x + s.rect.width / 2f, line == 0 ? 43f : -43f), s.rect.size);
                    x += s.rect.width - overlap;
                    letters.Add(l);
                }
            }

            var bob = logo.gameObject.AddComponent<LogoBob>();
            Set(bob, "periodSeconds", S.logoBobPeriod);
            Set(bob, "staggerPerLetterSeconds", S.logoBobStagger);
            Set(bob, "liftPixels", S.logoBobLift);
            Set(bob, "rotateDegrees", S.logoBobRotate);
            Set(bob, "letters", letters.ToArray());
            return logo;
        }

        /// <summary>A white pill holding key caps and words, e.g. [A] [D] or [&lt;] [&gt;] TO STEER.</summary>
        private static RectTransform KeyHint(Transform parent, string name, float width, float height, string[] parts,
            Color? fill = null)
        {
            RectTransform pill = Use("Chip_Pill", parent, name);
            Face(pill, fill ?? White);
            Object.DestroyImmediate(pill.GetComponent<StickerAutoWidth>());
            pill.sizeDelta = new Vector2(width, height);
            Transform row = pill.Find("Content/Row");
            row.Find("Icon").gameObject.SetActive(false);
            TMP_Text first = Part<TMP_Text>(pill, "Content/Row/Label");
            first.gameObject.SetActive(false);
            row.GetComponent<HorizontalLayoutGroup>().spacing = 7;

            foreach (string part in parts)
            {
                bool isKey = (part.Length == 1 && char.IsLetter(part[0])) || part == "ESC" || part == "SPACE";
                if (isKey || part == "<" || part == ">")
                {
                    RectTransform key = Use("Chip_KeyCap", row, "Key " + part);
                    var le = key.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = S.keyCapHeight;
                    if (part == "<" || part == ">")
                    {
                        Image ic = Part<Image>(key, "Content/Row/Icon");
                        ic.sprite = Spr(part == "<" ? "Icons/icon_chevron_left" : "Icons/icon_chevron_right");
                        ic.gameObject.SetActive(true);
                        Part<TMP_Text>(key, "Content/Row/Label").gameObject.SetActive(false);
                        le.preferredWidth = S.keyCapHeight;
                    }
                    else
                    {
                        Text(key, "Content/Row/Label", part);
                        le.preferredWidth = Mathf.Max(S.keyCapHeight, 12f + part.Length * 11f);
                    }
                }
                else
                {
                    TextMeshProUGUI word = Label("Word", row, part, 17f, part == "|" ? new Color(Ink.r, Ink.g, Ink.b, 0.4f) : Ink);
                }
            }
            return pill;
        }

        // --- 2. HUD ------------------------------------------------------------------------------
        private static HudScreen BuildHud(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen HUD", out HudScreen screen);
            Set(screen, "showSeconds", 0.15f);

            // Speed lines first, so every HUD widget draws over them. Pushed past the safe area
            // so they stream right to the physical screen edge.
            RectTransform lines = Stretch(UI("Speed Lines", root));
            lines.offsetMin = new Vector2(-200f, -200f);
            lines.offsetMax = new Vector2(200f, 200f);
            lines.gameObject.AddComponent<SpeedLinesView>();

            // The plate rides on the gate row (PromptFollower on this anchor), centred above the doors.
            RectTransform signAnchor = UI("Prompt Anchor", root);
            signAnchor.anchorMin = signAnchor.anchorMax = signAnchor.pivot = new Vector2(0.5f, 0.5f);
            signAnchor.sizeDelta = Vector2.zero;
            RectTransform sign = Use("Control_SignPlate", signAnchor, "Prompt");
            Place(sign, At(0.5f, 0.5f, 0, S.signPlateHeight.x / 2f, S.signPlateWidth.x, S.signPlateHeight.x, S.tiltSign),
                At(0.5f, 0.5f, 0, S.signPlateHeight.y / 2f, S.signPlateWidth.y, S.signPlateHeight.y, S.tiltSign));
            var follower = signAnchor.gameObject.AddComponent<PromptFollower>();
            Set(follower, "plate", sign);

            RectTransform pause = Use("Button_IconSquare", root, "Pause");
            SetIcon(pause, "icon_pause", null, 22);
            Place(pause, TL(18, 24, S.iconRoundSize.x, S.iconRoundSize.x, S.tiltPause),
                TL(40, 26, S.iconRoundSize.y, S.iconRoundSize.y, 5f));

            RectTransform sound = Use("Button_IconSquare", root, "Sound");
            Face(sound, T.Lilac);
            SetIcon(sound, "icon_sound", null, 24);
            GameObject slash = MutedSlash(sound);
            Place(sound, Off(TL(84, 24, 52, 52)), TL(114, 26, S.iconRoundSize.y, S.iconRoundSize.y, -3f));

            // Landscape only, beside Sound; portrait has no room up there mid-run, and the menu has one.
            FullscreenButton(root, "Button_IconSquare", T.Mint, 22,
                Off(TL(150, 24, 52, 52)), TL(188, 26, S.iconRoundSize.y, S.iconRoundSize.y, 4f));

            RectTransform streak = Use("Chip_Streak", root, "Streak");
            Place(streak, At(0.5f, 1, 0, -45, 150, S.hudChipHeight.x, S.tiltStreak),
                At(0.5f, 1, 0, -51, 200, S.hudChipHeight.y, S.tiltStreak));
            Responsive(Part<TMP_Text>(streak, "Content/Row/Label"), S.streakFont);
            IconSize(Part<RectTransform>(streak, "Content/Row/Icon"), 24);

            RectTransform score = Use("Chip_ScoreBubble", root, "Score");
            Place(score, TR(18, 20, S.scoreBubbleSize.x, S.scoreBubbleSize.x, S.tiltScore),
                TR(40, 26, S.scoreBubbleSize.y, S.scoreBubbleSize.y, S.tiltScore));

            RectTransform coins = Use("Chip_Coin", root, "Coins");
            Place(coins, At(0, 1, 18, -104, 90, 34, S.tiltCoin, px: 0f), At(0, 1, 40, -124, 110, 40, S.tiltCoin, px: 0f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), new Vector2(17, 20));

            // Optional lane arrows: portrait only, and only when the player turned them on.
            RectTransform arrows = Stretch(UI("Arrows", root));
            RectTransform left = Use("Button_Arrow", arrows, "Steer Left");
            Place(left, At(0, 0, S.arrowEdge + S.arrowSize / 2, S.arrowBottom + S.arrowSize / 2, S.arrowSize, S.arrowSize, S.arrowTilt),
                Off(At(0, 0, 70, 130, S.arrowSize, S.arrowSize)));
            RectTransform right = Use("Button_Arrow", arrows, "Steer Right");
            SetIcon(right, "icon_chevron_right", null, S.arrowChevron + 6);
            Place(right, At(1, 0, -(S.arrowEdge + S.arrowSize / 2), S.arrowBottom + S.arrowSize / 2, S.arrowSize, S.arrowSize, -S.arrowTilt),
                Off(At(1, 0, -70, 130, S.arrowSize, S.arrowSize)));

            RectTransform bar = Use("Control_ProgressBar", root, "Zone Progress");
            Place(bar, Band(0, 0, 34, 34, 34, -(34 + S.progressHeight.x)),
                At(1, 0, -190, 59, 300, S.progressHeight.y, 1f));

            RectTransform keys = UI("Key Hints", root);
            Place(keys, Off(At(0, 0, 40, 66, 600, 64, px: 0f)), At(0, 0, 40, 66, 600, 64, px: 0f));
            RectTransform steerKeys = KeyHint(keys, "Steer Keys", 370f, 60f, new[] { "A", "<", "LEFT", "|", "RIGHT", "D", ">" });
            Point(steerKeys, new Vector2(0, 0.5f), Vector2.zero, new Vector2(370, 60), new Vector2(0, 0.5f));
            steerKeys.localRotation = Quaternion.Euler(0, 0, 1f);
            // No ESC/PAUSE chip: the pause button in the corner already says it.

            RectTransform tip = Use("Control_TutorialTip", root, "Steer Hint");
            Place(tip, At(0.5f, 0, 0, 118, 270, 52), At(0.5f, 0, 0, 160, 300, 56));
            TMP_Text tipText = Part<TMP_Text>(tip, "Content/Label");
            RectTransform tipKeys = KeyHint(Part<RectTransform>(tip, "Content"), "Keys", 280f, 48f, new[] { "A", "D", "or", "<", ">", "TO STEER" });
            Object.DestroyImmediate(Part<RectTransform>(tipKeys, "Shadow").gameObject);
            Part<Image>(tipKeys, "Content/Border").enabled = false;
            Part<Image>(tipKeys, "Content/Face").enabled = false;
            Stretch(tipKeys);
            Place(tipText.rectTransform, Band(0, 1, 12, 0, 12, 0), Off(Band(0, 1, 12, 0, 12, 0)));
            Place(tipKeys, Off(Band(0, 1, 0, 0, 0, 0)), Band(0, 1, 0, 0, 0, 0));

            // Countdown badge sits between the kart and the sign (36% of the frame from the top).
            RectTransform countdownHost = Stretch(UI("Countdown", root));
            RectTransform badge = Use("Control_CountdownRing", countdownHost, "Badge");
            Place(badge, At(0.5f, 0.64f, 0, 0, S.countdownSize.x, S.countdownSize.x),
                At(0.5f, 0.64f, 0, 0, S.countdownSize.y, S.countdownSize.y));
            var countdown = countdownHost.gameObject.AddComponent<CountdownView>();
            Set(countdown, "panel", badge.gameObject);
            Set(countdown, "badge", badge);
            Set(countdown, "label", Part<TMP_Text>(badge, "Content/Number"));

            RectTransform popRoot = UI("Score Pop", root);
            Point(popRoot, new Vector2(1, 1), new Vector2(-56, -110), new Vector2(120, 50));
            TextMeshProUGUI pop = Label("Label", popRoot, "+1", 34f, White, MatOutline);
            Stretch(pop.rectTransform);
            var popper = popRoot.gameObject.AddComponent<ScorePopLabel>();
            Set(popper, "label", pop);
            Set(popper, "rect", popRoot);

            // Sweet Timing: the grade shout sits between the kart and the sign, where the eyes
            // already are. Ink outline, so the coloured word reads on sky, road and grass alike.
            RectTransform gradeRoot = UI("Grade Pop", root);
            Place(gradeRoot, At(0.5f, 0.42f, 0, 0, 320, 60), At(0.5f, 0.42f, 0, 0, 420, 70));
            TextMeshProUGUI grade = Label("Label", gradeRoot, "PERFECT!", 40f, T.Sunshine, MatOutline);
            Responsive(grade, new Vector2(40, 48));
            Stretch(grade.rectTransform);
            var gradePopper = gradeRoot.gameObject.AddComponent<ScorePopLabel>();
            Set(gradePopper, "label", grade);
            Set(gradePopper, "rect", gradeRoot);
            Set(gradePopper, "riseDistance", 40f);
            Set(gradePopper, "seconds", 0.7f);

            // First lying sign of a player's life: same spot, shown while that row is the one to read.
            RectTransform lieTip = Use("Control_TutorialTip", root, "Lie Hint");
            Text(lieTip, "Content/Label", "THE INK LIES! READ THE WORD");
            Place(lieTip, At(0.5f, 0.42f, 0, 0, 300, 52), At(0.5f, 0.42f, 0, 0, 360, 56));

            // Running power-ups, stacked down the left edge under the coin chip. Each slot is the
            // pickup's own badge with the used share of its time shaded over it like a clock.
            RectTransform puRoot = Stretch(UI("Power-Ups", root));
            var puView = puRoot.gameObject.AddComponent<PowerUpHudView>();
            var puSo = new SerializedObject(puView);
            var puSlots = puSo.FindProperty("slots");
            const int puCount = 5;
            puSlots.arraySize = puCount;
            for (int i = 0; i < puCount; i++)
            {
                RectTransform slot = UI($"Slot {i}", puRoot);
                Place(slot, At(0, 1, 41, -152 - i * 54, 46, 46), At(0, 1, 66, -180 - i * 60, 52, 52));
                Image icon = Img(Stretch(UI("Icon", slot)), null, White);
                icon.preserveAspect = true;
                Image used = Img(Stretch(UI("Elapsed", slot), 6, 6, 6, 6), Spr("UI/ui_circle"),
                    new Color(Ink.r, Ink.g, Ink.b, 0.45f));
                used.type = Image.Type.Filled;
                used.fillMethod = Image.FillMethod.Radial360;
                used.fillOrigin = (int)Image.Origin360.Top;
                used.fillClockwise = true;
                used.fillAmount = 0f;
                SerializedProperty e = puSlots.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("root").objectReferenceValue = slot.gameObject;
                e.FindPropertyRelative("icon").objectReferenceValue = icon;
                e.FindPropertyRelative("elapsed").objectReferenceValue = used;
                slot.gameObject.SetActive(false);
            }
            puSo.ApplyModifiedPropertiesWithoutUndo();

            Set(screen, "gradePop", gradePopper);
            Set(screen, "shieldSavedColour", T.Bubblegum);
            Set(screen, "perfectColour", T.Sunshine);
            Set(screen, "greatColour", T.Mint);
            Set(screen, "sweetColour", White);
            Set(screen, "phewColour", T.Bubblegum);
            Set(screen, "lieHint", lieTip.gameObject);
            Set(screen, "scoreLabel", Part<TMP_Text>(score, "Content/Value"));
            Set(screen, "scoreBadge", score);
            Set(screen, "scoreCaption", Part<TMP_Text>(score, "Content/Caption"));

            // Time Attack's clock, under the score bubble.
            RectTransform timer = Use("Chip_Pill", root, "Timer");
            ConfigurePill(timer, T.Aqua, Spr("Icons/icon_clock"), White, "1:00");
            Part<TMP_Text>(timer, "Content/Row/Label").color = White;
            Place(timer, At(1, 1, -18, -(20 + S.scoreBubbleSize.x + 26), 92, 36, 2f, px: 1f),
                At(1, 1, -40, -(26 + S.scoreBubbleSize.y + 30), 104, 40, 2f, px: 1f));
            Responsive(Part<TMP_Text>(timer, "Content/Row/Label"), new Vector2(20, 22));
            timer.gameObject.SetActive(false);
            RectTransform timePopRoot = UI("Time Pop", root);
            Point(timePopRoot, new Vector2(1, 1), new Vector2(-70, -150), new Vector2(100, 44));
            TextMeshProUGUI timePopLabel = Label("Label", timePopRoot, "+1", 30f, White, MatOutline);
            Stretch(timePopLabel.rectTransform);
            var timePopper = timePopRoot.gameObject.AddComponent<ScorePopLabel>();
            Set(timePopper, "label", timePopLabel);
            Set(timePopper, "rect", timePopRoot);
            Set(screen, "timerChip", timer.gameObject);
            Set(screen, "timerLabel", Part<TMP_Text>(timer, "Content/Row/Label"));
            Set(screen, "timerFace", Part<Image>(timer, "Content/Face"));
            Set(screen, "timerColour", T.Aqua);
            Set(screen, "timePop", timePopper);
            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "streakChip", streak.gameObject);
            Set(screen, "streakLabel", Part<TMP_Text>(streak, "Content/Row/Label"));
            Set(screen, "promptPanel", sign.gameObject);
            Set(screen, "promptLabel", Part<TMP_Text>(sign, "Content/Word"));
            Set(screen, "promptPop", sign.GetComponent<StickerPop>());
            Set(screen, "promptIcon", Part<Image>(sign, "Content/Icon"));
            Set(screen, "promptCaption", Part<TMP_Text>(sign, "Caption/Content/Row/Label"));
            Set(screen, "captionFace", Part<Image>(sign, "Caption/Content/Face"));
            Set(screen, "avoidMark", sign.Find("Content/AvoidMark").gameObject);
            Set(screen, "captionColour", T.Bubblegum);
            Set(screen, "captionShuffleColour", T.Violet);
            Set(screen, "captionAvoidColour", T.Alert);
            Set(screen, "zoneProgressFill", null);
            Set(screen, "speedBar", bar.GetComponent<ProgressBarView>());
            Set(screen, "pauseButton", pause.GetComponent<Button>());
            Set(screen, "soundButton", sound.GetComponent<Button>());
            Set(screen, "mutedSlash", slash);
            Set(screen, "steerLeftButton", left.GetComponent<Button>());
            Set(screen, "steerRightButton", right.GetComponent<Button>());
            Set(screen, "steerArrows", arrows.gameObject);
            Set(screen, "steerHint", tip.gameObject);
            Set(screen, "steerHintSeconds", S.tutorialShowSec);
            Set(screen, "scorePunchScale", S.scoreBumpScale);
            Set(screen, "scorePunchSeconds", S.scoreBumpSec);
            Set(screen, "scorePop", popper);
            return screen;
        }

        // --- meta screens (shells) ----------------------------------------------------------------
        // --- 8. Shop (SCREENS.md 8) -------------------------------------------------------------------
        private static ShopScreen BuildShop(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen Shop", out ShopScreen screen);
            Use("Panel_Paper", root, "Paper");

            RectTransform back = Use("Button_IconRound", root, "Back");
            Face(back, T.Bubblegum);
            SetIcon(back, "icon_chevron_left", null, 24);
            Place(back, TL(18, 24, S.iconRoundSize.x, S.iconRoundSize.x), TL(40, 26, S.iconRoundSize.y, S.iconRoundSize.y));

            RectTransform title = Use("Panel_Ribbon", root, "Title");
            Text(title, "Content/Label", "SHOP");
            Place(title, At(0.5f, 1, 0, -50, 140, S.ribbonHeight.x, S.tiltRibbon), At(0.5f, 1, 0, -52, 170, S.ribbonHeight.y, S.tiltRibbon));

            RectTransform coins = Use("Chip_Coin", root, "Coins");
            Place(coins, At(1, 1, -18, -50, 100, S.hudChipHeight.x, S.tiltCoin, px: 1f),
                At(1, 1, -40, -56, 110, S.hudChipHeight.y, S.tiltCoin, px: 1f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), S.hudChipFont);

            RectTransform level = Use("Chip_Pill", root, "Level");
            ConfigurePill(level, T.Lilac, Spr("Icons/icon_star"), White, "LV 1");
            Place(level, Off(At(1, 1, -18, -96, 80, 34, -2f, px: 1f)), At(1, 1, -190, -56, 90, S.hudChipHeight.y, -2f, px: 1f));

            // Tabs: KARTS / TRAILS / BOOSTS (driver colours are swatches on KARTS).
            RectTransform tabs = UI("Tabs", root);
            Place(tabs, Band(1, 1, 14, -150, 14, 104), At(1, 1, -295, -130, 540, 48));
            var h = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            string[] tabNames = { "KARTS", "TRAILS", "BOOSTS" };
            var tabButtons = new Object[3];
            var tabFaces = new Object[3];
            var tabRings = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform tab = Use("Button_Tab", tabs, "Tab " + tabNames[i]);
                Text(tab, "Content/Label", tabNames[i]);
                tabButtons[i] = tab.GetComponent<Button>();
                tabFaces[i] = Part<Image>(tab, "Content/Face");
                tabRings[i] = tab.Find("Content/Ring").gameObject;
            }

            // Preview of the chosen card: across the top in portrait, a tall panel on the left in landscape.
            RectTransform card = Use("Panel_Card", root, "Preview");
            // Portrait: 80 px taller than the art and text need, for the swatch rows at its foot.
            Place(card, Band(1, 1, 18, -452, 18, 166), At(0, 1, 270, -400, 440, 560));

            RectTransform art = UI("Art", card);
            Place(art, At(0, 1, 92, -99, 168, 160), At(0.5f, 1, 0, -140, 280, 220));
            RectTransform kart = Stretch(UI("Kart", art));
            Hero(kart, dizzy: false, followEquipped: true, animate: true);
            Image icon = Img(Point(UI("Icon", art), new Vector2(0.5f, 0.5f), new Vector2(-14, 8), new Vector2(96, 96)),
                Spr("World/fx_puff"), White);
            icon.preserveAspect = true;
            Image icon2 = Img(Point(UI("Icon Second", art), new Vector2(0.5f, 0.5f), new Vector2(28, -18), new Vector2(70, 70)),
                Spr("World/fx_puff"), White);
            icon2.preserveAspect = true;
            // Drawn before the kart, so trail puffs show behind it.
            icon2.transform.SetAsFirstSibling();
            icon.transform.SetAsFirstSibling();

            TextMeshProUGUI name = Label("Name", card, "SKY SCOOTER", 24f, Ink);
            Responsive(name, new Vector2(22, 34));
            name.enableAutoSizing = true;
            name.fontSizeMin = 14f;
            name.fontSizeMax = 24f;
            Place(name.rectTransform, At(1, 1, -96, -40, 164, 34), At(0.5f, 1, 0, -276, 380, 40));

            TextMeshProUGUI text = Label("Description", card, "A breezy blue scooter.", 14f, new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            Responsive(text, new Vector2(14, 18));
            text.textWrappingMode = TextWrappingModes.Normal;
            Place(text.rectTransform, At(1, 1, -96, -92, 164, 64), At(0.5f, 1, 0, -318, 370, 52));

            RectTransform action = Use("Button_Primary", card, "Action");
            Text(action, "Content/Row/Label", "EQUIPPED");
            Responsive(Part<TMP_Text>(action, "Content/Row/Label"), new Vector2(20, 26));
            Image actionIcon = SetIcon(action, "icon_coin", White, 22);
            Place(action, At(1, 1, -96, -162, 164, 52), At(0.5f, 0, 0, 58, 300, S.primaryHeight));

            // Colour swatches (KARTS tab): paints and driver colours, shared by every body.
            RectTransform swatches = UI("Swatches", card);
            Place(swatches, At(0.5f, 0, -4, 44, 330, 76), At(0.5f, 1, 0, -388, 400, 76));
            var vertical = swatches.gameObject.AddComponent<VerticalLayoutGroup>();
            vertical.spacing = 8;
            vertical.childControlWidth = vertical.childControlHeight = true;
            vertical.childForceExpandWidth = true;
            vertical.childForceExpandHeight = false;
            Transform SwatchRow(string title)
            {
                RectTransform row = UI("Row " + title, swatches);
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = 4;
                hl.childAlignment = TextAnchor.MiddleLeft;
                hl.childControlWidth = hl.childControlHeight = true;
                hl.childForceExpandWidth = hl.childForceExpandHeight = false;
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
                TextMeshProUGUI label = Label("Label", row, title, 13f, new Color(Ink.r, Ink.g, Ink.b, 0.75f));
                label.alignment = TextAlignmentOptions.Left;
                var lle = label.gameObject.AddComponent<LayoutElement>();
                lle.preferredWidth = lle.minWidth = 48;
                RectTransform dots = UI("Dots", row);
                var dl = dots.gameObject.AddComponent<HorizontalLayoutGroup>();
                dl.spacing = 4;
                dl.childAlignment = TextAnchor.MiddleLeft;
                dl.childControlWidth = dl.childControlHeight = false;
                dl.childForceExpandWidth = dl.childForceExpandHeight = false;
                dots.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                return dots;
            }
            Transform paintRow = SwatchRow("KART");
            Transform driverRow = SwatchRow("DRIVER");

            // The grid: a vertical scroll of cards; ShopScreen picks the column count from the width.
            RectTransform scrollRt = UI("Cards", root);
            Place(scrollRt, Band(0, 1, 10, 10, 10, 464), Band(0, 1, 506, 18, 28, 166));
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Stretch(UI("Viewport", scrollRt));
            Img(viewport, Spr("UI/ui_solid"), new Color(1, 1, 1, 0), raycast: true);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = UI("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.padding = new RectOffset(8, 8, 10, 16);
            grid.spacing = new Vector2(12, 14);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(160, 190);
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;

            Set(screen, "theme", T);
            Set(screen, "backButton", back.GetComponent<Button>());
            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "levelLabel", Part<TMP_Text>(level, "Content/Row/Label"));
            Set(screen, "tabButtons", tabButtons);
            Set(screen, "tabFaces", tabFaces);
            Set(screen, "tabRings", tabRings);
            Set(screen, "cardPrefab", Kit["Panel_ShopCard"].GetComponent<ShopCardView>());
            Set(screen, "grid", grid);
            Set(screen, "scroll", scroll);
            Set(screen, "previewKart", kart.GetComponent<KartHeroView>());
            Set(screen, "swatches", swatches.gameObject);
            Set(screen, "swatchPrefab", Kit["Button_Swatch"].GetComponent<SwatchView>());
            Set(screen, "paintRow", paintRow);
            Set(screen, "driverRow", driverRow);
            Set(screen, "previewIcon", icon);
            Set(screen, "previewIconSecond", icon2);
            Set(screen, "previewName", name);
            Set(screen, "previewText", text);
            Set(screen, "actionButton", action.GetComponent<StickerButton>());
            Set(screen, "actionLabel", Part<TMP_Text>(action, "Content/Row/Label"));
            Set(screen, "actionIcon", actionIcon);
            Set(screen, "coinIcon", Spr("Icons/icon_coin"));
            return screen;
        }

        // --- Modes (M3) ------------------------------------------------------------------------------
        private static ModesScreen BuildModes(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen Modes", out ModesScreen screen);
            Use("Panel_Paper", root, "Paper");

            RectTransform back = Use("Button_IconRound", root, "Back");
            Face(back, T.Bubblegum);
            SetIcon(back, "icon_chevron_left", null, 24);
            Place(back, TL(18, 24, S.iconRoundSize.x, S.iconRoundSize.x), TL(40, 26, S.iconRoundSize.y, S.iconRoundSize.y));

            RectTransform title = Use("Panel_Ribbon", root, "Title");
            Text(title, "Content/Label", "MODES");
            Face(title, T.Lilac);
            Place(title, At(0.5f, 1, 0, -48, 190, 50, S.tiltRibbon), At(0.5f, 1, 0, -52, 230, 54, S.tiltRibbon));

            RectTransform coins = Use("Chip_Coin", root, "Coins");
            Place(coins, At(1, 1, -18, -50, 100, S.hudChipHeight.x, S.tiltCoin, px: 1f),
                At(1, 1, -40, -56, 110, S.hudChipHeight.y, S.tiltCoin, px: 1f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), S.hudChipFont);

            // Four cards: a column in portrait, a 2 x 2 grid in landscape.
            const int count = 4;
            var cards = new Object[count];
            float[] tilts = { -1f, 1f, -0.5f, 0.8f };
            for (int i = 0; i < count; i++)
            {
                float top = 104 + i * 164;
                int col = i % 2, row = i / 2;
                RectTransform card = Use("Panel_Card", root, "Card " + i);
                Place(card, Band(1, 1, 22, -(top + 150), 22, top, tilts[i]),
                    At(0.5f, 1, col == 0 ? -282 : 282, -(130 + row * 226 + 100), 540, 200, tilts[i]));
                cards[i] = ModeCard(card);
            }

            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "backButton", back.GetComponent<Button>());
            Set(screen, "cards", cards);
            return screen;
        }

        private static ModeCardView ModeCard(RectTransform card)
        {
            Image face = Part<Image>(card, "Content/Face");
            face.raycastTarget = true;
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            var group = card.gameObject.AddComponent<CanvasGroup>();

            // Selected: an ink ring round the card.
            Image ring = Shape("Selected", Part<RectTransform>(card, "Content"), Ink, S.radiusModal, 6f, RingSprite);
            Stretch(ring.rectTransform, -6, -6, -6, -6);
            ring.transform.SetAsFirstSibling();

            RectTransform discRt = UI("Disc", card);
            Place(discRt, At(0, 0.5f, 62, 0, 84, 84), At(0, 0.5f, 84, 0, 112, 112));
            Image disc = Shape("Face", discRt, T.CandyPink, -1, 0f);
            Image icon = Img(Point(UI("Icon", discRt), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46)),
                Spr("Icons/icon_play"), White);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, 19, 19, 19, 19);

            TextMeshProUGUI name = Label("Title", card, "CLASSIC", 26f, Ink);
            name.alignment = TextAlignmentOptions.Left;
            name.enableAutoSizing = true;
            name.fontSizeMin = 16f;
            name.fontSizeMax = 26f;
            Place(name.rectTransform, Band(0.5f, 0.5f, 118, 14, 18, -46), Band(0.5f, 0.5f, 160, 26, 24, -66));
            Responsive(name, new Vector2(26, 32));

            TextMeshProUGUI rules = Label("Rules", card, "One wrong gate ends the run.", 15f,
                new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            rules.alignment = TextAlignmentOptions.Left;
            rules.textWrappingMode = TextWrappingModes.Normal;
            Place(rules.rectTransform, Band(0.5f, 0.5f, 118, -22, 18, -12), Band(0.5f, 0.5f, 160, -22, 24, -24));
            Responsive(rules, new Vector2(15, 19));

            RectTransform pill = Use("Chip_Pill", card, "Status");
            ConfigurePill(pill, T.Lemon, Spr("Icons/icon_star"), Ink, "PLAY");
            Place(pill, At(0, 0.5f, 118, -44, 160, 32, px: 0f), At(0, 0.5f, 160, -60, 200, 38, px: 0f));
            Responsive(Part<TMP_Text>(pill, "Content/Row/Label"), new Vector2(16, 19));

            RectTransform isNew = Use("Chip_Pill", card, "New");
            ConfigurePill(isNew, T.Alert, null, White, "NEW");
            Part<TMP_Text>(isNew, "Content/Row/Label").color = White;
            Place(isNew, At(1, 1, -12, -4, 66, 30, 8f, px: 1f), At(1, 1, -14, -4, 74, 34, 8f, px: 1f));

            var view = card.gameObject.AddComponent<ModeCardView>();
            Set(view, "button", button);
            Set(view, "group", group);
            Set(view, "disc", disc);
            Set(view, "icon", icon);
            Set(view, "titleLabel", name);
            Set(view, "rulesLabel", rules);
            Set(view, "pillFace", Part<Image>(pill, "Content/Face"));
            Set(view, "pillIcon", Part<Image>(pill, "Content/Row/Icon"));
            Set(view, "pillLabel", Part<TMP_Text>(pill, "Content/Row/Label"));
            Set(view, "newBadge", isNew.gameObject);
            Set(view, "selectedRing", ring.gameObject);
            Set(view, "theme", T);
            Set(view, "lockIcon", Spr("Icons/icon_lock"));
            Set(view, "checkIcon", Spr("Icons/icon_check"));
            Set(view, "starIcon", Spr("Icons/icon_star"));
            return view;
        }

        private static StubScreen BuildStub(Transform safe, string name, string title, string body)
        {
            RectTransform root = NewScreen(safe, name, out StubScreen screen);
            Use("Panel_Paper", root, "Paper");

            RectTransform back = Use("Button_IconRound", root, "Back");
            Face(back, T.Bubblegum);
            SetIcon(back, "icon_chevron_left", null, 24);
            Place(back, TL(18, 24, S.iconRoundSize.x, S.iconRoundSize.x), TL(40, 26, S.iconRoundSize.y, S.iconRoundSize.y));

            RectTransform coins = Use("Chip_Coin", root, "Coins");
            Place(coins, At(1, 1, -18, -50, 100, S.hudChipHeight.x, S.tiltCoin, px: 1f),
                At(1, 1, -40, -56, 110, S.hudChipHeight.y, S.tiltCoin, px: 1f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), S.hudChipFont);

            RectTransform card = Use("Panel_Card", root, "Body");
            Place(card, Band(0, 1, 24, 60, 24, 130), At(0.5f, 0.5f, 0, -40, 720, 470));

            RectTransform ribbon = Use("Panel_Ribbon", card, "Title");
            Text(ribbon, "Content/Label", title);
            Place(ribbon, At(0.5f, 1, 0, 0, 200, 48, S.tiltRibbon), At(0.5f, 1, 0, 0, 260, 52, S.tiltRibbon));

            RectTransform soon = Use("Chip_Pill", card, "Soon");
            ConfigurePill(soon, T.Lemon, Spr("Icons/icon_star"), White, "COMING SOON");
            Same(soon, At(0.5f, 0.5f, 0, 50, 180, S.pillHeight, -2f));

            TextMeshProUGUI text = Label("Placeholder", card, body, S.modalTextFont + 2, new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            text.textWrappingMode = TextWrappingModes.Normal;
            Same(text.rectTransform, At(0.5f, 0.5f, 0, -30, 300, 90));

            Set(screen, "titleLabel", Part<TMP_Text>(ribbon, "Content/Label"));
            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "backButton", back.GetComponent<Button>());
            Set(screen, "placeholderLabel", text);
            Set(screen, "title", title);
            Set(screen, "placeholder", body);
            return screen;
        }

        // --- 10. Pause -----------------------------------------------------------------------------
        private static PauseScreen BuildPause(Transform safe, HudScreen hud)
        {
            RectTransform root = NewScreen(safe, "Screen Pause", out PauseScreen screen);
            Use("Panel_Dim", root, "Dim");

            RectTransform card = Use("Panel_Card", root, "Card");
            Place(card, At(0.5f, 0.5f, 0, 0, 350, 420), At(0.5f, 0.5f, 0, 0, S.modalWidth + 30, 370));

            RectTransform ribbon = Use("Panel_Ribbon", card, "Ribbon");
            Face(ribbon, T.Aqua);
            TMP_Text rl = Part<TMP_Text>(ribbon, "Content/Label");
            rl.text = "PAUSED";
            rl.color = Ink;
            rl.fontSharedMaterial = Font.material;
            Same(ribbon, At(0.5f, 1, 0, 0, 190, 48, 2f));

            RectTransform close = Use("Button_IconRound", card, "Close");
            Face(close, T.Bubblegum);
            SetIcon(close, "icon_close", null, 20);
            Same(close, At(1, 1, -9, -7, 46, 46));

            TextMeshProUGUI title = Label("Title", card, "TAKE A BREATHER!", S.modalTitleFont, Ink);
            Same(title.rectTransform, At(0.5f, 1, 0, -74, 320, 40));
            TextMeshProUGUI body = Label("Body", card, "Your streak is safe while the race is paused.", S.modalTextFont,
                new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            body.textWrappingMode = TextWrappingModes.Normal;
            Same(body.rectTransform, At(0.5f, 1, 0, -124, 290, 52));

            Toggle sound = OptionRow(card, "Sound Row", "SOUND", At(0.5f, 1, 0, -190, 270, 44), At(0.5f, 1, 0, -190, 300, 44));
            Toggle arrows = OptionRow(card, "Arrows Row", "LANE ARROWS", At(0.5f, 1, 0, -242, 270, 44),
                Off(At(0.5f, 1, 0, -242, 300, 44)));

            RectTransform resume = Use("Button_Primary", card, "Resume");
            Text(resume, "Content/Row/Label", "RESUME");
            Place(resume, At(0.5f, 0, -60, 58, 170, 60), At(0.5f, 0, -70, 60, 190, 60));
            RectTransform quit = Use("Button_Secondary", card, "Quit");
            Text(quit, "Content/Row/Label", "QUIT");
            Place(quit, At(0.5f, 0, 92, 58, 116, 60), At(0.5f, 0, 104, 60, 130, 60));

            Set(screen, "animatedRoot", card);
            Set(screen, "showSeconds", S.popInSec);
            Set(screen, "fromScale", 0.6f);
            Set(screen, "resumeButton", resume.GetComponent<Button>());
            Set(screen, "closeButton", close.GetComponent<Button>());
            Set(screen, "homeButton", quit.GetComponent<Button>());
            Set(screen, "homeLabel", Part<TMP_Text>(quit, "Content/Row/Label"));
            Set(screen, "soundToggle", sound);
            Set(screen, "arrowsToggle", arrows);
            Set(screen, "hud", hud);
            return screen;
        }

        private static Toggle OptionRow(Transform card, string name, string label, Pl p, Pl l)
        {
            RectTransform row = UI(name, card);
            Place(row, p, l);
            TextMeshProUGUI text = Label("Label", row, label, 22f, Ink);
            text.alignment = TextAlignmentOptions.Left;
            Point(text.rectTransform, new Vector2(0, 0.5f), new Vector2(6, 0), new Vector2(180, 30), new Vector2(0, 0.5f));
            RectTransform toggle = Use("Control_Toggle", row, "Toggle");
            Point(toggle, new Vector2(1, 0.5f), Vector2.zero, S.toggleSize, new Vector2(1, 0.5f));
            return toggle.GetComponent<Toggle>();
        }

        // --- 4. Revive (SCREENS.md 4) ----------------------------------------------------------------
        private static ReviveScreen BuildRevive(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen Revive", out ReviveScreen screen);
            Use("Panel_Dim", root, "Dim");

            RectTransform card = Use("Panel_Card", root, "Card");
            Place(card, At(0.5f, 0.5f, 0, 10, 330, 400), At(0.5f, 0.5f, 0, 0, 400, 380));

            RectTransform ribbon = Use("Panel_Ribbon", card, "Ribbon");
            Face(ribbon, T.Sunshine);
            TMP_Text rl = Part<TMP_Text>(ribbon, "Content/Label");
            rl.text = "CONTINUE?";
            rl.color = Ink;
            rl.fontSharedMaterial = Font.material;
            Same(ribbon, At(0.5f, 1, 0, 0, 210, 48, -2f));

            // The ring drains with the offer: its arc becomes a radial fill from the top.
            RectTransform ring = Use("Control_CountdownRing", card, "Timer");
            Same(ring, At(0.5f, 1, 0, -112, 110, 110));
            Image arc = Part<Image>(ring, "Content/Face/Arc");
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Top;
            arc.fillClockwise = false;
            arc.fillAmount = 1f;

            RectTransform coins = Use("Button_Primary", card, "Revive Coins");
            SetIcon(coins, "icon_coin", null, 24);
            Text(coins, "Content/Row/Label", "REVIVE 50");
            Same(coins, At(0.5f, 1, 0, -212, 240, 60));

            RectTransform ad = Use("Button_Reward", card, "Revive Ad");
            SetIcon(ad, "icon_play", Ink, 18);
            Text(ad, "Content/Row/Label", "WATCH VIDEO");
            Same(ad, At(0.5f, 1, 0, -284, 240, S.secondaryHeight));

            RectTransform no = Use("Button_Link", card, "No Thanks");
            Same(no, At(0.5f, 0, 0, 30, 180, 44));

            Set(screen, "animatedRoot", card);
            Set(screen, "showSeconds", S.popInSec);
            Set(screen, "fromScale", 0.6f);
            Set(screen, "secondsLabel", Part<TMP_Text>(ring, "Content/Number"));
            Set(screen, "timerFill", arc);
            Set(screen, "coinsButton", coins.GetComponent<Button>());
            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "adRow", ad.gameObject);
            Set(screen, "adButton", ad.GetComponent<Button>());
            Set(screen, "adLabel", Part<TMP_Text>(ad, "Content/Row/Label"));
            Set(screen, "declineButton", no.GetComponent<Button>());
            return screen;
        }

        // --- 3. Game over --------------------------------------------------------------------------
        private static GameOverScreen BuildGameOver(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen Game Over", out GameOverScreen screen);
            Use("Panel_Dim", root, "Dim");

            RectTransform dizzy = UI("Dizzy", root);
            Place(dizzy, At(0, 1, 195, -262, 245, 224, 12f, 0.486f, 0.439f),
                At(0, 1, 250, -390, 330, 302, 10f, 0.486f, 0.439f));
            RectTransform art = Stretch(UI("Art", dizzy));
            Hero(art, dizzy: true, followEquipped: true, animate: true);
            RectTransform stars = UI("Stars", dizzy);
            Point(stars, new Vector2(0.486f, 0.9f), Vector2.zero, new Vector2(10, 10));
            for (int i = 0; i < 3; i++)
            {
                RectTransform star = UI("Star", stars);
                star.sizeDelta = Vector2.one * 30f;
                Img(star, Spr("Icons/icon_star"), T.Sunshine);
            }
            var orbit = stars.gameObject.AddComponent<OrbitChildren>();
            Set(orbit, "radius", new Vector2(78f, 20f));

            RectTransform card = Use("Panel_Card", root, "Card");
            Place(card, Band(1, 1, 28, -638, 28, 338, 1f), At(0, 1, 810, -365, 660, 430, 1f));

            RectTransform ribbon = Use("Panel_Ribbon", card, "Ribbon");
            Place(ribbon, At(0.5f, 1, 0, 0, 170, S.ribbonHeight.x, S.tiltRibbon),
                At(0.5f, 1, 0, 0, 240, S.ribbonHeight.y, S.tiltRibbon));

            TextMeshProUGUI caption = Label("Caption", card, "YOUR SCORE", 20f, Ink, null, 3f);
            Responsive(caption, new Vector2(20, 26));
            Place(caption.rectTransform, At(0.5f, 1, 0, -50, 300, 26), At(0.5f, 1, 0, -68, 400, 32));

            TextMeshProUGUI scoreText = Label("Score", card, "12", S.resultScoreFont.x, T.CandyPink, MatShadowLarge);
            Responsive(scoreText, S.resultScoreFont);
            Place(scoreText.rectTransform, At(0.5f, 1, 0, -112, 300, 100), At(0.5f, 1, 0, -146, 400, 124));

            RectTransform best = Use("Chip_Pill", card, "Best");
            ConfigurePill(best, T.Lemon, null, White, "BEST 18");
            Place(best, At(0.5f, 1, -7, -182, 110, 38, px: 1f), At(0.5f, 1, -8, -238, 130, 46, px: 1f));
            Responsive(Part<TMP_Text>(best, "Content/Row/Label"), new Vector2(19, 24));
            RectTransform coins = Use("Chip_Pill", card, "Coins");
            ConfigurePill(coins, T.Ice, Spr("Icons/icon_coin"), White, "+8 COINS");
            Place(coins, At(0.5f, 1, 7, -182, 120, 38, px: 0f), At(0.5f, 1, 8, -238, 150, 46, px: 0f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), new Vector2(19, 24));

            RectTransform xpChip = Use("Chip_Pill", card, "XP");
            ConfigurePill(xpChip, T.Lilac, Spr("Icons/icon_star"), White, "+12 XP");
            Place(xpChip, At(1, 0, -10, 0, 100, 34, 6f, px: 1f, py: 0.5f), At(1, 1, -18, -16, 120, 40, 6f, px: 1f, py: 1f));

            RectTransform mistake = UI("Mistake", card);
            Place(mistake, At(0.5f, 1, 0, -232, 320, 30), At(0.5f, 1, 0, -292, 560, 32));
            var row = mistake.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 8;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            Vector2 mistakeFont = new Vector2(16, 20);
            TextMeshProUGUI said = Label("Sign Said", mistake, "Sign said MINT", mistakeFont.x, Ink);
            Responsive(said, mistakeFont);
            Image signEmblem = Icon(mistake, Spr("Gates/emblem_mint"), 26, White, "Sign Swatch");
            TextMeshProUGUI hit = Label("You Hit", mistake, "You hit YELLOW", mistakeFont.x, Ink);
            Responsive(hit, mistakeFont);
            Image hitEmblem = Icon(mistake, Spr("Gates/emblem_lemon"), 26, White, "Hit Swatch");

            // HOME / RETRY / SHOP: icon stickers under the card in portrait, labelled pills inside it in landscape.
            RectTransform home = Use("Button_IconSquare", root, "Home");
            SetIcon(home, "icon_home", null, 30);
            Text(home, "Content/Row/Label", "HOME");
            SplitIconLabel(home);
            SetRadius(home, S.radiusMd, 0f);
            Place(home, At(0.5f, 1, -108, -724, 68, 68, S.tiltPause), At(0, 1, 625, -509, 112, 60));

            RectTransform retry = Use("Button_PrimaryLarge", root, "Retry");
            SetIcon(retry, "icon_retry", Ink, 50);
            Text(retry, "Content/Row/Label", "RETRY");
            SplitIconLabel(retry);
            Responsive(Part<TMP_Text>(retry, "Content/Row/Label"), new Vector2(34, 34));
            Place(retry, At(0.5f, 1, 0, -724, 104, 104), At(0, 1, 805, -509, 214, 76));
            var pulse = retry.gameObject.AddComponent<IdlePulse>();
            Set(pulse, "periodSeconds", S.playPulsePeriod);
            Set(pulse, "peakScale", S.playPulseScale);
            RectTransform space = Use("Chip_KeyCap", Part<RectTransform>(retry, "Content/Row"), "Key Space");
            Text(space, "Content/Row/Label", "SPACE");
            var spaceLe = space.gameObject.AddComponent<LayoutElement>();
            spaceLe.preferredWidth = 64; spaceLe.preferredHeight = 28;
            Place(space, Off(At(0.5f, 0.5f, 0, 0, 64, 28)), At(0.5f, 0.5f, 0, 0, 64, 28));

            RectTransform shop = Use("Button_IconSquare", root, "Shop");
            Face(shop, T.Bubblegum);
            SetIcon(shop, "icon_shop", null, 30);
            Text(shop, "Content/Row/Label", "SHOP");
            SplitIconLabel(shop);
            SetRadius(shop, S.radiusMd, 0f);
            Place(shop, At(0.5f, 1, 108, -724, 68, 68, -S.tiltPause), At(0, 1, 990, -509, 106, 60));

            RectTransform ad = Use("Button_Reward", root, "Watch Ad");
            SetIcon(ad, "icon_play", Ink, 18);
            Place(ad, At(0.5f, 0, 0, 36, 230, 50), At(0, 1, 810, -628, 250, S.secondaryHeight));

            Set(screen, "animatedRoot", card);
            Set(screen, "showSeconds", S.popInSec);
            Set(screen, "fromScale", 0.6f);
            Set(screen, "hideWhileOpen", WorldKartArt());
            Set(screen, "headlineLabel", Part<TMP_Text>(ribbon, "Content/Label"));
            Set(screen, "scoreLabel", scoreText);
            Set(screen, "bestLabel", Part<TMP_Text>(best, "Content/Row/Label"));
            Set(screen, "bestChip", best.gameObject);
            Set(screen, "scoreCaption", caption);
            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "xpLabel", Part<TMP_Text>(xpChip, "Content/Row/Label"));
            Set(screen, "mistakeRow", mistake.gameObject);
            Set(screen, "signSwatch", signEmblem);
            Set(screen, "hitSwatch", hitEmblem);
            Set(screen, "mistakeLabel", said);
            Set(screen, "mistakeHitLabel", hit);
            Set(screen, "retryButton", retry.GetComponent<Button>());
            Set(screen, "homeButton", home.GetComponent<Button>());
            Set(screen, "shopButton", shop.GetComponent<Button>());
            Set(screen, "watchAdRow", ad.gameObject);
            Set(screen, "watchAdButton", ad.GetComponent<Button>());
            Set(screen, "watchAdLabel", Part<TMP_Text>(ad, "Content/Row/Label"));
            Set(screen, "countUpMsPerPoint", S.scoreCountUpMsPerPoint);
            return screen;
        }

        /// <summary>Icon only in portrait, label only in landscape.</summary>
        private static void SplitIconLabel(RectTransform button)
        {
            RectTransform icon = Part<RectTransform>(button, "Content/Row/Icon");
            RectTransform label = Part<RectTransform>(button, "Content/Row/Label");
            icon.gameObject.SetActive(true);
            label.gameObject.SetActive(true);
            var irr = icon.gameObject.AddComponent<ResponsiveRect>();
            var lrr = label.gameObject.AddComponent<ResponsiveRect>();
            Set(irr, "driveRect", false);
            Set(lrr, "driveRect", false);
            WriteActive(irr, true, false);
            WriteActive(lrr, false, true);
        }

        private static void WriteActive(ResponsiveRect rr, bool portrait, bool landscape)
        {
            var so = new SerializedObject(rr);
            so.FindProperty("portrait").FindPropertyRelative("active").boolValue = portrait;
            so.FindProperty("landscape").FindPropertyRelative("active").boolValue = landscape;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- 5. Zone banner -----------------------------------------------------------------------
        private static ZoneBannerView BuildZoneBannerOverlay(Transform safe)
        {
            RectTransform host = Stretch(UI("Zone Banner", safe));
            RectTransform banner = Use("Control_ZoneBanner", host, "Banner");
            Place(banner,
                // Top of the screen, in the sky: the middle of the screen is where the prompt plate
                // rides with the gate row, and the banner must never hide the colour word.
                new Pl { aMin = new Vector2(-0.08f, 1f), aMax = new Vector2(1.08f, 1f), pivot = new Vector2(0.5f, 0.5f),
                         oMin = new Vector2(0, -S.zoneBannerCentreFromTop.x - S.zoneBannerHeight.x / 2),
                         oMax = new Vector2(0, -S.zoneBannerCentreFromTop.x + S.zoneBannerHeight.x / 2),
                         rot = S.zoneBannerTilt, on = true, scale = S.zoneBannerScale.x },
                new Pl { aMin = new Vector2(0.15f, 1f), aMax = new Vector2(0.85f, 1f), pivot = new Vector2(0.5f, 0.5f),
                         oMin = new Vector2(0, -S.zoneBannerCentreFromTop.y - S.zoneBannerHeight.y / 2),
                         oMax = new Vector2(0, -S.zoneBannerCentreFromTop.y + S.zoneBannerHeight.y / 2),
                         rot = S.zoneBannerTilt, on = true, scale = S.zoneBannerScale.y });

            var view = host.gameObject.AddComponent<ZoneBannerView>();
            Set(view, "banner", banner);
            Set(view, "background", Part<Image>(banner, "Content/Face"));
            Set(view, "zoneNumberLabel", Part<TMP_Text>(banner, "Chip/Content/Row/Label"));
            Set(view, "zoneNameLabel", Part<TMP_Text>(banner, "Content/Title"));
            float total = S.zoneBannerSec;
            Set(view, "slideInSeconds", total * S.zoneBannerPhases.x);
            Set(view, "holdSeconds", total * (S.zoneBannerPhases.y - S.zoneBannerPhases.x));
            Set(view, "slideOutSeconds", total * (S.zoneBannerPhases.z - S.zoneBannerPhases.y));
            return view;
        }

        // =====================================================================================
        // Gameplay: the word now lives on the HUD sign plate, not on a board over the gates.
        // =====================================================================================

        /// <summary>Candy-stripe kerbs and dashed lane lines, as drawn in the Gameplay mockup.</summary>
        private static void PatchTrackSegment()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(TrackSegmentPath);
            try
            {
                TrackSegment segment = contents.GetComponent<TrackSegment>();
                if (segment == null) return;
                var so = new SerializedObject(segment);
                Sprite pattern = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/Sprites/World/dash_pattern.png");
                so.FindProperty("dashPattern").objectReferenceValue = pattern;

                foreach (string side in new[] { "Left", "Right" })
                {
                    var kerb = so.FindProperty("kerb" + side).objectReferenceValue as SpriteRenderer;
                    if (kerb == null) continue;
                    string stripeName = "Kerb Stripe " + side;
                    Transform existing = kerb.transform.parent.Find(stripeName);
                    if (existing != null) Object.DestroyImmediate(existing.gameObject);

                    GameObject copy = Object.Instantiate(kerb.gameObject, kerb.transform.parent);
                    copy.name = stripeName;
                    var sr = copy.GetComponent<SpriteRenderer>();
                    sr.sprite = pattern;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.color = Color.white;
                    sr.sortingOrder = kerb.sortingOrder + 1;
                    so.FindProperty("kerbStripe" + side).objectReferenceValue = sr;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, TrackSegmentPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void PatchGateRow()
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(GateRowPath);
            try
            {
                GateRow row = contents.GetComponent<GateRow>();
                GateSignView sign = contents.GetComponentInChildren<GateSignView>(true);
                if (row != null) Set(row, "sign", null);
                if (sign != null)
                {
                    sign.gameObject.SetActive(false);
                    Vector3 p0 = sign.transform.localPosition;
                    sign.transform.localPosition = new Vector3(0f, S.signAnchorY, p0.z);
                    if (row != null) Set(row, "signAnchor", sign.transform);
                }

                foreach (Gate gate in contents.GetComponentsInChildren<Gate>(true))
                {
                    var so = new SerializedObject(gate);
                    var emblem = so.FindProperty("emblem").objectReferenceValue as SpriteRenderer;
                    if (emblem == null) continue;
                    Vector3 p = emblem.transform.localPosition;
                    emblem.transform.localPosition = new Vector3(p.x, S.gateEmblemY, p.z);
                    emblem.transform.localScale = Vector3.one * S.gateEmblemScale;
                }
                PrefabUtility.SaveAsPrefabAsset(contents, GateRowPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
