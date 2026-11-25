using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShellPodTests
    {
        const int Cols = ShellPod.Segments + 1;
        const int Rows = ShellPod.Rings + 1;
        const float Groove = 1.5f * Mathf.PI;   // the underside's midline, as an angle round the long axis

        static PodParams Cowrie() => new PodParams
        {
            Length = 0.02f, WidthRatio = 0.75f, HeightRatio = 0.65f, Flat = 0.45f, Slit = 0.25f, SlitWidth = 0.22f,
        };

        static float Phi(int i) => 2f * Mathf.PI * i / ShellPod.Segments;

        // y of the equator row (s = 1) at column i, straight from the brief's formula, before the shape is centred.
        static float EquatorY(PodParams p, int i)
        {
            float h = 0.5f * p.Length * p.HeightRatio, phi = Phi(i), uy = Mathf.Sin(phi);
            float y = h * uy;
            if (uy < 0f) y *= 1f - p.Flat;
            float d = Mathf.Abs(phi - Groove);
            return y + p.Slit * h * (1f - p.Flat) * Mathf.Exp(-(d / p.SlitWidth) * (d / p.SlitWidth));
        }

        [Test]
        public void Build_IsDeterministic()
        {
            // the seed is unused: two seeds give the same arrays
            var a = ShellPod.Build(Cowrie(), 7);
            var b = ShellPod.Build(Cowrie(), 8);
            CollectionAssert.AreEqual(a.Vertices, b.Vertices);
            CollectionAssert.AreEqual(a.Normals, b.Normals);
            CollectionAssert.AreEqual(a.Uv, b.Uv);
            CollectionAssert.AreEqual(a.Triangles, b.Triangles);
        }

        [Test]
        public void Build_Counts_NamesAndFlags()
        {
            var s = ShellPod.Build(Cowrie(), 3);
            Assert.That(s.Name, Is.EqualTo("Shell_Pod"));
            Assert.That(s.Vertices.Length, Is.EqualTo(Cols * Rows));
            Assert.That(s.Normals.Length, Is.EqualTo(s.Vertices.Length));
            Assert.That(s.Uv.Length, Is.EqualTo(s.Vertices.Length));
            Assert.That(s.Triangles.Length / 3, Is.EqualTo(2 * ShellPod.Segments * (ShellPod.Rings - 1)));
            Assert.That(s.ShowsItsTop, Is.True, "its back is shown, like any shell's (ruling of the look pass, 2026-11-11)");
            Assert.That(s.SmoothDeltaVertices, Is.Null);
            foreach (int t in s.Triangles) Assert.That(t, Is.InRange(0, s.Vertices.Length - 1));
        }

        [Test]
        public void Build_SizeFollowsTheFormula()
        {
            var p = Cowrie();
            // top: the back's crest, h. bottom: the lowest column of the equator row, which is one of the lips beside the groove.
            float h = 0.5f * p.Length * p.HeightRatio;
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            for (int i = 0; i < Cols; i++) { float y = EquatorY(p, i); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            Assert.That(hi, Is.EqualTo(h).Within(1e-7f));
            var s = ShellPod.Build(p, 3);
            Assert.That(s.Size.x, Is.EqualTo(p.Length).Within(1e-6f));
            Assert.That(s.Size.y, Is.EqualTo(hi - lo).Within(1e-6f));
            Assert.That(s.Size.z, Is.EqualTo(p.Length * p.WidthRatio).Within(1e-6f));
            Assert.That(s.RestOffset, Is.EqualTo(s.Size.y / 2f).Within(1e-7f));
        }

        [Test]
        public void Build_UvsCoverTheSphereAndCloseAtTheSeam()
        {
            var s = ShellPod.Build(Cowrie(), 3);
            foreach (var uv in s.Uv)
            {
                Assert.That(uv.x, Is.InRange(0f, 1f));
                Assert.That(uv.y, Is.InRange(0f, 1f));
            }
            for (int r = 0; r < Rows; r++)
            {
                Assert.That(s.Uv[r * Cols].x, Is.EqualTo(0f), "first column, row " + r);
                Assert.That(s.Uv[r * Cols + Cols - 1].x, Is.EqualTo(1f), "seam column, row " + r);
            }
            for (int i = 0; i < Cols; i++)
            {
                Assert.That(s.Uv[i].y, Is.EqualTo(0f).Within(1e-6f), "first pole row, column " + i);
                Assert.That(s.Uv[(Rows - 1) * Cols + i].y, Is.EqualTo(1f).Within(1e-6f), "last pole row, column " + i);
            }
        }

        [Test]
        public void ANoWidthSlit_IsTheUngroovedOvoid_NotNaN()
        {
            var plain = Cowrie(); plain.Slit = 0f;
            var noWidth = Cowrie(); noWidth.SlitWidth = 0f;
            var a = ShellPod.Build(plain, 3);
            var b = ShellPod.Build(noWidth, 3);
            foreach (var v in b.Vertices) Assert.That(float.IsFinite(v.x + v.y + v.z), Is.True, "NaN vertex");
            foreach (var n in b.Normals) Assert.That(float.IsFinite(n.x + n.y + n.z), Is.True, "NaN normal");
            CollectionAssert.AreEqual(a.Vertices, b.Vertices);
            CollectionAssert.AreEqual(a.Normals, b.Normals);
            Assert.That(a.Size, Is.EqualTo(b.Size));
        }

        [Test]
        public void Build_NormalsAreUnitFiniteAndPointOutward()
        {
            var p = Cowrie();
            var s = ShellPod.Build(p, 3);
            int checkedOutward = 0;
            for (int r = 0; r < Rows; r++)
            {
                for (int i = 0; i < Cols; i++)
                {
                    int k = r * Cols + i;
                    var n = s.Normals[k];
                    Assert.That(float.IsFinite(n.x) && float.IsFinite(n.y) && float.IsFinite(n.z), Is.True, "normal " + k);
                    Assert.That(n.magnitude, Is.EqualTo(1f).Within(1e-3f), "normal length " + k);
                    if (Mathf.Abs(Phi(i) - Groove) <= 3f * p.SlitWidth) continue;   // in the groove the surface turns back on itself
                    Assert.That(Vector3.Dot(n, s.Vertices[k]), Is.GreaterThan(0f), "row " + r + " column " + i);
                    checkedOutward++;
                }
            }
            Assert.That(checkedOutward, Is.GreaterThan(Cols * Rows / 2));
        }

        [Test]
        public void Build_GrooveIsHigherThanItsLips()
        {
            var s = ShellPod.Build(Cowrie(), 3);
            int mid = ShellPod.Rings / 2 * Cols;
            int iGroove = ShellPod.Segments * 3 / 4;
            float yGroove = s.Vertices[mid + iGroove].y;
            Assert.That(yGroove, Is.GreaterThan(s.Vertices[mid + iGroove - 4].y));
            Assert.That(yGroove, Is.GreaterThan(s.Vertices[mid + iGroove + 4].y));
        }

        [Test]
        public void Build_PolesAndSeamAreClosed()
        {
            var s = ShellPod.Build(Cowrie(), 3);
            for (int i = 1; i < Cols; i++)
            {
                Assert.That(s.Vertices[i], Is.EqualTo(s.Vertices[0]));
                Assert.That(s.Vertices[(Rows - 1) * Cols + i], Is.EqualTo(s.Vertices[(Rows - 1) * Cols]));
            }
            for (int r = 0; r < Rows; r++)
            {
                Assert.That((s.Vertices[r * Cols + Cols - 1] - s.Vertices[r * Cols]).magnitude, Is.LessThan(1e-6f), "seam row " + r);
                Assert.That(s.Normals[r * Cols + Cols - 1], Is.EqualTo(s.Normals[r * Cols]), "seam normal row " + r);
            }
        }
    }
}
