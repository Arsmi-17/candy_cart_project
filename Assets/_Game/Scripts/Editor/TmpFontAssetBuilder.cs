using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Builds a TextMeshPro font asset from a TTF or OTF dropped into
    /// Assets/_Game/Art/Fonts. A TMP font asset holds a generated SDF atlas, so it
    /// cannot be written by hand or checked in from outside the editor - this is the
    /// one step that has to happen inside Unity.
    ///
    /// The game ships pointed at LiberationSans SDF so it runs out of the box. Drop
    /// Lilita One in, run this, then assign the result to the UI Theme asset's
    /// Display Font field to get the intended look.
    /// </summary>
    public static class TmpFontAssetBuilder
    {
        private const string FontFolder = "Assets/_Game/Art/Fonts";

        /// <summary>Atlas size. 1024 is ample for a Latin display face at this weight.</summary>
        private const int AtlasWidth = 1024;
        private const int AtlasHeight = 1024;
        private const int SamplingPointSize = 90;
        private const int AtlasPadding = 9;

        [MenuItem("Candy Kart/Build TMP Font Assets From Art/Fonts", priority = 40)]
        private static void BuildAll()
        {
            if (!Directory.Exists(FontFolder))
            {
                Debug.LogWarning($"[Candy Kart] No folder at {FontFolder}. Create it and drop a .ttf or .otf in.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { FontFolder });
            if (guids.Length == 0)
            {
                Debug.LogWarning(
                    $"[Candy Kart] No font files found in {FontFolder}. " +
                    "Download Lilita One (SIL Open Font License) from Google Fonts, drop the .ttf in there, and run this again.");
                return;
            }

            int built = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Font source = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (source == null) continue;

                string outputPath = Path.ChangeExtension(path, null) + " SDF.asset";
                if (File.Exists(outputPath))
                {
                    Debug.Log($"[Candy Kart] Skipping {source.name}: {outputPath} already exists.");
                    continue;
                }

                TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                    source,
                    SamplingPointSize,
                    AtlasPadding,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    AtlasWidth,
                    AtlasHeight,
                    AtlasPopulationMode.Dynamic,
                    enableMultiAtlasSupport: true);

                if (fontAsset == null)
                {
                    Debug.LogError($"[Candy Kart] Could not build a font asset from {path}.");
                    continue;
                }

                fontAsset.name = source.name + " SDF";
                AssetDatabase.CreateAsset(fontAsset, outputPath);

                // The atlas texture and material are sub-assets of the font asset.
                if (fontAsset.atlasTextures != null)
                {
                    foreach (Texture2D atlas in fontAsset.atlasTextures)
                    {
                        if (atlas == null) continue;
                        atlas.name = fontAsset.name + " Atlas";
                        AssetDatabase.AddObjectToAsset(atlas, fontAsset);
                    }
                }
                if (fontAsset.material != null)
                {
                    fontAsset.material.name = fontAsset.name + " Material";
                    AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                }

                EditorUtility.SetDirty(fontAsset);
                built++;
                Debug.Log($"[Candy Kart] Built {outputPath}. Assign it to UITheme.displayFont and to the text components.");
            }

            if (built > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }
    }
}
