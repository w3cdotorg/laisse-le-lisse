using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PebbleTexturesTests
    {
        const int Size = 64;

        static PebbleLook Look() => new PebbleLook
        {
            Base = new Color(0.6f, 0.6f, 0.6f, 1f),
            Vein = new Color(0.8f, 0.8f, 0.8f, 1f),
            VeinAmount = 0.3f,
            Grain = 0.8f,
            Speckle = 0.3f,
        };

        static float Luminance(Color32[] px)
        {
            double sum = 0;
            foreach (var c in px) sum += 0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b;
            return (float)(sum / px.Length);
        }

        [Test]
        public void Bake_IsDeterministic()
        {
            var a = PebbleTextures.Bake(Look(), 11, Size);
            var b = PebbleTextures.Bake(Look(), 11, Size);
            CollectionAssert.AreEqual(a.Albedo, b.Albedo);
            CollectionAssert.AreEqual(a.Normal, b.Normal);
            CollectionAssert.AreEqual(a.Mask, b.Mask);
            CollectionAssert.AreEqual(a.WetAlbedo, b.WetAlbedo);
        }

        [Test]
        public void Bake_ArraysHaveSizeSquared()
        {
            var d = PebbleTextures.Bake(Look(), 11, Size);
            Assert.That(d.Size, Is.EqualTo(Size));
            foreach (var arr in new[] { d.Albedo, d.WetAlbedo, d.Normal, d.Mask })
                Assert.That(arr.Length, Is.EqualTo(Size * Size));
            // Mask alpha is the smoothness channel; the other three are opaque.
            foreach (var arr in new[] { d.Albedo, d.WetAlbedo, d.Normal })
                foreach (var c in arr) Assert.That(c.a, Is.EqualTo(255));
        }

        [Test]
        public void Bake_NormalPointsOutward()
        {
            var d = PebbleTextures.Bake(Look(), 11, Size);
            double b = 0, dr = 0, dg = 0;
            foreach (var c in d.Normal) { b += c.b; dr += Mathf.Abs(c.r - 128); dg += Mathf.Abs(c.g - 128); }
            int n = d.Normal.Length;
            Assert.That(b / n, Is.GreaterThan(200));
            Assert.That(dr / n, Is.LessThan(40));
            Assert.That(dg / n, Is.LessThan(40));
        }

        [Test]
        public void Bake_WetIsDarker()
        {
            var d = PebbleTextures.Bake(Look(), 11, Size);
            Assert.That(Luminance(d.WetAlbedo), Is.LessThan(0.75f * Luminance(d.Albedo)));
        }

        [Test]
        public void Bake_SeamIsContinuous()
        {
            var d = PebbleTextures.Bake(Look(), 11, Size);
            double diff = 0;
            for (int y = 0; y < Size; y++)
            {
                var l = d.Albedo[y * Size];
                var r = d.Albedo[y * Size + Size - 1];
                diff += (Mathf.Abs(l.r - r.r) + Mathf.Abs(l.g - r.g) + Mathf.Abs(l.b - r.b)) / 3.0;
            }
            Assert.That(diff / Size, Is.LessThanOrEqualTo(24));
        }

        static PebbleLook V3Look(PebblePattern pattern, Color baseColour, Color accent, Color accent2, float scale = 40f, float strength = 1f)
            => new PebbleLook
            {
                Base = baseColour, Vein = accent, VeinAmount = 0f, Grain = 0.5f, Speckle = 0.2f,
                Family = PebbleFamily.GraniteGris, Pattern = pattern, Accent = accent, Accent2 = accent2,
                PatternScale = scale, PatternStrength = strength,
                DrySmoothMin = 0.2f, DrySmoothMax = 0.4f, WetSmoothMin = 0.8f, WetSmoothMax = 0.9f, WetValue = 0.6f, WetSaturation = 1.3f,
            };

        static float Variance(Color32[] px)
        {
            double sum = 0, sq = 0;
            foreach (var c in px) { double l = (c.r + c.g + c.b) / 3.0; sum += l; sq += l * l; }
            double mean = sum / px.Length;
            return (float)(sq / px.Length - mean * mean);
        }

        [Test]
        public void Bake_V3IsDeterministic()
        {
            var look = V3Look(PebblePattern.Speckle, new Color(0.6f, 0.58f, 0.55f), new Color(0.9f, 0.88f, 0.85f), new Color(0.6f, 0.62f, 0.63f));
            CollectionAssert.AreEqual(PebbleTextures.Bake(look, 5, Size).Albedo, PebbleTextures.Bake(look, 5, Size).Albedo);
        }

        [Test]
        public void Bake_V3SpeckleHasMoreColourVarianceThanPlain()
        {
            var grey = new Color(0.55f, 0.53f, 0.5f);
            var speckle = PebbleTextures.Bake(V3Look(PebblePattern.Speckle, grey, new Color(0.9f, 0.88f, 0.85f), new Color(0.6f, 0.62f, 0.63f)), 5, Size);
            var plain = PebbleTextures.Bake(V3Look(PebblePattern.Plain, grey, grey, grey), 5, Size);
            Assert.That(Variance(speckle.Albedo), Is.GreaterThan(3f * Variance(plain.Albedo)));
        }

        [Test]
        public void Bake_V3VeinsHaveBrightLines()
        {
            var grey = new Color(0.35f, 0.35f, 0.34f);
            var white = new Color(0.95f, 0.94f, 0.92f);
            var d = PebbleTextures.Bake(V3Look(PebblePattern.Veins, grey, white, grey, 2.4f, 1f), 5, Size);
            int bright = 0;
            foreach (var c in d.Albedo) if ((c.r + c.g + c.b) / 3 > 215) bright++;
            float fraction = bright / (float)d.Albedo.Length;
            Assert.That(fraction, Is.InRange(0.02f, 0.25f), "vein fraction " + fraction);
        }

        [Test]
        public void Bake_V3FlintCortexIsMatte()
        {
            // The chalk rind is what identifies a flint: it must be matte whatever the family's dry range.
            var look = V3Look(PebblePattern.Waxy, new Color(0.4f, 0.35f, 0.3f), new Color(0.3f, 0.25f, 0.2f), new Color(0.93f, 0.91f, 0.86f), 1.5f, 1f);
            look.DrySmoothMin = 0.6f; look.DrySmoothMax = 0.8f;
            var d = PebbleTextures.Bake(look, 5, Size);
            int matte = 0;
            foreach (var c in d.Mask) if (c.a < 0.3f * 255f) matte++;
            Assert.That(matte / (float)d.Mask.Length, Is.InRange(0.02f, 0.5f), "matte fraction");
        }

        [Test]
        public void Bake_V3WetStaysInRange()
        {
            var look = V3Look(PebblePattern.Waxy, new Color(0.7f, 0.3f, 0.1f), new Color(0.3f, 0.25f, 0.2f), new Color(0.93f, 0.91f, 0.86f));
            look.WetValue = 0.3f; look.WetSaturation = 2f;
            var d = PebbleTextures.Bake(look, 5, Size);
            foreach (var c in d.WetAlbedo) Assert.That(c.a, Is.EqualTo(255));
            Assert.That(Luminance(d.WetAlbedo), Is.LessThan(Luminance(d.Albedo)));
            Assert.That(Luminance(d.WetAlbedo), Is.GreaterThan(5f));
        }

        [Test]
        public void TemplateMaterial_KeepsLayerKeywordsForBuilds()
        {
            // shader_feature_local keywords are stripped from a build unless a saved material carries them.
            var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(LaisseLeLisse.Editor.PebbleWorkbenchBuilder.MaterialPath);
            Assert.That(mat, Is.Not.Null, "template material asset missing");
            foreach (var kw in new[] { "_NORMALMAP0", "_NORMALMAP1", "_MASKMAP0", "_MASKMAP1" })
                Assert.That(mat.IsKeywordEnabled(kw), Is.True, kw);
        }

        [Test, Explicit("timing only")]
        public void Bake_1024_Timing()
        {
            var sw = Stopwatch.StartNew();
            PebbleTextures.Bake(Look(), 11, 1024);
            sw.Stop();
            Assert.Pass("Bake 1024: " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
