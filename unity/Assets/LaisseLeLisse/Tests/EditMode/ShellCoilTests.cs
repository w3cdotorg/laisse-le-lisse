using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShellCoilTests
    {
        const int Cols = ShellCoil.TubeSteps + 1;

        static CoilParams Periwinkle(float turns = 5f) => new CoilParams
        {
            Height = 0.022f, Turns = turns, Expansion = 1.75f, Translation = 3.5f, ApertureRatio = 0.95f, Squash = 1.0f,
        };

        static readonly float[] TurnsValues = { 5f, 5.3f, 4.8f };

        // row 0 is the apex, rows 1.. the tube, then the mouth rings: read from the shape, not from the builder's formula
        static int FirstTubeRow => 1;
        static int LastTubeRow(FoundShape s) => s.Vertices.Length / Cols - 1 - ShellCoil.MouthRings;

        static Vector3 RingCentre(FoundShape s, int row)
        {
            Vector3 c = Vector3.zero;
            for (int k = 0; k < ShellCoil.TubeSteps; k++) c += s.Vertices[row * Cols + k];
            return c / ShellCoil.TubeSteps;
        }

        [Test]
        public void Build_IsDeterministic()
        {
            var a = ShellCoil.Build(Periwinkle(), 7);
            var b = ShellCoil.Build(Periwinkle(), 7);
            CollectionAssert.AreEqual(a.Vertices, b.Vertices);
            CollectionAssert.AreEqual(a.Normals, b.Normals);
            CollectionAssert.AreEqual(a.Uv, b.Uv);
            CollectionAssert.AreEqual(a.Triangles, b.Triangles);
        }

        [Test]
        public void Build_IsFiniteAndIndexed([ValueSource(nameof(TurnsValues))] float turns)
        {
            var s = ShellCoil.Build(Periwinkle(turns), 3);
            Assert.That(s.Normals.Length, Is.EqualTo(s.Vertices.Length));
            Assert.That(s.Uv.Length, Is.EqualTo(s.Vertices.Length));
            Assert.That(s.Triangles.Length % 3, Is.EqualTo(0));
            Assert.That(s.SmoothDeltaVertices, Is.Null);
            Assert.That(s.SmoothDeltaNormals, Is.Null);
            for (int i = 0; i < s.Vertices.Length; i++)
            {
                var v = s.Vertices[i]; var n = s.Normals[i]; var uv = s.Uv[i];
                Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), Is.True, "vertex " + i);
                Assert.That(float.IsFinite(n.x) && float.IsFinite(n.y) && float.IsFinite(n.z), Is.True, "normal " + i);
                Assert.That(n.magnitude, Is.EqualTo(1f).Within(1e-3f), "normal length " + i);
                Assert.That(uv.x, Is.InRange(0f, 1f), "u " + i);
                Assert.That(uv.y, Is.InRange(0f, 1f), "v " + i);
            }
            foreach (int t in s.Triangles) Assert.That(t, Is.InRange(0, s.Vertices.Length - 1));
        }

        [Test]
        public void Build_HasNoFlatTriangle([ValueSource(nameof(TurnsValues))] float turns)
        {
            var s = ShellCoil.Build(Periwinkle(turns), 3);
            double min = MinArea(s);
            Assert.That(min, Is.GreaterThan(1e-12), "smallest triangle area " + min);
        }

        [Test]
        public void Build_HasTheHeightAsked([ValueSource(nameof(TurnsValues))] float turns)
        {
            var p = Periwinkle(turns);
            var s = ShellCoil.Build(p, 3);
            Assert.That(s.Size.x, Is.EqualTo(p.Height).Within(0.02f * p.Height), "Size " + s.Size);
        }

        [Test]
        public void Build_IsCentredAndRests()
        {
            var s = ShellCoil.Build(Periwinkle(), 3);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var v in s.Vertices) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
            Assert.That(0.5f * (min.x + max.x), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(0.5f * (min.y + max.y), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(0.5f * (min.z + max.z), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(min.y, Is.EqualTo(-s.RestOffset).Within(1e-7f));
        }

        [Test]
        public void Build_IsTallerThanWide_LikeAPeriwinkle()
        {
            var s = ShellCoil.Build(Periwinkle(), 3);
            float ratio = s.Size.x / Mathf.Max(s.Size.y, s.Size.z);
            Assert.That(ratio, Is.InRange(1.0f, 1.5f), "Size " + s.Size + ", ratio " + ratio);
        }

        [Test]
        public void TheMouth_FacesDown([ValueSource(nameof(TurnsValues))] float turns)
        {
            var s = ShellCoil.Build(Periwinkle(turns), 3);
            // Before Finish centres the box (BuildRaw), the axis is the x axis: the roll makes the last tube ring's centre as low
            // as it can be, so its z is 0 and its y negative. With an integer Turns that is true before the roll; with 5.3 or
            // 4.8 only a right roll gives it (and a roll by half a turn gives z = 0 but a positive y).
            ShellCoil.BuildRaw(Periwinkle(turns), out var raw, out _, out _, out _);
            int last = LastTubeRow(s);
            Vector3 centre = Vector3.zero;
            for (int k = 0; k < ShellCoil.TubeSteps; k++) centre += raw[last * Cols + k];
            centre /= ShellCoil.TubeSteps;
            Assert.That(centre.z, Is.EqualTo(0f).Within(1e-5f), "turns " + turns + ": mouth centre " + centre);
            Assert.That(centre.y, Is.LessThan(0f), "turns " + turns + ": mouth centre " + centre);
            // and after Finish, which only translates, the mouth is still below the apex
            Assert.That(RingCentre(s, last).y, Is.LessThan(RingCentre(s, 1).y));
            Vector3 sum = Vector3.zero; int n = 0;
            for (int i = LastTubeRow(s) * Cols; i < s.Vertices.Length; i++) { sum += s.Vertices[i]; n++; }
            Assert.That(sum.y / n, Is.LessThan(0f));
        }

        [Test]
        public void TextureDirections_RunFromApexToMouth([ValueSource(nameof(TurnsValues))] float turns)
        {
            var s = ShellCoil.Build(Periwinkle(turns), 3);
            int last = LastTubeRow(s);
            for (int k = 0; k < Cols; k++)
            {
                Assert.That(s.Uv[FirstTubeRow * Cols + k].y, Is.LessThan(0.1f), "first ring, column " + k);
                Assert.That(s.Uv[last * Cols + k].y, Is.GreaterThan(0.9f), "last tube ring, column " + k);
                Assert.That(s.Uv[k].y, Is.EqualTo(0f).Within(1e-6f), "apex");
                for (int r = 1; r < s.Vertices.Length / Cols; r++)
                    Assert.That(s.Uv[r * Cols + k].y, Is.GreaterThanOrEqualTo(s.Uv[(r - 1) * Cols + k].y), "row " + r + ", column " + k);
            }
            Assert.That(s.Uv[(s.Vertices.Length / Cols - 1) * Cols].y, Is.EqualTo(1f).Within(1e-6f), "mouth point");
            for (int r = 0; r < s.Vertices.Length / Cols; r++)
            {
                Assert.That(s.Uv[r * Cols].x, Is.EqualTo(0f));
                Assert.That(s.Uv[r * Cols + ShellCoil.TubeSteps].x, Is.EqualTo(1f));   // the seam column is exactly 1, not 0
            }
        }

        [Test]
        public void Build_StaysWithinBudget([ValueSource(nameof(TurnsValues))] float turns)
        {
            var s = ShellCoil.Build(Periwinkle(turns), 3);
            Assert.That(s.Vertices.Length, Is.LessThan(2400));
            Assert.That(s.Triangles.Length / 3, Is.LessThan(4300));
        }

        [Test]
        public void ToMesh_Works()
        {
            var s = ShellCoil.Build(Periwinkle(), 3);
            var mesh = s.ToMesh();
            try
            {
                Assert.That(mesh.blendShapeCount, Is.EqualTo(0));
                Assert.That(mesh.vertexCount, Is.EqualTo(s.Vertices.Length));
                Assert.That(mesh.bounds.size.x, Is.EqualTo(s.Size.x).Within(1e-6f));
                Assert.That(mesh.bounds.size.y, Is.EqualTo(s.Size.y).Within(1e-6f));
                Assert.That(mesh.bounds.size.z, Is.EqualTo(s.Size.z).Within(1e-6f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Triangles_FaceTheSameWayAsTheirNormals([ValueSource(nameof(TurnsValues))] float turns)
        {
            // The convention first, on a shape that is known to be right: a pebble (same check as ShellCapTests).
            var pebble = FoundGenerators.Get(3).Build(new FoundKey(42, 3, Beach.CriqueAuMole)).Shape;
            Assert.That(WorstAgreement(pebble).worst, Is.GreaterThan(0.0), "the check's sign is wrong for a pebble");
            var s = ShellCoil.Build(Periwinkle(turns), 3);
            // The tube strictly. Tolerance (-0.25, not 0) only for the strips at the mouth's rim (the last tube strip and the
            // hollow): the rim ring is shared by the tube and the cup (no vertex budget spent on a hard edge), so its normals
            // blend the two and a face there may sit well off them (measured worst -0.04 at Turns 5, -0.18 at 5.3 and 4.8,
            // where the last strip is a fraction of a step), a crease of the mouth, not a flip.
            int rim = (LastTubeRow(s) - 1) * Cols;
            var tube = WorstAgreement(s, 0, rim);
            Assert.That(tube.worst, Is.GreaterThan(0.0), "turns " + turns + ", tube, worst cosine " + tube.worst + " at row " + tube.at / Cols + ", column " + tube.at % Cols);
            var mouth = WorstAgreement(s, rim, int.MaxValue);
            Assert.That(mouth.worst, Is.GreaterThan(-0.25), "turns " + turns + ", mouth rim, worst cosine " + mouth.worst + " at row " + mouth.at / Cols);
        }

        [Test]
        public void ASliverOfALastStep_IsMergedIntoTheOneBefore()
        {
            // q = 28 Turns - 14 steps: 126.01 leaves a last step of 1 % of a full one. It must not make a nearly flat triangle.
            var p = Periwinkle((126.01f + 14f) / 28f);
            var s = ShellCoil.Build(p, 3);
            Assert.That(s.Vertices.Length / Cols - 1 - ShellCoil.MouthRings, Is.EqualTo(127), "apex row + 126 tube rings: the sliver ring is merged, not added");
            double min = MinArea(s);
            Assert.That(min, Is.GreaterThan(1e-12), "smallest triangle area " + min);
            Assert.That(WorstAgreement(s, 0, (LastTubeRow(s) - 1) * Cols).worst, Is.GreaterThan(0.0));
        }

        [Test]
        public void LessThanAWhorl_IsRefused([Values(0f, 0.5f, 0.99f, -2f, float.NaN)] float turns)
        {
            var ex = Assert.Throws<System.ArgumentException>(() => ShellCoil.Build(Periwinkle(turns), 3));
            StringAssert.Contains("Turns", ex.Message + ex.ParamName);
        }

        static double MinArea(FoundShape s)
        {
            double min = double.MaxValue;
            for (int t = 0; t < s.Triangles.Length; t += 3)
            {
                Vector3 a = s.Vertices[s.Triangles[t]], b = s.Vertices[s.Triangles[t + 1]], c = s.Vertices[s.Triangles[t + 2]];
                double ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, wx = c.x - a.x, wy = c.y - a.y, wz = c.z - a.z;
                double cx = uy * wz - uz * wy, cy = uz * wx - ux * wz, cz = ux * wy - uy * wx;
                min = System.Math.Min(min, 0.5 * System.Math.Sqrt(cx * cx + cy * cy + cz * cz));
            }
            return min;
        }

        [Test]
        public void ACoil_WetsWhereItIsTouched()
        {
            var s = ShellCoil.Build(Periwinkle(), 3);
            var mesh = s.ToMesh();
            try
            {
                var map = new SurfaceMap(mesh);
                var rng = new System.Random(11);
                int near = 0, total = 2000; float worst = 0f;
                for (int k = 0; k < total; k++)
                {
                    Vector3 d = RandomDirection(rng);
                    Vector3 axis = Vector3.Cross(d, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(d, Vector3.up).normalized : Vector3.right;
                    Vector3 e = Quaternion.AngleAxis(5f, axis) * d;
                    float apart = Vector3.Angle(map.TextureDirection(d), map.TextureDirection(e));
                    if (apart < 40f) near++;
                    worst = Mathf.Max(worst, apart);
                }
                float share = (float)near / total;
                Debug.Log("ACoil_WetsWhereItIsTouched: " + (100f * share) + " % of pairs under 40 degrees, worst " + worst);
                Assert.That(share, Is.GreaterThanOrEqualTo(0.9f), "share " + share + ", worst " + worst);
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        static Vector3 RandomDirection(System.Random rng)
        {
            double y = rng.NextDouble() * 2.0 - 1.0, a = rng.NextDouble() * 2.0 * System.Math.PI, r = System.Math.Sqrt(1.0 - y * y);
            return new Vector3((float)(r * System.Math.Cos(a)), (float)y, (float)(r * System.Math.Sin(a)));
        }

        // The worst cosine between a triangle's face ((b - a) x (c - a), a front face in Unity) and the mean of its three
        // vertex normals, over the triangles whose first vertex is in [from, to), and where it is. In double (tiny triangles).
        static (double worst, int at) WorstAgreement(FoundShape s, int from = 0, int to = int.MaxValue)
        {
            double worst = double.MaxValue; int at = -1;
            for (int t = 0; t < s.Triangles.Length; t += 3)
            {
                int ia = s.Triangles[t], ib = s.Triangles[t + 1], ic = s.Triangles[t + 2];
                if (ia < from || ia >= to) continue;
                Vector3 a = s.Vertices[ia], b = s.Vertices[ib], c = s.Vertices[ic];
                double ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, wx = c.x - a.x, wy = c.y - a.y, wz = c.z - a.z;
                double cx = uy * wz - uz * wy, cy = uz * wx - ux * wz, cz = ux * wy - uy * wx;
                Vector3 m = s.Normals[ia] + s.Normals[ib] + s.Normals[ic];
                double cl = System.Math.Sqrt(cx * cx + cy * cy + cz * cz), ml = System.Math.Sqrt((double)m.x * m.x + (double)m.y * m.y + (double)m.z * m.z);
                if (cl <= 0 || ml <= 0) return (double.NegativeInfinity, ia);
                double cos = (cx * m.x + cy * m.y + cz * m.z) / (cl * ml);
                if (cos < worst) { worst = cos; at = ia; }
            }
            return (worst, at);
        }

        [Test]
        public void Build_ShowsItsTop()
        {
            Assert.That(ShellCoil.Build(Periwinkle(), 7).ShowsItsTop, Is.True);
        }
    }
}
