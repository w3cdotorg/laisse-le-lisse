using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>
    /// Characterisation of the V3 pebble: for a handful of keys, one SHA-256 over the mesh (vertex positions,
    /// "Smooth" blend-shape vertex, normal and tangent deltas, UV0, triangles, normals, tangents), the look's scalar fields and the 64 px texture bake. If a hash moves,
    /// the pebbles players have kept would change: fix the code, never the hash.
    /// </summary>
    public class PebbleGoldenTests
    {
        const int BakeSize = 64;

        internal static readonly (int seed, Beach beach, bool mustPreferFlat, string hash)[] Golden =
        {
            (1386173605, Beach.GreveDuSoir, false, "f049fc07a5f721bc2734e6a60f6a2dab0fa16e10f7f28bb4a11c38ce524b1464"),
            (128407984, Beach.GrandePlage, false, "523b3572e6d1b74c74c9968684be26b0a78ccc72f1553b16ffe43d02f167b1b1"),
            (861863542, Beach.GreveDuSoir, false, "4e5c816225194503a950f7be84cfd9c5dbc228bb84acd4db1aedc9317b7cfa5c"),
            (42, Beach.CriqueAuMole, false, "ada9fa4a7c2a8a248529f9e1db3033834f4cbdcf117eee4972a3ff3698edc244"),
            (7, Beach.GreveDuSoir, false, "f2fe3891e8c78f395b449fbe5ca0194b64474840d29926c4bf7e67b08e49a240"),
            (101, Beach.CriqueAuMole, true, "f31a510ca39b409383f31320825f3506e6abae92793fcff76de38cafc8a9ddf2"),   // schist: PreferFlat, covers FlatShapes and ThicknessRatio
        };

        [Test]
        public void V3_IsByteStable()
        {
            var lib = PebbleShapeLibrary.Load();
            Assert.That(lib, Is.Not.Null, "the real shape library must be loaded, or the hashes would pin the fallback sphere");
            Assert.That(lib.Shapes.Count, Is.GreaterThan(0));

            var actual = new List<string>();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, mustPreferFlat, expected) in Golden)
            {
                string hash = HashOf(new PebbleGeneratorV3(lib), new FoundKey(seed, 3, beach), mustPreferFlat);
                actual.Add($"({seed}, {beach}) {hash}");
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        [Test]
        public void V3_IsByteStable_BuiltOnAWorkerThread()
        {
            var lib = PebbleShapeLibrary.Load();
            Assert.That(lib, Is.Not.Null);
            var gen = new PebbleGeneratorV3(lib);
            gen.Prepare();   // the one main-thread step
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, mustPreferFlat, expected) in Golden)
            {
                var key = new FoundKey(seed, 3, beach);
                var model = Task.Run(() => gen.Build(key)).Result;
                var texture = Task.Run(() => PebbleTextures.Bake((PebbleLook)model.Look, seed, BakeSize)).Result;
                string hash = HashOf(model, texture, key, mustPreferFlat);
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        static string HashOf(PebbleGeneratorV3 gen, FoundKey key, bool mustPreferFlat)
        {
            var model = gen.Build(key);
            var texture = PebbleTextures.Bake((PebbleLook)model.Look, key.Seed, BakeSize);
            return HashOf(model, texture, key, mustPreferFlat);
        }

        /// <summary>Shared with PebbleGoldenV4Tests: a version 4 stone that hides nothing is hashed by this very function.</summary>
        internal static string HashOf(FoundModel model, FoundTextureData texture, FoundKey key, bool mustPreferFlat)
        {
            if (mustPreferFlat) Assert.That(FamilyRecipes.Get(((PebbleLook)model.Look).Family).PreferFlat, Is.True, $"{key}: family {((PebbleLook)model.Look).Family} no longer takes the flat-shape path");
            var mesh = model.Shape.ToMesh();
            try
            {
                var deltaV = new Vector3[mesh.vertexCount];
                var deltaN = new Vector3[mesh.vertexCount];
                var deltaT = new Vector3[mesh.vertexCount];
                Assert.That(mesh.GetBlendShapeIndex("Smooth"), Is.EqualTo(0));
                mesh.GetBlendShapeFrameVertices(0, 0, deltaV, deltaN, deltaT);
                var uvs = new List<Vector2>();
                mesh.GetUVs(0, uvs);

                var bytes = new List<byte>();
                Append(bytes, mesh.vertices);
                Append(bytes, deltaV);
                Append(bytes, uvs.ToArray());
                foreach (int t in mesh.GetTriangles(0)) Append(bytes, t);
                Append(bytes, mesh.normals);
                foreach (var t in mesh.tangents) { Append(bytes, t.x); Append(bytes, t.y); Append(bytes, t.z); Append(bytes, t.w); }
                Append(bytes, deltaN);
                Append(bytes, deltaT);
                AppendLook(bytes, (PebbleLook)model.Look);
                Append(bytes, texture.Albedo);
                Append(bytes, texture.WetAlbedo);
                Append(bytes, texture.Normal);
                Append(bytes, texture.Mask);

                using var sha = SHA256.Create();
                var digest = sha.ComputeHash(bytes.ToArray());
                var hex = new StringBuilder(digest.Length * 2);
                foreach (byte b in digest) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        static void Append(List<byte> bytes, float value) => bytes.AddRange(BitConverter.GetBytes(value));
        static void Append(List<byte> bytes, int value) => bytes.AddRange(BitConverter.GetBytes(value));

        static void Append(List<byte> bytes, Vector3[] values)
        {
            foreach (var v in values) { Append(bytes, v.x); Append(bytes, v.y); Append(bytes, v.z); }
        }

        static void Append(List<byte> bytes, Vector2[] values)
        {
            foreach (var v in values) { Append(bytes, v.x); Append(bytes, v.y); }
        }

        static void Append(List<byte> bytes, Color32[] values)
        {
            foreach (var c in values) { bytes.Add(c.r); bytes.Add(c.g); bytes.Add(c.b); bytes.Add(c.a); }
        }

        static void Append(List<byte> bytes, Color c) { Append(bytes, c.r); Append(bytes, c.g); Append(bytes, c.b); Append(bytes, c.a); }

        /// <summary>Every field of the look: the bake only reads some of them, the material reads the rest.</summary>
        internal static void AppendLook(List<byte> bytes, PebbleLook look)
        {
            Append(bytes, (int)look.Family);
            Append(bytes, (int)look.Pattern);
            Append(bytes, 3);   // the look's old Style field, always 3 (V3) here: kept in the hash so the pinned values stay valid
            Append(bytes, look.Base); Append(bytes, look.Vein); Append(bytes, look.Accent); Append(bytes, look.Accent2);
            Append(bytes, look.VeinAmount); Append(bytes, look.Grain); Append(bytes, look.Speckle);
            Append(bytes, look.PatternScale); Append(bytes, look.PatternStrength);
            Append(bytes, look.DrySmoothMin); Append(bytes, look.DrySmoothMax);
            Append(bytes, look.WetSmoothMin); Append(bytes, look.WetSmoothMax);
            Append(bytes, look.WetValue); Append(bytes, look.WetSaturation);
        }
    }
    /// <summary>The helpers every generator version shares, pinned directly (they moved here from the V1 and V2 test files).</summary>
    public class PebbleKernelTests
    {
        /// <summary>A library of squashed ellipsoids with a bump, a different one per shape.</summary>
        static PebbleShapeLibrary Library(int shapes)
        {
            var lib = ScriptableObject.CreateInstance<PebbleShapeLibrary>();
            Icosphere.Build(PebbleShapeLibrary.Subdivisions, out var dirs, out _);
            for (int s = 0; s < shapes; s++)
            {
                var radii = new float[dirs.Length];
                for (int i = 0; i < dirs.Length; i++)
                {
                    var d = dirs[i];
                    float ry = 0.4f + 0.1f * s, rz = 0.7f + 0.05f * s;
                    radii[i] = 1f / Mathf.Sqrt(d.x * d.x + (d.y * d.y) / (ry * ry) + (d.z * d.z) / (rz * rz));
                    radii[i] *= 1f + 0.05f * Mathf.Sin(7f * d.x + s) * Mathf.Cos(5f * d.y);
                }
                lib.Shapes.Add(new PebbleShapeLibrary.Shape { Name = "test" + s, Radii = radii });
            }
            return lib;
        }

        static Mesh Shape(PebbleShapeLibrary lib, int seed = 3, bool mirror = false)
        {
            bool reported = false;
            return PebbleKernel.BuildShape(lib, 0, mirror, 0.05f, Vector3.zero, new FoundKey(seed, 3, Beach.GreveDuSoir), ref reported).ToMesh();
        }

        [Test]
        public void FoundKey_EqualityAndToString()
        {
            var a = new FoundKey(123, 3, Beach.GreveDuSoir);
            var b = new FoundKey(123, 3, Beach.GreveDuSoir);
            Assert.That(a, Is.EqualTo(b));
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
            Assert.That(a, Is.Not.EqualTo(new FoundKey(123, 3, Beach.GrandePlage)));
            Assert.That(a.ToString(), Is.EqualTo("v3:GreveDuSoir:123"));
        }

        [Test]
        public void Registry_KnowsV3AndV4_AndUnknownThrows()
        {
            Assert.That(FoundGenerators.Get(3).Version, Is.EqualTo(3));
            Assert.That(FoundGenerators.Get(4).Version, Is.EqualTo(4), "version 4 (plan 21) is known now; 1, 2 and 99 are not");
            Assert.That(FoundGenerators.TryGet(1, out _), Is.False);
            Assert.That(FoundGenerators.TryGet(2, out _), Is.False);
            Assert.That(FoundGenerators.TryGet(99, out _), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => FoundGenerators.Get(99));
        }

        [Test]
        public void MixSeed_IsDeterministicAndSeparatesOppositeSeeds()
        {
            // System.Random(seed) uses |seed|: the mix must make 5 and -5 different streams.
            Assert.That(PebbleKernel.MixSeed(5), Is.EqualTo(PebbleKernel.MixSeed(5)));
            Assert.That(PebbleKernel.MixSeed(5), Is.Not.EqualTo(PebbleKernel.MixSeed(-5)));
            var a = new System.Random(PebbleKernel.MixSeed(5));
            var b = new System.Random(PebbleKernel.MixSeed(-5));
            Assert.That(a.NextDouble(), Is.Not.EqualTo(b.NextDouble()));
        }

        [Test]
        public void BuildShape_NormalsAreUnitAndOutward()
        {
            // Area-weighted face normals on a 3 cm pebble are tiny: Vector3.normalized must not zero them.
            var m = Shape(Library(3));
            var v = m.vertices;
            var n = m.normals;
            for (int i = 0; i < n.Length; i++)
            {
                Assert.That(n[i].magnitude, Is.EqualTo(1f).Within(1e-3f), "normal " + i);
                Assert.That(Vector3.Dot(n[i], v[i].normalized), Is.GreaterThan(0.2f), "normal " + i + " not outward");
            }
            Assert.That(m.tangents.Length, Is.EqualTo(m.vertexCount));
            UnityEngine.Object.DestroyImmediate(m);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BuildShape_NoTriangleStraddlesTheUvSeam(bool mirror)
        {
            var m = Shape(Library(3), 3, mirror);
            var uv = m.uv;
            var tris = m.triangles;
            Assert.That(uv.Length, Is.EqualTo(m.vertexCount));
            Assert.That(m.vertexCount, Is.GreaterThanOrEqualTo(2562));   // icosphere plus the seam duplicates
            for (int t = 0; t < tris.Length; t += 3)
            {
                float a = uv[tris[t]].x, b = uv[tris[t + 1]].x, c = uv[tris[t + 2]].x;
                float span = Mathf.Max(a, Mathf.Max(b, c)) - Mathf.Min(a, Mathf.Min(b, c));
                Assert.That(span, Is.LessThan(0.5f), "triangle " + t / 3 + " spans the seam: " + a + " " + b + " " + c);
            }
            UnityEngine.Object.DestroyImmediate(m);
        }

        [Test]
        public void BuildShape_WorksWithOneShape()
        {
            var m = Shape(Library(1));
            Assert.That(m.vertexCount, Is.GreaterThanOrEqualTo(2562));
            UnityEngine.Object.DestroyImmediate(m);
        }

        [Test]
        public void BuildShape_WorksWithEmptyLibraryAndSaysSo()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("shape library"));
            var m = Shape(ScriptableObject.CreateInstance<PebbleShapeLibrary>());
            Assert.That(m.vertexCount, Is.GreaterThanOrEqualTo(2562));
            UnityEngine.Object.DestroyImmediate(m);
        }

        [Test]
        public void BuildShape_SmoothFrameIsSmoother()
        {
            var m = Shape(Library(3), 4);
            var rough = m.vertices;
            var deltas = new Vector3[m.vertexCount];
            m.GetBlendShapeFrameVertices(0, 0, deltas, null, null);
            var smooth = new Vector3[m.vertexCount];
            for (int i = 0; i < smooth.Length; i++) smooth[i] = rough[i] + deltas[i];
            Assert.That(Laplacian(smooth, m.triangles), Is.LessThan(Laplacian(rough, m.triangles)));
            UnityEngine.Object.DestroyImmediate(m);
        }

        static float Laplacian(Vector3[] p, int[] tris)
        {
            // Seam duplicates share a position: merge them so every vertex sees its whole ring.
            var canonical = new int[p.Length];
            var byPosition = new Dictionary<Vector3, int>();
            for (int i = 0; i < p.Length; i++)
            {
                if (!byPosition.TryGetValue(p[i], out int first)) { first = i; byPosition[p[i]] = i; }
                canonical[i] = first;
            }
            var neighbours = new List<int>[p.Length];
            for (int i = 0; i < p.Length; i++) neighbours[i] = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = canonical[tris[t]], b = canonical[tris[t + 1]], c = canonical[tris[t + 2]];
                neighbours[a].Add(b); neighbours[a].Add(c);
                neighbours[b].Add(a); neighbours[b].Add(c);
                neighbours[c].Add(a); neighbours[c].Add(b);
            }
            float sum = 0f;
            int counted = 0;
            for (int i = 0; i < p.Length; i++)
            {
                if (canonical[i] != i) continue;
                counted++;
                var avg = Vector3.zero;
                foreach (int n in neighbours[i]) avg += p[n];
                avg /= neighbours[i].Count;
                sum += (p[i] - avg).magnitude;
            }
            return sum / counted;
        }
    }
}
