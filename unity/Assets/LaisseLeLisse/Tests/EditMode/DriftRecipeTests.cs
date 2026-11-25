using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class DriftRecipeTests
    {
        static Texture2D Tex(string name) => new Texture2D(2, 2) { name = name };

        static DriftLook Look(DriftSpecies s) => new DriftLook { Palette = DriftPalettes.Get(s) };

        [Test]
        public void For_OneInstancePerSpecies()
        {
            Assert.That(DriftRecipe.For(DriftSpecies.Feather), Is.SameAs(DriftRecipe.For(DriftSpecies.Feather)));
            Assert.That(DriftRecipe.For(DriftSpecies.Feather), Is.Not.SameAs(DriftRecipe.For(DriftSpecies.Driftwood)));
            Assert.That(Look(DriftSpecies.Cuttlebone).Recipe, Is.SameAs(DriftRecipe.For(DriftSpecies.Cuttlebone)));
        }

        [Test]
        public void Template_IsTheStone()
        {
            var go = new GameObject("Materials");
            var stone = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var mats = go.AddComponent<FoundMaterials>(); mats.Stone = stone;
                Assert.That(DriftRecipe.For(DriftSpecies.Driftwood).Template(mats), Is.SameAs(stone));
            }
            finally { Object.DestroyImmediate(stone); Object.DestroyImmediate(go); }
        }

        [Test]
        public void BindAndApply_PolishingUsesThePalettesNumbers_AndTheWetLayerKeepsItsGloss()
        {
            foreach (var s in new[] { DriftSpecies.Driftwood, DriftSpecies.Cuttlebone, DriftSpecies.Feather, DriftSpecies.CrabMoult, DriftSpecies.MermaidsPurse })
            {
                var material = new Material(Shader.Find("HDRP/LayeredLit"));
                var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n"), Mask = Tex("m") };
                var wet = Tex("wet");
                try
                {
                    var look = Look(s);
                    var p = look.Palette;
                    var recipe = DriftRecipe.For(s);
                    recipe.Bind(material, look, set, wet);
                    Assert.That(material.GetTexture("_BaseColorMap0"), Is.SameAs(set.Albedo));
                    Assert.That(material.GetTexture("_BaseColorMap1"), Is.SameAs(set.WetAlbedo));
                    Assert.That(material.GetTexture("_NormalMap0"), Is.SameAs(set.Normal));
                    Assert.That(material.GetTexture("_NormalMap1"), Is.SameAs(set.Normal));
                    Assert.That(material.GetTexture("_MaskMap0"), Is.SameAs(set.Mask));
                    Assert.That(material.GetTexture("_MaskMap1"), Is.SameAs(set.Mask));
                    Assert.That(material.GetTexture("_LayerMaskMap"), Is.SameAs(wet));
                    Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.GreaterThanOrEqualTo(DriftRecipe.WetGlossFloor), s.ToString());
                    Assert.That(material.GetColor("_BaseColor1").r, Is.EqualTo(DriftRecipe.WetTint).Within(1e-5f), s.ToString());

                    if (s == DriftSpecies.CrabMoult)
                    {
                        Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.EqualTo(0.7f).Within(1e-5f));
                        Assert.That(material.GetFloat("_SmoothnessRemapMax1"), Is.EqualTo(0.9f).Within(1e-5f));
                    }
                    recipe.Apply(material, 1f);
                    Assert.That(material.GetFloat("_SmoothnessRemapMax0"), Is.EqualTo(DriftRecipe.DrySmoothnessMax).Within(1e-5f), s.ToString());
                    Assert.That(material.GetFloat("_NormalScale1"), Is.EqualTo(DriftRecipe.WetNormalScalePolished).Within(1e-5f), s.ToString());
                    Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(p.PolishedFloor).Within(1e-5f), s.ToString());
                    Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(p.PolishedNormal).Within(1e-5f), s.ToString());
                    Assert.That(material.GetColor("_BaseColor0").r, Is.EqualTo(p.PolishedTint).Within(1e-5f), s.ToString());
                    recipe.Apply(material, 0f);
                    Assert.That(material.GetFloat("_SmoothnessRemapMax0"), Is.EqualTo(DriftRecipe.DrySmoothnessMax).Within(1e-5f), s.ToString());
                    Assert.That(material.GetFloat("_NormalScale1"), Is.EqualTo(DriftRecipe.WetNormalScaleAtRest).Within(1e-5f), s.ToString());
                    Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(0f).Within(1e-5f), s.ToString());
                    Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(DriftRecipe.DryNormalScale).Within(1e-5f), s.ToString());
                    Assert.That(material.GetColor("_BaseColor0").r, Is.EqualTo(1f).Within(1e-5f), s.ToString());
                }
                finally { Object.DestroyImmediate(material); Object.DestroyImmediate(wet); set.Destroy(); }
            }
        }
    }
}
