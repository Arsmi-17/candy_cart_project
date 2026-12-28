using UnityEditor;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Runs every scene builder in the one order that works, so nobody has to remember it:
    /// the kart (frames, tint masks, exhaust), the modes, UI kit + screens, then scenery (it re-creates what the UI builder resets on the road
    /// tile), then power-ups + road items, then the shop data. Each step is safe to re-run.
    ///
    /// From a terminal, with the editor closed:
    ///   Unity.exe -batchmode -projectPath . -executeMethod CandyKart.EditorTools.RebuildAll.RunBatch -quit -logFile -
    /// </summary>
    public static class RebuildAll
    {
        [MenuItem("Candy Kart/Rebuild All (UI + Scenery + Power-Ups + Shop)", priority = 39)]
        public static void Run()
        {
            KartFxBuilder.Rebuild();
            ModeBuilder.Rebuild();
            DailyBuilder.Rebuild();
            UIKitBuilder.RebuildAll();
            SceneryBuilder.Rebuild();
            RoadItemBuilder.Rebuild();
            ShopBuilder.Rebuild();
            Debug.Log("[rebuild] all builders done");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
