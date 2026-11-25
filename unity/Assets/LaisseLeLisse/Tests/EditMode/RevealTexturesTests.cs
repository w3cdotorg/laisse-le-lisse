using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class RevealTexturesTests
    {
        const int Size = 64;

        static RevealLook DoleriteRing(int seed = 11)
        {
            var model = new PebbleGeneratorV4(PebbleShapeLibrary.Load()).BuildWithReveal(new FoundKey(seed, 4, Beach.CriqueAuMole), PebbleReveal.QuartzRing, PebbleFamily.Dolerite);
            return (RevealLook)model.Look;
        }

        static float Distance(Color32 c, int r, int g, int b) => Mathf.Sqrt((c.r - r) * (c.r - r) + (c.g - g) * (c.g - g) + (c.b - b) * (c.b - b));

        static float Luminance(Color32 c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        [Test]
        public void TheStoneAsFound_IsUntouched()
        {
            var look = DoleriteRing();
            var d = look.Bake(11, Size);
            var stone = PebbleTextures.Bake(look.Stone, 11, Size);
            Assert.That(d.Size, Is.EqualTo(Size));
            Assert.That(d.Albedo, Is.EqualTo(stone.Albedo));
            Assert.That(d.Normal, Is.EqualTo(stone.Normal));
            Assert.That(d.Mask, Is.EqualTo(stone.Mask));
        }

        [Test]
        public void Inner_AndRelief_AreFilled()
        {
            var d = DoleriteRing().Bake(11, Size);
            Assert.That(d.Inner, Is.Not.Null); Assert.That(d.Inner.Length, Is.EqualTo(Size * Size));
            Assert.That(d.Relief, Is.Not.Null); Assert.That(d.Relief.Length, Is.EqualTo(Size * Size));
            int hidden = 0;
            foreach (var r in d.Relief) if (r > 0) hidden++;
            Assert.That(hidden, Is.GreaterThan(0), "the ring is somewhere");
            Assert.That(hidden, Is.LessThan(Size * Size / 3), "and only a ring");
            for (int i = 0; i < d.Inner.Length; i++)
                if (d.Relief[i] == 0) Assert.That(d.Inner[i], Is.EqualTo(d.Albedo[i]), "nothing hidden: the inner layer is the stone, texel " + i);
        }

        static (int x, int y) TexelOf(Vector3 dir, int size = Size)
        {
            var uv = PebbleKernel.UvOf(dir);
            return (Mathf.Clamp((int)(uv.x * size), 0, size - 1), Mathf.Clamp((int)(uv.y * size), 0, size - 1));
        }

        [Test]
        public void TheTexelDirection_IsTheInverseOfUvOf()
        {
            for (int y = 0; y < Size; y += 7)
                for (int x = 0; x < Size; x += 5)
                {
                    var dir = RevealTextures.DirectionOfTexel(x, y, Size);
                    Assert.That(dir.magnitude, Is.EqualTo(1f).Within(1e-4f));
                    var uv = PebbleKernel.UvOf(dir);
                    Assert.That(uv.y, Is.EqualTo((y + 0.5f) / Size).Within(1e-4f), x + "," + y);
                    float du = Mathf.Abs(uv.x - (x + 0.5f) / Size); du = Mathf.Min(du, 1f - du);
                    Assert.That(du, Is.LessThan(1e-4f), x + "," + y);
                }
        }

        [Test]
        public void ARing_GoesAllTheWayRound()
        {
            // The ring's middle wanders a little (Wobble), so the test does not follow the circle dot == Offset: it walks from
            // one end of the axis to the other along 360 half great circles, and every one must cross the ring.
            // At 256 px, the size of a tide's bake: at 64 px a ring of 1.6 mm on a small stone is narrower than a texel.
            const int size = 256, steps = 1500;
            foreach (int seed in new[] { 11, 12, 13, 14 })
            {
                var look = DoleriteRing(seed);
                var d = look.Bake(seed, size);
                Vector3 e1 = Vector3.Cross(look.Axis, Mathf.Abs(look.Axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 e2 = Vector3.Cross(look.Axis, e1);
                int crossed = 0;
                for (int k = 0; k < 360; k++)
                {
                    float t = k * Mathf.Deg2Rad;
                    Vector3 away = Mathf.Cos(t) * e1 + Mathf.Sin(t) * e2;
                    bool hit = false;
                    for (int j = 0; j <= steps && !hit; j++)
                    {
                        float polar = Mathf.PI * j / steps;
                        var (x, y) = TexelOf((Mathf.Cos(polar) * look.Axis + Mathf.Sin(polar) * away).normalized, size);
                        hit = d.Relief[y * size + x] > 0;
                    }
                    if (hit) crossed++;
                }
                Assert.That(crossed, Is.GreaterThanOrEqualTo(342), "seed " + seed + ": " + crossed + " of 360 half great circles cross the ring");
                foreach (var pole in new[] { look.Axis, -look.Axis })
                {
                    var (x, y) = TexelOf(pole, size);
                    Assert.That(d.Relief[y * size + x], Is.EqualTo(0), "seed " + seed + ": nothing along the axis");
                }
            }
        }

        [Test]
        public void ARing_IsPalerThanADarkStone()
        {
            var look = DoleriteRing();
            var d = look.Bake(11, Size);
            double inner = 0, stone = 0; int n = 0;
            for (int i = 0; i < d.Relief.Length; i++)
                if (d.Relief[i] > 0) { inner += Luminance(d.Inner[i]); stone += Luminance(d.Albedo[i]); n++; }
            Assert.That(n, Is.GreaterThan(0));
            Assert.That(inner / n, Is.GreaterThan(stone / n + 20), "quartz white in dolerite");
        }

        [Test]
        public void ALick_HintsAtIt()
        {
            var look = DoleriteRing();
            var d = look.Bake(11, Size);
            var stone = PebbleTextures.Bake(look.Stone, 11, Size);
            int best = 0;
            for (int i = 1; i < d.Relief.Length; i++) if (d.Relief[i] > d.Relief[best]) best = i;
            Assert.That(d.Relief[best], Is.GreaterThan(200), "the middle of the ring");
            Assert.That(d.WetAlbedo[best], Is.Not.EqualTo(stone.WetAlbedo[best]), "the lick hints at the ring");
            Assert.That(Luminance(d.WetAlbedo[best]), Is.GreaterThan(Luminance(stone.WetAlbedo[best])), "toward the pale quartz");
            for (int i = 0; i < d.Relief.Length; i++)
                if (d.Relief[i] == 0) Assert.That(d.WetAlbedo[i], Is.EqualTo(stone.WetAlbedo[i]), "texel " + i);
        }

        [Test]
        public void EveryAlpha_Is255()
        {
            var d = DoleriteRing().Bake(11, Size);
            foreach (var arr in new[] { d.Albedo, d.WetAlbedo, d.Inner })
                foreach (var c in arr) Assert.That(c.a, Is.EqualTo(255));
        }

        // ---- plan 21, task 3: a hole worn right through ----

        static (FoundShape shape, RevealLook look) Holed(int seed)
        {
            var model = new PebbleGeneratorV4(PebbleShapeLibrary.Load()).BuildWithReveal(new FoundKey(seed, 4, Beach.CriqueAuMole), PebbleReveal.Hole, PebbleFamily.Silex);
            return (model.Shape, (RevealLook)model.Look);
        }

        /// <summary>The mouth's edge, degrees from the pole of that side, at an azimuth (degrees, atan2(z, x)): the side's profile there.</summary>
        static float Edge(RevealLook look, bool top, float azimuthDeg) => PebblePierce.MouthAt(top ? look.TopMouth : look.BottomMouth, azimuthDeg * Mathf.Deg2Rad);

        static Vector3 FromPole(float polarDeg, float azimuthDeg, bool top)
        {
            float t = polarDeg * Mathf.Deg2Rad, a = azimuthDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(t) * Mathf.Cos(a), (top ? 1f : -1f) * Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(a));
        }

        [Test]
        public void AHole_IsCutAtBothPoles()
        {
            const int size = 256;
            foreach (int seed in new[] { 5, 6, 7 })
            {
                var d = Holed(seed).look.Bake(seed, size);
                // The first and last rows are half a texel (0.35 degrees) from the poles: alpha is a few units there (255 * 0.35 / the mouth's angle, a
                // thick stone has a narrow mouth), nowhere near the 255 of the stone's skin.
                foreach (int row in new[] { 0, size - 1 })
                    foreach (var layer in new[] { d.Albedo, d.Inner, d.WetAlbedo })
                        Assert.That(layer[row * size + size / 2].a, Is.LessThanOrEqualTo(24), "seed " + seed + " row " + row);
                foreach (int row in new[] { size / 2 - 1, size / 2 })
                    foreach (var layer in new[] { d.Albedo, d.Inner, d.WetAlbedo })
                        for (int x = 0; x < size; x += 9) Assert.That(layer[row * size + x].a, Is.EqualTo((byte)255), "seed " + seed + " equator row " + row + " x " + x);
            }
        }

        [Test]
        public void TheCut_FollowsTheMouthsEdge()
        {
            const int size = 256;
            foreach (int seed in new[] { 5, 6, 7 })
            {
                var (shape, look) = Holed(seed);
                var d = look.Bake(seed, size);
                foreach (bool top in new[] { true, false })
                {
                    float edge = Edge(look, top, 40f);
                    var (xh, yh) = TexelOf(FromPole(edge * 0.5f, 40f, top), size);
                    Assert.That(d.Albedo[yh * size + xh].a, Is.InRange(85, 175), "halfway to the edge, seed " + seed + " top " + top);
                    var (xo, yo) = TexelOf(FromPole(edge * 1.3f, 40f, top), size);
                    Assert.That(d.Albedo[yo * size + xo].a, Is.EqualTo((byte)255), "beyond the edge, seed " + seed + " top " + top);
                    Assert.That(d.Inner[yo * size + xo].a, Is.EqualTo((byte)255));
                    Assert.That(d.WetAlbedo[yo * size + xo].a, Is.EqualTo((byte)255));
                }
            }
        }

        [Test]
        public void TheTubesTexels_AreOpaque()
        {
            const int size = 256;
            foreach (int seed in new[] { 5, 6, 7, 8 })
            {
                var (shape, look) = Holed(seed);
                var d = look.Bake(seed, size);
                int n = PebbleGeneratorV3Vertices(seed);
                Assert.That(shape.Vertices.Length, Is.GreaterThan(n));
                for (int i = n; i < shape.Vertices.Length; i++)
                {
                    var uv = shape.Uv[i];
                    int x = Mathf.Clamp((int)((uv.x - Mathf.Floor(uv.x)) * size), 0, size - 1), y = Mathf.Clamp((int)(uv.y * size), 0, size - 1);
                    string why = "seed " + seed + " tube vertex " + (i - n);
                    Assert.That(d.Albedo[y * size + x].a, Is.EqualTo((byte)255), why);
                    Assert.That(d.Inner[y * size + x].a, Is.EqualTo((byte)255), why);
                    Assert.That(d.WetAlbedo[y * size + x].a, Is.EqualTo((byte)255), why);
                }
            }
        }

        static int PebbleGeneratorV3Vertices(int seed) =>
            new PebbleGeneratorV3(PebbleShapeLibrary.Load()).BuildForFamily(new FoundKey(seed, 3, Beach.CriqueAuMole), PebbleFamily.Silex).Shape.Vertices.Length;

        [Test]
        public void AHole_ShowsAPlugAtRest()
        {
            const int size = 256;
            foreach (int seed in new[] { 5, 6, 7 })
            {
                var look = Holed(seed).look;
                var d = look.Bake(seed, size);
                var stone = PebbleTextures.Bake(look.Stone, seed, size);
                foreach (bool top in new[] { true, false })
                {
                    var (x, y) = TexelOf(FromPole(Edge(look, top, 10f) * 0.3f, 10f, top), size);
                    int i = y * size + x;
                    // "Darkened toward packed wet sand": it moves toward 6E6253, so it is darker on a lighter stone and lighter on a darker one.
                    float before = Distance(stone.Albedo[i], 0x6E, 0x62, 0x53), after = Distance(d.Albedo[i], 0x6E, 0x62, 0x53);
                    Assert.That(after, Is.LessThan(before - 4f), "the plug is nearer the sand than the stone, seed " + seed + " top " + top);
                }
                // On the equator the stone is the stone's.
                for (int x = 0; x < size; x += 7)
                {
                    int i = (size / 2) * size + x;
                    Assert.That(d.Albedo[i].r, Is.EqualTo(stone.Albedo[i].r)); Assert.That(d.Albedo[i].g, Is.EqualTo(stone.Albedo[i].g)); Assert.That(d.Albedo[i].b, Is.EqualTo(stone.Albedo[i].b));
                }
                Assert.That(d.Normal, Is.EqualTo(stone.Normal)); Assert.That(d.Mask, Is.EqualTo(stone.Mask));
            }
        }

        [Test]
        public void TheLip_IsWornAndShowsEarly()
        {
            const int size = 256;
            var look = Holed(5).look;
            var d = look.Bake(5, size);
            var stone = PebbleTextures.Bake(look.Stone, 5, size);
            var (xl, yl) = TexelOf(FromPole(Edge(look, true, 70f) * 1.25f, 70f, true), size);   // past the edge, within 1.5 times it
            int lip = yl * size + xl;
            Assert.That(d.Relief[lip], Is.GreaterThan(0), "the lip has a relief");
            Assert.That(Luminance(d.Inner[lip]), Is.LessThan(Luminance(stone.Albedo[lip]) * 0.7f), "the lip is darker");
            var (xe, ye) = TexelOf(FromPole(Edge(look, true, 70f) * 1.02f, 70f, true), size);
            Assert.That(d.Relief[ye * size + xe], Is.GreaterThan(d.Relief[lip]), "strongest at the edge");
            var (xf, yf) = TexelOf(FromPole(Edge(look, true, 70f) * 1.8f, 70f, true), size);
            Assert.That(d.Relief[yf * size + xf], Is.EqualTo((byte)0), "nothing out there");
            Assert.That(d.Inner[yf * size + xf], Is.EqualTo(stone.Albedo[yf * size + xf]), "out there the inner layer is the stone");
        }

        static RevealLook Forced(PebbleReveal kind, PebbleFamily family, int seed)
        {
            var model = new PebbleGeneratorV4(PebbleShapeLibrary.Load()).BuildWithReveal(new FoundKey(seed, 4, Beach.CriqueAuMole), kind, family);
            return (RevealLook)model.Look;
        }

        [Test]
        public void Garnets_AreSmallAndRed()
        {
            const int size = 256;
            foreach (int seed in new[] { 21, 22, 23 })
            {
                var look = Forced(PebbleReveal.Garnets, PebbleFamily.Schiste, seed);
                var d = look.Bake(seed, size);
                int hidden = 0; double r = 0, g = 0, b = 0; int core = 0;
                for (int i = 0; i < d.Relief.Length; i++)
                {
                    if (d.Relief[i] > 0) hidden++;
                    if (d.Relief[i] > 200) { r += d.Inner[i].r; g += d.Inner[i].g; b += d.Inner[i].b; core++; }
                }
                float share = hidden / (float)(size * size);
                Assert.That(share, Is.InRange(0.005f, 0.25f), "seed " + seed + ": share of texels with a garnet (the brief's own values give 0.6 to 8 percent, not 3)");
                Assert.That(core, Is.GreaterThan(0), "seed " + seed);
                Assert.That(r / core, Is.GreaterThan(2 * g / core), "seed " + seed + ": red over green");
                Assert.That(r / core, Is.GreaterThan(2 * b / core), "seed " + seed + ": red over blue");
            }
        }

        [Test]
        public void Garnets_AreSeparateGrains()
        {
            const int size = 256;
            foreach (int seed in new[] { 21, 22, 23 })
            {
                var look = Forced(PebbleReveal.Garnets, PebbleFamily.Schiste, seed);
                var d = look.Bake(seed, size);
                int parts = Components(d.Relief, size);
                Assert.That(parts, Is.InRange(look.Count / 2, look.Count), "seed " + seed + ": " + parts + " grains of " + look.Count);
            }
        }

        /// <summary>Connected components (four neighbours, wrapping across the seam) of the texels with Relief above zero.</summary>
        static int Components(byte[] relief, int size)
        {
            var seen = new bool[relief.Length];
            var stack = new System.Collections.Generic.Stack<int>();
            int parts = 0;
            for (int start = 0; start < relief.Length; start++)
            {
                if (relief[start] == 0 || seen[start]) continue;
                parts++;
                seen[start] = true; stack.Push(start);
                while (stack.Count > 0)
                {
                    int i = stack.Pop(); int x = i % size, y = i / size;
                    void Visit(int nx, int ny)
                    {
                        if (ny < 0 || ny >= size) return;
                        nx = (nx + size) % size;
                        int j = ny * size + nx;
                        if (relief[j] == 0 || seen[j]) return;
                        seen[j] = true; stack.Push(j);
                    }
                    Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
                }
            }
            return parts;
        }

        [Test]
        public void AFossil_LiesWithinItsRadius()
        {
            const int size = 256;
            foreach (int seed in new[] { 31, 32, 33 })
            {
                var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, seed);
                var d = look.Bake(seed, size);
                int hidden = 0;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        if (d.Relief[y * size + x] == 0) continue;
                        hidden++;
                        float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(RevealTextures.DirectionOfTexel(x, y, size), look.Centre), -1f, 1f));
                        Assert.That(angle, Is.LessThanOrEqualTo(look.Radius * 1.05f), "seed " + seed + " texel " + x + "," + y);
                    }
                Assert.That(hidden, Is.GreaterThan(0), "seed " + seed + ": the fossil is somewhere");
                Assert.That(Mathf.Abs(look.Centre.y), Is.InRange(Mathf.Cos(40f * Mathf.Deg2Rad) - 1e-3f, Mathf.Cos(10f * Mathf.Deg2Rad) + 1e-3f), "on a flat face");
                Assert.That(look.Radius, Is.LessThanOrEqualTo(0.60f + 1e-6f));
            }
        }

        [Test]
        public void AFossil_CoilsThreeTimes()
        {
            // A ray from the centre outward crosses the coil's line once per whorl. At 256 px the inner whorls of a fossil of
            // 5 mm are narrower than a texel, so the test grows the fossil to its cap (0.45 rad) before it counts.
            const int size = 256, steps = 4000;
            foreach (int seed in new[] { 31, 32, 33 })
            {
                var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, seed);
                look.Radius = 0.45f;
                var d = look.Bake(seed, size);
                Vector3 e1 = Vector3.Cross(look.Centre, Vector3.right).normalized;
                Vector3 e2 = Vector3.Cross(look.Centre, e1);
                int best = 0, worst = 99;
                for (int k = 0; k < 8; k++)
                {
                    float t = k * Mathf.PI / 4f;
                    Vector3 away = Mathf.Cos(t) * e1 + Mathf.Sin(t) * e2;
                    int crossings = 0; bool on = false;
                    for (int j = 0; j <= steps; j++)
                    {
                        float a = look.Radius * 1.02f * j / steps;
                        var (x, y) = TexelOf((Mathf.Cos(a) * look.Centre + Mathf.Sin(a) * away).normalized, size);
                        bool line = d.Relief[y * size + x] >= 250;
                        if (line && !on) crossings++;
                        on = line;
                    }
                    best = Mathf.Max(best, crossings); worst = Mathf.Min(worst, crossings);
                }
                Assert.That(best, Is.InRange(2, 4), "seed " + seed + ": most crossings");
                Assert.That(worst, Is.InRange(2, 4), "seed " + seed + ": fewest crossings");
            }
        }

        [Test]
        public void AFossil_SeptaRunOnAcrossTheSeam()
        {
            // atan2 cuts the tangent plane along one ray. Turning the tangent basis by alpha (and the fossil's Turn with it, the other
            // way when mirrored) moves that cut to another ray and leaves the drawing as it was: a fault along the old cut shows as
            // points whose septa, or their strength, change with where the cut lies.
            const float alpha = 1.0f;
            foreach (int seed in new[] { 31, 32, 33 })
                foreach (bool mirror in new[] { false, true })
                {
                    var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, seed);
                    look.Mirror = mirror;
                    var t0 = RevealTextures.Tangent.At(look.Centre);
                    var t1 = new RevealTextures.Tangent
                    {
                        E1 = Mathf.Cos(alpha) * t0.E1 + Mathf.Sin(alpha) * t0.E2,
                        E2 = -Mathf.Sin(alpha) * t0.E1 + Mathf.Cos(alpha) * t0.E2,
                    };
                    float turn0 = look.Turn;
                    int compared = 0, septa = 0, differ = 0;
                    string first = null;
                    for (int i = 1; i < 200; i++)
                    {
                        float r = look.Radius * (0.12f + 0.86f * i / 200f);
                        for (int k = 0; k < 360; k++)
                        {
                            float phi = (k + 0.5f) * Mathf.PI / 180f;
                            var dir = (Mathf.Cos(r) * look.Centre + Mathf.Sin(r) * (Mathf.Cos(phi) * t0.E1 + Mathf.Sin(phi) * t0.E2)).normalized;
                            look.Turn = turn0;
                            bool a = RevealTextures.PaintFossil(look, dir, t0, out float amountA, out float strengthA, out _);
                            look.Turn = turn0 + (mirror ? -alpha : alpha);
                            bool b = RevealTextures.PaintFossil(look, dir, t1, out float amountB, out float strengthB, out _);
                            if (!a || !b) continue;
                            compared++;
                            if (strengthA > 0.5f && strengthA < 1f) septa++;
                            if (strengthA != strengthB || amountA != amountB) { differ++; first = first ?? "radius step " + i + " angle " + k; }
                        }
                    }
                    Assert.That(compared, Is.GreaterThan(20000), "points compared");
                    Assert.That(septa, Is.GreaterThan(500), "septa among them");
                    // Float rounding may flip a point sitting on a band's edge; a fault along a ray flips a wedge of them.
                    Assert.That(differ, Is.LessThan(compared / 1000), "seed " + seed + " mirror " + mirror + ": " + differ + " points change with the cut's place, the first at " + first);
                }
        }

        [Test]
        public void AFossil_PaintsNothingBeyondItsLastWhorl()
        {
            // A shell ends at its last whorl: along a ray from the centre, nothing hidden past the last texel of a full-strength line.
            const int size = 256, steps = 4000;
            foreach (int seed in new[] { 31, 32, 33 })
            {
                var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, seed);
                look.Radius = 0.45f;
                var d = look.Bake(seed, size);
                var tangent = RevealTextures.Tangent.At(look.Centre);
                Vector3 e1 = tangent.E1, e2 = tangent.E2;
                float mouth = look.Mirror ? look.Turn : -look.Turn;   // the ray where the turn wraps: the lip of the mouth runs out along it, past the line on its far side
                int raysWithALine = 0, beyond = 0; string first = null;
                for (int k = 0; k < 64; k++)
                {
                    float t = k * 2f * Mathf.PI / 64f;
                    if (Mathf.Abs(Mathf.DeltaAngle(t * Mathf.Rad2Deg, mouth * Mathf.Rad2Deg)) < 9f) continue;   // within the lip's width and a texel or two (0.09 rad = 5 degrees)
                    Vector3 away = Mathf.Cos(t) * e1 + Mathf.Sin(t) * e2;
                    var reliefs = new byte[steps + 1];
                    int last = -1;
                    for (int j = 0; j <= steps; j++)
                    {
                        float a = look.Radius * 1.02f * j / steps;
                        var (x, y) = TexelOf((Mathf.Cos(a) * look.Centre + Mathf.Sin(a) * away).normalized, size);
                        reliefs[j] = d.Relief[y * size + x];
                        if (reliefs[j] >= 250) last = j;
                    }
                    if (last < 0) continue;
                    raysWithALine++;
                    for (int j = last + 1; j <= steps; j++)
                        if (reliefs[j] > 0) { beyond++; first = first ?? "ray " + k + " step " + j + " relief " + reliefs[j]; break; }
                }
                Assert.That(raysWithALine, Is.GreaterThan(55), "seed " + seed + ": rays that cross a line");
                Assert.That(beyond, Is.EqualTo(0), "seed " + seed + ": rays with something painted past the last line, the first at " + first);
            }
        }

        [Test]
        public void AFossil_IsClosedAtItsMouth()
        {
            // The last whorl ends at the ray where the turn wraps. On a small circle round the centre, at a radius inside that whorl's band (2.5 whorls out),
            // just before the ray the coil is painted, with a line as wide as a septum against the ray, and just after it there is nothing.
            foreach (int seed in new[] { 31, 32, 33 })
                foreach (bool mirror in new[] { false, true })
                {
                    var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, seed);
                    look.Mirror = mirror;
                    var tangent = RevealTextures.Tangent.At(look.Centre);
                    float r = look.Radius * Mathf.Pow(9f, -1f / 6f);   // r0 * growth^2.5, r0 = Radius / 9, growth = 9^(1/3)
                    // The point where the angle phi (after the mirror and Turn) is this far from a whole turn.
                    Vector3 At(float phi)
                    {
                        float a = mirror ? look.Turn - phi : phi - look.Turn;
                        return (Mathf.Cos(r) * look.Centre + Mathf.Sin(r) * (Mathf.Cos(a) * tangent.E1 + Mathf.Sin(a) * tangent.E2)).normalized;
                    }
                    bool before = RevealTextures.PaintFossil(look, At(-0.04f), tangent, out _, out float lip, out _);
                    Assert.That(before, Is.True, $"seed {seed} mirror {mirror}: the lip is painted");
                    Assert.That(lip, Is.GreaterThanOrEqualTo(0.6f - 1e-6f), $"seed {seed} mirror {mirror}: with a septum's strength");
                    Assert.That(RevealTextures.PaintFossil(look, At(-0.5f), tangent, out _, out _, out _), Is.True, $"seed {seed} mirror {mirror}: the whorl is painted further back");
                    Assert.That(RevealTextures.PaintFossil(look, At(0.04f), tangent, out _, out _, out _), Is.False, $"seed {seed} mirror {mirror}: nothing just after the mouth's ray");
                    Assert.That(RevealTextures.PaintFossil(look, At(0.5f), tangent, out _, out _, out _), Is.False, $"seed {seed} mirror {mirror}: nor further on");
                }
        }

        [Test]
        public void AFossil_IsMirroredByItsFlag()
        {
            const int size = 256;
            var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, 31);
            look.Mirror = false;
            var plain = look.Bake(31, size);
            look.Mirror = true;
            var mirrored = look.Bake(31, size);
            Assert.That(mirrored.Relief, Is.Not.EqualTo(plain.Relief));
        }

        [Test]
        public void AFossil_IsPaleCalcite()
        {
            var look = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, 31);
            var d = look.Bake(31, 256);
            double inner = 0, stone = 0; int n = 0;
            for (int i = 0; i < d.Relief.Length; i++)
                if (d.Relief[i] >= 250) { inner += Luminance(d.Inner[i]); stone += Luminance(d.Albedo[i]); n++; }
            Assert.That(n, Is.GreaterThan(0), "the coil's line is there");
            Assert.That(inner / n, Is.GreaterThan(stone / n), "calcite is paler than the sandstone");
        }

        [Test]
        public void GarnetsAndFossil_LeaveTheStoneAsFound()
        {
            foreach (var (kind, family) in new[] { (PebbleReveal.Garnets, PebbleFamily.Schiste), (PebbleReveal.Fossil, PebbleFamily.Gres) })
            {
                var look = Forced(kind, family, 41);
                var d = look.Bake(41, Size);
                var stone = PebbleTextures.Bake(look.Stone, 41, Size);
                Assert.That(d.Albedo, Is.EqualTo(stone.Albedo), kind.ToString());
                Assert.That(d.Normal, Is.EqualTo(stone.Normal), kind.ToString());
                Assert.That(d.Mask, Is.EqualTo(stone.Mask), kind.ToString());
            }
        }

        [Test]
        public void TheDraws_OfOneKind_LeaveTheOthersAlone()
        {
            var a = Forced(PebbleReveal.QuartzRing, PebbleFamily.Dolerite, 11);
            var ring = (a.Axis, a.Offset, a.HalfWidth, a.Wobble);
            var g = Forced(PebbleReveal.Garnets, PebbleFamily.Schiste, 11);
            var f = Forced(PebbleReveal.Fossil, PebbleFamily.Gres, 11);
            Assert.That(g.Count, Is.InRange(14, 40));
            Assert.That(g.GrainRadius * g.MeanRadius * 1000f, Is.InRange(0.9f - 1e-3f, 1.8f + 1e-3f), "millimetres");
            Assert.That(f.Centre.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Forced(PebbleReveal.QuartzRing, PebbleFamily.Dolerite, 11).Axis, Is.EqualTo(ring.Axis), "the ring's draws do not move");
        }
    }
}
