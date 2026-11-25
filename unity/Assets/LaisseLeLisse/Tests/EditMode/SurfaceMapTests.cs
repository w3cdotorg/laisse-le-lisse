using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SurfaceMapTests
    {
        static float UvGap(Vector2 a, Vector2 b)
        {
            float du = Mathf.Abs(a.x - b.x); du = Mathf.Min(du, 1f - du);
            return Mathf.Max(du, Mathf.Abs(a.y - b.y));
        }

        // Plan 27: the tongue reads the whole face that looks at the eye, every frame of a lick. Asked point by point
        // (LocalPointToward, three passes over the vertices each) it cost 130 microseconds a reading, 3.6 ms a frame for
        // twenty-seven of them (measured in the Editor, 2026-11-24). Profile reads it in one pass.
        static Mesh UnitSphere()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);   // radius 0.5
            var mesh = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(go);
            return mesh;
        }

        [Test]
        public void Profile_OfASphere_IsItsCircle_FootAndHeadAtItsPoles()
        {
            var mesh = UnitSphere();
            try
            {
                var map = new SurfaceMap(mesh);
                var depths = new float[25]; var met = new bool[25];
                Assert.That(map.Profile(Vector3.back, Vector3.up, 0.05f, 0.06f, depths, met, out float foot, out float head), Is.True);
                Assert.That(head, Is.EqualTo(0.5f).Within(0.03f));
                Assert.That(foot, Is.EqualTo(-0.5f).Within(0.03f));
                for (int i = 0; i < 25; i++)
                {
                    float h = (i - 12) * 0.05f;
                    if (Mathf.Abs(h) > 0.52f) { Assert.That(met[i], Is.False, "over the head or under the foot: bin " + i); continue; }
                    if (Mathf.Abs(h) > 0.4f) continue;   // the last bins before the poles: met or not, by a vertex
                    Assert.That(met[i], Is.True, "bin " + i);
                    Assert.That(depths[i], Is.EqualTo(Mathf.Sqrt(0.25f - h * h)).Within(0.03f), "bin " + i);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Profile_WithAnUpThatLeans_GivesPointsOfTheFace_InThatLeaningFrame()
        {
            // The camera's up is not square to the line from the thing to the eye: a point of the face is up * height + dir * depth.
            var mesh = UnitSphere();
            try
            {
                var map = new SurfaceMap(mesh);
                var up = (Vector3.up + Vector3.back * 0.3f).normalized;
                var depths = new float[25]; var met = new bool[25];
                Assert.That(map.Profile(Vector3.back, up, 0.05f, 0.06f, depths, met, out _, out _), Is.True);
                int seen = 0;
                for (int i = 4; i < 21; i++)
                {
                    if (!met[i]) continue;
                    var point = up * ((i - 12) * 0.05f) + Vector3.back * depths[i];
                    if (point.magnitude < 0.3f) continue;   // (a bin near a pole in this frame)
                    Assert.That(point.magnitude, Is.EqualTo(0.5f).Within(0.04f), "bin " + i);
                    seen++;
                }
                Assert.That(seen, Is.GreaterThan(8));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Profile_OnAPebble_AgreesWithTheFingersPoint()
        {
            var mesh = FoundGenerators.Get(3).Build(new FoundKey(42, 3, Beach.CriqueAuMole)).Shape.ToMesh();
            try
            {
                var map = new SurfaceMap(mesh);
                var dir = new Vector3(0.2f, 0.1f, -1f).normalized; var up = Vector3.up;
                var depths = new float[41]; var met = new bool[41];
                Assert.That(map.Profile(dir, up, 0.004f, 0.003f, depths, met, out float foot, out float head), Is.True);
                Assert.That(head, Is.GreaterThan(foot + 0.01f));
                int compared = 0;
                for (int i = 0; i < 41; i++)
                {
                    float h = (i - 20) * 0.004f;
                    if (!met[i] || h > head - 0.006f || h < foot + 0.006f) continue;   // the rims: the finger's rule takes a vertex beside the line there
                    var finger = map.LocalPointToward(dir, up * h);
                    Assert.That(depths[i], Is.EqualTo(Vector3.Dot(finger - up * h, dir)).Within(0.004f), "bin " + i);
                    compared++;
                }
                Assert.That(compared, Is.GreaterThan(4));
                for (int i = 1; i < 40; i++) if (met[i - 1] && met[i + 1]) Assert.That(met[i], Is.True, "no hole inside the face: bin " + i);
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Profile_NothingThere_SaysSo()
        {
            var empty = new Mesh();
            var mesh = UnitSphere();
            try
            {
                var depths = new float[9]; var met = new bool[9];
                Assert.That(new SurfaceMap(empty).Profile(Vector3.back, Vector3.up, 0.05f, 0.06f, depths, met, out _, out _), Is.False);
                foreach (var m in met) Assert.That(m, Is.False);
                var map = new SurfaceMap(mesh);
                Assert.That(map.Profile(Vector3.zero, Vector3.up, 0.05f, 0.06f, depths, met, out _, out _), Is.False, "no direction");
                Assert.That(map.Profile(Vector3.back, Vector3.back, 0.05f, 0.06f, depths, met, out _, out _), Is.False, "an up along the direction");
                Assert.That(map.Profile(Vector3.back, Vector3.up, 0f, 0.06f, depths, met, out _, out _), Is.False, "no step");
            }
            finally { Object.DestroyImmediate(empty); Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Map_SendsEachVertexDirectionToItsOwnTexel()
        {
            int mirroredOrStretched = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var mesh = FoundGenerators.Get(3).Build(new FoundKey(seed, 3, Beach.GreveDuSoir)).Shape.ToMesh();
                var map = new SurfaceMap(mesh);
                var vs = mesh.vertices; var uvs = mesh.uv;
                for (int i = 0; i < vs.Length; i += 5)
                {
                    if (Mathf.Abs(vs[i].normalized.y) > 0.98f) continue;   // the poles: every u is the same point
                    var uv = PebbleKernel.UvOf(map.TextureDirection(vs[i]));
                    Assert.That(UvGap(uv, uvs[i]), Is.LessThan(1.5f / 256f), "seed " + seed + " vertex " + i);
                    if (UvGap(PebbleKernel.UvOf(vs[i].normalized), uvs[i]) > 0.02f) mirroredOrStretched++;
                }
            }
            Assert.That(mirroredOrStretched, Is.GreaterThan(0), "some seeds must be mirrored, or the test proves nothing");
        }

        [Test]
        public void LocalPointToward_IsWhereTheFingerMeetsAPebble()
        {
            var mesh = FoundGenerators.Get(3).Build(new FoundKey(42, 3, Beach.CriqueAuMole)).Shape.ToMesh();
            try
            {
                var map = new SurfaceMap(mesh);
                var rng = new System.Random(11);
                for (int k = 0; k < 200; k++)
                {
                    Vector3 d = new Vector3((float)(rng.NextDouble() - 0.5), (float)(rng.NextDouble() - 0.5), (float)(rng.NextDouble() - 0.5)).normalized;
                    Vector3 p = map.LocalPointToward(d);
                    Assert.That(Vector3.Dot(p, d), Is.GreaterThan(0f), "direction " + d);
                    Assert.That(Vector3.Angle(p, d), Is.LessThan(25f), "direction " + d);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void AMeshWithoutNormals_AnswersByAngleAndDoesNotThrow()
        {
            var mesh = new Mesh();
            mesh.SetVertices(new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(-1, 0, 0) });
            mesh.SetUVs(0, new[] { new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0.75f, 0.5f), new Vector2(0f, 0.5f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 3, 1, 2 }, 0);   // no SetNormals: mesh.normals is empty
            try
            {
                var map = new SurfaceMap(mesh);
                Vector3 p = Vector3.zero, t = Vector3.zero;
                Assert.DoesNotThrow(() => { p = map.LocalPointToward(new Vector3(0.9f, 0.2f, 0f)); t = map.TextureDirection(Vector3.up); });
                Assert.That(p, Is.EqualTo(new Vector3(1, 0, 0)));
                Assert.That(t.y, Is.EqualTo(1f).Within(1e-5f));   // the old rule: the vertex nearest by angle, here (0, 1, 0) at the north pole
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        // Plan 15, task 7a: the thumb holds a shell by its lower edge, along a line moved off the centre.
        static FoundShape LimpetShape() => ShellCap.Build(new CapParams
        {
            Length = 0.04f, WidthRatio = 0.82f, HeightRatio = 0.38f, Apex = new Vector2(-0.2f, 0f), Dome = 1.25f,
            RimRibs = 11, RimRibDepth = 0.04f, Thickness = 0.0016f, BowlUp = false,
        }, 5);

        [Test]
        public void AnOffsetLine_MeetsTheFaceLowerDown()
        {
            var shape = LimpetShape();
            var mesh = shape.ToMesh();
            try
            {
                var map = new SurfaceMap(mesh);
                float extent = Mathf.Max(shape.Size.x, shape.Size.z);
                Vector3 d = Vector3.up;
                Vector3 centre = map.LocalPointToward(d);
                Vector3 low = map.LocalPointToward(d, Vector3.back * 0.3f * extent);   // "downward" for an eye looking down on the dome
                float dropped = centre.z - low.z;
                Assert.That(dropped, Is.InRange(0.2f * extent, 0.4f * extent));
                int at = -1; float best = float.MaxValue;
                for (int i = 0; i < mesh.vertexCount; i++) { float g = (mesh.vertices[i] - low).sqrMagnitude; if (g < best) { best = g; at = i; } }
                Assert.That(best, Is.LessThan(1e-10f), "a vertex of the mesh");
                Assert.That(Vector3.Dot(mesh.normals[at], d), Is.GreaterThan(0.2f), "on the outer surface, not the inner one");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        /// <summary>
        /// The rule written out, independent of SurfaceMap: among the vertices facing the finger (normal . d above 0.2), the near set is
        /// those within 0.1 of the extent of the smallest lateral distance to the line through the centre along d; the wall met first
        /// is the greatest depth in the near set; on it (within 0.15 of the extent of that depth) the smallest lateral distance wins,
        /// the lowest index on a tie.
        /// </summary>
        static Vector3 PointByTheRule(Mesh mesh, Vector3 d)
        {
            var points = mesh.vertices; var normals = mesh.normals;
            float extent = Mathf.Max(mesh.bounds.size.x, Mathf.Max(mesh.bounds.size.y, mesh.bounds.size.z));
            float Lateral(Vector3 p) => (p - Vector3.Dot(p, d) * d).magnitude;
            float latMin = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
                if (Vector3.Dot(normals[i], d) > 0.2f) latMin = Mathf.Min(latMin, Lateral(points[i]));
            Assert.That(float.IsPositiveInfinity(latMin), Is.False, "a vertex faces every direction tested, or the fallback rule would apply");
            float depthMax = float.NegativeInfinity;
            for (int i = 0; i < points.Length; i++)
                if (Vector3.Dot(normals[i], d) > 0.2f && Lateral(points[i]) <= latMin + 0.1f * extent) depthMax = Mathf.Max(depthMax, Vector3.Dot(points[i], d));
            int best = -1; float bestLateral = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                if (Vector3.Dot(normals[i], d) <= 0.2f) continue;
                float lateral = Lateral(points[i]);
                if (lateral > latMin + 0.1f * extent || Vector3.Dot(points[i], d) < depthMax - 0.15f * extent) continue;
                if (lateral < bestLateral) { bestLateral = lateral; best = i; }
            }
            return points[best];
        }

        [Test]
        public void TheOneArgumentOverload_FollowsTheRuleWrittenOut()
        {
            var meshes = new[] { FoundGenerators.Get(3).Build(new FoundKey(42, 3, Beach.CriqueAuMole)).Shape.ToMesh(), LimpetShape().ToMesh() };
            try
            {
                foreach (var mesh in meshes)
                {
                    var map = new SurfaceMap(mesh);
                    var rng = new System.Random(23);
                    for (int k = 0; k < 200; k++)
                    {
                        Vector3 d = new Vector3((float)(rng.NextDouble() - 0.5), (float)(rng.NextDouble() - 0.5), (float)(rng.NextDouble() - 0.5)).normalized;
                        Assert.That(map.LocalPointToward(d), Is.EqualTo(PointByTheRule(mesh, d)), mesh.name + " " + d);
                    }
                }
            }
            finally { foreach (var m in meshes) Object.DestroyImmediate(m); }
        }
    }
}
