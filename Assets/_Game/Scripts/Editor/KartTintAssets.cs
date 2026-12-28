using System.IO;
using CandyKart.UI.Kit;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// The recolourable-kart plumbing shared by the builders (M2 part 2):
    ///
    ///   Art/Sprites/Kart/Masks/*_mask.png  import settings: linear data, no mips, same compression as the frames
    ///   every kart / hero frame            gets its mask as the secondary texture _MaskTex
    ///   Art/Materials/KartTintSprite.mat   "Candy Kart/Kart Tint (Sprite)" for the in-game kart
    ///   Art/Materials/KartTintUI.mat       "Candy Kart/Kart Tint (UI)" for the heroes and shop cards
    ///
    /// Tools/kart3d/finish_sprite.py writes a frame's mask as Masks/&lt;frame name&gt;_mask.png.
    /// </summary>
    public static class KartTintAssets
    {
        private const string KartDir = "Assets/_Game/Art/Sprites/Kart";
        private const string MaskDir = KartDir + "/Masks";
        private const string MaterialDir = "Assets/_Game/Art/Materials";
        public const string SpriteMaterialPath = MaterialDir + "/KartTintSprite.mat";
        public const string UIMaterialPath = MaterialDir + "/KartTintUI.mat";
        private const string SpriteShader = "Candy Kart/Kart Tint (Sprite)";
        private const string UIShader = "Candy Kart/Kart Tint (UI)";
        private const string MaskProperty = "_MaskTex";

        /// <summary>Imports the masks and hangs each on its frame. Safe to re-run.</summary>
        public static void ImportAll()
        {
            AssetDatabase.Refresh();
            if (!AssetDatabase.IsValidFolder(MaskDir))
                throw new System.Exception("[kart-tint] no " + MaskDir + " - run Tools/kart3d/finish_sprite.py");

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { MaskDir }))
                ImportMask(AssetDatabase.GUIDToAssetPath(guid));

            int linked = 0, missing = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { KartDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(MaskDir)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                if (!(name.StartsWith("kart_") || name.StartsWith("hero_") || name.StartsWith("char_front_"))) continue;

                var mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MaskDir}/{name}_mask.png");
                if (mask == null) { missing++; Debug.LogWarning("[kart-tint] no mask for " + path); continue; }
                if (LinkMask(path, mask)) linked++;
            }
            Debug.Log($"[kart-tint] masks linked: {linked} new, {missing} missing");
        }

        private static void ImportMask(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            bool dirty = ti.textureType != TextureImporterType.Default || ti.sRGBTexture || ti.mipmapEnabled
                         || !ti.alphaIsTransparency || ti.textureCompression != TextureImporterCompression.CompressedHQ
                         || ti.wrapMode != TextureWrapMode.Clamp || ti.maxTextureSize != 1024;
            if (!dirty) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;   // codes, not colours
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;   // bleeds the codes into clear pixels, so edges sample clean
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }

        private static bool LinkMask(string spritePath, Texture2D mask)
        {
            if (!(AssetImporter.GetAtPath(spritePath) is TextureImporter ti)) return false;
            SecondarySpriteTexture[] current = ti.secondarySpriteTextures;
            if (current != null && current.Length == 1 && current[0].name == MaskProperty && current[0].texture == mask)
                return false;
            ti.secondarySpriteTextures = new[] { new SecondarySpriteTexture { name = MaskProperty, texture = mask } };
            ti.SaveAndReimport();
            return true;
        }

        /// <summary>The two materials, created if missing.</summary>
        public static Material SpriteMaterial() => EnsureMaterial(SpriteMaterialPath, SpriteShader);
        public static Material UIMaterial() => EnsureMaterial(UIMaterialPath, UIShader);

        /// <summary>"Candy Kart/Sticker Outline (UI)": the hero driver's run-time sticker border.</summary>
        public static Material OutlineMaterial() => EnsureMaterial(MaterialDir + "/StickerOutlineUI.mat", "Candy Kart/Sticker Outline (UI)");

        private static Material EnsureMaterial(string path, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception("[kart-tint] shader not found: " + shaderName);
            CheckCompiles(shader);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/_Game/Art", "Materials");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        /// <summary>Fails the build on a shader that does not compile, instead of drawing it pink.</summary>
        private static void CheckCompiles(Shader shader)
        {
            ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader);
            int errors = 0;
            foreach (ShaderMessage m in messages)
            {
                if (m.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) continue;
                errors++;
                Debug.LogError($"[kart-tint] {shader.name}: {m.message} ({m.file}:{m.line}, {m.platform})");
            }
            if (errors > 0 || ShaderUtil.ShaderHasError(shader))
                throw new System.Exception($"[kart-tint] {shader.name} does not compile");
            Debug.Log($"[kart-tint] {shader.name} compiles ({messages.Length} messages)");
        }

        /// <summary>Makes a UI Image showing kart frames draw through the tint shader.</summary>
        public static void AddTo(GameObject go)
        {
            if (go.GetComponent<Image>() == null) return;
            KartLookImage look = go.GetComponent<KartLookImage>();
            if (look == null) look = go.AddComponent<KartLookImage>();
            var so = new SerializedObject(look);
            so.FindProperty("tintMaterial").objectReferenceValue = UIMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
