using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>
    /// The night sky's assets (plan 25b): the Milky Way's map imported as a cube, the star catalogue, the stars' material.
    /// The two files under Sky/ come from <c>tools/sky/build_sky.py</c>; this only sets how Unity reads them.
    /// </summary>
    public static class SkyAssets
    {
        public const string MilkyWayPath = "Assets/LaisseLeLisse/Sky/MilkyWay.exr";
        public const string CatalogPath = "Assets/LaisseLeLisse/Sky/Stars.bytes";
        public const string StarsMaterialPath = "Assets/LaisseLeLisse/Generated/Stars.mat";
        public const string StarsShader = "LaisseLeLisse/Stars";

        /// <summary>
        /// The map as a cube: a plate carree read as a cylinder (faces of 1024 from 2048 x 1024), linear, no mips (the sky reads level 0),
        /// compressed HDR (BC6H: 6 MB, where half floats were 50), not readable. Idempotent: reimports only when a setting differs.
        /// </summary>
        public static Cubemap EnsureMilkyWay()
        {
            var importer = AssetImporter.GetAtPath(MilkyWayPath) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("SkyAssets: no texture at " + MilkyWayPath + " (run tools/sky/build_sky.py all)");
            bool right = importer.textureShape == TextureImporterShape.TextureCube
                && importer.generateCubemap == TextureImporterGenerateCubemap.Cylindrical
                && !importer.sRGBTexture && !importer.mipmapEnabled && !importer.isReadable
                && importer.textureCompression == TextureImporterCompression.CompressedHQ
                && importer.maxTextureSize == 2048 && importer.wrapMode == TextureWrapMode.Clamp && importer.filterMode == FilterMode.Bilinear;
            if (!right)
            {
                importer.textureShape = TextureImporterShape.TextureCube;
                importer.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                importer.sRGBTexture = false; importer.mipmapEnabled = false; importer.isReadable = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 2048; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(MilkyWayPath);
            if (cube == null) throw new System.InvalidOperationException("SkyAssets: " + MilkyWayPath + " did not import as a cube");
            return cube;
        }

        /// <summary>
        /// Reads a catalogue as the dome will and returns how many stars it holds; throws when it cannot be read or is empty. At run time
        /// a bad catalogue is one error line in a player's log and a sky without stars: the builder stops on it instead.
        /// </summary>
        public static int Validate(TextAsset catalog)
        {
            if (catalog == null) throw new System.InvalidOperationException("SkyAssets: no star catalogue (run tools/sky/build_sky.py all)");
            int count;
            try { count = StarCatalog.Parse(catalog.bytes).Count; }
            catch (System.FormatException e)
            {
                throw new System.InvalidOperationException("SkyAssets: the star catalogue at " + CatalogPath + " cannot be read (" + e.Message + "); rebuild it with tools/sky/build_sky.py stars", e);
            }
            if (count == 0) throw new System.InvalidOperationException("SkyAssets: the star catalogue at " + CatalogPath + " is empty; rebuild it with tools/sky/build_sky.py stars");
            return count;
        }

        public static TextAsset Catalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);
            if (catalog == null) throw new System.InvalidOperationException("SkyAssets: no star catalogue at " + CatalogPath + " (run tools/sky/build_sky.py all)");
            Validate(catalog);
            return catalog;
        }

        /// <summary>
        /// The stars' material. The look is <see cref="StarDome"/>'s constants, which the dome writes to the instance it draws with; the
        /// asset is given the same, so that opening it misleads nobody (an asset keeps the values of the day it was made).
        /// </summary>
        public static Material EnsureStarsMaterial()
        {
            var shader = Shader.Find(StarsShader);
            if (shader == null) throw new System.InvalidOperationException("SkyAssets: shader " + StarsShader + " not found");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(StarsMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Stars" };
                AssetDatabase.CreateAsset(mat, StarsMaterialPath);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
            if (StarDome.WearLook(mat)) EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
