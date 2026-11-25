using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class DriftLensTests
    {
        const int Cols = DriftLens.Segments + 1;
        const int TopRows = DriftLens.TopRings + 1;
        const int BottomRows = DriftLens.BottomRings + 1;
        const int Rows = TopRows + BottomRows;

        static LensParams Stick() => new LensParams { Length = 0.06f, WidthRatio = 0.3f, TopRatio = 0.15f, BottomRatio = 0.12f, Edge = 0.002f, Dome = 2f, Squareness = 3f, Bow = 0.04f };
        static LensParams Cuttlebone() => new LensParams { Length = 0.065f, WidthRatio = 0.36f, TopRatio = 0.10f, BottomRatio = 0.05f, Edge = 0.0015f, Dome = 2f };
        static LensParams Feather() => new LensParams { Length = 0.065f, WidthRatio = 0.28f, TopRatio = 0.012f, BottomRatio = 0.008f, Edge = 0.0006f, Dome = 2f, Taper = 0.5f, Bow = 0.03f, Ridge = 0.02f };
        static LensParams CrabMoult() => new LensParams { Length = 0.05f, WidthRatio = 0.8f, TopRatio = 0.22f, BottomRatio = 0.06f, Edge = 0.0015f, Dome = 2.2f };
        static LensParams Purse() => new LensParams { Length = 0.06f, WidthRatio = 0.45f, TopRatio = 0.07f, BottomRatio = 0.05f, Edge = 0.001f, Dome = 2f, Squareness = 4f, Horns = 0.35f };

        static LensParams[] All() => new[] { Stick(), Cuttlebone(), Feather(), CrabMoult(), Purse() };
        static readonly string[] Names = { "stick", "cuttlebone", "feather", "crab moult", "purse" };

        static float ExpectedHeight(LensParams p) => p.Edge + (p.TopRatio + p.BottomRatio + 2f * p.Ridge) * p.Length;

        [Test]
        public void Build_HasTheCountsTheGridGives([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = DriftLens.Build(All()[which]);
            // one grid: (Segments + 1) columns by (TopRings + 1) + (BottomRings + 1) rows
            Assert.That(s.Vertices.Length, Is.EqualTo(Cols * Rows), Names[which]);
            // two triangles a cell, over (Rows - 1) strips of Segments cells; each pole row loses one collapsed triangle a cell
            Assert.That(s.Triangles.Length, Is.EqualTo(3 * (2 * DriftLens.Segments * (Rows - 1) - 2 * DriftLens.Segments)), Names[which]);
            Assert.That(s.Normals.Length, Is.EqualTo(s.Vertices.Length));
            Assert.That(s.Uv.Length, Is.EqualTo(s.Vertices.Length));
            Assert.That(s.SmoothDeltaVertices, Is.Null);
            foreach (int t in s.Triangles) Assert.That(t, Is.InRange(0, s.Vertices.Length - 1));
        }

        [Test]
        public void Build_IsFiniteWithUnitNormalsAndUvsInRange([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = DriftLens.Build(All()[which]);
            for (int i = 0; i < s.Vertices.Length; i++)
            {
                var v = s.Vertices[i]; var n = s.Normals[i]; var uv = s.Uv[i];
                Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), Is.True, "vertex " + i);
                Assert.That(float.IsFinite(n.x) && float.IsFinite(n.y) && float.IsFinite(n.z), Is.True, "normal " + i);
                Assert.That(n.magnitude, Is.EqualTo(1f).Within(1e-3f), "normal length " + i);
                Assert.That(uv.x, Is.InRange(0f, 1f), "u " + i);
                Assert.That(uv.y, Is.InRange(0f, 1f), "v " + i);
            }
        }

        [Test]
        public void Normals_PointUpOnTheTopAndDownUnderneath([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = DriftLens.Build(All()[which]);
            int up = 0, down = 0;
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < Cols; i++)
                {
                    float ny = s.Normals[r * Cols + i].y;
                    if (r < TopRows) { if (ny > 0f) up++; }
                    else if (ny < 0f) down++;
                }
            Assert.That(up, Is.GreaterThanOrEqualTo(0.95f * Cols * TopRows), Names[which] + ": top normals up");
            Assert.That(down, Is.GreaterThanOrEqualTo(0.95f * Cols * BottomRows), Names[which] + ": underside normals down");
        }

        [Test]
        public void Normals_PointOutwardOnTheLip([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = DriftLens.Build(All()[which]);
            // The rim vertices belong to the lip: their normal leans away from the centre (the middle of the shape's own xz box).
            int top = (TopRows - 1) * Cols, outward = 0;
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < Cols; i++) mid += s.Vertices[top + i];
            mid /= Cols;
            for (int i = 0; i < Cols - 1; i++)
            {
                Vector3 flat = s.Vertices[top + i] - mid; flat.y = 0f;
                Vector3 n = s.Normals[top + i]; n.y = 0f;
                if (Vector3.Dot(flat, n) > 0f) outward++;
            }
            Assert.That(outward, Is.GreaterThanOrEqualTo(0.95f * (Cols - 1)), Names[which]);
        }

        [Test]
        public void Size_IsWhatTheParametersAsk([Values(0, 1, 2, 3, 4)] int which)
        {
            var p = All()[which];
            var s = DriftLens.Build(p);
            if (which == 4)
            {
                Assert.That(s.Size.x, Is.GreaterThan(p.Length), "the horns reach past the outline");
                Assert.That(s.Size.x, Is.LessThan(p.Length * (1f + p.Horns)), "but by less than Horns");
            }
            else Assert.That(s.Size.x, Is.EqualTo(p.Length).Within(0.03f * p.Length), Names[which]);
            Assert.That(s.Size.y, Is.EqualTo(ExpectedHeight(p)).Within(0.02f * ExpectedHeight(p)), Names[which]);
        }

        // Mean z of the rim vertices near the middle minus the mean near the two ends: how far the midline bulges.
        static float MidlineBulge(FoundShape s, float length)
        {
            int rim = (TopRows - 1) * Cols;
            float half = 0.5f * length, mid = 0f, end = 0f;
            int nm = 0, ne = 0;
            for (int i = 0; i < Cols - 1; i++)
            {
                Vector3 v = s.Vertices[rim + i];
                if (Mathf.Abs(v.x) < 0.1f * half) { mid += v.z; nm++; }
                else if (Mathf.Abs(v.x) > 0.9f * half) { end += v.z; ne++; }
            }
            Assert.That(nm, Is.GreaterThan(0)); Assert.That(ne, Is.GreaterThan(0));
            return mid / nm - end / ne;
        }

        [Test]
        public void Bow_BendsTheMidline([Values(0, 2)] int which)
        {
            // The bow moves both sides of the outline together, so the box does not widen: the midline bends instead.
            var p = All()[which];
            var flat = p; flat.Bow = 0f;
            float bowed = MidlineBulge(DriftLens.Build(p), p.Length), unbowed = MidlineBulge(DriftLens.Build(flat), p.Length);
            float want = p.Bow * p.Length;
            Assert.That(bowed - unbowed, Is.EqualTo(want).Within(0.25f * Mathf.Abs(want)), Names[which]);
            if (which == 0) Assert.That(Mathf.Abs(unbowed), Is.LessThan(0.05f * Mathf.Abs(want)), "a symmetric outline has no bulge of its own");
        }

        [Test]
        public void Uv_TopIsTheNorthernHalfAndTheSeamIsOne([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = DriftLens.Build(All()[which]);
            for (int r = 0; r < Rows; r++)
            {
                Assert.That(s.Uv[r * Cols].x, Is.EqualTo(0f));
                Assert.That(s.Uv[r * Cols + Cols - 1].x, Is.EqualTo(1f), "seam column u, row " + r);
                for (int i = 0; i < Cols; i++)
                {
                    float v = s.Uv[r * Cols + i].y;
                    if (r < TopRows) Assert.That(v, Is.GreaterThanOrEqualTo(0.5f), "top v, row " + r);
                    else Assert.That(v, Is.LessThanOrEqualTo(0.5f), "underside v, row " + r);
                }
            }
        }

        [Test]
        public void Build_ShowsItsTopAndRestsOnHalfItsHeight([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = DriftLens.Build(All()[which]);
            Assert.That(s.ShowsItsTop, Is.True);
            Assert.That(s.RestOffset, Is.EqualTo(s.Size.y / 2f).Within(1e-6f));
            Assert.That(s.Name, Is.EqualTo("Drift_Lens"));
        }

        [Test]
        public void Build_IsDeterministic([Values(0, 1, 2, 3, 4)] int which)
        {
            var a = DriftLens.Build(All()[which]);
            var b = DriftLens.Build(All()[which]);
            CollectionAssert.AreEqual(a.Vertices, b.Vertices);
            CollectionAssert.AreEqual(a.Normals, b.Normals);
            CollectionAssert.AreEqual(a.Uv, b.Uv);
            CollectionAssert.AreEqual(a.Triangles, b.Triangles);
        }

        [Test]
        public void ADomeOfZeroCountsAsTwo()
        {
            var p = Cuttlebone();
            var zero = p; zero.Dome = 0f;
            var s = DriftLens.Build(zero);
            foreach (var v in s.Vertices) Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), Is.True);
            foreach (var n in s.Normals) Assert.That(float.IsFinite(n.x) && float.IsFinite(n.y) && float.IsFinite(n.z), Is.True);
            CollectionAssert.AreEqual(DriftLens.Build(p).Vertices, s.Vertices);   // Cuttlebone's own Dome is 2
            var negative = p; negative.Dome = -1f;
            CollectionAssert.AreEqual(s.Vertices, DriftLens.Build(negative).Vertices);
        }

        [Test]
        public void Horns_AreFourAndPointOutward()
        {
            var p = Purse();
            var s = DriftLens.Build(p);
            int rim = (TopRows - 1) * Cols;
            // The outline's own angle is the column's: the polar angle of a vertex of a wide outline is not.
            float[] want = { 35f, -35f, 180f - 35f, 180f + 35f };
            var far = new int[4];
            var best = new float[4];
            for (int i = 0; i < Cols - 1; i++)
            {
                Vector3 v = s.Vertices[rim + i];
                float d = new Vector2(v.x, v.z).magnitude;
                float theta = 360f * i / DriftLens.Segments;
                int quarter = theta < 90f ? 0 : theta < 180f ? 2 : theta < 270f ? 3 : 1;
                if (d > best[quarter]) { best[quarter] = d; far[quarter] = i; }
            }
            for (int q = 0; q < 4; q++)
            {
                float theta = 360f * far[q] / DriftLens.Segments;
                float diff = Mathf.Abs(Mathf.DeltaAngle(theta, want[q]));
                Assert.That(diff, Is.LessThan(7f), "quarter " + q + " horn at " + theta);
                // it points outward: farther than the plain outline's rim at the same column
                var plain = p; plain.Horns = 0f;
                Vector3 pv = DriftLens.Build(plain).Vertices[rim + far[q]];
                Assert.That(best[q], Is.GreaterThan(new Vector2(pv.x, pv.z).magnitude * 1.2f), "quarter " + q);
            }
        }

        [Test]
        public void Taper_NarrowsOneEnd()
        {
            float Reach(FoundShape s, bool minusEnd)
            {
                int rim = (TopRows - 1) * Cols;
                float m = 0f;
                for (int i = 0; i < Cols; i++)
                {
                    var v = s.Vertices[rim + i];
                    if (minusEnd ? v.x < -0.5f * 0.0325f : v.x > 0.5f * 0.0325f) m = Mathf.Max(m, Mathf.Abs(v.z));
                }
                return m;
            }
            var p = Feather(); p.Bow = 0f;
            var tapered = DriftLens.Build(p);
            Assert.That(Reach(tapered, true), Is.LessThan(0.75f * Reach(tapered, false)), "narrower toward -x");
            p.Taper = 0f;
            var plain = DriftLens.Build(p);
            Assert.That(Reach(plain, true), Is.EqualTo(Reach(plain, false)).Within(0.02f * Reach(plain, false)));
        }

        [Test]
        public void Ridge_RaisesAMidline()
        {
            var p = Feather(); p.Bow = 0f; p.Taper = 0f;   // the taper would narrow the z of the ring-3 vertex
            var bare = p; bare.Ridge = 0f;
            var ridged = DriftLens.Build(p);
            var plain = DriftLens.Build(bare);
            // the pole (the middle of the shape), and a ring-3 vertex at mid-length on the +z side (z = 0.3 b)
            int pole = 0;
            int off = 3 * Cols + DriftLens.Segments / 4;
            float a = 0.5f * p.Length, b = a * p.WidthRatio;
            Assert.That(Mathf.Abs(ridged.Vertices[off].x - ridged.Vertices[pole].x), Is.LessThan(1e-5f), "same x: mid-length");
            Assert.That(Mathf.Abs(ridged.Vertices[off].z - ridged.Vertices[pole].z), Is.EqualTo(0.3f * b).Within(0.01f * b));
            float raised = (ridged.Vertices[pole].y - ridged.Vertices[off].y) - (plain.Vertices[pole].y - plain.Vertices[off].y);
            Assert.That(raised, Is.EqualTo(p.Ridge * p.Length).Within(0.15f * p.Ridge * p.Length));
        }

        [Test]
        public void FoundKind_HasDriftAtThree()
        {
            Assert.That((int)FoundKind.Drift, Is.EqualTo(3));   // saved in every key's version / 100; the registry's side is DriftGeneratorTests.Register_*
        }

        [Test]
        public void PoleToRim_IsTheTopAndBottomRatiosPlusTheRidge([Values(0, 1, 2, 3, 4)] int which)
        {
            var p = All()[which];
            var s = DriftLens.Build(p);
            float ridge = p.Ridge * p.Length;
            int topPole = 0, topRim = (TopRows - 1) * Cols, underRim = TopRows * Cols, underPole = (Rows - 1) * Cols;
            for (int i = 0; i < Cols; i++)
            {
                Assert.That(s.Vertices[topPole + i].y - s.Vertices[topRim + i].y, Is.EqualTo(p.TopRatio * p.Length + ridge).Within(1e-6f), Names[which] + " top, column " + i);
                Assert.That(s.Vertices[underRim + i].y - s.Vertices[underPole + i].y, Is.EqualTo(p.BottomRatio * p.Length + ridge).Within(1e-6f), Names[which] + " underside, column " + i);
                Assert.That(s.Vertices[topRim + i].y - s.Vertices[underRim + i].y, Is.EqualTo(p.Edge).Within(1e-6f), Names[which] + " the gap between the two rim rows, column " + i);
            }
        }

        [Test]
        public void Size_Z_IsTheOutlinesWidth_OnTheUnbowedSets()
        {
            var stick = Stick(); stick.Bow = 0f;
            foreach (var (p, name) in new[] { (stick, "stick"), (Cuttlebone(), "cuttlebone"), (CrabMoult(), "crab moult") })
                Assert.That(DriftLens.Build(p).Size.z, Is.EqualTo(p.WidthRatio * p.Length).Within(0.01f * p.WidthRatio * p.Length), name);
        }

        [Test]
        public void TheRidge_FallsToNothingAtTheRim_OnBothFaces()
        {
            var p = Feather(); p.Bow = 0f; p.Taper = 0f;
            var bare = p; bare.Ridge = 0f;
            var ridged = DriftLens.Build(p); var plain = DriftLens.Build(bare);
            int topRim = (TopRows - 1) * Cols, underRim = TopRows * Cols, underPole = (Rows - 1) * Cols;
            foreach (int column in new[] { 0, DriftLens.Segments / 2 })   // the ends of the midline, z = 0: where the quill is widest
            {
                Assert.That(ridged.Vertices[topRim + column].y, Is.EqualTo(plain.Vertices[topRim + column].y).Within(1e-7f), "a top rim vertex on the midline is not raised, column " + column);
                Assert.That(ridged.Vertices[underRim + column].y, Is.EqualTo(plain.Vertices[underRim + column].y).Within(1e-7f), "nor an underside rim vertex, column " + column);
            }
            Assert.That(plain.Vertices[underPole].y - ridged.Vertices[underPole].y, Is.EqualTo(p.Ridge * p.Length).Within(1e-6f), "the underside's pole is lowered by the ridge");
        }

        static void AssertNoNaN(FoundShape s, string why)
        {
            foreach (var v in s.Vertices) Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), Is.True, why + ": vertex");
            foreach (var n in s.Normals) Assert.That(float.IsFinite(n.x) && float.IsFinite(n.y) && float.IsFinite(n.z), Is.True, why + ": normal");
            foreach (var uv in s.Uv) Assert.That(float.IsFinite(uv.x) && float.IsFinite(uv.y), Is.True, why + ": uv");
            Assert.That(float.IsFinite(s.Size.x) && float.IsFinite(s.Size.y) && float.IsFinite(s.Size.z) && float.IsFinite(s.RestOffset), Is.True, why + ": size");
        }

        [Test]
        public void ADefaultStruct_AndAZeroLengthWithATaper_AndAZeroEdge_GiveNoNaN()
        {
            AssertNoNaN(DriftLens.Build(default(LensParams)), "default(LensParams)");
            var tapered = Feather(); tapered.Length = 0f;   // a == 0 under the taper's division
            AssertNoNaN(DriftLens.Build(tapered), "Length 0 with a taper");
            var negative = Feather(); negative.Length = -0.05f;
            AssertNoNaN(DriftLens.Build(negative), "a negative Length");
            for (int k = 0; k < 5; k++)
            {
                var p = All()[k]; p.Edge = 0f;
                AssertNoNaN(DriftLens.Build(p), Names[k] + " with Edge 0");
            }
        }
    }
}
