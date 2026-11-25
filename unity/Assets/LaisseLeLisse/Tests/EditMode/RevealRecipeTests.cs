using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class RevealRecipeTests
    {
        static Texture2D Tex(string name, bool linear = false) => new Texture2D(2, 2, TextureFormat.RGBA32, false, linear) { name = name };
        static RevealLook Look(PebbleLook stone = null) => new RevealLook { Stone = stone ?? new PebbleLook(), Kind = PebbleReveal.QuartzRing };

        [Test]
        public void Shown_NothingAtRest()
        {
            foreach (float x in new[] { 0f, 0.5f, 1f }) Assert.That(RevealRecipe.Shown(x, 0f), Is.EqualTo(0f), "strength " + x);
        }

        [Test]
        public void Shown_AllOfItWhenPolished()
        {
            foreach (float x in new[] { 0f, 0.5f, 1f }) Assert.That(RevealRecipe.Shown(x, 0.95f), Is.GreaterThan(0.95f), "strength " + x);
        }

        [Test]
        public void Shown_TheStrongestFirst()
        {
            Assert.That(RevealRecipe.Shown(1f, 0.4f), Is.GreaterThan(RevealRecipe.Shown(0f, 0.4f)));
            Assert.That(RevealRecipe.Shown(1f, 0.4f), Is.GreaterThan(0.5f));
        }

        [Test]
        public void Shown_NeverGoesBack()
        {
            for (int i = 0; i <= 20; i++)
            {
                float strength = i / 20f;
                for (int j = 0; j < 20; j++)
                    Assert.That(RevealRecipe.Shown(strength, (j + 1) / 20f), Is.GreaterThanOrEqualTo(RevealRecipe.Shown(strength, j / 20f)), "strength " + strength + " smoothness " + j / 20f);
            }
        }

        [Test]
        public void ReliefTable_ZeroStaysZero()
        {
            var table = new byte[256];
            for (int j = 0; j <= 20; j++)
            {
                float s = j / 20f;
                RevealRecipe.ReliefTable(s, table);
                Assert.That(table[0], Is.EqualTo(0), "smoothness " + s);
                for (int r = 1; r < 256; r++)
                    Assert.That(table[r], Is.EqualTo((byte)Mathf.RoundToInt(255f * RevealRecipe.Shown((r - 1) / 254f, s))), "relief " + r + " smoothness " + s);
            }
        }

        [Test]
        public void WriteLayerMask_IsByteForByteTheFormula()
        {
            var rng = new System.Random(2118);
            const int reliefSize = 64;
            var relief = new byte[reliefSize * reliefSize];
            rng.NextBytes(relief);
            for (int i = 0; i < relief.Length; i += 3) relief[i] = 0;   // plenty of "nothing hidden"
            var baked = new FoundTextureData { Size = reliefSize, Relief = relief };
            foreach (int maskSize in new[] { 64, 32 })
            {
                var wet = new byte[maskSize * maskSize];
                rng.NextBytes(wet);
                foreach (float s in new[] { 0f, 0.13f, 0.5f, 0.87f, 1f })
                {
                    var dst = new byte[2 * maskSize * maskSize];
                    RevealRecipe.Instance.WriteLayerMask(dst, wet, maskSize, baked, s);
                    int wrong = 0;
                    for (int y = 0; y < maskSize; y++)
                        for (int x = 0; x < maskSize; x++)
                        {
                            int sy = Mathf.Min(reliefSize - 1, (int)((y + 0.5f) * reliefSize / maskSize));
                            int sx = Mathf.Min(reliefSize - 1, (int)((x + 0.5f) * reliefSize / maskSize));
                            int r = relief[sy * reliefSize + sx];
                            int red = r == 0 ? 0 : Mathf.RoundToInt(255f * RevealRecipe.Shown((r - 1) / 254f, s));
                            int green = Mathf.RoundToInt(wet[y * maskSize + x] * (255 - red) / 255f);
                            int i = y * maskSize + x;
                            if (dst[2 * i] != (byte)red || dst[2 * i + 1] != (byte)green) wrong++;
                        }
                    Assert.That(wrong, Is.EqualTo(0), "mask " + maskSize + " smoothness " + s + ": texels that differ");
                }
            }
        }

        [Test]
        public void WriteLayerMask_ANullRelief_ShowsNothing_AndAllTheWet()
        {
            var dst = new byte[8];
            RevealRecipe.Instance.WriteLayerMask(dst, new byte[] { 255, 100, 0, 255 }, 2, new FoundTextureData { Size = 2 }, 1f);
            Assert.That(dst, Is.EqualTo(new byte[] { 0, 255, 0, 100, 0, 0, 0, 255 }));
        }

        [Test]
        public void TheLayout_IsTwoChannelsFollowingPolish()
        {
            var r = RevealRecipe.Instance;
            Assert.That(r.LayerMaskFormat, Is.EqualTo(TextureFormat.RG16));
            Assert.That(r.LayerMaskBytes, Is.EqualTo(2));
            Assert.That(r.MaskFollowsPolish, Is.True);
        }

        [Test]
        public void Bind_FillsThreeLayers()
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(RevealPath));
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true), Inner = Tex("i") };
            var layerMask = Tex("lm", true);
            try
            {
                RevealRecipe.Instance.Bind(material, Look(), set, layerMask);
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
                Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.EqualTo(RevealRecipe.InnerSmoothMin).Within(1e-5f));
                Assert.That(material.GetFloat("_SmoothnessRemapMax1"), Is.EqualTo(RevealRecipe.InnerSmoothMax).Within(1e-5f));
                Assert.That(material.GetFloat("_NormalScale1"), Is.EqualTo(RevealRecipe.InnerNormalScale).Within(1e-5f));
                Assert.That(material.GetFloat("_AlphaCutoff"), Is.EqualTo(0f));
                HDMaterial.ValidateMaterial(material);
                Assert.That(material.IsKeywordEnabled("_LAYEREDLIT_3_LAYERS"), Is.True);
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(layerMask); set.Destroy(); }
        }

        [Test]
        public void Bind_WithoutAnInnerMap_UsesTheAlbedo()
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(RevealPath));
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true) };
            try
            {
                RevealRecipe.Instance.Bind(material, Look(), set, Tex("lm", true));
                Assert.That(material.GetTexture("_BaseColorMap1"), Is.SameAs(set.Albedo));
            }
            finally { Object.DestroyImmediate(material); set.Destroy(); }
        }

        const string RevealPath = "Assets/LaisseLeLisse/Generated/RevealLayered.mat";

        [Test]
        public void AHiddenStone_LooksLikeAnyOther()
        {
            var stone = new PebbleLook { WetSmoothMin = 0.1f, WetSmoothMax = 0.2f };
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true), Inner = Tex("i") };
            var reveal = new Material(AssetDatabase.LoadAssetAtPath<Material>(RevealPath));
            var plain = new Material(Shader.Find("HDRP/LayeredLit"));
            var layerMask = Tex("lm", true);
            try
            {
                foreach (float s in new[] { 0f, 0.3f, 1f })
                {
                    RevealRecipe.Instance.Bind(reveal, Look(stone), set, layerMask);
                    RevealRecipe.Instance.Apply(reveal, s);
                    StoneRecipe.Instance.Bind(plain, stone, set, layerMask);
                    StoneRecipe.Instance.Apply(plain, s);
                    string why = "smoothness " + s;
                    Assert.That(reveal.GetFloat("_NormalScale0"), Is.EqualTo(plain.GetFloat("_NormalScale0")).Within(1e-6f), why);
                    Assert.That(reveal.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(plain.GetFloat("_SmoothnessRemapMin0")).Within(1e-6f), why);
                    Assert.That(reveal.GetFloat("_SmoothnessRemapMax0"), Is.EqualTo(plain.GetFloat("_SmoothnessRemapMax0")).Within(1e-6f), why);
                    Assert.That(reveal.GetColor("_BaseColor0"), Is.EqualTo(plain.GetColor("_BaseColor0")), why);
                    Assert.That(reveal.GetTexture("_BaseColorMap0"), Is.SameAs(plain.GetTexture("_BaseColorMap0")), why);
                    // The wet layer of the stone is layer 2 of the reveal.
                    Assert.That(reveal.GetTexture("_BaseColorMap2"), Is.SameAs(set.WetAlbedo), why);
                    Assert.That(reveal.GetFloat("_SmoothnessRemapMin2"), Is.EqualTo(plain.GetFloat("_SmoothnessRemapMin1")).Within(1e-6f), why);
                    Assert.That(reveal.GetFloat("_SmoothnessRemapMax2"), Is.EqualTo(plain.GetFloat("_SmoothnessRemapMax1")).Within(1e-6f), why);
                    Assert.That(reveal.GetColor("_BaseColor2"), Is.EqualTo(plain.GetColor("_BaseColor1")), why);
                    Assert.That(reveal.GetFloat("_NormalScale2"), Is.EqualTo(plain.GetFloat("_NormalScale1")).Within(1e-6f), why);
                }
            }
            finally { Object.DestroyImmediate(reveal); Object.DestroyImmediate(plain); Object.DestroyImmediate(layerMask); set.Destroy(); }
        }

        [Test]
        public void TheSavedTemplate_CarriesEveryPlaceholder()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RevealPath);
            Assert.That(mat, Is.Not.Null, "reveal template asset missing");
            Assert.That(mat.GetFloat("_LayerCount"), Is.EqualTo(3f));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(mat.GetTexture("_BaseColorMap" + i), Is.Not.Null, "_BaseColorMap" + i);
                Assert.That(mat.GetTexture("_NormalMap" + i), Is.Not.Null, "_NormalMap" + i);
                Assert.That(mat.GetTexture("_MaskMap" + i), Is.Not.Null, "_MaskMap" + i);
            }
            Assert.That(mat.GetTexture("_LayerMaskMap"), Is.Not.Null);
            foreach (var kw in new[] { "_NORMALMAP0", "_NORMALMAP1", "_NORMALMAP2", "_MASKMAP0", "_MASKMAP1", "_MASKMAP2", "_LAYEREDLIT_3_LAYERS", "_ALPHATEST_ON", "_DOUBLESIDED_ON" })
                Assert.That(mat.IsKeywordEnabled(kw), Is.True, kw);
            Assert.That(mat.GetFloat("_AlphaCutoff"), Is.EqualTo(0f), "nothing is clipped until a hole asks");
            Assert.That(RevealPath, Is.EqualTo(LaisseLeLisse.Editor.PebbleWorkbenchBuilder.RevealMaterialPath));
        }

        // ---- plan 21, task 3: a hole worn right through ----

        [Test]
        public void HoleCutoff_ClosedAtRest_OpenWhenPolished()
        {
            Assert.That(RevealRecipe.HoleCutoff(0f), Is.EqualTo(0f));
            Assert.That(RevealRecipe.HoleCutoff(RevealRecipe.HoleStart), Is.EqualTo(0f));
            Assert.That(RevealRecipe.HoleCutoff(0.9f), Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(RevealRecipe.HoleCutoff(1f), Is.GreaterThanOrEqualTo(0.99f));
            Assert.That(RevealRecipe.HoleCutoff(1f), Is.LessThan(1f), "never 1: an opaque texel is never clipped");
            float last = -1f;
            for (int i = 0; i <= 100; i++)
            {
                float c = RevealRecipe.HoleCutoff(i / 100f);
                Assert.That(c, Is.GreaterThanOrEqualTo(last), "smoothness " + i / 100f);
                last = c;
            }
        }

        [Test]
        public void Apply_WritesTheHolesCutoff()
        {
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(RevealPath));
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true), Inner = Tex("i") };
            var layerMask = Tex("lm", true);
            try
            {
                RevealRecipe.Instance.Bind(material, Look(), set, layerMask);
                foreach (float s in new[] { 0f, 0.3f, 0.6f, 0.8f, 1f })
                {
                    RevealRecipe.Instance.Apply(material, s);
                    Assert.That(material.GetFloat("_AlphaCutoff"), Is.EqualTo(RevealRecipe.HoleCutoff(s)).Within(1e-6f), "smoothness " + s);
                }
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(layerMask); set.Destroy(); }
        }

        [Test]
        public void ARingStone_IsNeverClipped()
        {
            var model = new PebbleGeneratorV4(PebbleShapeLibrary.Load()).BuildWithReveal(new FoundKey(11, 4, Beach.CriqueAuMole), PebbleReveal.QuartzRing, PebbleFamily.Dolerite);
            var d = model.Look.Bake(11, 64);
            foreach (var layer in new[] { d.Albedo, d.Inner, d.WetAlbedo })
                foreach (var c in layer) Assert.That(c.a, Is.EqualTo((byte)255));
            for (int i = 0; i <= 100; i++) Assert.That(RevealRecipe.HoleCutoff(i / 100f), Is.LessThan(1f));
        }
    }
}
