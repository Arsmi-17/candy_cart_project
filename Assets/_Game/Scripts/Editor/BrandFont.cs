using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds the Lilita One SDF asset and puts it on every piece of text in the game.
    ///
    /// The design is carried almost entirely by this typeface, so shipping with TextMeshPro's
    /// bundled Liberation Sans makes the whole thing read as a different product.
    /// </summary>
    public static class BrandFont
    {
        private const string Ttf = "Assets/_Game/Art/Fonts/LilitaOne-Regular.ttf";
        private const string Output = "Assets/_Game/Art/Fonts/LilitaOne SDF.asset";

        [MenuItem("Candy Kart/Apply Brand Font", priority = 41)]
        public static void Apply()
        {
            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Output) ?? Build();
            if (fontAsset == null)
            {
                Debug.LogError($"[font] could not build from {Ttf}");
                return;
            }

            int changed = 0;

            // Prefabs first: a scene may hold instances of them.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                int n = Retarget(root.GetComponentsInChildren<TMP_Text>(true), fontAsset);
                if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                changed += n;
                if (n > 0) Debug.Log($"[font] {path}: {n}");
            }

            foreach (string path in new[] { "Assets/_Game/Scenes/Game.unity", "Assets/_Game/Scenes/Boot.unity" })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var texts = new List<TMP_Text>();
                foreach (GameObject root in scene.GetRootGameObjects())
                    texts.AddRange(root.GetComponentsInChildren<TMP_Text>(true));

                int n = Retarget(texts, fontAsset);
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                changed += n;
                Debug.Log($"[font] {path}: {n}");
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[font] retargeted {changed} text objects onto {fontAsset.name}");
        }

        private static int Retarget(IEnumerable<TMP_Text> texts, TMP_FontAsset fontAsset)
        {
            int n = 0;
            foreach (TMP_Text text in texts)
            {
                if (text == null || text.font == fontAsset) continue;
                text.font = fontAsset;
                text.fontSharedMaterial = fontAsset.material;
                EditorUtility.SetDirty(text);
                n++;
            }
            return n;
        }

        private static TMP_FontAsset Build()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(Ttf);
            if (font == null) return null;

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(
                font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = Path.GetFileNameWithoutExtension(Output);

            AssetDatabase.CreateAsset(asset, Output);
            if (asset.atlasTextures != null)
                foreach (Texture2D atlas in asset.atlasTextures)
                {
                    atlas.name = asset.name + " Atlas";
                    AssetDatabase.AddObjectToAsset(atlas, asset);
                }
            if (asset.material != null)
            {
                asset.material.name = asset.name + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Output, ImportAssetOptions.ForceUpdate);
            Debug.Log($"[font] built {Output}");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Output);
        }
    }
}
