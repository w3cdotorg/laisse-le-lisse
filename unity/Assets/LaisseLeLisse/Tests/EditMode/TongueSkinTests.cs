using System.Collections.Generic;
using LaisseLeLisse.Editor;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>The tongue's procedural skin: the smooth colour and smoothness fields, the papillae, the three generated maps.</summary>
    public class TongueSkinTests
    {
        const float L = TongueShape.Length;

        static Color C(float u, float v) { return TongueSkin.ColorAt(u, v); }
        static float Hw(float d) { return Mathf.Max(TongueShape.HalfWidthAt(d), 0.005f); }
        static float RedMinusGreen(Color c) { return c.r - c.g; }
        static float DecodeX(Color32 c) { return c.r / 255f * 2f - 1f; }
        static float DecodeY(Color32 c) { return c.g / 255f * 2f - 1f; }
        static float DecodeZ(Color32 c) { return c.b / 255f * 2f - 1f; }

        // ---- ColorAt ----

        [Test]
        public void ColorAt_TipAndEdgeAreRedderThanTheMiddleOfTheTop()
        {
            float middle = RedMinusGreen(C(0.25f, 0.6f));
            Assert.That(RedMinusGreen(C(0.25f, 0.99f)), Is.GreaterThan(middle + 0.05f), "the tip");
            Assert.That(RedMinusGreen(C(0.02f, 0.6f)), Is.GreaterThan(middle + 0.05f), "the edge at mid length");
        }

        [Test]
        public void ColorAt_TheBackOfTheTopIsPalerThanNearTheTip()
        {
            Assert.That(C(0.25f, 0.3f).g, Is.GreaterThan(C(0.25f, 0.9f).g + 0.05f));
        }

        [Test]
        public void ColorAt_TheUndersideIsDarkerThanTheTop()
        {
            var under = C(0.75f, 0.5f); var top = C(0.25f, 0.6f);
            Assert.That(under.r + under.g + under.b, Is.LessThan(top.r + top.g + top.b - 0.3f));
        }

        [Test]
        public void ColorAt_AVeinIsBlueAndTheUndersideMidlineIsNot()
        {
            float best = float.MinValue; Color bluest = Color.black;
            for (float u = 0.8375f - 0.02f; u <= 0.8375f + 0.02f; u += 0.0005f)
            {
                var c = C(u, 0.5f);
                if (c.b - c.r > best) { best = c.b - c.r; bluest = c; }
            }
            Assert.That(bluest.b, Is.GreaterThan(bluest.r - 0.1f), "the bluest pixel near the vein centre");
            var mid = C(0.75f, 0.5f);
            Assert.That(mid.b, Is.LessThan(mid.r - 0.2f), "the underside midline");
        }

        [Test]
        public void ColorAt_IsContinuousAtTheTwoSeams()
        {
            foreach (var v in new[] { 0.3f, 0.6f, 0.95f })
            {
                AssertClose(C(0.499f, v), C(0.501f, v), 0.03f, "u = 0.5 at v " + v);
                AssertClose(C(0.999f, v), C(0.001f, v), 0.03f, "the wrap at v " + v);
            }
        }

        static void AssertClose(Color a, Color b, float tol, string what)
        {
            Assert.That(Mathf.Abs(a.r - b.r), Is.LessThan(tol), what + " r");
            Assert.That(Mathf.Abs(a.g - b.g), Is.LessThan(tol), what + " g");
            Assert.That(Mathf.Abs(a.b - b.b), Is.LessThan(tol), what + " b");
        }

        // ---- SmoothnessAt ----

        [Test]
        public void SmoothnessAt_TopMiddleTipEdgesAndUnderside()
        {
            Assert.That(TongueSkin.SmoothnessAt(0.25f, 0.6f), Is.EqualTo(0.45f).Within(0.02f), "middle");
            Assert.That(TongueSkin.SmoothnessAt(0.25f, 0.99f), Is.GreaterThanOrEqualTo(0.7f), "tip");
            Assert.That(TongueSkin.SmoothnessAt(0.02f, 0.6f), Is.GreaterThanOrEqualTo(0.7f), "right edge");
            Assert.That(TongueSkin.SmoothnessAt(0.48f, 0.6f), Is.GreaterThanOrEqualTo(0.7f), "left edge");
            Assert.That(TongueSkin.SmoothnessAt(0.75f, 0.5f), Is.EqualTo(0.85f).Within(0.02f), "underside");
        }

        // ---- Papillae ----

        static float Metres(Vector2 a, Vector2 b)
        {
            float hw = Hw((1f - (a.y + b.y) * 0.5f) * L);
            float dx = (a.x - b.x) * 4.4f * hw, dy = (a.y - b.y) * L;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static float D(TongueSkin.Papilla p) { return (1f - p.Uv.y) * L; }
        static float A(TongueSkin.Papilla p) { return Mathf.Abs(p.Uv.x - 0.25f) / 0.25f; }

        /// <summary>Area in cm2 of the part of the top with d in [d0, d1] and a <= aMax.</summary>
        static float AreaCm2(float d0, float d1, float aMax)
        {
            double m2 = 0; const int N = 400;
            for (int i = 0; i < N; i++)
            {
                float d = d0 + (i + 0.5f) / N * (d1 - d0);
                m2 += aMax * 0.5f * 4.4f * Hw(d) * ((d1 - d0) / N);                    // a <= aMax is 2 * aMax * 0.25 of u, i.e. aMax * 0.5 (a is 0..1 over a quarter of u each side)
            }
            return (float)(m2 * 1e4);
        }

        [Test]
        public void Papillae_AllOnTheTop_NoneBeyondTenCentimetres_RadiiInRange_CountPlausible()
        {
            var list = TongueSkin.Papillae(27);
            Assert.That(list.Count, Is.InRange(300, 3000));
            foreach (var p in list)
            {
                Assert.That(p.Uv.x, Is.GreaterThanOrEqualTo(0f).And.LessThan(0.5f));
                Assert.That(p.Uv.y, Is.GreaterThanOrEqualTo(0f).And.LessThanOrEqualTo(1f));
                Assert.That(D(p), Is.LessThanOrEqualTo(0.10f + 1e-5f));
                Assert.That(p.Radius, Is.InRange(0.0004f - 1e-7f, 0.0006f + 1e-7f));
            }
        }

        [Test]
        public void Papillae_TheTipIsAtLeastThreeTimesDenserThanTheMiddle()
        {
            var list = TongueSkin.Papillae(27);
            int tip = 0, mid = 0;
            foreach (var p in list)
            {
                if (D(p) <= 0.015f && A(p) <= 0.6f) tip++;
                if (D(p) >= 0.04f && D(p) <= 0.08f && A(p) <= 0.5f) mid++;
            }
            float tipDensity = tip / AreaCm2(0f, 0.015f, 0.6f), midDensity = mid / AreaCm2(0.04f, 0.08f, 0.5f);
            Assert.That(mid, Is.GreaterThan(10), "enough in the middle zone to measure");
            Assert.That(tipDensity, Is.GreaterThanOrEqualTo(3f * midDensity), "tip " + tipDensity + " per cm2, middle " + midDensity);
        }

        [Test]
        public void Papillae_NoTwoCloserThan1_2Millimetres()
        {
            var list = TongueSkin.Papillae(27);
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    if (Mathf.Abs(list[i].Uv.y - list[j].Uv.y) * L >= 0.0012f) continue;   // cheap along-test first
                    Assert.That(Metres(list[i].Uv, list[j].Uv), Is.GreaterThanOrEqualTo(0.0012f - 1e-6f), "papillae " + i + " and " + j);
                }
        }

        [Test]
        public void Papillae_SameSeedSameList_OtherSeedOtherList()
        {
            var a = TongueSkin.Papillae(27); var b = TongueSkin.Papillae(27); var c = TongueSkin.Papillae(28);
            Assert.That(b.Count, Is.EqualTo(a.Count));
            for (int i = 0; i < a.Count; i++)
            {
                Assert.That(b[i].Uv, Is.EqualTo(a[i].Uv));
                Assert.That(b[i].Radius, Is.EqualTo(a[i].Radius));
            }
            bool differs = c.Count != a.Count;
            for (int i = 0; !differs && i < a.Count; i++) differs = c[i].Uv != a[i].Uv;
            Assert.That(differs, Is.True);
        }

        // ---- Generate ----

        [Test]
        public void Generate_ArraysHaveSizeSquaredEntries_AndAreDeterministic()
        {
            const int S = 128;
            TongueSkin.Generate(S, 27, out var c1, out var n1, out var m1);
            TongueSkin.Generate(S, 27, out var c2, out var n2, out var m2);
            Assert.That(c1.Length, Is.EqualTo(S * S)); Assert.That(n1.Length, Is.EqualTo(S * S)); Assert.That(m1.Length, Is.EqualTo(S * S));
            for (int i = 0; i < S * S; i++)
            {
                Assert.That(c2[i].Equals(c1[i]), Is.True, "colour " + i);
                Assert.That(n2[i].Equals(n1[i]), Is.True, "normal " + i);
                Assert.That(m2[i].Equals(m1[i]), Is.True, "mask " + i);
            }
        }

        [Test]
        public void Generate_AnotherSeedGivesAnotherColourMap()
        {
            const int S = 128;
            TongueSkin.Generate(S, 27, out var c1, out _, out _);
            TongueSkin.Generate(S, 28, out var c2, out _, out _);
            int diff = 0;
            for (int i = 0; i < S * S; i++) if (!c1[i].Equals(c2[i])) diff++;
            Assert.That(diff, Is.GreaterThan(S * S / 10));
        }

        [Test]
        public void Generate_NormalsAreUnitAndBalanced_AndTheUndersideIsFlat()
        {
            const int S = 256;
            TongueSkin.Generate(S, 27, out _, out var normal, out _);
            double sx = 0, sy = 0;
            for (int i = 0; i < normal.Length; i++)
            {
                float x = DecodeX(normal[i]), y = DecodeY(normal[i]), z = DecodeZ(normal[i]);
                Assert.That(Mathf.Sqrt(x * x + y * y + z * z), Is.EqualTo(1f).Within(0.02f), "pixel " + i);
                Assert.That(normal[i].a, Is.EqualTo(255));
                sx += x; sy += y;
            }
            Assert.That(sx / normal.Length, Is.EqualTo(0.0).Within(0.02), "mean x");
            Assert.That(sy / normal.Length, Is.EqualTo(0.0).Within(0.02), "mean y");
            var flat = normal[(S / 2) * S + (int)(0.75f * S)];                         // underside midline at mid length: no pile, no veins
            Assert.That(DecodeZ(flat), Is.GreaterThan(0.98f));
        }

        [Test]
        public void Generate_TheNormalsOfTheTopAreNotFlat()
        {
            const int S = 512;
            TongueSkin.Generate(S, 27, out _, out var normal, out _);
            int tilted = 0;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S / 2; x++) if (DecodeZ(normal[y * S + x]) < 0.95f) tilted++;
            Assert.That(tilted, Is.GreaterThan(100), "the papillae must show on the top");
        }

        [Test]
        public void Generate_MaskHasNoMetalNoDetail_AndTheTopIsLessSmoothThanTheUnderside()
        {
            const int S = 256;
            TongueSkin.Generate(S, 27, out _, out _, out var mask);
            for (int i = 0; i < mask.Length; i++)
            {
                Assert.That(mask[i].r, Is.EqualTo(0)); Assert.That(mask[i].b, Is.EqualTo(0));
                Assert.That(mask[i].g, Is.GreaterThanOrEqualTo(216), "occlusion no lower than 0.85");
            }
            int row = (int)(0.6f * S);
            Assert.That(mask[row * S + (int)(0.25f * S)].a, Is.LessThan(mask[row * S + (int)(0.75f * S)].a));
            Assert.That(mask[row * S + (int)(0.75f * S)].a, Is.EqualTo(Mathf.RoundToInt(0.85f * 255f)).Within(3));
            // the groove is the only occlusion
            Assert.That(mask[row * S + (int)(0.25f * S)].g, Is.LessThan(255));
            Assert.That(mask[row * S + (int)(0.75f * S)].g, Is.EqualTo(255));
        }

        [Test]
        public void Generate_APapillaCentreIsRedderThanTheSmoothColourThere()
        {
            const int S = 512;
            var list = TongueSkin.Papillae(27);
            TongueSkin.Generate(S, 27, out var color, out _, out _);
            bool found = false; float bestOffset = float.MaxValue; int bx = 0, by = 0;
            foreach (var p in list)
            {
                if (D(p) < 0.04f || D(p) > 0.09f || A(p) > 0.5f) continue;             // on the body, where the base is not already red
                int x = Mathf.FloorToInt(p.Uv.x * S), y = Mathf.FloorToInt(p.Uv.y * S);
                var pixelUv = new Vector2((x + 0.5f) / S, (y + 0.5f) / S);
                float offset = Metres(pixelUv, p.Uv) / p.Radius;
                if (offset < bestOffset) { bestOffset = offset; bx = x; by = y; found = true; }
            }
            Assert.That(found, Is.True, "a papilla on the body of the top");
            var px = color[by * S + bx];
            var smooth = C((bx + 0.5f) / S, (by + 0.5f) / S);
            float pr = (px.r - px.g) / 255f;
            Assert.That(pr, Is.GreaterThanOrEqualTo(RedMinusGreen(smooth) + 0.08f), "offset " + bestOffset + " of a radius");
        }
    }
}
