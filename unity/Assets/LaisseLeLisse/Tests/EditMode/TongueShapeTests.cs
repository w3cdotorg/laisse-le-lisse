using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    [TestFixture]
    public class TongueShapeTests
    {
        // Plan 27. The resting form, lengths in metres. The front does not stretch with Length: every position below is millimetres from the tip.
        static float T(float mmFromTip) => 1f - mmFromTip * 0.001f / TongueShape.Length;
        static float Mm(float t) => (1f - t) * TongueShape.Length * 1000f;

        [Test]
        public void Constants_AreThePlansOnes()
        {
            Assert.That(TongueShape.Length, Is.EqualTo(0.16f));   // 12 cm let the root's open end into the frame at the top of a big stone (2026-11-24)
            Assert.That(TongueShape.Bones, Is.EqualTo(26));
            Assert.That(TongueShape.Rings, Is.EqualTo(80));
            Assert.That(TongueShape.Segments, Is.EqualTo(32));
            Assert.That(TongueShape.WidestHalfWidth, Is.EqualTo(0.022f));   // 4.4 cm: a tongue put out is narrower than at rest (5 cm read too wide beside the thumb, 2026-11-24)
        }

        [Test]
        public void HalfWidth_WidestIs25mm_Between25And40mmFromTheTip()
        {
            float best = 0f, bestMm = 0f;
            for (float t = 0f; t <= 1f; t += 0.005f)
            {
                float w = TongueShape.HalfWidth(t);
                if (w > best) { best = w; bestMm = Mm(t); }
            }
            Assert.That(best, Is.EqualTo(TongueShape.WidestHalfWidth).Within(2e-5f), "4.4 cm wide");
            Assert.That(bestMm, Is.InRange(25f - 0.7f, 40f + 0.7f), "the widest, in mm from the tip (the scan's step is 0.6 mm)");
            Assert.That(TongueShape.HalfWidthAt(0.030f), Is.EqualTo(TongueShape.WidestHalfWidth).Within(1e-6f));
        }

        [Test]
        public void HalfWidth_BehindTheWidest_EasesTo09AndStaysThere()
        {
            float W = TongueShape.WidestHalfWidth;
            Assert.That(TongueShape.HalfWidthAt(0.060f), Is.EqualTo(0.9f * W).Within(1e-5f));
            Assert.That(TongueShape.HalfWidth(0f), Is.EqualTo(0.9f * W).Within(1e-5f), "the root");
            for (float mm = 60f; mm <= 120f; mm += 1f)
                Assert.That(TongueShape.HalfWidthAt(mm * 0.001f), Is.EqualTo(0.9f * W).Within(1e-5f), mm + " mm");
            // smooth: no step bigger than a hair between neighbours 0.5 mm apart
            for (float mm = 30f; mm < 60f; mm += 0.5f)
                Assert.That(Mathf.Abs(TongueShape.HalfWidthAt((mm + 0.5f) * 0.001f) - TongueShape.HalfWidthAt(mm * 0.001f)), Is.LessThan(0.0003f), mm + " mm");
        }

        [Test]
        public void HalfWidth_TheTipIsBroadAndRound()
        {
            float W = TongueShape.WidestHalfWidth;
            Assert.That(TongueShape.HalfWidth(T(15f)), Is.GreaterThanOrEqualTo(0.8f * W), "15 mm from the end");
            Assert.That(TongueShape.HalfWidth(T(5f)), Is.GreaterThanOrEqualTo(0.5f * W), "5 mm from the end");
            Assert.That(TongueShape.HalfWidth(1f), Is.EqualTo(0f), "exactly 0 at the tip");
            Assert.That(TongueShape.HalfWidth(T(0.5f)), Is.GreaterThan(0f));
        }

        [Test]
        public void HalfWidth_FallsMonotonicallyFromTheWidestToTheTip_NeverNegative_Continuous()
        {
            float prev = TongueShape.HalfWidthAt(0.030f);
            for (float mm = 30f; mm >= 0f; mm -= 0.25f)
            {
                float w = TongueShape.HalfWidthAt(mm * 0.001f);
                Assert.That(w, Is.LessThanOrEqualTo(prev + 1e-7f), mm + " mm");
                Assert.That(w, Is.GreaterThanOrEqualTo(0f));
                prev = w;
            }
            // continuity over the whole length (0.1 mm steps: the steepest is the round tip, about 0.0016 per step)
            float last = TongueShape.HalfWidthAt(0f);
            for (float mm = 0.1f; mm <= 120f; mm += 0.1f)
            {
                float w = TongueShape.HalfWidthAt(mm * 0.001f);
                Assert.That(Mathf.Abs(w - last), Is.LessThan(0.003f), mm + " mm");
                last = w;
            }
        }

        [Test]
        public void HalfThickness_RootBladeAndTip()
        {
            Assert.That(TongueShape.HalfThickness(0f), Is.EqualTo(0.010f).Within(1e-6f), "root");
            Assert.That(TongueShape.HalfThicknessAt(0.060f), Is.EqualTo(0.010f).Within(1e-6f));
            Assert.That(TongueShape.HalfThickness(T(45f)), Is.EqualTo(0.009f).Within(0.0003f));
            Assert.That(TongueShape.HalfThickness(T(10f)), Is.EqualTo(0.0035f).Within(0.0003f));
            Assert.That(TongueShape.HalfThickness(1f), Is.EqualTo(0f), "exactly 0 at the tip");
            Assert.That(TongueShape.HalfThickness(T(2f)), Is.GreaterThanOrEqualTo(0.0015f), "rounded end, not a wedge");
        }

        [Test]
        public void HalfThickness_NonIncreasingFrom45mmToTheTip_AndNeverNegative()
        {
            float prev = TongueShape.HalfThicknessAt(0.045f);
            for (float mm = 45f; mm >= 0f; mm -= 0.25f)
            {
                float h = TongueShape.HalfThicknessAt(mm * 0.001f);
                Assert.That(h, Is.LessThanOrEqualTo(prev + 1e-7f), mm + " mm");
                Assert.That(h, Is.GreaterThanOrEqualTo(0f));
                prev = h;
            }
        }

        [Test]
        public void Section_KeepsTheArea_AndClampsTheSpread()
        {
            foreach (float spread in new[] { 0.8f, 1f, 1.2f, 1.4f })
                foreach (float t in new[] { 0.3f, 0.6f, 0.9f })
                {
                    TongueShape.Section(t, spread, out float hw, out float ht);
                    Assert.That(hw * ht, Is.EqualTo(TongueShape.HalfWidth(t) * TongueShape.HalfThickness(t)).Within(1e-9f), "spread " + spread + " t " + t);
                    Assert.That(hw, Is.EqualTo(TongueShape.HalfWidth(t) * spread).Within(1e-7f));
                }
            TongueShape.Section(0.6f, 5f, out float w2, out float h2);
            Assert.That(w2, Is.EqualTo(TongueShape.HalfWidth(0.6f) * 2f).Within(1e-7f), "spread clamped to 2");
            Assert.That(h2, Is.EqualTo(TongueShape.HalfThickness(0.6f) / 2f).Within(1e-7f));
            TongueShape.Section(0.6f, 0.1f, out w2, out h2);
            Assert.That(w2, Is.EqualTo(TongueShape.HalfWidth(0.6f) * 0.5f).Within(1e-7f), "spread clamped to 0.5");
        }

        [Test]
        public void Groove_DeepestOnTheMidline_FadesToTheTip()
        {
            Assert.That(TongueShape.Groove(0.3f, 0f), Is.EqualTo(0.002f).Within(1e-7f));
            Assert.That(TongueShape.GrooveAt(0.036f, 0f), Is.EqualTo(0.002f).Within(1e-7f), "36 mm from the tip: full");
            Assert.That(TongueShape.GrooveAt(0.100f, 0f), Is.EqualTo(0.002f).Within(1e-7f));
            Assert.That(TongueShape.GrooveAt(0.018f, 0f), Is.EqualTo(0f).Within(1e-9f), "18 mm from the tip: gone");
            Assert.That(TongueShape.Groove(T(10f), 0f), Is.EqualTo(0f));
            Assert.That(TongueShape.Groove(T(0f), 0f), Is.EqualTo(0f));
            float mid = TongueShape.GrooveAt(0.027f, 0f);
            Assert.That(mid, Is.EqualTo(0.001f).Within(0.0002f), "halfway (27 mm): about half of 2 mm");
            float prev = 0f;
            for (float mm = 0f; mm <= 60f; mm += 0.5f)
            {
                float g = TongueShape.GrooveAt(mm * 0.001f, 0f);
                Assert.That(g, Is.GreaterThanOrEqualTo(prev - 1e-9f), mm + " mm");
                prev = g;
            }
            float across = 0f;
            foreach (float x in new[] { 0f, 0.05f, 0.12f, 0.3f, 0.6f, 0.99f })
            {
                float g = TongueShape.Groove(0.3f, x);
                Assert.That(g, Is.LessThanOrEqualTo(across == 0f ? 0.002f + 1e-7f : across + 1e-9f), "x " + x);
                across = g;
            }
            Assert.That(TongueShape.Groove(0.3f, 0.2f), Is.EqualTo(0.002f * Mathf.Exp(-0.5f)).Within(1e-7f), "gaussian of sigma 0.2");
        }

        [Test]
        public void Groove_ZeroAtTheEdges_Symmetric_NeverNegative()
        {
            Assert.That(TongueShape.Groove(0.3f, 1f), Is.EqualTo(0f));
            Assert.That(TongueShape.Groove(0.3f, -1f), Is.EqualTo(0f));
            Assert.That(TongueShape.Groove(0.3f, 1.5f), Is.EqualTo(0f));
            for (float x = -1f; x <= 1f; x += 0.05f)
                for (float t = 0f; t <= 1f; t += 0.1f)
                {
                    Assert.That(TongueShape.Groove(t, x), Is.EqualTo(TongueShape.Groove(t, -x)).Within(1e-9f));
                    Assert.That(TongueShape.Groove(t, x), Is.GreaterThanOrEqualTo(0f));
                }
        }

        [Test]
        public void SectionPoint_TopIsLoweredByTheGroove_UndersideIsFlatter_EdgeIsTheWidth()
        {
            float t = 0.4f;
            TongueShape.Section(t, 1f, out float hw, out float ht);
            var top = TongueShape.SectionPoint(t, Mathf.PI * 0.5f, 1f);
            Assert.That(top.y, Is.EqualTo(ht - TongueShape.Groove(t, 0f)).Within(1e-5f));
            Assert.That(ht - top.y, Is.EqualTo(0.002f).Within(1e-5f), "the groove's depth at t 0.4");
            Assert.That(top.x, Is.EqualTo(0f).Within(1e-4f));
            var under = TongueShape.SectionPoint(t, Mathf.PI * 1.5f, 1f);
            Assert.That(under.y, Is.EqualTo(-0.8f * ht).Within(1e-6f));
            var right = TongueShape.SectionPoint(t, 0f, 1f);
            Assert.That(right.x, Is.EqualTo(hw).Within(1e-6f));
            Assert.That(right.y, Is.EqualTo(0f).Within(1e-6f));
            var left = TongueShape.SectionPoint(t, Mathf.PI, 1f);
            Assert.That(left.x, Is.EqualTo(-hw).Within(1e-6f));
            // spread widens and flattens
            var wide = TongueShape.SectionPoint(t, 0f, 1.4f);
            Assert.That(wide.x, Is.EqualTo(hw * 1.4f).Within(1e-6f));
            // a superellipse of exponent 2.3 is fuller than an ellipse: at 45 degrees it lies outside the ellipse
            var d = TongueShape.SectionPoint(0.2f, Mathf.PI * 1.25f, 1f);   // underside diagonal, no groove there
            TongueShape.Section(0.2f, 1f, out float hw2, out float ht2);
            float e = (d.x / hw2) * (d.x / hw2) + (d.y / (0.8f * ht2)) * (d.y / (0.8f * ht2));
            Assert.That(e, Is.GreaterThan(1.02f));
        }

        // ---- the mesh

        static int Nearest(Mesh m, float z)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < m.vertices.Length; i++) { float d = Mathf.Abs(m.vertices[i].z - z); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        [Test]
        public void Build_VertexCount_Finite_Bounds_UV()
        {
            var m = TongueShape.Build();
            try
            {
                Assert.That(m.name, Is.EqualTo("Tongue"));
                Assert.That(m.vertexCount, Is.EqualTo((TongueShape.Rings + 1) * (TongueShape.Segments + 1)));
                Assert.That(m.triangles.Length, Is.EqualTo(TongueShape.Rings * TongueShape.Segments * 6));
                foreach (var v in m.vertices) Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z), Is.True);
                var b = m.bounds;
                Assert.That(b.size.x, Is.EqualTo(0.044f).Within(0.002f));
                Assert.That(b.size.y, Is.EqualTo(0.018f).Within(0.002f), "top to underside: 0.010 + 0.008");
                Assert.That(b.size.z, Is.EqualTo(0.16f).Within(0.002f));
                Assert.That(b.min.z, Is.EqualTo(0f).Within(1e-5f), "the root at z 0");
                Assert.That(b.max.z, Is.EqualTo(TongueShape.Length).Within(1e-5f), "the tip at z Length");
                foreach (var uv in m.uv) { Assert.That(uv.x, Is.InRange(0f, 1f)); Assert.That(uv.y, Is.InRange(0f, 1f)); }
                Assert.That(m.uv[0], Is.EqualTo(new Vector2(0f, 0f)));
                Assert.That(m.uv[m.uv.Length - 1].y, Is.EqualTo(1f).Within(1e-6f));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Build_BindPoses_OnePerBone_SpacedAlongZ()
        {
            var m = TongueShape.Build();
            try
            {
                Assert.That(m.bindposes.Length, Is.EqualTo(TongueShape.Bones));
                float spacing = TongueShape.Length / TongueShape.Bones;
                for (int i = 0; i < TongueShape.Bones; i++)
                {
                    var p = m.bindposes[i].MultiplyPoint3x4(Vector3.zero);
                    Assert.That(p.x, Is.EqualTo(0f).Within(1e-7f));
                    Assert.That(p.y, Is.EqualTo(0f).Within(1e-7f));
                    Assert.That(p.z, Is.EqualTo(-i * spacing).Within(1e-6f), "bone " + i);
                }
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Build_TheTipsPoint_LooksAlongTheTongue()
        {
            // The last ring closes to a point: left to RecalculateNormals each of its vertices took one face's normal and the
            // last 2 mm shaded as a fan of 32 faces (review, 2026-11-24).
            var m = TongueShape.Build();
            try
            {
                var normals = m.normals; int per = TongueShape.Segments + 1, first = TongueShape.Rings * per;
                for (int s = 0; s < per; s++) Assert.That((normals[first + s] - Vector3.forward).magnitude, Is.LessThan(1e-4f), "segment " + s);
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Build_Weights_SumToOne_ValidBones_HalfAndHalfBetweenBones()
        {
            var m = TongueShape.Build();
            try
            {
                var w = m.boneWeights;
                Assert.That(w.Length, Is.EqualTo(m.vertexCount));
                for (int i = 0; i < w.Length; i++)
                {
                    Assert.That(w[i].weight0 + w[i].weight1, Is.EqualTo(1f).Within(1e-5f), "vertex " + i);
                    Assert.That(w[i].boneIndex0, Is.InRange(0, TongueShape.Bones - 1));
                    Assert.That(w[i].boneIndex1, Is.InRange(0, TongueShape.Bones - 1));
                    Assert.That(w[i].weight0, Is.GreaterThanOrEqualTo(0f)); Assert.That(w[i].weight1, Is.GreaterThanOrEqualTo(0f));
                }
                float spacing = TongueShape.Length / TongueShape.Bones;
                int v = Nearest(m, 2.5f * spacing);
                float share = m.vertices[v].z / spacing - 2f;   // how far the vertex is from bone 2 toward bone 3 (the rings do not fall on half spacings)
                Assert.That(share, Is.InRange(0.3f, 0.7f), "a ring near the middle of the two bones");
                Assert.That(w[v].weight0, Is.EqualTo(1f - share).Within(0.01f));
                Assert.That(w[v].weight1, Is.EqualTo(share).Within(0.01f));
                Assert.That(w[v].boneIndex0, Is.EqualTo(2)); Assert.That(w[v].boneIndex1, Is.EqualTo(3));
                // a vertex on a bone's own z belongs to it alone
                int onBone = Nearest(m, 13f * spacing);   // bone 13 stands at half the length, where a ring falls
                Assert.That(m.vertices[onBone].z, Is.EqualTo(13f * spacing).Within(1e-5f));
                float mine = w[onBone].boneIndex0 == 13 ? w[onBone].weight0 : w[onBone].weight1;
                Assert.That(mine, Is.EqualTo(1f).Within(0.01f));
                // beyond the last bone's origin: the last bone alone (the tip vertex)
                int tip = Nearest(m, TongueShape.Length);
                Assert.That(w[tip].boneIndex0, Is.EqualTo(TongueShape.Bones - 1));
                Assert.That(w[tip].weight0, Is.EqualTo(1f).Within(1e-5f));
                // the root vertex: bone 0 alone
                Assert.That(w[0].boneIndex0, Is.EqualTo(0)); Assert.That(w[0].weight0, Is.EqualTo(1f).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Build_Normals_AreUnit_PointOutward_SeamAgrees()
        {
            var m = TongueShape.Build();
            try
            {
                int S = TongueShape.Segments + 1;
                for (int r = 2; r <= TongueShape.Rings - 3; r++)
                    for (int s = 0; s < S; s++)
                    {
                        int i = r * S + s;
                        var n = m.normals[i]; var p = m.vertices[i];
                        Assert.That(n.magnitude, Is.EqualTo(1f).Within(1e-3f), "ring " + r + " seg " + s);
                        Assert.That(n.x * p.x + n.y * p.y, Is.GreaterThan(0f), "outward: ring " + r + " seg " + s);
                    }
                for (int r = 0; r <= TongueShape.Rings; r++)
                {
                    var a = m.normals[r * S]; var b = m.normals[r * S + S - 1];
                    Assert.That((a - b).magnitude, Is.LessThan(1e-4f), "seam of ring " + r);
                }
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Build_NoDegenerateTriangleAmongRings1ToRingsMinus2()
        {
            var m = TongueShape.Build();
            try
            {
                int S = TongueShape.Segments + 1, tris = m.triangles.Length / 3;
                for (int k = 0; k < tris; k++)
                {
                    int a = m.triangles[k * 3], b = m.triangles[k * 3 + 1], c = m.triangles[k * 3 + 2];
                    int rmin = Mathf.Min(a / S, Mathf.Min(b / S, c / S)), rmax = Mathf.Max(a / S, Mathf.Max(b / S, c / S));
                    if (rmin < 1 || rmax > TongueShape.Rings - 2) continue;
                    var area = Vector3.Cross(m.vertices[b] - m.vertices[a], m.vertices[c] - m.vertices[a]).magnitude * 0.5f;
                    Assert.That(area, Is.GreaterThan(1e-9f), "triangle " + k);
                }
            }
            finally { Object.DestroyImmediate(m); }
        }
    }
}
