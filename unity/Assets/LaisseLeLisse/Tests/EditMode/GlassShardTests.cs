using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class GlassShardTests
    {
        const int Cols = GlassShard.Segments + 1;

        static FoundShape Shard(float longest = 0.035f, float aspect = 0.7f, int corners = 4, float round = 0.4f, float thickness = 0.005f, float curve = 0.04f, int seed = 123) =>
            GlassShard.Build("Glass_Shard", longest, aspect, corners, round, thickness, curve, seed);

        // A spread of what the generator can draw, one shard each: (longest, aspect, corners, round, thickness, curve, seed).
        static readonly (float, float, int, float, float, float, int)[] Cases =
        {
            (0.035f, 0.7f, 4, 0.4f, 0.005f, 0.04f, 123),
            (0.045f, 0.95f, 5, 0.6f, 0.007f, 0.04f, 7),
            (0.025f, 0.6f, 3, 0.25f, 0.004f, 0.035f, 99),
            (0.030f, 0.8f, 4, 0.3f, 0.005f, 0f, 5),
            (0.040f, 0.55f, 3, 0.5f, 0.003f, 0f, 31),
        };

        static FoundShape Case(int i) { var c = Cases[i]; return Shard(c.Item1, c.Item2, c.Item3, c.Item4, c.Item5, c.Item6, c.Item7); }

        static (int, int, int) Weld(Vector3 v) => ((int)System.Math.Round(v.x * 1e7), (int)System.Math.Round(v.y * 1e7), (int)System.Math.Round(v.z * 1e7));

        static float Sagitta(float longest, float aspect, float curve) => curve > 0f ? curve * (1f - Mathf.Cos(0.5f * longest * aspect / curve)) : 0f;

        [Test]
        public void AShard_IsClosed([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = Case(which);
            var id = new Dictionary<(int, int, int), int>();
            int Id(int vertex)
            {
                var k = Weld(s.Vertices[vertex]);
                if (!id.TryGetValue(k, out int n)) { n = id.Count; id[k] = n; }
                return n;   // the seam's duplicate column and a pole's repeats weld to one
            }
            var edges = new Dictionary<(int, int), int>();
            for (int t = 0; t < s.Triangles.Length; t += 3)
            {
                int a = Id(s.Triangles[t]), b = Id(s.Triangles[t + 1]), c = Id(s.Triangles[t + 2]);
                Assert.That(a != b && b != c && a != c, Is.True, "no collapsed triangle, triangle " + t / 3);
                foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
                {
                    var e = p < q ? (p, q) : (q, p);
                    edges[e] = edges.TryGetValue(e, out int n) ? n + 1 : 1;
                }
            }
            foreach (var kv in edges) Assert.That(kv.Value, Is.EqualTo(2), "edge " + kv.Key + " of case " + which);
        }

        [Test]
        public void AShard_IsThin([Values(0, 1, 2, 3, 4)] int which)
        {
            var c = Cases[which];
            var s = Case(which);
            float sag = Sagitta(c.Item1, c.Item2, c.Item6);
            Assert.That(s.Size.y, Is.GreaterThanOrEqualTo(c.Item5 - 1e-6f), "at least the wall");
            Assert.That(s.Size.y, Is.LessThanOrEqualTo(c.Item5 + sag + 1e-5f), "at most the wall and the bend");
            Assert.That(s.Size.y, Is.LessThan(0.4f * Mathf.Min(s.Size.x, s.Size.z)), "thin along y: " + s.Size);
        }

        [Test]
        public void ItsLongestSide_IsWhatWasAsked([Values(0, 1, 2, 3, 4)] int which)
        {
            var c = Cases[which];
            var s = Case(which);
            Assert.That(Mathf.Max(s.Size.x, s.Size.z), Is.EqualTo(c.Item1).Within(0.05f * c.Item1));
            Assert.That(s.Size.x, Is.EqualTo(c.Item1).Within(0.05f * c.Item1), "the long side lies along x");
            if (c.Item6 <= 0f) Assert.That(s.Size.z, Is.EqualTo(c.Item1 * c.Item2).Within(0.05f * c.Item1 * c.Item2), "flat: the other side is longest * aspect");
        }

        [Test]
        public void Normals_PointOutward([Values(0, 1, 2, 3, 4)] int which)
        {
            var s = Case(which);
            int rows = GlassShard.Rows, sheet = GlassShard.SheetRings, rim = GlassShard.RimRows;
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < Cols; i++)
                {
                    var n = s.Normals[r * Cols + i];
                    Assert.That(n.magnitude, Is.EqualTo(1f).Within(1e-3f));
                    Assert.That(float.IsFinite(n.x + n.y + n.z), Is.True);
                }
            int up = 0, down = 0, outward = 0;
            for (int i = 0; i < Cols; i++)
            {
                for (int r = 0; r < sheet; r++) if (s.Normals[r * Cols + i].y > 0f) up++;
                for (int r = sheet + rim; r < rows; r++) if (s.Normals[r * Cols + i].y < 0f) down++;
            }
            Assert.That(up, Is.GreaterThanOrEqualTo(0.95f * Cols * sheet), "the top sheet faces up");
            Assert.That(down, Is.GreaterThanOrEqualTo(0.95f * Cols * sheet), "the underside faces down");
            // the rim's equator: its normal leans away from the middle of the rim
            int eq = (sheet + rim / 2) * Cols;
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < Cols - 1; i++) mid += s.Vertices[eq + i];
            mid /= Cols - 1;
            for (int i = 0; i < Cols - 1; i++)
            {
                Vector3 flat = s.Vertices[eq + i] - mid; flat.y = 0f;
                Vector3 n = s.Normals[eq + i]; n.y = 0f;
                if (Vector3.Dot(flat, n) > 0f) outward++;
            }
            Assert.That(outward, Is.GreaterThanOrEqualTo(0.9f * (Cols - 1)), "the rim faces out");
        }

        [Test]
        public void NoBlendShape_ShowsItsTop_RestsOnItsHalfThickness([Values(0, 3)] int which)
        {
            var s = Case(which);
            Assert.That(s.SmoothDeltaVertices, Is.Null);
            Assert.That(s.SmoothDeltaNormals, Is.Null);
            Assert.That(s.ShowsItsTop, Is.True);
            Assert.That(s.RestOffset, Is.EqualTo(0.5f * s.Size.y).Within(1e-7f));
            Assert.That(s.Vertices.Length, Is.EqualTo(Cols * GlassShard.Rows));
            Assert.That(s.Uv.Length, Is.EqualTo(s.Vertices.Length));
            foreach (var uv in s.Uv) { Assert.That(uv.x, Is.InRange(0f, 1f)); Assert.That(uv.y, Is.InRange(0f, 1f)); }
            for (int r = 0; r < GlassShard.Rows; r++)
            {
                Assert.That(s.Uv[r * Cols].x, Is.EqualTo(0f)); Assert.That(s.Uv[r * Cols + Cols - 1].x, Is.EqualTo(1f));
                Assert.That(s.Vertices[r * Cols], Is.EqualTo(s.Vertices[r * Cols + Cols - 1]), "the seam repeats its first column, row " + r);
            }
        }

        [Test]
        public void Flat_WhenTheCurveIsZero()
        {
            var s = Shard(curve: 0f, thickness: 0.005f);
            Assert.That(s.Size.y, Is.EqualTo(0.005f).Within(1e-6f));
            for (int r = 0; r < GlassShard.SheetRings; r++)
                for (int i = 0; i < Cols; i++)
                    Assert.That(s.Vertices[r * Cols + i].y, Is.EqualTo(0.0025f).Within(1e-6f), "the top sheet is level, row " + r);
        }

        [Test]
        public void Curved_IsBentByTheSagitta()
        {
            var flat = Shard(curve: 0f);
            var bent = Shard(curve: 0.035f);
            float sag = Sagitta(0.035f, 0.7f, 0.035f);
            Assert.That(sag, Is.GreaterThan(0.001f), "a bend worth testing");
            // the lowest point is the underside's rim, one wall inside the outline, so a little under the sagitta of the outline itself
            Assert.That(bent.Size.y - flat.Size.y, Is.InRange(0.5f * sag, sag + 1e-5f));
            Assert.That(bent.Size.x, Is.EqualTo(flat.Size.x).Within(1e-6f), "bent about the long axis: the length stays");
            Assert.That(bent.Size.z, Is.LessThan(flat.Size.z), "the width is an arc seen from above");
        }

        [Test]
        public void Build_IsDeterministic_AndTheSeedMovesTheOutline()
        {
            var a = Shard(); var b = Shard(); var other = Shard(seed: 124);
            CollectionAssert.AreEqual(a.Vertices, b.Vertices);
            CollectionAssert.AreEqual(a.Normals, b.Normals);
            CollectionAssert.AreEqual(a.Triangles, b.Triangles);
            CollectionAssert.AreNotEqual(a.Vertices, other.Vertices);
        }

        [Test]
        public void TheCorners_ChangeTheOutline()
        {
            var three = Shard(corners: 3); var five = Shard(corners: 5);
            CollectionAssert.AreNotEqual(three.Vertices, five.Vertices);
            // more rounding pulls the outline's farthest and nearest points closer
            float Spread(FoundShape s)
            {
                int eq = (GlassShard.SheetRings + GlassShard.RimRows / 2) * Cols;
                float lo = float.MaxValue, hi = 0f;
                for (int i = 0; i < Cols - 1; i++) { var p = new Vector2(s.Vertices[eq + i].x, s.Vertices[eq + i].z); float d = p.magnitude; lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
                return hi / lo;
            }
            Assert.That(Spread(Shard(corners: 3, round: 0.6f)), Is.LessThan(Spread(Shard(corners: 3, round: 0.1f))));
        }

        // ---- Sweeps over the draw space (fix round 1): a spike, a notch or a fold must show.

        // One shard drawn the way the generator draws, thickness capped at 0.3 of the width (the generator's cap).
        static FoundShape Drawn(int seed, bool flat, out float h)
        {
            var rng = new System.Random(seed);
            float longest = Mathf.Lerp(0.018f, 0.045f, (float)rng.NextDouble());
            float aspect = Mathf.Lerp(0.55f, 0.95f, (float)rng.NextDouble());
            int corners = 3 + rng.Next(3);
            float round = Mathf.Lerp(0.25f, 0.6f, (float)rng.NextDouble());
            float thickness = Mathf.Min(Mathf.Lerp(0.003f, 0.007f, (float)rng.NextDouble()), 0.3f * longest * aspect);
            float curve = flat ? 0f : Mathf.Lerp(0.030f, 0.045f, (float)rng.NextDouble());
            h = 0.5f * thickness;
            return GlassShard.Build("Glass_Shard", longest, aspect, corners, round, thickness, curve, rng.Next());
        }

        [Test]
        public void TheRawOutline_StaysBetweenItsCorners_AndHasNoJump()
        {
            for (int corners = 3; corners <= 5; corners++)
                for (int seed = 1; seed <= 500; seed++)
                {
                    var r = GlassShard.RawOutline(corners, seed, out _);
                    string why = corners + " corners, seed " + seed;
                    for (int i = 0; i < r.Length; i++)
                    {
                        Assert.That(r[i], Is.InRange(0.15f, 1.0001f), why + ": column " + i);
                        float next = r[(i + 1) % r.Length];   // including the wrap pair (63, 0)
                        Assert.That(Mathf.Abs(r[i] - next), Is.LessThan(0.5f), why + ": columns " + i + " and " + (i + 1) % r.Length);
                    }
                }
        }

        [Test]
        public void TheEquator_HasNoSpike_AcrossTheDrawSpace()
        {
            int eq = (GlassShard.SheetRings + GlassShard.RimRows / 2) * Cols;
            for (int seed = 1; seed <= 300; seed++)
            {
                var s = Drawn(seed, false, out _);
                float perimeter = 0f;
                var gaps = new float[GlassShard.Segments];
                for (int i = 0; i < GlassShard.Segments; i++)
                {
                    var a = s.Vertices[eq + i]; var b = s.Vertices[eq + i + 1];
                    gaps[i] = new Vector2(b.x - a.x, b.z - a.z).magnitude;   // column 63 to the seam column, which is column 0
                    perimeter += gaps[i];
                }
                float mean = perimeter / GlassShard.Segments;
                for (int i = 0; i < gaps.Length; i++) Assert.That(gaps[i], Is.LessThan(4f * mean), "seed " + seed + " columns " + i + " to " + (i + 1) % GlassShard.Segments);
            }
        }

        [Test]
        public void TheRim_NeverLeavesTheOutline_NorCollapsesOnThePole()
        {
            int top = 0, rimTop = GlassShard.SheetRings * Cols, eq = (GlassShard.SheetRings + GlassShard.RimRows / 2) * Cols;
            for (int seed = 1; seed <= 300; seed++)
            {
                var s = Drawn(seed, true, out float h);
                var pole = s.Vertices[top];
                for (int i = 0; i < GlassShard.Segments; i++)
                {
                    float dTop = new Vector2(s.Vertices[rimTop + i].x - pole.x, s.Vertices[rimTop + i].z - pole.z).magnitude;
                    float dEq = new Vector2(s.Vertices[eq + i].x - pole.x, s.Vertices[eq + i].z - pole.z).magnitude;
                    string why = "seed " + seed + " column " + i;
                    Assert.That(dTop, Is.GreaterThan(1e-6f), why + ": the sheet reaches the rim (the outline is at least a wall from the pole)");
                    Assert.That(dEq - dTop, Is.EqualTo(h).Within(1e-5f), why + ": the rim's equator is one half wall beyond the sheet");
                }
            }
        }

        [Test]
        public void ThePlanView_KeepsOneWindingAlongEveryRing([Values(true, false)] bool flat)
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var s = Drawn(seed, flat, out _);
                for (int row = 0; row < GlassShard.Rows - 1; row++)
                {
                    int sign = 0;
                    for (int i = 0; i < GlassShard.Segments; i++)
                    {
                        Vector3 a = s.Vertices[row * Cols + i], b = s.Vertices[row * Cols + i + 1], c = s.Vertices[(row + 1) * Cols + i];
                        float cross = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                        if (Mathf.Abs(cross) < 1e-12f) continue;   // a pole's collapsed cell
                        int sg = cross > 0f ? 1 : -1;
                        if (sign == 0) sign = sg;
                        Assert.That(sg, Is.EqualTo(sign), "seed " + seed + " row " + row + " column " + i + ": the cell folds");
                    }
                }
            }
        }

        // By eye, 2026-11-18: the face's outer sixth shared one latitude with the rim's first row, so one row of texels was
        // smeared along every radius there (streaks toward the edge). One radius, one latitude: v falls at every ring, from
        // the pole over the rim to the other pole, and the face ends where the bake says the rim begins.
        [Test]
        public void EveryRing_HasItsOwnLatitude([Values(0, 2, 4)] int which)
        {
            var s = Case(which);
            for (int col = 0; col < Cols; col += 8)
                for (int r = 0; r + 1 < GlassShard.Rows; r++)
                    Assert.That(s.Uv[(r + 1) * Cols + col].y, Is.LessThan(s.Uv[r * Cols + col].y - 1e-4f), "ring " + r + " to " + (r + 1) + ", column " + col);
            float rimV = 0.5f + GlassTextures.RimLatitude / Mathf.PI;
            Assert.That(s.Uv[GlassShard.SheetRings * Cols].y, Is.EqualTo(rimV).Within(1e-5f), "the rim's first row is at the latitude where the bake's faces end");
        }
    }
}
