using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class WrackLineTests
    {
        GameObject go;
        WrackLine line;
        Material material;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("Wrack");
            material = new Material(Shader.Find("HDRP/Lit"));
            line = go.AddComponent<WrackLine>();
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.DestroyImmediate(go);
            Object.DestroyImmediate(material);
        }

        static Vector3[] Vertices(Mesh m) { var v = new List<Vector3>(); m.GetVertices(v); return v.ToArray(); }

        [Test]
        public void Build_LaysAMesh_OnTheSand_AlongThePath()
        {
            line.Build(Beach.GreveDuSoir, 7, null);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh, Is.Not.Null);
            Assert.That(line.TriangleCount, Is.GreaterThan(0));
            Assert.That(mesh.vertexCount, Is.LessThan(60000));
            var path = line.Path;
            float lo = float.MaxValue, hi = float.MinValue;
            for (float x = WrackPath.MinX; x <= WrackPath.MaxX; x += 0.05f) { lo = Mathf.Min(lo, path.Z(x)); hi = Mathf.Max(hi, path.Z(x)); }
            var b = mesh.bounds;
            Assert.That(b.min.z, Is.GreaterThanOrEqualTo(lo - 0.3f));
            Assert.That(b.max.z, Is.LessThanOrEqualTo(hi + 0.3f));
            float lowestSand = Mathf.Min(Mathf.Min(SandRelief.Height(b.min.x, b.min.z), SandRelief.Height(b.max.x, b.min.z)), Mathf.Min(SandRelief.Height(b.min.x, b.max.z), SandRelief.Height(b.max.x, b.max.z)));
            Assert.That(b.min.y, Is.GreaterThan(lowestSand - 0.001f), "nothing sinks under the sand");
            Assert.That(b.max.y, Is.LessThan(SandRelief.Height(b.center.x, b.center.z) + 0.05f));
        }

        [Test]
        public void Drift_IsEmptyBeforeABuild_AndFollowsEachBuild()
        {
            Assert.That(line.Drift.Count, Is.EqualTo(0));
            int seen = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                line.Build(Beach.CriqueAuMole, seed, null);
                var tide = WrackComposer.Compose(Beach.CriqueAuMole, seed, null);
                Assert.That(line.Drift.Count, Is.EqualTo(tide.Drift.Count), "seed " + seed);
                for (int i = 0; i < tide.Drift.Count; i++)
                {
                    Assert.That(line.Drift[i].Key, Is.EqualTo(tide.Drift[i].Key));
                    Assert.That(line.Drift[i].Position, Is.EqualTo(tide.Drift[i].Position));
                }
                seen += line.Drift.Count;
            }
            Assert.That(seen, Is.GreaterThan(0));
            line.Build(Beach.CriqueAuMole, 3, p => true);
            Assert.That(line.Drift.Count, Is.EqualTo(0), "a build with everything forbidden holds no drift");
        }

        [Test]
        public void Build_TheMeshHoldsFrondsAndSticksOnly()
        {
            foreach (var beach in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait })
                for (int seed = 1; seed <= 20; seed++)
                {
                    line.Build(beach, seed, null);
                    int expected = 0;
                    var buffer = new MeshBuffer();
                    foreach (var piece in line.Pieces)
                    {
                        Assert.That(piece.Kind == WrackKind.Frond || piece.Kind == WrackKind.Driftwood);
                        buffer.Clear();
                        WrackShapes.Append(buffer, piece.Kind, piece.Length, piece.Seed, piece.Variant);
                        expected += buffer.Triangles.Count / 3;
                    }
                    Assert.That(line.TriangleCount, Is.EqualTo(expected), beach + " seed " + seed);
                }
        }

        [Test]
        public void Build_ALongPiece_LiesLevelOnTheSlopingSand()
        {
            // Along -z the sand falls 3 % toward the sea: ends of a 0.30 m stick are 9 mm apart in sand height.
            var at = new Vector3(0.2f, 0f, 1.45f); at.y = SandRelief.Height(at.x, at.z);
            var piece = new WrackPiece(WrackKind.Driftwood, at, 90f, 0.30f, 5, 0);
            line.Build(WrackPath.For(Beach.GreveDuSoir, 1), new List<WrackPiece> { piece });
            var v = Vertices(go.GetComponent<MeshFilter>().sharedMesh);
            var shape = new MeshBuffer();
            WrackShapes.Append(shape, piece.Kind, piece.Length, piece.Seed, piece.Variant);
            Assert.AreEqual(shape.Vertices.Count, v.Length);
            float[] lowest = { float.MaxValue, float.MaxValue }, shapeLowest = { float.MaxValue, float.MaxValue };
            for (int i = 0; i < v.Length; i++)
            {
                float above = v[i].y - SandRelief.Height(v[i].x, v[i].z) - WrackLine.Lift;   // height over the sand under this vertex
                Assert.AreEqual(shape.Vertices[i].y, above, 0.001f, "vertex " + i);
                int end = shape.Vertices[i].x > 0f ? 1 : 0;
                lowest[end] = Mathf.Min(lowest[end], above);
                shapeLowest[end] = Mathf.Min(shapeLowest[end], shape.Vertices[i].y);
            }
            for (int e = 0; e < 2; e++) Assert.AreEqual(shapeLowest[e], lowest[e], 0.001f, "end " + e);
            Assert.Greater(Mathf.Abs(SandRelief.Height(at.x, at.z - 0.15f) - SandRelief.Height(at.x, at.z + 0.15f)), 0.008f, "the ends do stand on different sand heights");
        }

        [Test]
        public void Build_TheSameSeed_TheSameMesh()
        {
            line.Build(Beach.GreveDuSoir, 11, null);
            var a = Vertices(go.GetComponent<MeshFilter>().sharedMesh);
            line.Build(Beach.GreveDuSoir, 11, null);
            Assert.That(Vertices(go.GetComponent<MeshFilter>().sharedMesh), Is.EqualTo(a));
        }

        [Test]
        public void Build_AnotherSeed_AnotherMesh()
        {
            line.Build(Beach.GreveDuSoir, 11, null);
            var a = Vertices(go.GetComponent<MeshFilter>().sharedMesh);
            line.Build(Beach.GreveDuSoir, 12, null);
            Assert.That(Vertices(go.GetComponent<MeshFilter>().sharedMesh), Is.Not.EqualTo(a));
        }

        [Test]
        public void Build_Again_DestroysTheOldMesh()
        {
            line.Build(Beach.GreveDuSoir, 1, null);
            var first = go.GetComponent<MeshFilter>().sharedMesh;
            line.Build(Beach.GreveDuSoir, 2, null);
            var second = go.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(first == null, Is.True, "the first mesh is destroyed");
            Assert.That(second, Is.Not.Null);
            Assert.That(second, Is.Not.SameAs(first));
        }

        [Test]
        public void Build_EverythingForbidden_LeavesNoMesh_AndNoException()
        {
            Assert.DoesNotThrow(() => line.Build(Beach.GreveDuSoir, 3, p => true));
            Assert.That(go.GetComponent<MeshFilter>().sharedMesh, Is.Null);
            Assert.That(line.Pieces.Count, Is.EqualTo(0));
            Assert.That(line.Drift.Count, Is.EqualTo(0));
            Assert.That(line.TriangleCount, Is.EqualTo(0));
        }

        [Test]
        public void Clear_LeavesNoMesh()
        {
            line.Build(Beach.GreveDuSoir, 4, null);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            line.Clear();
            Assert.That(go.GetComponent<MeshFilter>().sharedMesh, Is.Null);
            Assert.That(mesh == null, Is.True);
            Assert.That(line.Pieces.Count, Is.EqualTo(0));
            Assert.That(line.Drift.Count, Is.EqualTo(0), "Clear empties the drift too");
            Assert.That(line.Path.Z(0f), Is.EqualTo(0f), "and the path");
        }

        [Test]
        public void OnDestroy_DestroysTheMesh()
        {
            line.Build(Beach.GreveDuSoir, 5, null);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            Assert.That(mesh == null, Is.True);
        }

        [Test]
        public void Build_NothingWhereForbidden()
        {
            var centre = new Vector3(0.45f, 0f, 1.45f);
            bool InDisc(Vector3 p) => (p.x - centre.x) * (p.x - centre.x) + (p.z - centre.z) * (p.z - centre.z) < 0.25f * 0.25f;
            // A frond is laid when its centre and both ends (half its length along its axis) lie outside the disc (radius 0.25).
            // Its triangles reach at most 0.12 across that axis (0.117 measured over 500 seeds at the longest frond, 0.22) and 0.03 past an end,
            // and a chord between two points of the circle dips 0.006 inside it: so a centroid lies no deeper than 0.13 inside.
            const float Reach = 0.13f;
            foreach (var beach in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait })
            {
                int seedsWithWeedInIt = 0;
                for (int seed = 1; seed <= 60; seed++)
                {
                    line.Build(beach, seed, null);
                    var free = go.GetComponent<MeshFilter>().sharedMesh;
                    if (free != null)
                    {
                        var fv = Vertices(free); var ft = free.triangles;
                        for (int i = 0; i < ft.Length; i += 3)
                            if (InDisc((fv[ft[i]] + fv[ft[i + 1]] + fv[ft[i + 2]]) / 3f)) { seedsWithWeedInIt++; break; }
                    }
                }
                Assert.That(seedsWithWeedInIt, Is.GreaterThanOrEqualTo(30), beach + ": the disc holds weed in at least half the seeds when nothing is forbidden");

                for (int seed = 1; seed <= 60; seed++)
                {
                    line.Build(beach, seed, InDisc);
                    var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                    if (mesh == null) continue;
                    var v = Vertices(mesh);
                    var t = mesh.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        var c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                        float d = Mathf.Sqrt((c.x - centre.x) * (c.x - centre.x) + (c.z - centre.z) * (c.z - centre.z));
                        Assert.That(d, Is.GreaterThanOrEqualTo(0.25f - Reach), beach + " seed " + seed);
                    }
                }
            }
        }

        [Test]
        public void Blocks_AnswersForThePiecesLaid()
        {
            Assert.That(line.Blocks(new Vector3(0f, 0f, 1.5f)), Is.False, "nothing before a Build");
            for (int seed = 1; seed < 400; seed++)
            {
                line.Build(Beach.GreveDuSoir, seed, null);
                WrackPiece? stick = null;
                foreach (var p in line.Pieces) if (p.Kind == WrackKind.Driftwood) { stick = p; break; }
                if (stick == null) continue;
                var s = stick.Value;
                Assert.That(line.Blocks(s.Position), Is.True);
                var along = Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.right;
                var across = new Vector3(-along.z, 0f, along.x);
                Assert.That(line.Blocks(s.Position + across * 0.3f), Is.False);
                // The rule is the mesh's stick: every vertex lies within the radius Blocks uses (0.02 + 0.03 * length) plus the stick's own thickness (0.02) of its segment.
                line.Build(line.Path, new List<WrackPiece> { s });
                var v = Vertices(go.GetComponent<MeshFilter>().sharedMesh);
                float reach = 0.02f + 0.03f * s.Length + 0.02f, widest = 0f;
                foreach (var p in v)
                {
                    float t = Mathf.Clamp((p.x - s.Position.x) * along.x + (p.z - s.Position.z) * along.z, -0.5f * s.Length, 0.5f * s.Length);
                    var nearest = s.Position + along * t;
                    widest = Mathf.Max(widest, new Vector2(p.x - nearest.x, p.z - nearest.z).magnitude);
                }
                Assert.That(widest, Is.LessThanOrEqualTo(reach), "the stick's mesh stays inside what Blocks says");
                Assert.That(widest, Is.GreaterThan(0.005f), "and it is a real stick, not a point");
                return;
            }
            Assert.Fail("no seed under 400 lays a driftwood");
        }
    }
}
