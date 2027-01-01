using System;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds the four modes (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md). Safe to re-run.
    ///
    ///   Data/Modes/Mode_*.asset    created with the launch numbers if missing. After that only the
    ///                              card art, id and kind are refreshed; the numbers are tuned in the
    ///                              inspector and kept.
    ///   Data/Modes/ModeSet.asset   the card order, Classic first (the fallback).
    ///   Icons/icon_clock, icon_zen import settings (Tools/make_mode_icons.py draws them)
    ///   Game.unity                 GameManager.modes
    /// </summary>
    public static class ModeBuilder
    {
        private const string Root = "Assets/_Game";
        private const string Folder = Root + "/Data/Modes";
        private const string SetPath = Folder + "/ModeSet.asset";
        private const string ScenePath = Root + "/Scenes/Game.unity";
        private const string Icons = Root + "/Art/Sprites/Icons/";

        private struct Spec
        {
            public string id, title, rules, icon, colour, board;
            public ModeKind kind;
            public int level;
            public float coinRate;
        }

        private static readonly Spec[] Launch =
        {
            new Spec { id = "classic", title = "CLASSIC", rules = "One wrong gate ends the run.", icon = "icon_play",
                colour = "#FF4D8D", kind = ModeKind.Classic, level = 1, coinRate = 1f, board = "score" },
            new Spec { id = "zen", title = "ZEN", rules = "No game over. Just cruise.", icon = "icon_zen",
                colour = "#43D9AD", kind = ModeKind.Zen, level = 1, coinRate = 0.5f, board = "" },
            new Spec { id = "daily", title = "DAILY CHALLENGE", rules = "Same road for everyone today.", icon = "icon_daily",
                colour = "#FFC53D", kind = ModeKind.Daily, level = 3, coinRate = 1f, board = "daily" },
            new Spec { id = "time_attack", title = "TIME ATTACK", rules = "60 seconds. Perfects add time.", icon = "icon_clock",
                colour = "#2EC5FF", kind = ModeKind.TimeAttack, level = 5, coinRate = 1f, board = "time_attack" },
        };

        [MenuItem("Candy Kart/Rebuild Modes", priority = 34)]
        public static void Rebuild()
        {
            foreach (string icon in new[] { "icon_clock", "icon_zen" }) ImportIcon(icon);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root + "/Data", "Modes");

            var modes = new ModeDef[Launch.Length];
            for (int i = 0; i < Launch.Length; i++) modes[i] = Ensure(Launch[i]);

            ModeSet set = AssetDatabase.LoadAssetAtPath<ModeSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ModeSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.modes = modes;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            WireScene();
        }

        public static void RunBatch()
        {
            try { Rebuild(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static ModeDef Ensure(Spec spec)
        {
            string path = $"{Folder}/Mode_{spec.id}.asset";
            ModeDef mode = AssetDatabase.LoadAssetAtPath<ModeDef>(path);
            if (mode == null)
            {
                mode = ScriptableObject.CreateInstance<ModeDef>();
                mode.title = spec.title;
                mode.rulesLine = spec.rules;
                mode.unlockLevel = spec.level;
                mode.coinRate = spec.coinRate;
                mode.leaderboardKey = spec.board;
                AssetDatabase.CreateAsset(mode, path);
            }
            mode.id = spec.id;
            mode.kind = spec.kind;
            mode.icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icons + spec.icon + ".png");
            if (mode.icon == null) throw new Exception($"[modes] icon {spec.icon} missing");
            ColorUtility.TryParseHtmlString(spec.colour, out mode.colour);
            EditorUtility.SetDirty(mode);
            return mode;
        }

        /// <summary>
        /// The icon kit's import settings (UIKitBuilder.FixImport), applied here so the sprite id
        /// the mode assets point at is the final one: a later reimport with other settings would
        /// replace it and leave the cards showing a white square.
        /// </summary>
        private static void ImportIcon(string name)
        {
            string path = Icons + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti))
                throw new Exception($"[modes] {path} missing: run Tools/make_mode_icons.py");
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.spritePixelsPerUnit = 100f;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.spriteBorder = Vector4.zero;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(st);
            ti.SaveAndReimport();
        }

        private static void WireScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // Load after OpenScene: an asset made earlier in this call can be unloaded by it.
            var set = AssetDatabase.LoadAssetAtPath<ModeSet>(SetPath);
            if (set == null) throw new Exception("[modes] ModeSet did not save");

            var game = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            if (game == null) throw new Exception("[modes] no GameManager in Game.unity");
            var so = new SerializedObject(game);
            so.FindProperty("modes").objectReferenceValue = set;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (new SerializedObject(game).FindProperty("modes").objectReferenceValue == null)
                throw new Exception("[modes] GameManager.modes did not stick");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[modes] {set.modes.Length} modes wired");
        }
    }
}
