using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShellTexturesTests
    {
        const int Size = 64;

        static ShellLook Look(ShellSpecies species) => Look(ShellPalettes.Get(species));

        static ShellLook Look(ShellPalette p)
        {
            return new ShellLook
            {
                Palette = p,
                Outer = PebbleKernel.FromHex(p.OuterHex[0]),
                Band = PebbleKernel.FromHex(p.BandHex),
                Inner = PebbleKernel.FromHex(p.InnerHex[0]),
                Inner2 = PebbleKernel.FromHex(p.InnerHex[1]),
                BandPhase = 1f,
                RibJitter = 1f,
            };
        }

        static float Lat(int y, int size) => ((y + 0.5f) / size - 0.5f) * Mathf.PI;

        [Test]
        public void Bake_IsDeterministic()
        {
            var a = ShellTextures.Bake(Look(ShellSpecies.Cockle), 11, Size);
            var b = ShellTextures.Bake(Look(ShellSpecies.Cockle), 11, Size);
            CollectionAssert.AreEqual(a.Albedo, b.Albedo);
            CollectionAssert.AreEqual(a.WetAlbedo, b.WetAlbedo);
            CollectionAssert.AreEqual(a.Normal, b.Normal);
            CollectionAssert.AreEqual(a.Mask, b.Mask);
            CollectionAssert.AreEqual(a.Inner, b.Inner);
            CollectionAssert.AreEqual(a.Relief, b.Relief);
        }

        [Test]
        public void Bake_OnAWorker_EqualsTheMainThread()
        {
            var look = Look(ShellSpecies.Limpet);
            var main = ShellTextures.Bake(look, 5, Size);
            var worker = Task.Run(() => ShellTextures.Bake(look, 5, Size)).GetAwaiter().GetResult();
            CollectionAssert.AreEqual(main.Albedo, worker.Albedo);
            CollectionAssert.AreEqual(main.WetAlbedo, worker.WetAlbedo);
            CollectionAssert.AreEqual(main.Normal, worker.Normal);
            CollectionAssert.AreEqual(main.Mask, worker.Mask);
            CollectionAssert.AreEqual(main.Inner, worker.Inner);
            CollectionAssert.AreEqual(main.Relief, worker.Relief);
        }

        [Test]
        public void Bake_FillsEveryMap()
        {
            foreach (var p in ShellPalettes.All)
            {
                var d = ShellTextures.Bake(Look(p.Species), 3, Size);
                Assert.That(d.Size, Is.EqualTo(Size));
                foreach (var arr in new[] { d.Albedo, d.WetAlbedo, d.Normal, d.Mask, d.Inner })
                    Assert.That(arr.Length, Is.EqualTo(Size * Size), p.Species.ToString());
                Assert.That(d.Relief.Length, Is.EqualTo(Size * Size));
            }
        }

        /// <summary>The same palette with the ribs off: a copy, the shared palette object is never touched.</summary>
        static ShellPalette WithoutRibs(ShellPalette p) => new ShellPalette
        {
            Species = p.Species, Form = p.Form, OuterHex = p.OuterHex, BandHex = p.BandHex, InnerHex = p.InnerHex,
            Ribs = p.Ribs, RibStrength = 0f, Rings = p.Rings, RingStrength = p.RingStrength, BandsAround = p.BandsAround, Nacre = p.Nacre,
            ChalkSmoothMin = p.ChalkSmoothMin, ChalkSmoothMax = p.ChalkSmoothMax, InnerSmooth = p.InnerSmooth,
            WetValue = p.WetValue, WetSaturation = p.WetSaturation,
        };

        /// <summary>Row y of the relief: its maxima above the mean that stand at least 60 (of 255) above the lower of the two minima beside them.</summary>
        static int RibMaxima(byte[] relief, int y, int size)
        {
            int At(int x) => relief[y * size + ((x % size) + size) % size];
            double mean = 0;
            for (int x = 0; x < size; x++) mean += At(x);
            mean /= size;
            int maxima = 0;
            for (int x = 0; x < size; x++)
            {
                int c = At(x);
                if (!(c > mean && c > At(x - 1) && c >= At(x + 1))) continue;
                int left = x, right = x;
                for (int n = 0; n < size && At(left - 1) <= At(left); n++) left--;
                for (int n = 0; n < size && At(right + 1) <= At(right); n++) right++;
                if (c - Mathf.Min(At(left), At(right)) >= 60) maxima++;
            }
            return maxima;
        }

        // along 0.7 on a cap: |lat| = 0.3 * pi / 2; the outside is the upper half (lat > 0).
        static int RibRow(int size)
        {
            int y = Mathf.RoundToInt((0.3f * Mathf.PI / 2f / Mathf.PI + 0.5f) * size - 0.5f);
            Assert.That(Lat(y, size), Is.GreaterThan(0f));
            return y;
        }

        [Test]
        public void ALimpet_HasItsRibs()
        {
            const int size = 128;
            var d = ShellTextures.Bake(Look(ShellSpecies.Limpet), 7, size);
            Assert.That(RibMaxima(d.Relief, RibRow(size), size), Is.InRange(30, 38), "34 ribs");
        }

        [Test]
        public void WithoutRibs_TheCountDrops()
        {
            const int size = 128;
            var palette = ShellPalettes.Get(ShellSpecies.Limpet);
            var d = ShellTextures.Bake(Look(WithoutRibs(palette)), 7, size);
            Assert.That(RibMaxima(d.Relief, RibRow(size), size), Is.LessThan(10));
            Assert.That(palette.RibStrength, Is.GreaterThan(0f), "the shared palette was not touched");
        }

        [Test]
        public void TheInside_IsSmoothAndGlossy()
        {
            var look = Look(ShellSpecies.Limpet);
            var d = ShellTextures.Bake(look, 7, Size);
            int checkedTexels = 0;
            for (int y = 0; y < Size; y++)
            {
                if (Lat(y, Size) >= 0f) continue;
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    Assert.That(d.Mask[i].a, Is.EqualTo(look.Palette.InnerSmooth * 255f).Within(1f));
                    Assert.That(d.Relief[i], Is.LessThan(70));
                    checkedTexels++;
                }
            }
            Assert.That(checkedTexels, Is.EqualTo(Size * Size / 2));
        }

        [Test]
        public void TheInnerMap_IsTheInsideColourEverywhere()
        {
            foreach (var species in new[] { ShellSpecies.Limpet, ShellSpecies.Cockle })
            {
                var d = ShellTextures.Bake(Look(species), 9, Size);
                var up = new double[3]; var down = new double[3];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        var c = d.Inner[y * Size + x];
                        var s = Lat(y, Size) >= 0f ? up : down;
                        s[0] += c.r; s[1] += c.g; s[2] += c.b;
                    }
                for (int k = 0; k < 3; k++)
                    Assert.That(up[k], Is.EqualTo(down[k]).Within(0.12 * down[k]), species + " channel " + k);
            }
        }

        [Test]
        public void ACoilsInside_IsItsMouth()
        {
            var look = Look(ShellSpecies.Periwinkle);
            var d = ShellTextures.Bake(look, 4, Size);
            int mouth = 0, other = 0;
            for (int y = 0; y < Size; y++)
            {
                bool isMouth = Lat(y, Size) > 80f * Mathf.Deg2Rad;
                for (int x = 0; x < Size; x++)
                {
                    float a = d.Mask[y * Size + x].a / 255f;
                    if (isMouth) { Assert.That(a, Is.EqualTo(look.Palette.InnerSmooth).Within(1f / 255f)); mouth++; }
                    else { Assert.That(a, Is.LessThan(look.Palette.InnerSmooth - 0.2f)); other++; }
                }
            }
            Assert.That(mouth, Is.GreaterThan(0));
            Assert.That(other, Is.GreaterThan(mouth));
        }

        [Test]
        public void EverySpecies_HasAPalette()
        {
            foreach (var p in ShellPalettes.All)
                Assert.That(ShellPalettes.Get(p.Species), Is.SameAs(p));
            Assert.That(ShellPalettes.All.Count, Is.EqualTo(3));
            Assert.That((int)ShellSpecies.Limpet, Is.EqualTo(0));
            Assert.That((int)ShellSpecies.Periwinkle, Is.EqualTo(1));
            Assert.That((int)ShellSpecies.Cockle, Is.EqualTo(2));
            Assert.That(ShellPalettes.Get(ShellSpecies.Periwinkle).Form, Is.EqualTo(ShellForm.Coil));
            Assert.That(ShellPalettes.Get(ShellSpecies.Limpet).Form, Is.EqualTo(ShellForm.Cap));
        }

        [Test]
        public void Palettes_ParseAsColours()
        {
            foreach (var p in ShellPalettes.All)
            {
                Assert.That(p.OuterHex.Length, Is.GreaterThan(0));
                Assert.That(p.InnerHex.Length, Is.EqualTo(2));
                foreach (var hex in p.OuterHex) Assert.DoesNotThrow(() => PebbleKernel.FromHex(hex));
                Assert.DoesNotThrow(() => PebbleKernel.FromHex(p.BandHex));
                foreach (var hex in p.InnerHex) Assert.DoesNotThrow(() => PebbleKernel.FromHex(hex));
                Assert.That(p.Ribs % 2, Is.EqualTo(0), "even, so the bands (Ribs / 2) close around the seam");
                Assert.That(p.ChalkSmoothMin, Is.LessThan(p.ChalkSmoothMax));
            }
        }

        // ---- Task 4: what the bake learns ----

        /// <summary>A full copy of a palette, edited by the caller (the shared palette is never touched).</summary>
        static ShellPalette Edited(ShellPalette p, System.Action<ShellPalette> edit)
        {
            var c = new ShellPalette
            {
                Species = p.Species, Form = p.Form, OuterHex = p.OuterHex, BandHex = p.BandHex, InnerHex = p.InnerHex,
                Ribs = p.Ribs, RibStrength = p.RibStrength, Rings = p.Rings, RingStrength = p.RingStrength, BandsAround = p.BandsAround, Nacre = p.Nacre,
                ChalkSmoothMin = p.ChalkSmoothMin, ChalkSmoothMax = p.ChalkSmoothMax, InnerSmooth = p.InnerSmooth,
                WetValue = p.WetValue, WetSaturation = p.WetSaturation,
                BandStrength = p.BandStrength, RingRelief = p.RingRelief, InnerEdgeAtRim = p.InnerEdgeAtRim, Mottle = p.Mottle, MottleHex = p.MottleHex,
                Holes = p.Holes, HoleAngle = p.HoleAngle, Spots = p.Spots, Slit = p.Slit,
            };
            edit(c);
            return c;
        }

        static int TexelX(float around, int size) => Mathf.Clamp(Mathf.RoundToInt((around / (2f * Mathf.PI) + 0.5f) * size - 0.5f), 0, size - 1);
        static int TexelY(float lat, int size) => Mathf.Clamp(Mathf.RoundToInt((lat / Mathf.PI + 0.5f) * size - 0.5f), 0, size - 1);
        // A cap's outer face is the upper half, its inner face the lower; a pod reads pole to pole.
        static int CapY(float along, bool outer, int size) => TexelY((outer ? 1f : -1f) * (1f - along) * Mathf.PI / 2f, size);
        static int PodY(float along, int size) => TexelY((along - 0.5f) * Mathf.PI, size);
        static int Px(float around, int y, int size) => y * size + TexelX(around, size);

        static bool Near(Color32 a, Color b, int tol)
        {
            Color32 g = b.gamma;
            return Mathf.Abs(a.r - g.r) <= tol && Mathf.Abs(a.g - g.g) <= tol && Mathf.Abs(a.b - g.b) <= tol;
        }

        static float Dist(Color32 a, Color b)
        {
            Color32 g = b.gamma;
            return Mathf.Abs(a.r - g.r) + Mathf.Abs(a.g - g.g) + Mathf.Abs(a.b - g.b);
        }

        static ShellPalette PodPalette() => new ShellPalette
        {
            Species = ShellSpecies.Cowrie, Form = ShellForm.Pod, OuterHex = new[] { "7A6A52" }, BandHex = "2A1A10", InnerHex = new[] { "F0E8DC", "8A5A32" },
            Ribs = 0, RibStrength = 0f, Rings = 0, RingStrength = 0f, BandsAround = false, Nacre = 0f,
            ChalkSmoothMin = 0.2f, ChalkSmoothMax = 0.4f, InnerSmooth = 0.6f, WetValue = 0.8f, WetSaturation = 1.2f,
        };

        [Test]
        public void Defaults_BakeWhatTheyBaked()
        {
            var shared = ShellPalettes.Get(ShellSpecies.Limpet);
            var written = Edited(shared, c => { c.BandStrength = 0.6f; c.RingRelief = 0.22f; });
            Assert.That(shared.BandStrength, Is.EqualTo(0.6f), "the default");
            Assert.That(shared.RingRelief, Is.EqualTo(0.22f), "the default");
            var a = ShellTextures.Bake(Look(shared), 21, Size);
            var b = ShellTextures.Bake(Look(written), 21, Size);
            CollectionAssert.AreEqual(a.Albedo, b.Albedo);
            CollectionAssert.AreEqual(a.WetAlbedo, b.WetAlbedo);
            CollectionAssert.AreEqual(a.Normal, b.Normal);
            CollectionAssert.AreEqual(a.Mask, b.Mask);
            CollectionAssert.AreEqual(a.Inner, b.Inner);
            CollectionAssert.AreEqual(a.Relief, b.Relief);
        }

        // q of the hole nearest a texel, by the brief's formula (the test's own copy, to find texels).
        static float HoleQ(float around, float along, int holes, float holeAngle)
        {
            float best = float.MaxValue;
            for (int k = 0; k < holes; k++)
            {
                float ak = 0.93f * Mathf.Pow(0.86f, k), rk = 0.035f * Mathf.Pow(0.86f, k);
                float dA = Mathf.Repeat(around - holeAngle + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;
                float dist = Mathf.Sqrt(Mathf.Pow(dA * ak * 0.6f, 2f) + Mathf.Pow(along - ak, 2f));
                best = Mathf.Min(best, dist / rk);
            }
            return best;
        }

        [Test]
        public void Holes_AreDarkLowAndRimmed()
        {
            var limpet = ShellPalettes.Get(ShellSpecies.Limpet);
            var with = ShellTextures.Bake(Look(Edited(limpet, c => { c.Holes = 6; c.HoleAngle = 1.0f; })), 5, Size);
            var without = ShellTextures.Bake(Look(Edited(limpet, c => { c.Holes = 0; c.HoleAngle = 1.0f; })), 5, Size);

            foreach (bool outer in new[] { true, false })
            {
                int i = Px(1.0f, CapY(0.93f, outer, Size), Size);
                Assert.That(with.Relief[i], Is.EqualTo(0), outer ? "outer relief" : "inner relief");
                Assert.That(with.Albedo[i].r, Is.LessThan(40)); Assert.That(with.Albedo[i].g, Is.LessThan(40)); Assert.That(with.Albedo[i].b, Is.LessThan(40));
                Assert.That(with.Inner[i].r, Is.LessThan(40), "a hole goes through: the inner map too");
            }

            // The outer texel whose q is nearest 1.3 (the rim): raised. At 128 px, so that a texel really lands near 1.3 (a hole is a few texels wide).
            const int big = 128;
            var withBig = ShellTextures.Bake(Look(Edited(limpet, c => { c.Holes = 6; c.HoleAngle = 1.0f; })), 5, big);
            var withoutBig = ShellTextures.Bake(Look(Edited(limpet, c => { c.Holes = 0; c.HoleAngle = 1.0f; })), 5, big);
            int best = -1, bestY = -1; float bestErr = float.MaxValue, bestQ = 0f;
            for (int y = 0; y < big; y++)
            {
                float lat = Lat(y, big);
                if (lat <= 0f) continue;
                float along = 1f - lat / (Mathf.PI / 2f);
                for (int x = 0; x < big; x++)
                {
                    float around = ((x + 0.5f) / big - 0.5f) * 2f * Mathf.PI;
                    float q = HoleQ(around, along, 6, 1.0f);
                    float err = Mathf.Abs(q - 1.3f);
                    if (err < bestErr) { bestErr = err; best = y * big + x; bestY = y; bestQ = q; }
                }
            }
            Assert.That(bestErr, Is.LessThan(0.05f), "a texel at q about 1.3 exists");
            // The rise the formula gives for this texel's own q, as much as the relief had room for.
            float expected = Mathf.Min(255f * 0.35f * PebbleTextures.SmoothStep(1.8f, 1f, bestQ), 255f - withoutBig.Relief[best]);
            float rise = withBig.Relief[best] - withoutBig.Relief[best];
            Assert.That(rise, Is.EqualTo(expected).Within(3f), "the raised rim, q = " + bestQ);
            Assert.That(rise, Is.GreaterThanOrEqualTo(40f));
            // The inner face (mirrored latitude, same q): the rim is outside only.
            int innerTexel = (big - 1 - bestY) * big + best % big;
            Assert.That(withBig.Relief[innerTexel], Is.EqualTo(withoutBig.Relief[innerTexel]), "no raised rim on the inner face");

            int far = Px(-2.0f, CapY(0.6f, true, Size), Size);
            Assert.That(with.Albedo[far], Is.EqualTo(without.Albedo[far]));
            Assert.That(with.Relief[far], Is.EqualTo(without.Relief[far]));
            Assert.That(with.Mask[far], Is.EqualTo(without.Mask[far]));
        }

        [Test]
        public void Mottle_MovesTheColourTowardsIt()
        {
            var limpet = ShellPalettes.Get(ShellSpecies.Limpet);
            var lookOff = Look(limpet);
            var lookOn = Look(Edited(limpet, c => c.Mottle = 0.6f));
            lookOn.Mottle = Color.white;
            var off = ShellTextures.Bake(lookOff, 5, Size);
            var on = ShellTextures.Bake(lookOn, 5, Size);
            double MeanOuter(Color32[] a)
            {
                double s = 0; int n = 0;
                for (int y = 0; y < Size; y++)
                {
                    if (Lat(y, Size) <= 0f) continue;
                    for (int x = 0; x < Size; x++) { var c = a[y * Size + x]; s += c.r + c.g + c.b; n++; }
                }
                return s / n;
            }
            Assert.That(MeanOuter(on.Albedo), Is.GreaterThan(MeanOuter(off.Albedo)));
            CollectionAssert.AreEqual(off.Relief, on.Relief);
        }

        [Test]
        public void InnerEdgeAtRim_DarkensTheMargin()
        {
            var limpet = ShellPalettes.Get(ShellSpecies.Limpet);
            Color32 InnerAt(bool atRim, float along)
            {
                var look = Look(Edited(limpet, c => { c.Nacre = 0f; c.InnerEdgeAtRim = atRim; }));
                look.Inner = Color.white; look.Inner2 = Color.black;
                return ShellTextures.Bake(look, 5, Size).Inner[Px(0f, CapY(along, true, Size), Size)];
            }
            Assert.That(InnerAt(true, 0.95f).r, Is.LessThan(InnerAt(true, 0.3f).r), "with the flag the margin is dark");
            Assert.That(InnerAt(false, 0.95f).r, Is.GreaterThan(InnerAt(false, 0.3f).r), "without it the scar is dark");
        }

        static int ColumnMaxima(byte[] relief, int x, int size)
        {
            int At(int y) => relief[Mathf.Clamp(y, 0, size - 1) * size + x];
            double mean = 0;
            for (int y = 0; y < size; y++) mean += At(y);
            mean /= size;
            int maxima = 0;
            for (int y = 0; y < size; y++)
            {
                int c = At(y);
                if (!(c > mean && c > At(y - 1) && c >= At(y + 1))) continue;
                int lo = y, hi = y;
                while (lo > 0 && At(lo - 1) <= At(lo)) lo--;
                while (hi < size - 1 && At(hi + 1) <= At(hi)) hi++;
                if (c - Mathf.Min(At(lo), At(hi)) >= 60) maxima++;
            }
            return maxima;
        }

        /// <summary>Maxima of a column smoothed over `window` rows (the rings' wander puts shoulders on a ring's flank, which are not rings), above the mean.</summary>
        static int SmoothedPeaks(byte[] relief, int x, int size, int window) => SmoothedPeakRows(relief, x, size, window).Count;

        /// <summary>The rows of those maxima, from the south pole up.</summary>
        static System.Collections.Generic.List<int> SmoothedPeakRows(byte[] relief, int x, int size, int window)
        {
            var sm = new float[size];
            for (int y = 0; y < size; y++)
            {
                float sum = 0;
                for (int k = -window / 2; k <= window / 2; k++) sum += relief[Mathf.Clamp(y + k, 0, size - 1) * size + x];
                sm[y] = sum / (window + 1);
            }
            float mean = 0;
            foreach (var v in sm) mean += v;
            mean /= size;
            var rows = new System.Collections.Generic.List<int>();
            for (int y = 1; y < size - 1; y++)
                if (sm[y] > mean && sm[y] > sm[y - 1] && sm[y] >= sm[y + 1]) rows.Add(y);
            return rows;
        }

        [Test]
        public void Pod_HasNoInsideAndReadsPoleToPole()
        {
            var palette = Edited(PodPalette(), c => { c.Rings = 22; c.RingStrength = 1f; c.RingRelief = 0.5f; c.RibStrength = 0f; });
            const int big = 256;   // 22 rings are under 3 texels a period at 64 px
            var d = ShellTextures.Bake(Look(palette), 7, big);
            Assert.That(ColumnMaxima(d.Relief, TexelX(0f, big), big), Is.GreaterThanOrEqualTo(15), "22 rings between the poles");
            int topMax = 0, bottomMax = 0;
            for (int y = 0; y < big; y++)
                for (int x = 0; x < big; x++)
                {
                    if (y < big / 2) bottomMax = Mathf.Max(bottomMax, d.Relief[y * big + x]);
                    else topMax = Mathf.Max(topMax, d.Relief[y * big + x]);
                }
            Assert.That(bottomMax, Is.GreaterThan(150), "the southern half is not the inside's flat relief");
            Assert.That(topMax, Is.GreaterThan(150));
        }

        [Test]
        public void Pod_RingsRunPoleToPole_FourRingsGiveFourMaxima()
        {
            const int big = 256;
            var palette = Edited(PodPalette(), c => { c.Rings = 4; c.RingStrength = 1f; c.RingRelief = 0.5f; c.RibStrength = 0f; });
            var d = ShellTextures.Bake(Look(palette), 7, big);
            // Read as a coil the same palette would run its rings over -80..80 degrees only and give the top 10 degrees the inside's flat relief:
            // the rings would be squeezed and the northern pole flat. Pole to pole, every latitude carries rings: exactly 4 maxima.
            // Where they lie: the ring term is sin(2 pi * 4 * along) with along = lat / pi + 1/2, so its maxima sit at along = 1/16 + k/4,
            // latitudes -78.75, -33.75, 11.25 and 56.25 degrees. A coil read (along = (lat + 80) / 160) would put the first at -70 and the
            // last at +50 degrees: 9 and 6 degrees off. The rings' wander and the smoothing move a maximum by about 2 degrees, so 4 tells them apart.
            float firstWanted = -78.75f * Mathf.Deg2Rad, lastWanted = 56.25f * Mathf.Deg2Rad;
            foreach (float around in new[] { 0f, 2f, -2f })
            {
                var rows = SmoothedPeakRows(d.Relief, TexelX(around, big), big, 24);
                Assert.That(rows.Count, Is.EqualTo(4), "meridian " + around);
                Assert.That(Lat(rows[0], big), Is.EqualTo(firstWanted).Within(4f * Mathf.Deg2Rad), "first maximum, meridian " + around);
                Assert.That(Lat(rows[3], big), Is.EqualTo(lastWanted).Within(4f * Mathf.Deg2Rad), "last maximum, meridian " + around);
            }
        }

        [Test]
        public void Holes_ReachAcrossTheSeam()
        {
            const int big = 256;
            var limpet = ShellPalettes.Get(ShellSpecies.Limpet);
            var d = ShellTextures.Bake(Look(Edited(limpet, c => { c.Holes = 6; c.HoleAngle = Mathf.PI - 0.01f; })), 5, big);
            int y = CapY(0.93f, true, big);
            Assert.That(d.Relief[y * big + (big - 1)], Is.EqualTo(0), "u near 1");
            Assert.That(d.Relief[y * big + 0], Is.EqualTo(0), "u near 0");
        }

        [Test]
        public void Spots_AndSlit()
        {
            var palette = Edited(PodPalette(), c => c.Spots = 3);
            var look = Look(palette);
            var d = ShellTextures.Bake(look, 7, Size);
            foreach (float along in new[] { 0.25f, 0.5f, 0.75f })
                Assert.That(Near(d.Albedo[Px(-Mathf.PI / 2f, PodY(along, Size), Size)], look.Band, 30), "spot at " + along);
            Assert.That(Near(d.Albedo[Px(-Mathf.PI / 2f, PodY(0.375f, Size), Size)], look.Band, 30), Is.False, "between two spots");

            // 128 px: at 64 the texel centres straddle around = PI / 2 by half a texel (0.049 rad), the core's whole radius.
            const int big = 128;
            var slitPalette = Edited(PodPalette(), c => c.Slit = true);
            var slitLook = Look(slitPalette);
            var withSlit = ShellTextures.Bake(slitLook, 7, big);
            var noSlit = ShellTextures.Bake(Look(PodPalette()), 7, big);
            int mid = Px(Mathf.PI / 2f, PodY(0.5f, big), big);
            Assert.That(Near(withSlit.Albedo[mid], slitLook.Band, 30), "the slit's core is dark");
            Assert.That(withSlit.Relief[mid], Is.LessThan(0.3f * noSlit.Relief[mid]), "and low");
            int lip = Px(Mathf.PI / 2f + 0.15f, PodY(0.5f, big), big);
            Assert.That(Dist(withSlit.Albedo[lip], slitLook.Inner2), Is.LessThan(Dist(withSlit.Albedo[lip], slitLook.Outer)), "the lips are the mouth's colour");
            // With no growth lines the band weight is high everywhere, so the line above passes on a no-op: compare with the same bake without the slit.
            Assert.That(Dist(noSlit.Albedo[lip], slitLook.Inner2) - Dist(withSlit.Albedo[lip], slitLook.Inner2), Is.GreaterThanOrEqualTo(15f), "the slit pulls the lips towards the mouth's colour");
        }

        [Test]
        public void BandStrength_Zero_PaintsNoBand()
        {
            var limpet = Edited(ShellPalettes.Get(ShellSpecies.Limpet), c => c.BandStrength = 0f);
            var a = Look(limpet);
            var b = Look(limpet);
            b.Band = Color.red;
            var x = ShellTextures.Bake(a, 5, Size);
            var y = ShellTextures.Bake(b, 5, Size);
            CollectionAssert.AreEqual(x.Albedo, y.Albedo);
            CollectionAssert.AreEqual(x.WetAlbedo, y.WetAlbedo);
        }
    }
}
