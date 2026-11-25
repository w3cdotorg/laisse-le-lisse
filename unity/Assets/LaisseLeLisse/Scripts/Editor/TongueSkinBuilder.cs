using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>
    /// Generated/Tongue/TongueColor.png, TongueNormal.png, TongueMask.png from TongueSkin (seed 27): written when missing (or forced), imported
    /// repeating around u and clamped along v. Pattern: BeachSceneBuilder.WriteShadowTexture (bytes, ImportAsset, importer fix-up).
    /// </summary>
    public static class TongueSkinBuilder
    {
        public const string Folder = "Assets/LaisseLeLisse/Generated/Tongue";
        public const int Size = 1024, Seed = 27;
        const string ColorPath = Folder + "/TongueColor.png", NormalPath = Folder + "/TongueNormal.png", MaskPath = Folder + "/TongueMask.png";

        public static void Ensure(out Texture2D color, out Texture2D normal, out Texture2D mask, bool force = false)
        {
            foreach (var dir in new[] { "Assets/LaisseLeLisse/Generated", Folder })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                    AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(dir).Replace('\\', '/'), System.IO.Path.GetFileName(dir));
            }
            if (force || !System.IO.File.Exists(ColorPath) || !System.IO.File.Exists(NormalPath) || !System.IO.File.Exists(MaskPath))
            {
                TongueSkin.Generate(Size, Seed, out var c, out var n, out var m);
                Write(ColorPath, c); Write(NormalPath, n); Write(MaskPath, m);
            }
            Configure(ColorPath, TextureImporterType.Default, true);
            Configure(NormalPath, TextureImporterType.NormalMap, false);
            Configure(MaskPath, TextureImporterType.Default, false);
            color = AssetDatabase.LoadAssetAtPath<Texture2D>(ColorPath);
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
            mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
        }

        static void Write(string path, Color32[] pixels)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(pixels);
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            System.IO.File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static void Configure(string path, TextureImporterType type, bool srgb)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            bool normalMap = type == TextureImporterType.NormalMap;
            bool differs = importer.textureType != type || (!normalMap && importer.sRGBTexture != srgb) || !importer.mipmapEnabled
                || importer.wrapModeU != TextureWrapMode.Repeat || importer.wrapModeV != TextureWrapMode.Clamp || importer.anisoLevel != 4
                || importer.textureCompression != TextureImporterCompression.CompressedHQ || importer.maxTextureSize != Size || importer.isReadable;
            if (!differs) return;
            importer.textureType = type;
            if (!normalMap) importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = Size;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }
    }
}
