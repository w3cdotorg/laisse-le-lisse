using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class GlassTexturesTests
    {
        const int Size = 64;

        static GlassLook Look(GlassColour c, float frost = 0.85f) => new GlassLook { Colour = c, Tint = GlassColours.Tint(c), Frost = frost, Thickness = 0.005f };

        static float Luma(Color32 c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        static (float r, float g, float b, float luma) Mean(Color32[] px)
        {
            double r = 0, g = 0, b = 0, l = 0;
            foreach (var p in px) { r += p.r; g += p.g; b += p.b; l += Luma(p); }
            int n = px.Length;
            return ((float)(r / n), (float)(g / n), (float)(b / n), (float)(l / n));
        }

        [Test]
        public void Frosted_IsPalerThanWet([Values(0, 1, 2, 3)] int colour)
        {
            var d = GlassTextures.Bake(Look((GlassColour)colour), 11, Size);
            Assert.That(Mean(d.Albedo).luma, Is.GreaterThan(Mean(d.WetAlbedo).luma), ((GlassColour)colour).ToString());
        }

        [Test]
        public void TheTint_ShowsInBoth()
        {
            var d = GlassTextures.Bake(Look(GlassColour.BottleGreen, 0.7f), 11, Size);
            foreach (var (name, px) in new[] { ("frosted", d.Albedo), ("wet", d.WetAlbedo) })
            {
                var m = Mean(px);
                Assert.That(m.g, Is.GreaterThan(m.r), name + ": G above R");
                Assert.That(m.g, Is.GreaterThan(m.b), name + ": G above B");
            }
            var amber = GlassTextures.Bake(Look(GlassColour.Amber, 0.7f), 11, Size);
            Assert.That(Mean(amber.WetAlbedo).r, Is.GreaterThan(Mean(amber.WetAlbedo).b), "amber is warm when wet");
            var cobalt = GlassTextures.Bake(Look(GlassColour.Cobalt, 0.7f), 11, Size);
            Assert.That(Mean(cobalt.WetAlbedo).b, Is.GreaterThan(Mean(cobalt.WetAlbedo).r), "cobalt is blue when wet");
        }

        [Test]
        public void MoreFrost_IsWhiter()
        {
            float low = Mean(GlassTextures.Bake(Look(GlassColour.BottleGreen, 0.7f), 11, Size).Albedo).luma;
            float high = Mean(GlassTextures.Bake(Look(GlassColour.BottleGreen, 1f), 11, Size).Albedo).luma;
            Assert.That(high, Is.GreaterThan(low));
        }

        [Test]
        public void EveryAlpha_Is255_AndTheMaskHoldsAGlassySmoothness()
        {
            var d = GlassTextures.Bake(Look(GlassColour.SeaFoam), 5, Size);
            Assert.That(d.Albedo.Length, Is.EqualTo(Size * Size));
            for (int i = 0; i < d.Albedo.Length; i++)
            {
                Assert.That(d.Albedo[i].a, Is.EqualTo(255), "albedo " + i);
                Assert.That(d.WetAlbedo[i].a, Is.EqualTo(255), "wet albedo " + i);
                Assert.That(d.Normal[i].a, Is.EqualTo(255), "normal " + i);
                var m = d.Mask[i];
                Assert.That(m.r, Is.EqualTo(0), "no metal"); Assert.That(m.g, Is.EqualTo(255), "AO 255");
                Assert.That(m.a / 255f, Is.InRange(0.18f - 0.005f, 0.30f + 0.005f), "smoothness (the mask's alpha) " + i);
            }
        }

        [Test]
        public void NoInner_NoRelief()
        {
            var d = GlassTextures.Bake(Look(GlassColour.Amber), 5, Size);
            Assert.That(d.Inner, Is.Null);
            Assert.That(d.Relief, Is.Null);
        }

        [Test]
        public void TheBake_IsDeterministic_AndTheSeedMovesIt()
        {
            var a = GlassTextures.Bake(Look(GlassColour.Amber), 5, Size);
            var b = GlassTextures.Bake(Look(GlassColour.Amber), 5, Size);
            var c = GlassTextures.Bake(Look(GlassColour.Amber), 6, Size);
            CollectionAssert.AreEqual(a.Albedo, b.Albedo); CollectionAssert.AreEqual(a.Normal, b.Normal); CollectionAssert.AreEqual(a.Mask, b.Mask);
            CollectionAssert.AreNotEqual(a.Albedo, c.Albedo);
        }

        [Test]
        public void TheFrost_IsPitted_ButWithinAFewPercent()
        {
            var d = GlassTextures.Bake(Look(GlassColour.SeaFoam), 5, Size);
            float lo = 255f, hi = 0f;
            foreach (var p in d.Albedo) { float l = Luma(p); lo = Mathf.Min(lo, l); hi = Mathf.Max(hi, l); }
            Assert.That(hi, Is.GreaterThan(lo), "pitted: not one flat colour");
            Assert.That(hi / lo, Is.LessThan(1.2f), "plus or minus 6 %");
        }

        // The frost's pits are drawn where a texel lies on the shard laid flat: a disc for each face, a band for the rim.
        [Test]
        public void ThePitsPlane_IsContinuous_FromFaceToRimToFace()
        {
            float rim = GlassTextures.RimLatitude;
            foreach (float around in new[] { -3f, -1f, 0f, 0.7f, 2.5f })
            {
                Assert.That(Vector3.Distance(GlassTextures.PitPoint(rim + 1e-4f, around), GlassTextures.PitPoint(rim - 1e-4f, around)), Is.LessThan(1e-3f), "top face to rim");
                Assert.That(Vector3.Distance(GlassTextures.PitPoint(-rim + 1e-4f, around), GlassTextures.PitPoint(-rim - 1e-4f, around)), Is.LessThan(1e-3f), "rim to bottom face");
                Assert.That(Vector3.Distance(GlassTextures.PitPoint(0.3f, around), GlassTextures.PitPoint(-0.3f, around)), Is.GreaterThan(0.1f), "the two faces are not the same place");
            }
            Assert.That(GlassTextures.PitPoint(0.5f * Mathf.PI, 1f).magnitude, Is.LessThan(1e-5f), "the pole is the face's middle");
            Assert.That(Vector3.Distance(GlassTextures.PitPoint(0.4f, Mathf.PI), GlassTextures.PitPoint(0.4f, -Mathf.PI)), Is.LessThan(1e-5f), "round the seam");
        }
    }
}
