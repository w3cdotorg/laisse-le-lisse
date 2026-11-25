using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class DriftTexturesTests
    {
        const int Size = 64;

        static readonly DriftSpecies[] Species =
        {
            DriftSpecies.Driftwood, DriftSpecies.Cuttlebone, DriftSpecies.Feather, DriftSpecies.CrabMoult, DriftSpecies.MermaidsPurse,
        };

        static DriftLook Look(DriftSpecies species, int topIndex = 0)
        {
            var p = DriftPalettes.Get(species);
            return new DriftLook
            {
                Palette = p,
                Top = PebbleKernel.FromHex(p.TopHex[topIndex]),
                Accent = PebbleKernel.FromHex(p.AccentHex),
                Under = PebbleKernel.FromHex(p.UnderHex),
                Phase = 1f,
            };
        }

        static (float rho, float px, float pz, bool top) Plane(int x, int y, int size)
        {
            float lat = ((y + 0.5f) / size - 0.5f) * Mathf.PI;
            float around = ((x + 0.5f) / size - 0.5f) * 2f * Mathf.PI;
            float rho = 1f - Mathf.Abs(lat) / (Mathf.PI / 2f);
            return (rho, rho * Mathf.Cos(around), rho * Mathf.Sin(around), lat >= 0f);
        }

        /// <summary>The texel nearest to a point of a face's plane.</summary>
        static int Texel(float px, float pz, bool top, int size)
        {
            float rho = Mathf.Sqrt(px * px + pz * pz);
            float lat = (1f - rho) * Mathf.PI / 2f * (top ? 1f : -1f);
            float around = Mathf.Atan2(pz, px);
            int y = Mathf.Clamp(Mathf.RoundToInt((lat / Mathf.PI + 0.5f) * size - 0.5f), 0, size - 1);
            int x = ((Mathf.RoundToInt((around / (2f * Mathf.PI) + 0.5f) * size - 0.5f) % size) + size) % size;
            return y * size + x;
        }

        static float Luma(Color32 c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        static float Dist(Color32 c, Color32 t) => Mathf.Abs(c.r - t.r) + Mathf.Abs(c.g - t.g) + Mathf.Abs(c.b - t.b);
        static Color32 Srgb(string hex) => PebbleKernel.FromHex(hex).gamma;

        /// <summary>Mean of f over the texels of a face where the filter holds.</summary>
        static float Mean(FoundTextureData d, bool top, System.Func<float, float, float, bool> filter, System.Func<int, float> f)
        {
            double sum = 0; int count = 0;
            for (int y = 0; y < d.Size; y++)
                for (int x = 0; x < d.Size; x++)
                {
                    var q = Plane(x, y, d.Size);
                    if (q.top != top || !filter(q.rho, q.px, q.pz)) continue;
                    sum += f(y * d.Size + x); count++;
                }
            Assert.That(count, Is.GreaterThan(0), "the filter picked no texel");
            return (float)(sum / count);
        }

        static Color32 MeanColor(Color32[] a, FoundTextureData d, bool top, System.Func<float, float, float, bool> filter)
        {
            float r = Mean(d, top, filter, i => a[i].r), g = Mean(d, top, filter, i => a[i].g), b = Mean(d, top, filter, i => a[i].b);
            return new Color32((byte)Mathf.RoundToInt(r), (byte)Mathf.RoundToInt(g), (byte)Mathf.RoundToInt(b), 255);
        }

        static bool All(float rho, float px, float pz) => true;

        [Test]
        public void Bake_IsDeterministic()
        {
            foreach (var s in Species)
            {
                var a = DriftTextures.Bake(Look(s), 11, Size);
                var b = DriftTextures.Bake(Look(s), 11, Size);
                CollectionAssert.AreEqual(a.Albedo, b.Albedo, s.ToString());
                CollectionAssert.AreEqual(a.WetAlbedo, b.WetAlbedo, s.ToString());
                CollectionAssert.AreEqual(a.Normal, b.Normal, s.ToString());
                CollectionAssert.AreEqual(a.Mask, b.Mask, s.ToString());
                CollectionAssert.AreEqual(a.Relief, b.Relief, s.ToString());
            }
        }

        [Test]
        public void Bake_FillsTheArrays_AndNoTexelIsPureBlackOrWhite()
        {
            foreach (var s in Species)
            {
                var d = DriftTextures.Bake(Look(s), 3, Size);
                Assert.That(d.Size, Is.EqualTo(Size));
                foreach (var arr in new[] { d.Albedo, d.WetAlbedo, d.Normal, d.Mask })
                    Assert.That(arr.Length, Is.EqualTo(Size * Size), s.ToString());
                Assert.That(d.Relief.Length, Is.EqualTo(Size * Size), s.ToString());
                Assert.That(d.Inner, Is.Null, s.ToString());
                foreach (var arr in new[] { d.Albedo, d.WetAlbedo })
                    foreach (var c in arr)
                    {
                        Assert.That(c.r == 0 && c.g == 0 && c.b == 0, Is.False, s + " has a black texel");
                        Assert.That(c.r == 255 && c.g == 255 && c.b == 255, Is.False, s + " has a white texel");
                    }
            }
        }

        [Test]
        public void Bake_MaskIsAStonesMask_AlphaHoldsTheDrySmoothness()
        {
            foreach (var s in Species)
            {
                var p = DriftPalettes.Get(s);
                var d = DriftTextures.Bake(Look(s), 3, Size);
                foreach (var m in d.Mask)
                {
                    Assert.That(m.r, Is.EqualTo(0), s.ToString());
                    Assert.That(m.b, Is.EqualTo(0), s.ToString());
                    Assert.That(m.g, Is.GreaterThanOrEqualTo(Mathf.FloorToInt(255f * 0.85f)), s.ToString());
                    Assert.That(m.a, Is.GreaterThanOrEqualTo(Mathf.FloorToInt(255f * p.DrySmoothMin)).And.LessThanOrEqualTo(Mathf.CeilToInt(255f * p.DrySmoothMax)), s.ToString());
                }
            }
        }

        /// <summary>A top colour that differs from the underside's where the palette offers one (driftwood's grey).</summary>
        static int TopIndex(DriftSpecies s) => s == DriftSpecies.Driftwood ? 1 : 0;

        static float Euclid(Color32 a, Color32 b) => Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));

        [Test]
        public void Bake_BothFacesKeepTheirColour_AndTheReliefVaries()
        {
            foreach (var s in Species)
            {
                var p = DriftPalettes.Get(s);
                var d = DriftTextures.Bake(Look(s, TopIndex(s)), 5, Size);
                var top = MeanColor(d.Albedo, d, true, All);
                var under = MeanColor(d.Albedo, d, false, All);
                var wantTop = Srgb(p.TopHex[TopIndex(s)]);
                var wantUnder = Srgb(p.UnderHex);
                if (s == DriftSpecies.Feather) wantUnder = (PebbleKernel.FromHex(p.UnderHex) * 1.08f).gamma;   // the underside is paler
                // A plain colour underneath (crab, cuttlebone): the recipe's under colour times a tone, nothing else.
                int underTol = s == DriftSpecies.CrabMoult || s == DriftSpecies.Cuttlebone ? 20 : 45;
                Assert.That(Mathf.Abs(top.r - wantTop.r), Is.LessThanOrEqualTo(45), s + " top r " + top.r + " want " + wantTop.r);
                Assert.That(Mathf.Abs(top.g - wantTop.g), Is.LessThanOrEqualTo(45), s + " top g " + top.g + " want " + wantTop.g);
                Assert.That(Mathf.Abs(top.b - wantTop.b), Is.LessThanOrEqualTo(45), s + " top b " + top.b + " want " + wantTop.b);
                Assert.That(Euclid(top, wantTop), Is.LessThan(Euclid(top, Srgb(p.AccentHex))), s + " top mean is nearer its accent than its top colour");
                Assert.That(Mathf.Abs(under.r - wantUnder.r), Is.LessThanOrEqualTo(underTol), s + " under r " + under.r + " want " + wantUnder.r);
                Assert.That(Mathf.Abs(under.g - wantUnder.g), Is.LessThanOrEqualTo(underTol), s + " under g " + under.g + " want " + wantUnder.g);
                Assert.That(Mathf.Abs(under.b - wantUnder.b), Is.LessThanOrEqualTo(underTol), s + " under b " + under.b + " want " + wantUnder.b);

                int lo = 255, hi = 0;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        if (!Plane(x, y, Size).top) continue;
                        int r = d.Relief[y * Size + x];
                        lo = Mathf.Min(lo, r); hi = Mathf.Max(hi, r);
                    }
                Assert.That(hi - lo, Is.GreaterThanOrEqualTo(40), s + " relief range on the top face");
            }
        }

        [Test]
        public void Bake_TheFacesAreAlike_ExceptTheFeathersWhichIsPaler()
        {
            foreach (var s in new[] { DriftSpecies.Driftwood, DriftSpecies.MermaidsPurse })
            {
                // Top = TopHex[0]: the palette's under colour is the same, so the two faces differ by pattern only.
                var d = DriftTextures.Bake(Look(s), 5, Size);
                var top = MeanColor(d.Albedo, d, true, All);
                var under = MeanColor(d.Albedo, d, false, All);
                Assert.That(Mathf.Abs(top.r - under.r), Is.LessThanOrEqualTo(8), s + " r");
                Assert.That(Mathf.Abs(top.g - under.g), Is.LessThanOrEqualTo(8), s + " g");
                Assert.That(Mathf.Abs(top.b - under.b), Is.LessThanOrEqualTo(8), s + " b");
            }
            var f = DriftTextures.Bake(Look(DriftSpecies.Feather), 5, Size);
            var ft = MeanColor(f.Albedo, f, true, All);
            var fu = MeanColor(f.Albedo, f, false, All);
            Assert.That(fu.r - ft.r, Is.InRange(4, 25), "feather r");
            Assert.That(fu.g - ft.g, Is.InRange(4, 25), "feather g");
            Assert.That(fu.b - ft.b, Is.InRange(4, 25), "feather b");
        }

        [Test]
        public void Bake_WetIsDarkerThanDry()
        {
            foreach (var s in Species)
            {
                var d = DriftTextures.Bake(Look(s), 5, Size);
                float dry = Mean(d, true, All, i => Luma(d.Albedo[i])), wet = Mean(d, true, All, i => Luma(d.WetAlbedo[i]));
                Assert.That(wet, Is.LessThan(dry), s.ToString());
                dry = Mean(d, false, All, i => Luma(d.Albedo[i])); wet = Mean(d, false, All, i => Luma(d.WetAlbedo[i]));
                Assert.That(wet, Is.LessThan(dry), s + " underside");
            }
        }

        // Patterns: each of these fails on a bake with the pattern left out.
        const int PatternSize = 256;

        static float MeanAbsStep(FoundTextureData d, bool alongPz)
        {
            double sum = 0; int count = 0;
            foreach (float fixedAt in new[] { -0.5f, -0.25f, 0f, 0.25f, 0.5f })
                for (float t = -0.3f; t < 0.3f; t += 0.01f)
                {
                    int a = alongPz ? Texel(fixedAt, t, true, d.Size) : Texel(t, fixedAt, true, d.Size);
                    int b = alongPz ? Texel(fixedAt, t + 0.01f, true, d.Size) : Texel(t + 0.01f, fixedAt, true, d.Size);
                    sum += Mathf.Abs(d.Relief[a] - d.Relief[b]); count++;
                }
            return (float)(sum / count);
        }

        [Test]
        public void Driftwood_ReliefVariesMoreAcrossTheLengthThanAlongIt()
        {
            var d = DriftTextures.Bake(Look(DriftSpecies.Driftwood), 9, PatternSize);
            float across = MeanAbsStep(d, true), along = MeanAbsStep(d, false);
            Assert.That(across, Is.GreaterThan(2f * along).And.GreaterThan(1f), "across " + across + " along " + along);
        }

        [Test]
        public void Cuttlebone_RimIsNearerTheAccentThanTheMiddle()
        {
            var d = DriftTextures.Bake(Look(DriftSpecies.Cuttlebone), 9, PatternSize);
            var accent = Srgb(DriftPalettes.Get(DriftSpecies.Cuttlebone).AccentHex);
            float rim = Mean(d, true, (r, x, z) => r > 0.92f, i => Dist(d.Albedo[i], accent));
            float mid = Mean(d, true, (r, x, z) => r < 0.5f, i => Dist(d.Albedo[i], accent));
            Assert.That(rim, Is.LessThan(mid - 10f), "rim " + rim + " middle " + mid);
        }

        [Test]
        public void Feather_QuillIsTheUnderColourAndHigherThanTheVane()
        {
            var p = DriftPalettes.Get(DriftSpecies.Feather);
            var d = DriftTextures.Bake(Look(DriftSpecies.Feather, 1), 9, PatternSize);   // the grey top: the quill is not just the top colour
            var under = Srgb(p.UnderHex);
            double quillR = 0, vaneR = 0; int n = 0;
            double vr = 0, vg = 0, vb = 0;
            for (float px = 0.1f; px <= 0.5f; px += 0.02f, n++)
            {
                int q = Texel(px, 0f, true, d.Size);
                Assert.That(Mathf.Abs(d.Albedo[q].r - under.r), Is.LessThanOrEqualTo(12), "quill r at px " + px);
                Assert.That(Mathf.Abs(d.Albedo[q].g - under.g), Is.LessThanOrEqualTo(12), "quill g at px " + px);
                Assert.That(Mathf.Abs(d.Albedo[q].b - under.b), Is.LessThanOrEqualTo(12), "quill b at px " + px);
                quillR += d.Relief[q];
                foreach (float pz in new[] { 0.4f, -0.4f })
                {
                    int v = Texel(px, pz, true, d.Size);
                    vaneR += d.Relief[v]; vr += d.Albedo[v].r; vg += d.Albedo[v].g; vb += d.Albedo[v].b;
                }
            }
            vaneR /= 2 * n;
            var grey = Srgb(p.TopHex[1]);
            Assert.That(Mathf.Abs((float)(vr / (2 * n)) - grey.r), Is.LessThanOrEqualTo(45), "vane r");
            Assert.That(Mathf.Abs((float)(vg / (2 * n)) - grey.g), Is.LessThanOrEqualTo(45), "vane g");
            Assert.That(Mathf.Abs((float)(vb / (2 * n)) - grey.b), Is.LessThanOrEqualTo(45), "vane b");
            Assert.That(quillR / n, Is.GreaterThan(vaneR + 40), "quill relief " + quillR / n + " vane " + vaneR);
        }

        [Test]
        public void Feather_SplitsAppear_AndAreLocal()
        {
            var look = Look(DriftSpecies.Feather);
            Color32 half = Color.Lerp(look.Top, look.Accent, 0.5f).gamma;
            const int size = 128;
            int bakesWithSplits = 0;
            double fractionSum = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var d = DriftTextures.Bake(look, seed, size);
                bool IsSplit(int i) => d.Relief[i] < 40 && Mathf.Abs(d.Albedo[i].r - half.r) <= 40 && Mathf.Abs(d.Albedo[i].g - half.g) <= 40 && Mathf.Abs(d.Albedo[i].b - half.b) <= 40;
                int vane = 0, split = 0;   // the vane's texels, apart from the dark tip (px > 0.6), whose colour is another blend
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var q = Plane(x, y, size);
                        if (!q.top || Mathf.Abs(q.pz) < 0.05f || q.px > 0.6f) continue;
                        vane++;
                        if (IsSplit(y * size + x)) split++;
                    }
                if (split > 0) bakesWithSplits++;
                fractionSum += (double)split / vane;
                // A split is local: at a column where one starts, some texel of the outer vane is not split.
                for (float px = -0.9f; px <= 0.6f; px += 0.02f)
                {
                    int splitAt = 0, whole = 0;
                    for (float az = 0.31f; az * az + px * px < 0.98f; az += 0.01f)
                        foreach (float sign in new[] { 1f, -1f })
                        {
                            whole++;
                            if (IsSplit(Texel(px, sign * az, true, size))) splitAt++;
                        }
                    if (splitAt > 0) Assert.That(splitAt, Is.LessThan(whole), "seed " + seed + ": a split runs the whole face at px " + px);
                }
            }
            Assert.That(bakesWithSplits, Is.GreaterThanOrEqualTo(8), "bakes with splits");
            double mean = fractionSum / 12;
            Assert.That(mean, Is.GreaterThan(0.01).And.LessThan(0.25), "mean fraction of split texels " + mean);
        }

        [Test]
        public void CrabMoult_RimIsPalerThanTheMiddle()
        {
            var d = DriftTextures.Bake(Look(DriftSpecies.CrabMoult), 9, PatternSize);
            float rim = Mean(d, true, (r, x, z) => r > 0.85f, i => Luma(d.Albedo[i]));
            float mid = Mean(d, true, (r, x, z) => r < 0.5f, i => Luma(d.Albedo[i]));
            Assert.That(rim, Is.GreaterThan(mid + 10f), "rim " + rim + " middle " + mid);
        }

        [Test]
        public void MermaidsPurse_HeartIsNearerTheAccentThanTheRim()
        {
            var d = DriftTextures.Bake(Look(DriftSpecies.MermaidsPurse), 9, PatternSize);
            var accent = Srgb(DriftPalettes.Get(DriftSpecies.MermaidsPurse).AccentHex);
            float heart = Mean(d, true, (r, x, z) => r < 0.25f, i => Dist(d.Albedo[i], accent));
            float rim = Mean(d, true, (r, x, z) => r > 0.85f, i => Dist(d.Albedo[i], accent));
            Assert.That(heart, Is.LessThan(rim - 10f), "heart " + heart + " rim " + rim);
        }

        // Palettes.
        [Test]
        public void Palettes_OnePerSpecies_HexesParse_AndARubIsSeen()
        {
            Assert.That(DriftPalettes.All.Count, Is.EqualTo(5));
            foreach (var s in Species)
            {
                var p = DriftPalettes.Get(s);
                Assert.That(p.Species, Is.EqualTo(s));
                Assert.That(p.TopHex.Length, Is.GreaterThan(0));
                foreach (var hex in p.TopHex) Assert.DoesNotThrow(() => PebbleKernel.FromHex(hex), s + " " + hex);
                Assert.DoesNotThrow(() => PebbleKernel.FromHex(p.AccentHex), s.ToString());
                Assert.DoesNotThrow(() => PebbleKernel.FromHex(p.UnderHex), s.ToString());
                Assert.That(p.PolishedFloor, Is.GreaterThanOrEqualTo(0.4f), s + ": a rub must be seen");
                Assert.That(p.PolishedTint, Is.LessThan(1f), s.ToString());
            }
        }
    }
}
