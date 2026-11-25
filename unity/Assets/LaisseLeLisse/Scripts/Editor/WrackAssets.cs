using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Editor
{
    /// <summary>The wrack's two atlas textures and its double-sided HDRP/Lit material, created or refreshed in place.</summary>
    public static class WrackAssets
    {
        const string AlbedoPath = "Assets/LaisseLeLisse/Generated/WrackAlbedo.png";
        const string MaskPath = "Assets/LaisseLeLisse/Generated/WrackMask.png";
        const string MaterialPath = EnvironmentBuilder.MaterialsDir + "/Wrack.mat";

        public static Material EnsureMaterial()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AlbedoPath));
            Directory.CreateDirectory(EnvironmentBuilder.MaterialsDir);
            WrackAtlas.Bake(out var albedoPixels, out var maskPixels);
            var albedo = WriteTexture(AlbedoPath, albedoPixels, true);
            var mask = WriteTexture(MaskPath, maskPixels, false);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Lit")) { name = "Wrack" };
            HDMaterial.SetSurfaceType(mat, false);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseColorMap", albedo);
            mat.SetTexture("_MaskMap", mask);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_SmoothnessRemapMin", 0f);
            mat.SetFloat("_SmoothnessRemapMax", 1f);
            mat.SetFloat("_AORemapMin", 0f);
            mat.SetFloat("_AORemapMax", 1f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            mat.SetFloat("_DoubleSidedNormalMode", 0f);   // HDRP's DoubleSidedNormalMode.Flip (the enum is internal)
            mat.SetFloat("_CullMode", (float)CullMode.Off);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, MaterialPath); else EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        /// <summary>Writes the PNG only when its bytes differ (git stays clean), then makes sure the importer is as the atlas needs.</summary>
        static Texture2D WriteTexture(string path, Color32[] pixels, bool srgb)
        {
            var tex = new Texture2D(WrackAtlas.Size, WrackAtlas.Size, TextureFormat.RGBA32, false, !srgb);
            tex.SetPixels32(pixels);
            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            if (!File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(path), bytes))
            {
                File.WriteAllBytes(path, bytes);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                importer = (TextureImporter)AssetImporter.GetAtPath(path);
            }
            if (importer.sRGBTexture != srgb || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp
                || importer.filterMode != FilterMode.Bilinear || importer.textureCompression != TextureImporterCompression.Uncompressed
                || importer.maxTextureSize != WrackAtlas.Size || importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.sRGBTexture = srgb;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = WrackAtlas.Size;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
