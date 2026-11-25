using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SandReliefTests
    {
        [Test]
        public void Relief_FlatWithinReach()
        {
            var rng = new System.Random(3);
            for (int i = 0; i < 50; i++)
            {
                float x = (float)(rng.NextDouble() * 1.4 - 0.7), z = (float)(rng.NextDouble() * 1.3);
                float slope = -(z - SandRelief.WaterlineZ) * SandRelief.Slope;
                Assert.That(SandRelief.Height(x, z), Is.EqualTo(slope).Within(0.001f), "the pebbles within reach lie on the plain slope");
            }
        }

        [Test]
        public void Relief_MeandersAtTheWaterline()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (float x = -15f; x <= 15f; x += 0.25f) { float d = SandRelief.Height(x, SandRelief.WaterlineZ); min = Mathf.Min(min, d); max = Mathf.Max(max, d); }
            Assert.That(max - min, Is.GreaterThanOrEqualTo(0.02f), "the still-water line wanders");
            Assert.That(max - min, Is.LessThanOrEqualTo(0.08f), "but stays a beach, not dunes");
            Assert.That(SandRelief.Height(3.3f, 7.1f), Is.EqualTo(SandRelief.Height(3.3f, 7.1f)), "deterministic");
        }

        [Test]
        public void Mesh_FollowsTheRelief()
        {
            var mesh = SandMesh.Build(30f, 0.25f, SandRelief.WaterlineZ);
            try
            {
                Assert.That(mesh.vertexCount, Is.EqualTo(121 * 121));
                var v = mesh.vertices; var uv = mesh.uv;
                for (int i = 0; i < v.Length; i += 97)
                {
                    Assert.That(v[i].y, Is.EqualTo(SandRelief.Height(v[i].x, v[i].z)).Within(1e-4f));
                    Assert.That(uv[i].x, Is.InRange(0f, 1f)); Assert.That(uv[i].y, Is.InRange(0f, 1f));
                }
                Assert.That(mesh.normals.Length, Is.EqualTo(mesh.vertexCount));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Relief_IsMonotoneSeaward()
        {
            // No closed basin: every point lower than its landward neighbour, so any dip below the water plane drains to the sea.
            int violations = 0; float worst = 0f;
            for (float x = -15f; x <= 15f; x += 0.1f)
                for (float z = 1f; z <= 20f; z += 0.05f)
                {
                    float d = SandRelief.Height(x, z + 0.05f) - SandRelief.Height(x, z);
                    if (d >= 0f) { violations++; worst = Mathf.Max(worst, d); }
                }
            Assert.That(violations, Is.EqualTo(0), "seaward rises (a lip that would hold a pool), worst +" + (worst * 1000f).ToString("F1") + " mm over 5 cm");
        }
    }
}
