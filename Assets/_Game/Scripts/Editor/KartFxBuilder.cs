using System.Linq;
using CandyKart.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Wires the rendered kart into Game.unity: the idle-drive frame loop on the kart body
    /// (Tools/kart3d renders it) and a particle exhaust that replaces the old static puff sprites.
    /// The body draws through the Kart Tint shader with KartLook dressing it in the equipped
    /// colours and trail (M2 part 2). Safe to re-run.
    /// </summary>
    public static class KartFxBuilder
    {
        private const string ScenePath = "Assets/_Game/Scenes/Game.unity";
        private const string AnimDir = "Assets/_Game/Art/Sprites/Kart/Anim";
        private const string PuffPath = "Assets/_Game/Art/Sprites/World/fx_puff.png";
        private const string SpriteMaterialPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        // Exhaust tuning (world units / seconds). Exhaust sits on the kart's two pipes.
        private static readonly Vector3 ExhaustLocal = new Vector3(0f, 0.12f, -0.05f);
        private const float ExhaustSpan = 0.34f;
        private const float PuffRate = 18f;
        private static readonly Vector2 PuffLife = new Vector2(0.5f, 0.75f);
        private static readonly Vector2 PuffSize = new Vector2(0.2f, 0.32f);
        private static readonly Vector2 PuffBack = new Vector2(-1.1f, -0.6f);   // towards the camera
        private static readonly Vector2 PuffRise = new Vector2(0.55f, 1.0f);
        private const float PuffSpread = 0.35f;
        private const float FrameFps = 12f;
        private const string FramePrefix = "kart_classic_";

        [MenuItem("Candy Kart/Rebuild Kart Animation + Exhaust")]
        public static void Rebuild()
        {
            ImportSettings();
            KartTintAssets.ImportAll();
            KartTintAssets.SpriteMaterial();
            KartTintAssets.UIMaterial();   // both shaders are compile-checked here
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            KartController kart = Object.FindFirstObjectByType<KartController>(FindObjectsInactive.Include);
            if (kart == null) throw new System.Exception("[kartfx] no KartController in Game.unity");
            var so = new SerializedObject(kart);
            var body = so.FindProperty("body").objectReferenceValue as Transform;
            var puffs = so.FindProperty("exhaustPuffs").objectReferenceValue as GameObject;
            if (body == null) throw new System.Exception("[kartfx] KartController.body is empty");

            // Frame loop on the body sprite.
            // Only the kart's own loop: the folder also holds the menu / game-over hero loops.
            Sprite[] frames = AssetDatabase.FindAssets("t:Sprite", new[] { AnimDir })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => System.IO.Path.GetFileName(p).StartsWith(FramePrefix)).OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>).Where(s => s != null).ToArray();
            if (frames.Length == 0) throw new System.Exception("[kartfx] no frames in " + AnimDir);
            // The renderer that already carries the animator (re-runs), else the one showing the kart.
            SpriteFrameAnimator existing = body.GetComponentInChildren<SpriteFrameAnimator>(true);
            SpriteRenderer bodyRenderer = existing != null
                ? existing.GetComponent<SpriteRenderer>()
                : body.GetComponentsInChildren<SpriteRenderer>(true)
                    .FirstOrDefault(r => r.sprite != null && r.sprite.name.StartsWith(FramePrefix.TrimEnd('_')));
            if (bodyRenderer == null) throw new System.Exception("[kartfx] no kart_classic SpriteRenderer under the kart body");
            bodyRenderer.sprite = frames[0];
            var anim = bodyRenderer.GetComponent<SpriteFrameAnimator>();
            if (anim == null) anim = bodyRenderer.gameObject.AddComponent<SpriteFrameAnimator>();
            var aso = new SerializedObject(anim);
            var fp = aso.FindProperty("frames");
            fp.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) fp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            aso.FindProperty("fps").floatValue = FrameFps;
            aso.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("bodyFrames").objectReferenceValue = anim;

            // Exhaust: one particle system on the existing Puffs object (KartController toggles it).
            if (puffs == null)
            {
                puffs = new GameObject("Puffs");
                puffs.transform.SetParent(body, false);
                so.FindProperty("exhaustPuffs").objectReferenceValue = puffs;
            }
            for (int i = puffs.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(puffs.transform.GetChild(i).gameObject);
            puffs.transform.localPosition = ExhaustLocal;
            puffs.transform.localRotation = Quaternion.identity;
            puffs.transform.localScale = Vector3.one;
            BuildExhaust(puffs, bodyRenderer.sortingLayerID, bodyRenderer.sortingOrder + 1);

            // Recolourable: the tint shader, and KartLook to set the colours and the trail.
            // Loaded by path after the scene opened, so the reference cannot save as empty.
            bodyRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(KartTintAssets.SpriteMaterialPath);
            if (bodyRenderer.sharedMaterial == null) throw new System.Exception("[kartfx] KartTintSprite.mat missing");
            var look = bodyRenderer.GetComponent<KartLook>();
            if (look == null) look = bodyRenderer.gameObject.AddComponent<KartLook>();
            var lso = new SerializedObject(look);
            lso.FindProperty("exhaust").objectReferenceValue = puffs.GetComponent<ParticleSystem>();
            lso.FindProperty("defaultParticle").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(PuffPath);
            lso.ApplyModifiedPropertiesWithoutUndo();

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(kart.gameObject.scene);
            EditorSceneManager.SaveScene(kart.gameObject.scene);
            Debug.Log($"[kartfx] {frames.Length} frames on {bodyRenderer.name}, exhaust on {puffs.name}, tint + KartLook");
        }

        public static void RunBatch()
        {
            try { Rebuild(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static void ImportSettings()
        {
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { AnimDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(path).StartsWith(FramePrefix)) Sprite(path, 0f, false);
            }
            Sprite(PuffPath, 128f, true);
        }

        /// <summary>ppu 0 keeps the importer's value (the kart frames carry theirs in the .meta).</summary>
        private static void Sprite(string path, float ppu, bool centrePivot)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            if (ppu > 0f) ti.spritePixelsPerUnit = ppu;
            if (centrePivot)
            {
                var s = new TextureImporterSettings();
                ti.ReadTextureSettings(s);
                s.spriteAlignment = (int)SpriteAlignment.Center;
                ti.SetTextureSettings(s);
            }
            ti.SaveAndReimport();
        }

        private static void BuildExhaust(GameObject go, int sortingLayer, int sortingOrder)
        {
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(PuffLife.x, PuffLife.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(PuffSize.x, PuffSize.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.86f, 0.93f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 40;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = PuffRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(ExhaustSpan, 0.01f, 0.01f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-PuffSpread, PuffSpread);
            vel.y = new ParticleSystem.MinMaxCurve(PuffRise.x, PuffRise.y);
            vel.z = new ParticleSystem.MinMaxCurve(PuffBack.x, PuffBack.y);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1.15f), new Keyframe(1f, 1.5f)));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.2f, 0f), new GradientAlphaKey(0.95f, 0.08f),
                        new GradientAlphaKey(0.7f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;

            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Sprites;
            while (sheet.spriteCount > 0) sheet.RemoveSprite(0);
            var puff = AssetDatabase.LoadAssetAtPath<Sprite>(PuffPath);
            if (puff == null) throw new System.Exception("[kartfx] missing " + PuffPath);
            sheet.AddSprite(puff);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
            r.sortingLayerID = sortingLayer;
            r.sortingOrder = sortingOrder;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
