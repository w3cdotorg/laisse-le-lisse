using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class StoneRecipeTests
    {
        static Texture2D Tex(string name) => new Texture2D(2, 2) { name = name };

        [Test]
        public void WriteLayerMask_ForAStone_CopiesTheWetWeights()
        {
            var recipe = StoneRecipe.Instance;
            Assert.That(recipe.LayerMaskFormat, Is.EqualTo(TextureFormat.R8));
            Assert.That(recipe.LayerMaskBytes, Is.EqualTo(1));
            Assert.That(recipe.MaskFollowsPolish, Is.False);
            var wet = new byte[16];
            for (int i = 0; i < wet.Length; i++) wet[i] = (byte)(i * 17);
            var dst = new byte[16];
            recipe.WriteLayerMask(dst, wet, 4, null, 0.8f);
            Assert.That(dst, Is.EqualTo(wet));
        }

        [Test]
        public void Bind_SetsBothLayersAndTheWetMask()
        {
            var material = new Material(Shader.Find("HDRP/LayeredLit"));
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n"), Mask = Tex("m") };
            var wet = Tex("wet");
            try
            {
                var look = new PebbleLook { WetSmoothMin = 0.1f, WetSmoothMax = 0.2f };
                StoneRecipe.Instance.Bind(material, look, set, wet);
                Assert.That(material.GetTexture("_BaseColorMap0"), Is.SameAs(set.Albedo));
                Assert.That(material.GetTexture("_BaseColorMap1"), Is.SameAs(set.WetAlbedo));
                Assert.That(material.GetTexture("_NormalMap0"), Is.SameAs(set.Normal));
                Assert.That(material.GetTexture("_NormalMap1"), Is.SameAs(set.Normal));
                Assert.That(material.GetTexture("_MaskMap0"), Is.SameAs(set.Mask));
                Assert.That(material.GetTexture("_MaskMap1"), Is.SameAs(set.Mask));
                Assert.That(material.GetTexture("_LayerMaskMap"), Is.SameAs(wet));
                Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.GreaterThanOrEqualTo(StoneRecipe.WetGlossFloor));
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(wet); set.Destroy(); }
        }

        [Test]
        public void Apply_PolishingLiftsTheDryFloor()
        {
            var material = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                StoneRecipe.Instance.Apply(material, 0f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(0f).Within(1e-5f));
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(1f).Within(1e-5f));
                StoneRecipe.Instance.Apply(material, 1f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(StoneRecipe.PolishedFloor).Within(1e-5f));
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(StoneRecipe.PolishedNormal).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(material); }
        }

        /// <summary>2026-11-10: no difference could be seen. Polishing must be seen: gloss, and a deeper colour.</summary>
        [Test]
        public void Apply_PolishingIsSeen_GlossAndADeeperColour()
        {
            var material = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                StoneRecipe.Instance.Apply(material, 0f);
                Assert.That(material.GetColor("_BaseColor0").r, Is.EqualTo(1f).Within(1e-5f), "an unpolished stone keeps its baked colour");
                StoneRecipe.Instance.Apply(material, 1f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.GreaterThanOrEqualTo(0.55f), "a polished stone shines whatever its family");
                Assert.That(material.GetColor("_BaseColor0").r, Is.LessThanOrEqualTo(0.85f), "the dust is gone: the colour deepens");
                Assert.That(material.GetColor("_BaseColor0").r, Is.GreaterThan(StoneRecipe.WetTint), "a lick still reads darker than the polish");
                Assert.That(StoneRecipe.PolishedFloor, Is.LessThanOrEqualTo(StoneRecipe.WetGlossFloor), "a wet patch is never duller than the polished stone around it");
                StoneRecipe.Instance.Apply(material, 0.5f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(StoneRecipe.PolishedFloor * 0.5f).Within(1e-5f), "halfway shows half");
            }
            finally { Object.DestroyImmediate(material); }
        }
    }
}
