using System;
using System.Linq;
using CandyKart.Core;
using CandyKart.Daily;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds the daily missions (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md). Safe to re-run.
    ///
    ///   Data/Daily/Mission_*.asset   created with the launch targets if missing. After that only id, kind,
    ///                                difficulty and scope are refreshed; targets and text are tuned in the
    ///                                inspector and kept.
    ///   Data/Daily/MissionSet.asset  the pool
    ///   Game.unity                   a MissionTracker beside the GameManager, wired to both
    /// </summary>
    public static class DailyBuilder
    {
        private const string Root = "Assets/_Game";
        private const string Folder = Root + "/Data/Daily";
        private const string SetPath = Folder + "/MissionSet.asset";
        private const string ScenePath = Root + "/Scenes/Game.unity";

        private struct Spec
        {
            public string id, text, colour, word;
            public MissionKind kind;
            public MissionDifficulty difficulty;
            public MissionScope scope;
            public int target;

            public Spec(string id, MissionKind kind, MissionDifficulty difficulty, MissionScope scope, int target,
                string text, string colour = "", string word = "")
            {
                this.id = id; this.kind = kind; this.difficulty = difficulty; this.scope = scope;
                this.target = target; this.text = text; this.colour = colour; this.word = word;
            }
        }

        private const MissionDifficulty E = MissionDifficulty.Easy, M = MissionDifficulty.Medium, H = MissionDifficulty.Hard;
        private const MissionScope Today = MissionScope.Today, Run = MissionScope.PerRun;

        // Targets: Docs/ECONOMY.md "Daily". Easy fits in a run or two, hard needs a good run.
        private static readonly Spec[] Launch =
        {
            new Spec("e_runs", MissionKind.Runs, E, Today, 2, "Play {n} runs"),
            new Spec("e_gumdrops", MissionKind.Gumdrops, E, Today, 15, "Collect {n} gumdrops"),
            new Spec("e_perfects", MissionKind.Perfects, E, Today, 5, "Get {n} Perfects"),
            new Spec("e_mint", MissionKind.ColourGates, E, Today, 10, "Pass {n} {colour} gates", "mint", "MINT"),
            new Spec("m_combo", MissionKind.Combo, M, Run, 4, "Reach combo x{n} in one run"),
            new Spec("m_powerups", MissionKind.PowerUps, M, Today, 3, "Use {n} power-ups"),
            new Spec("m_avoid", MissionKind.AvoidRows, M, Today, 5, "Clear {n} AVOID rows"),
            new Spec("m_pink", MissionKind.ColourGates, M, Today, 20, "Pass {n} {colour} gates", "pink", "PINK"),
            new Spec("m_zen", MissionKind.ZenGates, M, Run, 25, "Finish a Zen run of {n} gates"),
            new Spec("h_zone", MissionKind.ReachZone, H, Run, 3, "Reach zone {n}"),
            new Spec("h_lies", MissionKind.LyingSigns, H, Today, 8, "Beat {n} lying signs"),
            new Spec("h_ta", MissionKind.TimeAttackScore, H, Run, 1500, "Score {n} in Time Attack"),
            new Spec("h_perfects", MissionKind.Perfects, H, Run, 12, "Get {n} Perfects in one run"),
        };

        [MenuItem("Candy Kart/Rebuild Daily", priority = 35)]
        public static void Rebuild()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root + "/Data", "Daily");
            MissionTemplate[] templates = Launch.Select(Ensure).ToArray();

            MissionSet set = AssetDatabase.LoadAssetAtPath<MissionSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<MissionSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            // Keep missions added by hand; launch ones first.
            set.templates = templates.Concat((set.templates ?? new MissionTemplate[0])
                .Where(t => t != null && !templates.Contains(t))).ToArray();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            WireScene();
        }

        public static void RunBatch()
        {
            try { Rebuild(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static MissionTemplate Ensure(Spec spec)
        {
            string path = $"{Folder}/Mission_{spec.id}.asset";
            MissionTemplate t = AssetDatabase.LoadAssetAtPath<MissionTemplate>(path);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<MissionTemplate>();
                t.target = spec.target;
                t.text = spec.text;
                t.colourId = spec.colour;
                t.colourWord = spec.word;
                AssetDatabase.CreateAsset(t, path);
            }
            t.id = spec.id;
            t.kind = spec.kind;
            t.difficulty = spec.difficulty;
            t.scope = spec.scope;
            EditorUtility.SetDirty(t);
            return t;
        }

        private static void WireScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var set = AssetDatabase.LoadAssetAtPath<MissionSet>(SetPath);
            if (set == null) throw new Exception("[daily] MissionSet did not save");

            var game = UnityEngine.Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            if (game == null) throw new Exception("[daily] no GameManager in Game.unity");
            // Unity's null: test with ==, never ??.
            MissionTracker tracker = game.GetComponent<MissionTracker>();
            if (tracker == null) tracker = game.gameObject.AddComponent<MissionTracker>();
            var so = new SerializedObject(tracker);
            so.FindProperty("game").objectReferenceValue = game;
            so.FindProperty("missions").objectReferenceValue = set;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (new SerializedObject(tracker).FindProperty("missions").objectReferenceValue == null)
                throw new Exception("[daily] MissionTracker.missions did not stick");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[daily] {set.templates.Length} missions wired");
        }
    }
}
