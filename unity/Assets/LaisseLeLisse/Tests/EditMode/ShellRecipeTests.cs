using NUnit.Framework;
using UnityEditor;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShellRecipeTests
    {
        const string TemplatePath = "Assets/LaisseLeLisse/Generated/ShellLayered.mat";

        static Texture2D Tex(string name, bool linear = false) => new Texture2D(2, 2, TextureFormat.RGBA32, false, linear) { name = name };

        [Test]
        public void Wear_NothingAtRest_RibsFirst_NeverTheGrooves()
        {
            Assert.That(ShellRecipe.Wear(0.9f, 0f), Is.EqualTo(0f));
            Assert.That(ShellRecipe.Wear(1f, 0f), Is.EqualTo(0f), "the highest rib is whole before anyone rubs it (review of task 2: 1.05 - 0.07 was under 1)");
            Assert.That(ShellRecipe.Wear(0.9f, 0.3f), Is.GreaterThan(0.5f));
            Assert.That(ShellRecipe.Wear(0.2f, 1f), Is.LessThan(0.05f), "the lowest groove, and the inside");
            Assert.That(ShellRecipe.Wear(0.6f, 1f), Is.EqualTo(1f));
            for (int i = 0; i <= 20; i++)
                for (int j = 0; j <= 20; j++)
                {
                    float r = i / 20f, s = j / 20f;
                    if (i < 20) Assert.That(ShellRecipe.Wear(r + 0.05f, s), Is.GreaterThanOrEqualTo(ShellRecipe.Wear(r, s)), "relief " + r + " polish " + s);
                    if (j < 20) Assert.That(ShellRecipe.Wear(r, s + 0.05f), Is.GreaterThanOrEqualTo(ShellRecipe.Wear(r, s)), "relief " + r + " polish " + s);
                }
        }

        [Test]
        public void WriteLayerMask_WetShowsOnlyWhereTheChalkIs()
        {
            var baked = new FoundTextureData { Size = 2, Relief = new byte[] { 230, 40, 230, 40 } };
            var wet = new byte[] { 255, 255, 255, 255 };
            var dst = new byte[8];
            ShellRecipe.Instance.WriteLayerMask(dst, wet, 2, baked, 1f);
            Assert.That(dst[0], Is.EqualTo(255)); Assert.That(dst[1], Is.EqualTo(0));
            Assert.That(dst[2], Is.EqualTo(0)); Assert.That(dst[3], Is.EqualTo(255));
        }

        [Test]
        public void WriteLayerMask_SamplesALargerRelief()
        {
            // 4 px relief: left half high, right half low. A 2 px mask takes the nearest texel of each cell.
            var relief = new byte[16];
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++) relief[y * 4 + x] = (byte)(x < 2 ? 230 : 40);
            var baked = new FoundTextureData { Size = 4, Relief = relief };
            var dst = new byte[8];
            ShellRecipe.Instance.WriteLayerMask(dst, new byte[] { 255, 255, 255, 255 }, 2, baked, 1f);
            Assert.That(dst[0], Is.EqualTo(255)); Assert.That(dst[1], Is.EqualTo(0));   // (0,0) high
            Assert.That(dst[2], Is.EqualTo(0)); Assert.That(dst[3], Is.EqualTo(255));   // (1,0) low
            Assert.That(dst[4], Is.EqualTo(255)); Assert.That(dst[5], Is.EqualTo(0));   // (0,1) high
            Assert.That(dst[6], Is.EqualTo(0)); Assert.That(dst[7], Is.EqualTo(255));   // (1,1) low
        }

        [Test]
        public void WriteLayerMask_ANullRelief_IsAllChalk()
        {
            var dst = new byte[8];
            ShellRecipe.Instance.WriteLayerMask(dst, new byte[] { 255, 100, 0, 255 }, 2, new FoundTextureData { Size = 2 }, 1f);
            Assert.That(dst, Is.EqualTo(new byte[] { 0, 255, 0, 100, 0, 0, 0, 255 }));
        }

        [Test]
        public void TheReliefTable_IsTheWearOfEveryReliefByte()
        {
            var table = new byte[256];
            for (int j = 0; j <= 20; j++)
            {
                float s = j / 20f;
                ShellRecipe.ReliefTable(s, table);
                for (int r = 0; r < 256; r++)
                    Assert.That(table[r], Is.EqualTo((byte)Mathf.RoundToInt(255f * ShellRecipe.Wear(r / 255f, s))), "relief " + r + " smoothness " + s);
            }
        }

        [Test]
        public void WriteLayerMask_IsByteForByteWhatTheTexelByTexelFormulaGave()
        {
            // The reference is the formula as it was written before the table: Pow, smoothstep and both roundings per texel.
            var rng = new System.Random(1507);
            const int reliefSize = 64;
            var relief = new byte[reliefSize * reliefSize];
            rng.NextBytes(relief);
            var baked = new FoundTextureData { Size = reliefSize, Relief = relief };
            foreach (int maskSize in new[] { 64, 32 })
            {
                var wet = new byte[maskSize * maskSize];
                rng.NextBytes(wet);
                foreach (float s in new[] { 0f, 0.13f, 0.5f, 0.87f, 1f })
                {
                    var dst = new byte[2 * maskSize * maskSize];
                    ShellRecipe.Instance.WriteLayerMask(dst, wet, maskSize, baked, s);
                    float k = Mathf.Pow(Mathf.Clamp01(s), ShellRecipe.PolishCurve);
                    float edge = Mathf.Lerp(ShellRecipe.WornEdgeAtRest, ShellRecipe.WornEdgePolished, k);
                    int wrong = 0;
                    for (int y = 0; y < maskSize; y++)
                        for (int x = 0; x < maskSize; x++)
                        {
                            int sy = Mathf.Min(reliefSize - 1, (int)((y + 0.5f) * reliefSize / maskSize));
                            int sx = Mathf.Min(reliefSize - 1, (int)((x + 0.5f) * reliefSize / maskSize));
                            float rel = relief[sy * reliefSize + sx] / 255f;
                            float t = Mathf.Clamp01((rel - (edge - ShellRecipe.WornSoftness)) / (2f * ShellRecipe.WornSoftness));
                            int red = Mathf.RoundToInt(255f * (t * t * (3f - 2f * t)));
                            int green = Mathf.RoundToInt(wet[y * maskSize + x] * (255 - red) / 255f);
                            int i = y * maskSize + x;
                            if (dst[2 * i] != (byte)red || dst[2 * i + 1] != (byte)green) wrong++;
                        }
                    Assert.That(wrong, Is.EqualTo(0), "mask " + maskSize + " smoothness " + s + ": texels that differ");
                }
            }
        }

        [Test]
        public void TheLayout_IsTwoChannelsFollowingPolish()
        {
            var r = ShellRecipe.Instance;
            Assert.That(r.LayerMaskFormat, Is.EqualTo(TextureFormat.RG16));
            Assert.That(r.LayerMaskBytes, Is.EqualTo(2));
            Assert.That(r.MaskFollowsPolish, Is.True);
        }

        [Test]
        public void Bind_FillsThreeLayers()
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(TemplatePath));
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true), Inner = Tex("i") };
            var layerMask = Tex("lm", true);
            try
            {
                ShellRecipe.Instance.Bind(material, new PebbleLook(), set, layerMask);
                Assert.That(material.GetTexture("_BaseColorMap0"), Is.SameAs(set.Albedo));
                Assert.That(material.GetTexture("_BaseColorMap1"), Is.SameAs(set.Inner));
                Assert.That(material.GetTexture("_BaseColorMap2"), Is.SameAs(set.WetAlbedo));
                for (int i = 0; i < 3; i++)
                {
                    Assert.That(material.GetTexture("_NormalMap" + i), Is.SameAs(set.Normal));
                    Assert.That(material.GetTexture("_MaskMap" + i), Is.SameAs(set.Mask));
                }
                Assert.That(material.GetTexture("_LayerMaskMap"), Is.SameAs(layerMask));
                Assert.That(material.GetFloat("_LayerCount"), Is.EqualTo(3f));
                Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.EqualTo(0.80f).Within(1e-5f));
                Assert.That(material.GetFloat("_SmoothnessRemapMax2"), Is.EqualTo(0.92f).Within(1e-5f));
                HDMaterial.ValidateMaterial(material);
                Assert.That(material.IsKeywordEnabled("_LAYEREDLIT_3_LAYERS"), Is.True);
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(layerMask); set.Destroy(); }
        }

        [Test]
        public void Bind_WithoutAnInnerMap_UsesTheAlbedo()
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(TemplatePath));
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true) };
            try
            {
                ShellRecipe.Instance.Bind(material, new PebbleLook(), set, Tex("lm", true));
                Assert.That(material.GetTexture("_BaseColorMap1"), Is.SameAs(set.Albedo));
            }
            finally { Object.DestroyImmediate(material); set.Destroy(); }
        }

        [Test]
        public void Apply_PolishSmoothsTheSurfaceAsFound()
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(TemplatePath));
            try
            {
                ShellRecipe.Instance.Apply(material, 1f);
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(0.35f).Within(1e-5f));
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(ShellRecipe.PolishedSmoothnessFloor).Within(1e-5f));
                Assert.That(ShellRecipe.PolishedSmoothnessFloor, Is.GreaterThanOrEqualTo(0.4f), "a sheen that is seen, the inside included (2026-11-11)");
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void TheSavedTemplate_CarriesEveryPlaceholder()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
            Assert.That(mat, Is.Not.Null, "shell template asset missing");
            for (int i = 0; i < 3; i++)
            {
                Assert.That(mat.GetTexture("_BaseColorMap" + i), Is.Not.Null, "_BaseColorMap" + i);
                Assert.That(mat.GetTexture("_NormalMap" + i), Is.Not.Null, "_NormalMap" + i);
                Assert.That(mat.GetTexture("_MaskMap" + i), Is.Not.Null, "_MaskMap" + i);
            }
            Assert.That(mat.GetTexture("_LayerMaskMap"), Is.Not.Null);
            foreach (var kw in new[] { "_NORMALMAP0", "_NORMALMAP1", "_NORMALMAP2", "_MASKMAP0", "_MASKMAP1", "_MASKMAP2", "_LAYEREDLIT_3_LAYERS" })
                Assert.That(mat.IsKeywordEnabled(kw), Is.True, kw);
        }

        // After hands-on testing (2026-11-11, shells could not be rubbed): at full polish 14 % of a limpet's
        // texels were worn and nothing before ten seconds of work; a periwinkle's highest relief is 0.6.
        static float SmoothnessAfter(float seconds) { var st = new FoundState(); st.Polish(seconds); return st.Smoothness; }

        [Test]
        public void Wear_IsSeenFromTheFirstStrokes()
        {
            Assert.That(ShellRecipe.Wear(0.70f, SmoothnessAfter(2f)), Is.GreaterThan(0.5f), "a limpet's rib crest after two seconds of work");
            Assert.That(ShellRecipe.Wear(0.55f, SmoothnessAfter(5f)), Is.GreaterThan(0.5f), "a periwinkle's cord, its highest relief, after five");
        }

        [Test]
        public void Wear_AtFullPolish_TakesAllButTheGrooves()
        {
            Assert.That(ShellRecipe.Wear(0.35f, 1f), Is.GreaterThan(0.95f), "the flanks of the ribs");
            Assert.That(ShellRecipe.Wear(0.22f, 1f), Is.LessThan(0.5f), "a groove keeps its chalk");
            Assert.That(ShellRecipe.Wear(0.20f, 1f), Is.LessThan(0.1f), "the inside is not chalk: nothing to wear");
        }
    }
}
