using System;
using System.IO;
using CandyKart.Data;
using CandyKart.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Creates the SoundDesign asset, wires it into the AudioManager in Game.unity, and can export
    /// every synthesised sound as a WAV preview (with level stats) to audition outside the game.
    /// Nothing exported is imported into Assets: the game renders its own audio at startup.
    /// </summary>
    public static class AudioBuilder
    {
        private const string DesignPath = "Assets/_Game/Data/Config/SoundDesign.asset";
        private const string ScenePath = "Assets/_Game/Scenes/Game.unity";

        [MenuItem("Candy Kart/Audio/Create + Wire Sound Design")]
        public static void Wire()
        {
            SoundDesign design = AssetDatabase.LoadAssetAtPath<SoundDesign>(DesignPath);
            if (design == null)
            {
                design = ScriptableObject.CreateInstance<SoundDesign>();
                AssetDatabase.CreateAsset(design, DesignPath);
                AssetDatabase.SaveAssets();
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>(FindObjectsInactive.Include);
            if (manager == null) throw new Exception("[audio] no AudioManager in Game.unity");
            var so = new SerializedObject(manager);
            so.FindProperty("design").objectReferenceValue = design;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            EditorSceneManager.SaveScene(manager.gameObject.scene);
            Debug.Log("[audio] SoundDesign wired into " + manager.name);
        }

        [MenuItem("Candy Kart/Audio/Export WAV Previews")]
        public static void ExportMenu()
        {
            string dir = EditorUtility.SaveFolderPanel("Export synth previews", "", "CandyKartAudio");
            if (!string.IsNullOrEmpty(dir)) Export(dir);
        }

        /// <summary>Batch: -executeMethod CandyKart.EditorTools.AudioBuilder.RunBatch -candyAudioOut &lt;dir&gt;</summary>
        public static void RunBatch()
        {
            try
            {
                Wire();
                string[] args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-candyAudioOut");
                if (i >= 0 && i + 1 < args.Length) Export(args[i + 1]);
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void Export(string dir)
        {
            SoundDesign d = AssetDatabase.LoadAssetAtPath<SoundDesign>(DesignPath);
            if (d == null) d = ScriptableObject.CreateInstance<SoundDesign>();
            Directory.CreateDirectory(dir);
            var t0 = DateTime.Now;
            foreach (SoundDesign.Sfx s in d.sfx)
            {
                float[] pcm = Synth.RenderSfx(s, d.sampleRate);
                Write(Path.Combine(dir, $"sfx_{s.name}.wav"), pcm, d.sampleRate);
                Stats("sfx_" + s.name, pcm, d.sampleRate);
            }

            float[] menu = null, runBase = null, runLead = null;
            foreach (SoundDesign.Track t in d.tracks)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                float[] pcm = Synth.RenderTrack(d, t, d.sampleRate);
                Debug.Log($"[audio] render {t.name}: {sw.ElapsedMilliseconds} ms");
                Write(Path.Combine(dir, $"music_{t.name}.wav"), Loop(pcm, 2), d.sampleRate);
                Stats("music_" + t.name, pcm, d.sampleRate);
                if (t.name == "menu") menu = pcm;
                if (t.name == "run_base") runBase = pcm;
                if (t.name == "run_lead") runLead = pcm;
            }

            // What the race sounds like with a streak going: both layers together.
            if (runBase != null && runLead != null && runBase.Length == runLead.Length)
            {
                var mix = new float[runBase.Length];
                for (int i = 0; i < mix.Length; i++) mix[i] = Mathf.Clamp(runBase[i] + runLead[i], -1f, 1f);
                Write(Path.Combine(dir, "music_run_full.wav"), Loop(mix, 2), d.sampleRate);
                Stats("music_run_full", mix, d.sampleRate);
            }
            Debug.Log($"[audio] exported to {dir} in {(DateTime.Now - t0).TotalMilliseconds:0} ms");
        }

        private static float[] Loop(float[] pcm, int times)
        {
            var o = new float[pcm.Length * times];
            for (int i = 0; i < times; i++) Array.Copy(pcm, 0, o, i * pcm.Length, pcm.Length);
            return o;
        }

        private static void Stats(string name, float[] pcm, int rate)
        {
            double sum = 0; float peak = 0f;
            foreach (float v in pcm) { sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); }
            float rms = (float)Math.Sqrt(sum / Math.Max(1, pcm.Length));
            Debug.Log($"[audio] {name,-18} {pcm.Length / (float)rate,6:0.00}s  peak {peak:0.00}  rms {rms:0.000}");
        }

        private static void Write(string path, float[] pcm, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = pcm.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2);
                w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                foreach (float v in pcm) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f));
            }
        }
    }
}
