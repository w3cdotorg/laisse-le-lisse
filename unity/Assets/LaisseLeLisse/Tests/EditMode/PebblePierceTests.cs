using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PebblePierceTests
    {
        static PebbleShapeLibrary Lib => PebbleShapeLibrary.Load();
        static readonly FoundKey Key = new FoundKey(5, 4, Beach.CriqueAuMole);

        static FoundModel Reference(FoundKey key) => new PebbleGeneratorV3(Lib).BuildForFamily(new FoundKey(key.Seed, 3, key.Beach), PebbleFamily.Silex);

        static FoundModel Holed(FoundKey key) => new PebbleGeneratorV4(Lib).BuildWithReveal(key, PebbleReveal.Hole, PebbleFamily.Silex);

        static RevealLook LookOf(FoundModel m) => (RevealLook)m.Look;

        static FoundShape Smoothed(FoundShape s)
        {
            var v = new Vector3[s.Vertices.Length];
            for (int i = 0; i < v.Length; i++) v[i] = s.Vertices[i] + s.SmoothDeltaVertices[i];
            return new FoundShape { Vertices = v, Triangles = s.Triangles };
        }

        static FoundShape Rough(FoundShape s) => new FoundShape { Vertices = s.Vertices, Triangles = s.Triangles };

        [Test]
        public void TheStonesOwnVertices_KeepTheirPlaces()
        {
            var reference = Reference(Key).Shape; var holed = Holed(Key).Shape;
            int n = reference.Vertices.Length;
            Assert.That(holed.Vertices.Length, Is.GreaterThan(n), "a tube was appended");
            for (int i = 0; i < n; i++)
            {
                Assert.That(holed.Vertices[i], Is.EqualTo(reference.Vertices[i]), "vertex " + i);
                Assert.That(holed.Normals[i], Is.EqualTo(reference.Normals[i]), "normal " + i);
                Assert.That(holed.Uv[i], Is.EqualTo(reference.Uv[i]), "uv " + i);
            }
            for (int i = 0; i < reference.Triangles.Length; i++) Assert.That(holed.Triangles[i], Is.EqualTo(reference.Triangles[i]), "triangle index " + i);
            Assert.That(holed.Triangles.Length, Is.GreaterThan(reference.Triangles.Length));
        }

        [Test]
        public void TheTube_StaysUnderTheSkin()
        {
            foreach (int seed in new[] { 5, 6, 7, 8 })
            {
                var key = new FoundKey(seed, 4, Beach.CriqueAuMole);
                var holed = Holed(key).Shape; var reference = Reference(key).Shape;
                int n = reference.Vertices.Length;
                var rough = Rough(reference); var smooth = Smoothed(reference);
                for (int i = n; i < holed.Vertices.Length; i++)
                {
                    var p = holed.Vertices[i];
                    float r = new Vector2(p.x, p.z).magnitude;
                    bool top = p.y > 0f;
                    if (Mathf.Abs(p.y) < 0.002f) continue;   // the middle ring is deep inside
                    Assert.That(Mathf.Abs(p.y), Is.LessThan(PebblePierce.SurfaceHeight(rough, r, top)), "rough, seed " + seed + " vertex " + i);
                    Assert.That(Mathf.Abs(p.y), Is.LessThan(PebblePierce.SurfaceHeight(smooth, r, top)), "smoothed, seed " + seed + " vertex " + i);
                }
            }
        }

        [Test]
        public void TheTube_FacesInward()
        {
            var holed = Holed(Key).Shape; var reference = Reference(Key).Shape;
            int n = reference.Vertices.Length;
            for (int i = n; i < holed.Vertices.Length; i++)
            {
                var p = holed.Vertices[i]; var inward = -new Vector3(p.x, 0f, p.z).normalized;
                Assert.That(Vector3.Dot(holed.Normals[i], inward), Is.GreaterThan(0.99f), "normal " + i);
            }
            int tubeTriangles = 0;
            for (int t = reference.Triangles.Length; t < holed.Triangles.Length; t += 3)
            {
                int a = holed.Triangles[t], b = holed.Triangles[t + 1], c = holed.Triangles[t + 2];
                Assert.That(a, Is.GreaterThanOrEqualTo(n)); Assert.That(b, Is.GreaterThanOrEqualTo(n)); Assert.That(c, Is.GreaterThanOrEqualTo(n));
                var face = Vector3.Cross(holed.Vertices[b] - holed.Vertices[a], holed.Vertices[c] - holed.Vertices[a]).normalized;
                Assert.That(Vector3.Dot(face, holed.Normals[a]), Is.GreaterThan(0.5f), "triangle " + t / 3);
                Assert.That(Vector3.Dot(face, holed.Normals[b]), Is.GreaterThan(0.5f));
                Assert.That(Vector3.Dot(face, holed.Normals[c]), Is.GreaterThan(0.5f));
                tubeTriangles++;
            }
            Assert.That(tubeTriangles, Is.EqualTo(4 * PebblePierce.Segments), "two bands of quads");
        }

        [Test]
        public void TheTube_RunsOnInU()
        {
            var holed = Holed(Key).Shape; var reference = Reference(Key).Shape;
            int n = reference.Vertices.Length, columns = PebblePierce.Segments + 1;
            Assert.That(holed.Vertices.Length - n, Is.EqualTo(3 * columns), "three rings");
            for (int ring = 0; ring < 3; ring++)
            {
                int first = n + ring * columns;
                for (int k = 1; k < columns; k++)
                {
                    float du = holed.Uv[first + k].x - holed.Uv[first + k - 1].x;
                    Assert.That(du, Is.InRange(0f, 0.1f), "ring " + ring + " column " + k);
                }
                Assert.That(holed.Uv[first + columns - 1].x - holed.Uv[first].x, Is.EqualTo(1f).Within(1e-4f), "ring " + ring);
            }
        }

        [Test]
        public void TheBlendShape_CoversEveryVertex()
        {
            var holed = Holed(Key).Shape; var reference = Reference(Key).Shape;
            int n = reference.Vertices.Length;
            Assert.That(holed.SmoothDeltaVertices.Length, Is.EqualTo(holed.Vertices.Length));
            Assert.That(holed.SmoothDeltaNormals.Length, Is.EqualTo(holed.Vertices.Length));
            for (int i = 0; i < n; i++)
            {
                Assert.That(holed.SmoothDeltaVertices[i], Is.EqualTo(reference.SmoothDeltaVertices[i]));
                Assert.That(holed.SmoothDeltaNormals[i], Is.EqualTo(reference.SmoothDeltaNormals[i]));
            }
            for (int i = n; i < holed.Vertices.Length; i++)
            {
                Assert.That(holed.SmoothDeltaVertices[i], Is.EqualTo(Vector3.zero), "tube vertex " + i);
                Assert.That(holed.SmoothDeltaNormals[i], Is.EqualTo(Vector3.zero), "tube vertex " + i);
            }
        }

        [Test]
        public void Size_RestOffset_AndShowsItsTop_AreTheStones()
        {
            var holed = Holed(Key).Shape; var reference = Reference(Key).Shape;
            Assert.That(holed.Size, Is.EqualTo(reference.Size));
            Assert.That(holed.RestOffset, Is.EqualTo(reference.RestOffset));
            Assert.That(holed.ShowsItsTop, Is.EqualTo(reference.ShowsItsTop));
        }

        [Test]
        public void ThePierce_IsPure()
        {
            var reference = Reference(Key).Shape;
            int n = reference.Vertices.Length, t = reference.Triangles.Length;
            PebblePierce.Pierce(reference, 0.0035f);
            Assert.That(reference.Vertices.Length, Is.EqualTo(n));
            Assert.That(reference.Triangles.Length, Is.EqualTo(t));
            Assert.That(reference.SmoothDeltaVertices.Length, Is.EqualTo(n));
        }

        [Test]
        public void TheMouths_AreWiderForAWiderHole()
        {
            var reference = Reference(Key).Shape;
            Assert.That(PebblePierce.MouthDegrees(reference, 0.0042f, true), Is.GreaterThan(PebblePierce.MouthDegrees(reference, 0.0028f, true)));
            Assert.That(PebblePierce.MouthDegrees(reference, 0.0035f, false), Is.InRange(1f, 89f));
            Assert.That(PebblePierce.SurfaceHeight(reference, 0.0035f, true), Is.InRange(0.002f, reference.Size.y));
        }

        /// <summary>Distance along the ray from the origin to the farthest hit with the stone's own triangles (those under index n): the skin. 0 if it misses.</summary>
        static float SkinDistance(Vector3[] v, int[] triangles, int n, Vector3 dir)
        {
            float far = 0f;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int i0 = triangles[t], i1 = triangles[t + 1], i2 = triangles[t + 2];
                if (i0 >= n || i1 >= n || i2 >= n) continue;   // the tube
                Vector3 e1 = v[i1] - v[i0], e2 = v[i2] - v[i0];
                Vector3 p = Vector3.Cross(dir, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-12f) continue;
                Vector3 s = -v[i0];
                float u = Vector3.Dot(s, p) / det;
                if (u < -1e-5f || u > 1f + 1e-5f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float w = Vector3.Dot(dir, q) / det;
                if (w < -1e-5f || u + w > 1f + 1e-5f) continue;
                far = Mathf.Max(far, Vector3.Dot(e2, q) / det);
            }
            return far;
        }

        /// <summary>The pierced stones of seeds 1..7500 (SampleSeeds) on la grande plage and la crique, natural keys (built once, shared by the tests below).</summary>
        static System.Collections.Generic.List<(Beach beach, int seed, FoundModel model, RevealLook look)> pierced;
        const int SampleSeeds = 7500, MinimumPierced = 30;
        static System.Collections.Generic.List<(Beach beach, int seed, FoundModel model, RevealLook look)> PiercedStones()
        {
            if (pierced != null) return pierced;
            var found = new System.Collections.Concurrent.ConcurrentBag<(Beach, int, FoundModel, RevealLook)>();
            var gen = new PebbleGeneratorV4(Lib);
            gen.Prepare();   // the one main-thread step; Build is pure and runs on workers
            foreach (var beach in new[] { Beach.GrandePlage, Beach.CriqueAuMole })
            {
                var b = beach;
                System.Threading.Tasks.Parallel.For(1, SampleSeeds + 1, seed =>
                {
                    var model = gen.Build(new FoundKey(seed, 4, b));
                    if (model.Look is RevealLook look && look.Kind == PebbleReveal.Hole) found.Add((b, seed, model, look));
                });
            }
            var ordered = new System.Collections.Generic.List<(Beach beach, int seed, FoundModel model, RevealLook look)>(found);
            ordered.Sort((x, y) => x.beach != y.beach ? x.beach.CompareTo(y.beach) : x.seed.CompareTo(y.seed));
            return pierced = ordered;
        }

        /// <summary>The skin at smoothness 0, 0.5 and 1: the vertices plus none, half and all of the smoothing delta.</summary>
        static Vector3[][] Skins(FoundShape shape)
        {
            var skins = new[] { shape.Vertices, new Vector3[shape.Vertices.Length], new Vector3[shape.Vertices.Length] };
            for (int i = 0; i < shape.Vertices.Length; i++)
            {
                skins[1][i] = shape.Vertices[i] + 0.5f * shape.SmoothDeltaVertices[i];
                skins[2][i] = shape.Vertices[i] + shape.SmoothDeltaVertices[i];
            }
            return skins;
        }

        static readonly string[] SkinNames = { "rough", "half-smoothed", "smoothed" };

        /// <summary>The stone's own triangles, the tube's left out.</summary>
        static int[] StoneTriangles(FoundShape shape, int n)
        {
            var kept = new System.Collections.Generic.List<int>();
            for (int t = 0; t < shape.Triangles.Length; t += 3)
                if (shape.Triangles[t] < n && shape.Triangles[t + 1] < n && shape.Triangles[t + 2] < n) { kept.Add(shape.Triangles[t]); kept.Add(shape.Triangles[t + 1]); kept.Add(shape.Triangles[t + 2]); }
            return kept.ToArray();
        }

        [Test]
        public void AHoleWhoseCircleLeavesTheStone_IsNotPierced()
        {
            // The natural draw pierces only where MouthsAreSound: a 0 in a profile is an azimuth where the hole's circle is off the stone (no cut there).
            var sound = new float[PebblePierce.MouthAzimuths];
            for (int i = 0; i < sound.Length; i++) sound[i] = 20f;
            Assert.That(PebblePierce.MouthsAreSound(sound, sound, 40f), Is.True);
            var offTop = (float[])sound.Clone(); offTop[7] = 0f;
            var offBottom = (float[])sound.Clone(); offBottom[31] = 0f;
            Assert.That(PebblePierce.MouthsAreSound(offTop, sound, 40f), Is.False, "the top circle leaves the stone");
            Assert.That(PebblePierce.MouthsAreSound(sound, offBottom, 40f), Is.False, "the bottom circle leaves the stone");
            var wide = (float[])sound.Clone(); wide[3] = 40.5f;
            Assert.That(PebblePierce.MouthsAreSound(wide, sound, 40f), Is.False, "a wide mouth, as before");
            Assert.That(PebblePierce.MouthsAreSound(sound, sound, 20f), Is.True, "exactly the limit is allowed");
            Assert.That(PebblePierce.MouthsAreSound(null, sound, 40f), Is.False);
            // And what the sample pierces is sound everywhere.
            foreach (var (beach, seed, model, look) in PiercedStones())
                Assert.That(PebblePierce.MouthsAreSound(look.TopMouth, look.BottomMouth, RevealDraw.HoleMaxMouthDegrees), Is.True, $"{beach} seed {seed}");
        }

        [Test, Timeout(900000)]   // the first of the three builds the shared sample of 15 000 stones: slow under a locked screen
        public void AMouth_IsRoundOnAnUnevenFace()
        {
            // The point of the skin at the cut's edge angle for an azimuth (no wander) is at the hole's radius from the axis, within 8 %: on the smoothed
            // skin the profile is cut from, and on the skin half way (smoothness 0.5) too.
            const int azimuths = 64;
            float worst = 0f; string where = "";
            var stones = PiercedStones();
            foreach (var (beach, seed, model, look) in stones)
            {
                var shape = model.Shape;
                int n = shape.Vertices.Length - 3 * (PebblePierce.Segments + 1);
                var triangles = StoneTriangles(shape, n);
                var skins = Skins(shape);
                foreach (int s in new[] { 1, 2 })
                    foreach (bool top in new[] { true, false })
                        for (int k = 0; k < azimuths; k++)
                        {
                            float az = 2f * Mathf.PI * k / azimuths;
                            float theta = EdgeAt(look, top, az) * Mathf.Deg2Rad;
                            var dir = new Vector3(Mathf.Sin(theta) * Mathf.Cos(az), top ? Mathf.Cos(theta) : -Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(az));
                            float distance = SkinDistance(skins[s], triangles, n, dir);
                            if (distance <= 0f) continue;
                            float deviation = Mathf.Abs(distance * Mathf.Sin(theta) / look.HoleRadius - 1f);
                            if (deviation > worst) { worst = deviation; where = $"{beach} seed {seed} {(top ? "top" : "bottom")} azimuth {k}/{azimuths} {SkinNames[s]}: the edge is {distance * Mathf.Sin(theta) * 1000f:F3} mm from the axis, the hole {look.HoleRadius * 1000f:F3} mm"; }
                        }
            }
            Assert.That(stones.Count, Is.GreaterThanOrEqualTo(MinimumPierced), "pierced stones checked");
            Assert.That(worst, Is.LessThanOrEqualTo(0.08f), $"worst of {stones.Count} holes: {where} (deviation {worst:F4})");
        }

        /// <summary>The cut's edge angle (degrees) on a side at an azimuth (radians, atan2(z, x)).</summary>
        static float EdgeAt(RevealLook look, bool top, float azimuth) =>
            (top ? look.TopMouth : look.BottomMouth) != null ? PebblePierce.MouthAt(top ? look.TopMouth : look.BottomMouth, azimuth) : (top ? look.TopDeg : look.BottomDeg);

        [Test]
        public void TheProfile_IsWhatTheBakeCuts()
        {
            // Seed 660 (la grande plage): the hole whose top mouth was a ragged cog. At 256 px the alpha is 255 * theta / edge, so it crosses 128 at half
            // the edge's angle; the edge wanders by 6 %: the crossing is found within two texels (0.7 degree each) plus that.
            const int size = 256;
            var model = new PebbleGeneratorV4(Lib).Build(new FoundKey(660, 4, Beach.GrandePlage));
            var look = (RevealLook)model.Look;
            Assert.That(look.Kind, Is.EqualTo(PebbleReveal.Hole));
            var d = look.Bake(660, size);
            foreach (bool top in new[] { true, false })
                for (int k = 0; k < 16; k++)
                {
                    float az = 2f * Mathf.PI * (k + 0.5f) / 16f;
                    float edge = EdgeAt(look, top, az);
                    float crossing = -1f;
                    for (float deg = 0.05f; deg < edge * 1.5f; deg += 0.05f)
                    {
                        float t = deg * Mathf.Deg2Rad;
                        var dir = new Vector3(Mathf.Sin(t) * Mathf.Cos(az), top ? Mathf.Cos(t) : -Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(az));
                        var uv = PebbleKernel.UvOf(dir);
                        int x = Mathf.Clamp((int)(uv.x * size), 0, size - 1), y = Mathf.Clamp((int)(uv.y * size), 0, size - 1);
                        if (d.Albedo[y * size + x].a >= 128) { crossing = deg; break; }
                    }
                    Assert.That(crossing, Is.GreaterThan(0f), $"top {top} azimuth {k}: alpha never reaches 128");
                    Assert.That(crossing, Is.EqualTo(edge * 0.5f).Within(1.4f + 0.06f * edge * 0.5f), $"top {top} azimuth {k}/16: the profile's edge is {edge:F2} degrees");
                }
        }

        [Test, Timeout(900000)]   // the first of the three builds the shared sample of 15 000 stones: slow under a locked screen
        public void TheCut_NeverPassesTheTube()
        {
            // The bake cuts the hole at the profile's angle for the azimuth, the edge wandering by up to 6 % (RevealTextures); on every skin from rough to
            // smoothed, the cut's widest reach must stay inside the tube (HoleRadius * TubeScale), or a sliver of the skin's back face shows beside it.
            const int azimuths = 64;
            const float reach = 1.06f;
            float worst = 0f; string where = "";
            var stones = PiercedStones();
            foreach (var (beach, seed, model, look) in stones)
            {
                var shape = model.Shape;
                int n = shape.Vertices.Length - 3 * (PebblePierce.Segments + 1);
                var triangles = StoneTriangles(shape, n);
                float tube = look.HoleRadius * PebblePierce.TubeScale;
                var skins = Skins(shape);
                foreach (bool top in new[] { true, false })
                    for (int s = 0; s < skins.Length; s++)
                        for (int k = 0; k < azimuths; k++)
                        {
                            float az = 2f * Mathf.PI * k / azimuths;
                            float theta = EdgeAt(look, top, az) * reach * Mathf.Deg2Rad;
                            var dir = new Vector3(Mathf.Sin(theta) * Mathf.Cos(az), top ? Mathf.Cos(theta) : -Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(az));
                            float distance = SkinDistance(skins[s], triangles, n, dir);
                            if (distance <= 0f) continue;
                            float cut = distance * Mathf.Sin(theta);   // horizontal distance of the cut circle from the axis
                            float ratio = cut / tube;
                            if (ratio > worst) { worst = ratio; where = $"{beach} seed {seed} {(top ? "top" : "bottom")} azimuth {k}/{azimuths} {SkinNames[s]}: cut radius {cut * 1000f:F3} mm, hole {look.HoleRadius * 1000f:F3} mm, tube {tube * 1000f:F3} mm"; }
                        }
            }
            Assert.That(stones.Count, Is.GreaterThanOrEqualTo(MinimumPierced), "pierced stones checked");
            Assert.That(worst, Is.LessThanOrEqualTo(1f), $"worst of {stones.Count} holes: {where} (cut/tube {worst:F4})");
            TestContext.WriteLine($"worst cut/tube {worst:F4} over {stones.Count} holes: {where}");
        }

        [Test, Timeout(900000)]   // the first of the three builds the shared sample of 15 000 stones: slow under a locked screen
        public void TheTube_LiesInsideTheStone()
        {
            // Every azimuth of the tube's circle, top and bottom, hits the stone on every skin: the wall never leaves the silhouette, and its ends sit on either side of the origin.
            const int azimuths = 64;
            var stones = PiercedStones();
            foreach (var (beach, seed, model, look) in stones)
            {
                var shape = model.Shape;
                int n = shape.Vertices.Length - 3 * (PebblePierce.Segments + 1);
                var triangles = StoneTriangles(shape, n);
                float tube = look.HoleRadius * PebblePierce.TubeScale;
                Assert.That(shape.Vertices[n].y, Is.GreaterThan(0f), $"{beach} seed {seed}: the tube's top end is above the origin");
                Assert.That(shape.Vertices[n + 2 * (PebblePierce.Segments + 1)].y, Is.LessThan(0f), $"{beach} seed {seed}: and its bottom end below it");
                var skins = Skins(shape);
                for (int s = 0; s < skins.Length; s++)
                    foreach (bool top in new[] { true, false })
                        for (int k = 0; k < azimuths; k++)
                        {
                            float a = 2f * Mathf.PI * k / azimuths;
                            float hit = PebblePierce.HitAt(skins[s], triangles, tube * Mathf.Cos(a), tube * Mathf.Sin(a), top);
                            Assert.That(float.IsInfinity(hit), Is.False, $"{beach} seed {seed} {(top ? "top" : "bottom")} azimuth {k}/{azimuths} {SkinNames[s]}: the tube's circle leaves the stone");
                        }
            }
            Assert.That(stones.Count, Is.GreaterThanOrEqualTo(MinimumPierced), "pierced stones checked");
        }
    }
}
