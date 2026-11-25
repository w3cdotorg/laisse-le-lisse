using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class StarMeshTests
    {
        static byte[] Bytes(params (Vector3 d, float mag, float bv)[] stars)
        {
            using var ms = new System.IO.MemoryStream();
            using var w = new System.IO.BinaryWriter(ms);
            w.Write(new[] { (byte)'L', (byte)'L', (byte)'L', (byte)'S' });
            w.Write(1); w.Write(stars.Length);
            foreach (var s in stars) { w.Write(s.d.x); w.Write(s.d.y); w.Write(s.d.z); w.Write(s.mag); w.Write(s.bv); }
            w.Flush();
            return ms.ToArray();
        }

        static StarCatalog Three() => StarCatalog.Parse(Bytes(
            (Vector3.right, -1f, 0f), (Vector3.up, 1f, 0.65f), (Vector3.forward, 3f, 1.8f)));

        static readonly Vector3 Planet = new Vector3(0f, 0.6f, 0.8f);

        [Test]
        public void TwoStarsAndAPlanet_AreTwelveVerticesEighteenIndices()
        {
            var m = StarMesh.Build(Three(), 2f, Planet);
            try
            {
                Assert.That(m.vertexCount, Is.EqualTo(12));
                Assert.That(m.GetIndexCount(0), Is.EqualTo(18));
                Assert.That(m.indexFormat, Is.EqualTo(UnityEngine.Rendering.IndexFormat.UInt32));
                Assert.That(m.name, Is.EqualTo("Stars"));
                var t = m.triangles;
                Assert.That(new[] { t[0], t[1], t[2], t[3], t[4], t[5], t[6] }, Is.EqualTo(new[] { 0, 1, 2, 0, 2, 3, 4 }));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void CornersAndDirections_AreAsSpecified()
        {
            var m = StarMesh.Build(Three(), 2f, Planet);
            try
            {
                var uv = m.uv; var v = m.vertices;
                var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
                for (var q = 0; q < 3; q++)
                    for (var k = 0; k < 4; k++)
                    {
                        Assert.That(uv[q * 4 + k], Is.EqualTo(corners[k]), "q" + q + " k" + k);
                        Assert.That(v[q * 4 + k], Is.EqualTo(v[q * 4]), "same direction q" + q);
                    }
                Assert.That(v[0], Is.EqualTo(Vector3.right));
                Assert.That(v[4], Is.EqualTo(Vector3.up));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Uv2_IsMagnitudeAndPlanetFlag()
        {
            var m = StarMesh.Build(Three(), 2f, Planet);
            try
            {
                var uv2 = m.uv2;
                for (var k = 0; k < 4; k++)
                {
                    Assert.That(uv2[k], Is.EqualTo(new Vector2(-1f, 0f)));
                    Assert.That(uv2[4 + k], Is.EqualTo(new Vector2(1f, 0f)));
                    Assert.That(uv2[8 + k], Is.EqualTo(new Vector2(StarMesh.PlanetMagnitude, 1f)));
                }
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void TheLastQuad_IsThePlanet()
        {
            var m = StarMesh.Build(Three(), 2f, Planet);
            try
            {
                var v = m.vertices; var c = m.colors;
                for (var k = 8; k < 12; k++)
                {
                    Assert.That(Vector3.Angle(v[k], Planet), Is.LessThan(1e-3f));
                    Assert.That(c[k], Is.EqualTo(StarMesh.PlanetTint));
                }
                Assert.That(c[0], Is.EqualTo(StarLook.Tint(0f)));
                Assert.That(c[4], Is.EqualTo(StarLook.Tint(0.65f)));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Phases_AreInUnitRange_ThePlanetsIsAHalf()
        {
            var m = StarMesh.Build(Three(), 5f, Planet);
            try
            {
                var uv3 = m.uv3;
                for (var k = 0; k < 12; k++) Assert.That(uv3[k].x, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
                Assert.That(uv3[4].x, Is.EqualTo(0.61803398875f).Within(1e-5f));
                Assert.That(uv3[12].x, Is.EqualTo(0.5f));
                Assert.That(uv3[12].y, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Bounds_AreHuge()
        {
            var m = StarMesh.Build(Three(), 2f, Planet);
            try { Assert.That(m.bounds.size.x, Is.EqualTo(1e6f)); Assert.That(m.bounds.size.y, Is.EqualTo(1e6f)); }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void CountUpTo_AtTheEdges()
        {
            var c = Three();
            Assert.That(StarMesh.CountUpTo(c, -2f), Is.EqualTo(0));
            Assert.That(StarMesh.CountUpTo(c, -1f), Is.EqualTo(1));
            Assert.That(StarMesh.CountUpTo(c, 1f), Is.EqualTo(2));
            Assert.That(StarMesh.CountUpTo(c, 2f), Is.EqualTo(2));
            Assert.That(StarMesh.CountUpTo(c, 99f), Is.EqualTo(c.Count));
            Assert.That(StarMesh.CountUpTo(null, 99f), Is.EqualTo(0));
        }

        [Test]
        public void ANullOrEmptyCatalogue_GivesThePlanetAlone()
        {
            foreach (var c in new[] { null, StarCatalog.Empty })
            {
                var m = StarMesh.Build(c, 6f, Planet);
                try
                {
                    Assert.That(m.vertexCount, Is.EqualTo(4));
                    Assert.That(m.GetIndexCount(0), Is.EqualTo(6));
                    Assert.That(m.uv2[0], Is.EqualTo(new Vector2(StarMesh.PlanetMagnitude, 1f)));
                }
                finally { Object.DestroyImmediate(m); }
            }
        }
    }
}
