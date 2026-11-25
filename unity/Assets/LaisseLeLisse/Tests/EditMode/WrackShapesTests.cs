using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class WrackShapesTests
    {
        static readonly WrackKind[] Kinds = { WrackKind.Frond, WrackKind.Driftwood };

        // A stick is at least 2 R thick (R up to 0.018): under 10 cm it would be taller than 0.4 of its length.
        // A frond's strap is 2.8 cm wide whatever its length: it is tested at the lengths the composer lays (0.10 to 0.22).
        static float[] Lengths(WrackKind k) => k == WrackKind.Driftwood ? new[] { 0.1f, 0.2f, 0.3f }
            : new[] { 0.10f, 0.16f, 0.22f };

        static bool Flat(WrackKind k) => k == WrackKind.Frond;

        static MeshBuffer Make(WrackKind kind, float length, int seed, int variant = 0)
        {
            var b = new MeshBuffer();
            WrackShapes.Append(b, kind, length, seed, variant);
            return b;
        }

        static void Bounds(MeshBuffer b, out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue); max = -min;
            foreach (var v in b.Vertices) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
        }

        static IEnumerable<(WrackKind kind, float length, int seed)> All()
        {
            foreach (var k in Kinds)
                foreach (var l in Lengths(k))
                    for (int s = 1; s <= 20; s++) yield return (k, l, s);
        }

        [Test]
        public void ArraysAreWellFormed()
        {
            foreach (var (k, l, s) in All())
            {
                var b = Make(k, l, s);
                string id = $"{k} L={l} seed={s}";
                Assert.AreEqual(b.Vertices.Count, b.Normals.Count, id);
                Assert.AreEqual(b.Vertices.Count, b.Uv.Count, id);
                Assert.AreEqual(0, b.Triangles.Count % 3, id);
                Assert.GreaterOrEqual(b.Triangles.Count / 3, 12, id);
                foreach (var i in b.Triangles) Assert.That(i >= 0 && i < b.Vertices.Count, id + " index " + i);
                foreach (var v in b.Vertices) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z), id);
                foreach (var n in b.Normals) { Assert.IsFalse(float.IsNaN(n.x + n.y + n.z), id); Assert.AreEqual(1f, n.magnitude, 1e-3f, id); }
                foreach (var uv in b.Uv) Assert.IsFalse(float.IsNaN(uv.x + uv.y), id);
            }
        }

        [Test]
        public void BoundsMatchTheLength()
        {
            foreach (var (k, l, s) in All())
            {
                var b = Make(k, l, s);
                Bounds(b, out var min, out var max);
                string id = $"{k} L={l} seed={s}: min {min} max {max}";
                float ex = max.x - min.x, ez = max.z - min.z;
                Assert.GreaterOrEqual(min.y, -1e-5f, id);
                Assert.LessOrEqual(min.y, 1e-5f, id + ": it touches the ground");
                if (k == WrackKind.Frond)
                {
                    Assert.That(Mathf.Max(ex, ez), Is.InRange(0.6f * l, 1.25f * l + 0.03f), id);   // the reach of its branches plus the strap's own width
                    Assert.GreaterOrEqual(ex, ez - 1e-6f, id);   // the longest extent lies along x
                    Assert.Less(max.y, 0.03f, id);
                }
                else
                {
                    Assert.AreEqual(l, ex, 0.15f * l, id);   // along x
                    Assert.LessOrEqual(ez, ex + 1e-6f, id);
                    Assert.Less(max.y, 0.4f * l, id);
                }
                // centred on the origin in xz
                Assert.AreEqual(0f, 0.5f * (min.x + max.x), 1e-4f, id);
                Assert.AreEqual(0f, 0.5f * (min.z + max.z), 1e-4f, id);
            }
        }

        [Test]
        public void NormalsPointOut()
        {
            foreach (var (k, l, s) in All())
            {
                var b = Make(k, l, s);
                string id = $"{k} L={l} seed={s}";
                if (Flat(k))
                {
                    var sum = Vector3.zero;
                    foreach (var n in b.Normals) sum += n;
                    Assert.Greater(sum.normalized.y, 0.7f, id);
                    // Every face of a flat kind looks up.
                    for (int t = 0; t < b.Triangles.Count; t += 3)
                    {
                        int i0 = b.Triangles[t], i1 = b.Triangles[t + 1], i2 = b.Triangles[t + 2];
                        var face = Vector3.Cross(b.Vertices[i1] - b.Vertices[i0], b.Vertices[i2] - b.Vertices[i0]);
                        Assert.Greater(face.y, 0f, id + " triangle " + t / 3);
                    }
                }
                else DriftwoodPointsOut(b, id);
            }
        }

        // A bowed stick is not convex: each vertex is measured against the centroid of its own ring (cap and pole rows
        // against their end ring), not the piece's centroid.
        static void DriftwoodPointsOut(MeshBuffer b, string id)
        {
            int cols = WrackShapes.StickSides + 1, rows = WrackShapes.StickRows;
            Assert.AreEqual(cols * rows, b.Vertices.Count, id);
            var centre = new Vector3[rows];
            for (int r = 0; r < rows; r++)
            {
                var c = Vector3.zero;
                for (int i = 0; i < WrackShapes.StickSides; i++) c += b.Vertices[r * cols + i];
                centre[r] = c / WrackShapes.StickSides;
            }
            int outward = 0;
            for (int r = 0; r < rows; r++)
            {
                var reference = centre[Mathf.Clamp(r, 2, rows - 3)];
                for (int i = 0; i < cols; i++)
                    if (Vector3.Dot(b.Normals[r * cols + i], b.Vertices[r * cols + i] - reference) > 0f) outward++;
            }
            Assert.GreaterOrEqual(outward, 0.9f * b.Vertices.Count, id + $" outward {outward}/{b.Vertices.Count}");
        }

        [Test]
        public void UvsStayInsideTheirCell()
        {
            for (int k = 0; k < Kinds.Length; k++)
            {
                for (int variant = 0; variant < 3; variant++)
                {
                    int cell = WrackCells.For(Kinds[k], variant);
                    var b = Make(Kinds[k], 0.2f, 3, variant);
                    float cw = 1f / WrackCells.Grid, col = cell % WrackCells.Grid, row = cell / WrackCells.Grid;
                    float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
                    foreach (var uv in b.Uv)
                    {
                        float lu = (uv.x - col * cw) / cw, lv = (uv.y - row * cw) / cw;
                        uMin = Mathf.Min(uMin, lu); uMax = Mathf.Max(uMax, lu); vMin = Mathf.Min(vMin, lv); vMax = Mathf.Max(vMax, lv);
                        string id = $"{Kinds[k]} variant {variant} cell {cell} uv {uv}";
                        Assert.GreaterOrEqual(lu, WrackCells.Inset - 1e-4f, id);
                        Assert.LessOrEqual(lu, 1f - WrackCells.Inset + 1e-4f, id);
                        Assert.GreaterOrEqual(lv, WrackCells.Inset - 1e-4f, id);
                        Assert.LessOrEqual(lv, 1f - WrackCells.Inset + 1e-4f, id);
                    }
                    // ...and they use the cell: u and v each span at least half of what the inset leaves.
                    float half = 0.5f * (1f - 2f * WrackCells.Inset);
                    Assert.GreaterOrEqual(uMax - uMin, half, $"{Kinds[k]} variant {variant}: u spans {uMax - uMin}");
                    Assert.GreaterOrEqual(vMax - vMin, half, $"{Kinds[k]} variant {variant}: v spans {vMax - vMin}");
                }
            }
        }

        [Test]
        public void CellUvRoundTrip()
        {
            var uv = WrackCells.Uv(4, 0f, 1f);   // cell 4 (unused now): column 0, row 1
            Assert.AreEqual(0.25f * WrackCells.Inset, uv.x, 1e-6f);
            Assert.AreEqual(0.25f * (1f + 1f - WrackCells.Inset), uv.y, 1e-6f);
            var mid = WrackCells.Uv(WrackCells.Wood, 0.5f, 0.5f);   // cell 3: column 3, row 0
            Assert.AreEqual(0.25f * 3.5f, mid.x, 1e-6f);
            Assert.AreEqual(0.25f * 0.5f, mid.y, 1e-6f);
        }

        [Test]
        public void Uv_KeepsAnEighthOfACellFromEveryEdge()
        {
            float cw = 1f / WrackCells.Grid;
            for (int cell = 0; cell < WrackCells.Grid * WrackCells.Grid; cell++)
            {
                float left = cell % WrackCells.Grid * cw, bottom = cell / WrackCells.Grid * cw;
                var lo = WrackCells.Uv(cell, 0f, 0f); var hi = WrackCells.Uv(cell, 1f, 1f);
                Assert.AreEqual(left + 0.125f * cw, lo.x, 1e-6f, "cell " + cell);
                Assert.AreEqual(bottom + 0.125f * cw, lo.y, 1e-6f, "cell " + cell);
                Assert.AreEqual(left + cw - 0.125f * cw, hi.x, 1e-6f, "cell " + cell);
                Assert.AreEqual(bottom + cw - 0.125f * cw, hi.y, 1e-6f, "cell " + cell);
            }
        }

        // A bladder is one apex then six ring vertices, added together: the ring at one height 0.003 under the apex, 0.0035 off it.
        static bool IsDomeAt(MeshBuffer b, int i)
        {
            if (i + 6 >= b.Vertices.Count) return false;
            var apex = b.Vertices[i];
            for (int j = 1; j <= 6; j++)
            {
                var r = b.Vertices[i + j];
                if (Mathf.Abs(apex.y - r.y - 0.003f) > 1e-5f) return false;
                if (Mathf.Abs(new Vector2(r.x - apex.x, r.z - apex.z).magnitude - 0.0035f) > 1e-5f) return false;
            }
            return true;
        }

        [Test]
        public void Bladders_SitOnTheStrapUnderThem()
        {
            int found = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var b = Make(WrackKind.Frond, 0.22f, seed);
                var inDome = new bool[b.Vertices.Count];
                var apexes = new List<int>();
                for (int i = 0; i < b.Vertices.Count; i++)
                    if (IsDomeAt(b, i)) { apexes.Add(i); for (int j = 0; j < 7; j++) inDome[i + j] = true; }
                foreach (int a in apexes)
                {
                    var c = b.Vertices[a];
                    float ringY = b.Vertices[a + 1].y, nearest = float.MaxValue; bool under = false;
                    for (int t = 0; t < b.Triangles.Count; t += 3)
                    {
                        int i0 = b.Triangles[t], i1 = b.Triangles[t + 1], i2 = b.Triangles[t + 2];
                        if (inDome[i0] || inDome[i1] || inDome[i2]) continue;
                        Vector3 p0 = b.Vertices[i0], p1 = b.Vertices[i1], p2 = b.Vertices[i2];
                        float d = (p1.z - p2.z) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.z - p2.z);
                        if (Mathf.Abs(d) < 1e-12f) continue;
                        float l0 = ((p1.z - p2.z) * (c.x - p2.x) + (p2.x - p1.x) * (c.z - p2.z)) / d;
                        float l1 = ((p2.z - p0.z) * (c.x - p2.x) + (p0.x - p2.x) * (c.z - p2.z)) / d;
                        float l2 = 1f - l0 - l1;
                        if (l0 < -1e-3f || l1 < -1e-3f || l2 < -1e-3f) continue;
                        under = true;
                        nearest = Mathf.Min(nearest, Mathf.Abs(ringY - (l0 * p0.y + l1 * p1.y + l2 * p2.y - 0.0007f)));   // the base sits 0.7 mm under the strap
                    }
                    Assert.IsTrue(under, $"seed {seed}: no strap under the bladder");
                    Assert.Less(nearest, 0.0002f, $"seed {seed}: the bladder's base is {nearest * 1000f:F2} mm off 0.7 mm under the strap");   // the brief's 1 mm would pass the old code: its error is a quarter of the edges' spread
                    found++;
                }
            }
            Assert.Greater(found, 10, "the seeds grow bladders");
        }

        [Test]
        public void CellsPerKindAndVariant()
        {
            Assert.AreEqual(WrackCells.WeedOlive, WrackCells.For(WrackKind.Frond, 0));
            Assert.AreEqual(WrackCells.WeedBrown, WrackCells.For(WrackKind.Frond, 1));
            Assert.AreEqual(WrackCells.WeedBlack, WrackCells.For(WrackKind.Frond, 2));
            Assert.AreEqual(WrackCells.Wood, WrackCells.For(WrackKind.Driftwood, 0));
        }

        [Test]
        public void CellsForAVariantOutOfRange_AreClamped()
        {
            Assert.AreEqual(WrackCells.WeedBlack, WrackCells.For(WrackKind.Frond, 7));
            Assert.AreEqual(WrackCells.WeedOlive, WrackCells.For(WrackKind.Frond, -3));
            Assert.AreEqual(WrackCells.Wood, WrackCells.For(WrackKind.Driftwood, 9));
        }

        [Test]
        public void AKindThisBuildDoesNotKnow_Throws_ForTheShapeAndTheCell()
        {
            // Plan 16 drew an unknown kind as a feather; the feather has left the strand, so a stale kind is a mistake to hear about.
            var unknown = (WrackKind)99;
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WrackCells.For(unknown, 0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => WrackShapes.Append(new MeshBuffer(), unknown, 0.12f, 5, 0));
            foreach (int old in new[] { 2, 3, 4, 5 })   // the four kinds that left: Cuttlebone, Feather, CrabMoult, MermaidsPurse
                Assert.Throws<System.ArgumentOutOfRangeException>(() => WrackCells.For((WrackKind)old, 0), "kind " + old);
        }

        [Test]
        public void AVeryShortStick_HasItsRowsInOrder_AndNoNaN()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                var b = Make(WrackKind.Driftwood, 0.02f, seed);
                string id = "seed " + seed;
                foreach (var v in b.Vertices) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z), id);
                foreach (var n in b.Normals) { Assert.IsFalse(float.IsNaN(n.x + n.y + n.z), id); Assert.AreEqual(1f, n.magnitude, 1e-3f, id); }
                // Not the ring rule: at length 0.02 the clamped span is 0, the ten rings stand in one plane and face +-x, so the rule
                // gives about 54/126 outward (measured). See the wave report.
                // Rows run along +x: with a negative span the end rings would swap sides.
                int cols = WrackShapes.StickSides + 1;
                for (int r = 1; r < WrackShapes.StickRows; r++)
                    Assert.GreaterOrEqual(b.Vertices[r * cols].x, b.Vertices[(r - 1) * cols].x - 1e-6f, id + " row " + r);
            }
        }

        [Test]
        public void Deterministic()
        {
            foreach (var k in Kinds)
            {
                foreach (int seed in new[] { 7, 13 })   // a second seed: a frond's branching follows its seed
                {
                    var a = Make(k, 0.2f, seed, 1);
                    var b = Make(k, 0.2f, seed, 1);
                    CollectionAssert.AreEqual(a.Vertices, b.Vertices, k + " seed " + seed);
                    CollectionAssert.AreEqual(a.Normals, b.Normals, k + " seed " + seed);
                    CollectionAssert.AreEqual(a.Uv, b.Uv, k + " seed " + seed);
                    CollectionAssert.AreEqual(a.Triangles, b.Triangles, k + " seed " + seed);
                }
            }
        }

        [Test]
        public void DifferentSeedsGiveDifferentFronds()
        {
            var a = Make(WrackKind.Frond, 0.2f, 1);
            var b = Make(WrackKind.Frond, 0.2f, 2);
            CollectionAssert.AreNotEqual(a.Vertices, b.Vertices);
        }

        [Test]
        public void AppendLeavesWhatIsThereAlone()
        {
            foreach (var k in Kinds)
            {
                var alone = Make(k, 0.15f, 5);
                var buf = new MeshBuffer();
                WrackShapes.Append(buf, WrackKind.Driftwood, 0.2f, 9, 0);
                int nv = buf.Vertices.Count, nt = buf.Triangles.Count;
                var before = new List<Vector3>(buf.Vertices);
                var beforeN = new List<Vector3>(buf.Normals);
                var beforeUv = new List<Vector2>(buf.Uv);
                var beforeT = new List<int>(buf.Triangles);
                WrackShapes.Append(buf, k, 0.15f, 5, 0);
                for (int i = 0; i < nv; i++) { Assert.AreEqual(before[i], buf.Vertices[i], k.ToString()); Assert.AreEqual(beforeN[i], buf.Normals[i], k.ToString()); Assert.AreEqual(beforeUv[i], buf.Uv[i], k.ToString()); }
                for (int i = 0; i < nt; i++) Assert.AreEqual(beforeT[i], buf.Triangles[i], k.ToString());
                Assert.AreEqual(alone.Vertices.Count, buf.Vertices.Count - nv, k.ToString());
                Assert.AreEqual(alone.Triangles.Count, buf.Triangles.Count - nt, k.ToString());
                for (int i = nt; i < buf.Triangles.Count; i++) Assert.That(buf.Triangles[i] >= nv, k + " references the earlier piece");
                for (int i = 0; i < alone.Vertices.Count; i++)
                {
                    Assert.AreEqual(alone.Vertices[i], buf.Vertices[nv + i], k.ToString());
                    Assert.AreEqual(alone.Normals[i], buf.Normals[nv + i], k.ToString());
                    Assert.AreEqual(alone.Uv[i], buf.Uv[nv + i], k.ToString());
                }
                for (int i = 0; i < alone.Triangles.Count; i++) Assert.AreEqual(alone.Triangles[i] + nv, buf.Triangles[nt + i], k.ToString());
            }
        }

        [Test]
        public void AFrondIsBushyAndLight()
        {
            // 15 branches of 3 steps (180 triangles), 8 tips (16), up to 12 pairs of bladders (24 each): the strand holds up to 250 fronds under 60 000 vertices
            for (int s = 1; s <= 20; s++)
            {
                int tris = Make(WrackKind.Frond, 0.2f, s).Triangles.Count / 3;
                Assert.That(tris, Is.InRange(196, 484), "seed " + s);
            }
        }

        [Test]
        public void AFrondsVertexCountIsWhatItsConstructionGives()
        {
            // A branch is BranchSteps + 1 cross-sections of 3 vertices; the branches fork down to FrondDepth (2^(FrondDepth + 1) - 1 of them);
            // each last branch adds a tip vertex; each branch from depth 2 may add a pair of bladders (apex + 6 ring vertices each).
            int branches = (1 << (WrackShapes.FrondDepth + 1)) - 1, tips = 1 << WrackShapes.FrondDepth;
            int bladderBranches = branches - 3;   // depths 2 and 3
            int min = branches * (WrackShapes.BranchSteps + 1) * 3 + tips, max = min + bladderBranches * 2 * 7;
            for (int s = 1; s <= 20; s++)
            {
                int n = Make(WrackKind.Frond, 0.2f, s).Vertices.Count;
                Assert.That(n, Is.InRange(min, max), "seed " + s);
                Assert.AreEqual(0, (n - min) % 14, "seed " + s + ": only whole pairs of bladders");
            }
        }

        [Test]
        public void ClearEmptiesABuffer()
        {
            var b = Make(WrackKind.Driftwood, 0.1f, 1);
            b.Clear();
            Assert.AreEqual(0, b.Vertices.Count + b.Normals.Count + b.Uv.Count + b.Triangles.Count);
        }
    }
}
