using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse.Tests
{
    public class SandhoppersTests
    {
        GameObject host;
        Sandhoppers hoppers;
        Material material;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("hoppers-test");
            hoppers = host.AddComponent<Sandhoppers>();
            material = new Material(Shader.Find("HDRP/Lit"));
            hoppers.Material = material;
            hoppers.Ground = (x, z) => 0f;
            hoppers.Ensure();
        }

        [TearDown]
        public void TearDown()
        {
            hoppers.ReleaseMesh();
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(material);
        }

        [Test]
        public void Ensure_MakesAPoolWithoutColliders()
        {
            Assert.AreEqual(Sandhoppers.Pool, host.transform.childCount);
            Assert.AreEqual(0, host.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(0, host.GetComponentsInChildren<Collider2D>(true).Length);
            for (int i = 0; i < host.transform.childCount; i++)
            {
                var c = host.transform.GetChild(i);
                Assert.AreEqual("Sandhopper" + i, c.name);
                Assert.IsFalse(c.gameObject.activeSelf);
                var r = c.GetComponent<MeshRenderer>();
                Assert.AreEqual(ShadowCastingMode.On, r.shadowCastingMode);
                Assert.AreEqual(MotionVectorGenerationMode.Object, r.motionVectorGenerationMode);
                Assert.IsNotNull(c.GetComponent<MeshFilter>().sharedMesh);
            }
        }

        [Test]
        public void Scatter_CountIsTheBeachs()
        {
            var range = LifeTables.HopCount(Beach.GreveDuSoir);
            var rng = new System.Random(11);
            for (int i = 0; i < 50; i++)
            {
                hoppers.Forget();
                hoppers.Scatter(Vector3.zero, Beach.GreveDuSoir, rng);
                Assert.That(hoppers.Alive, Is.InRange(3, 6));
                Assert.That(hoppers.Alive, Is.InRange(range.x, range.y));
            }
        }

        [Test]
        public void Tick_PosesThenBuries()
        {
            var origin = new Vector3(2f, 0f, 3f);
            hoppers.Scatter(origin, Beach.GreveDuSoir, new System.Random(5));
            hoppers.Tick(0.3f);
            bool near = false;
            for (int i = 0; i < host.transform.childCount; i++)
            {
                var c = host.transform.GetChild(i);
                if (c.gameObject.activeSelf && Vector2.Distance(new Vector2(c.position.x, c.position.z), new Vector2(origin.x, origin.z)) <= 0.25f) near = true;
            }
            Assert.IsTrue(near);
            hoppers.Tick(5f);
            Assert.AreEqual(0, hoppers.Alive);
            for (int i = 0; i < host.transform.childCount; i++) Assert.IsFalse(host.transform.GetChild(i).gameObject.activeSelf);
        }

        [Test]
        public void AScatter_WhenTheyAreAllUp_ReusesTheOldest()
        {
            var rng = new System.Random(2);
            for (int i = 0; i < 3; i++)
            {
                Assert.DoesNotThrow(() => hoppers.Scatter(Vector3.zero, Beach.CriqueAuMole, rng));
                Assert.LessOrEqual(hoppers.Alive, Sandhoppers.Pool);
                hoppers.Tick(0.1f * i);
            }
            Assert.AreEqual(Sandhoppers.Pool, hoppers.Alive, "three scatters of 5 to 10 fill the pool");
        }

        [Test]
        public void Forget_DeactivatesAll()
        {
            hoppers.Scatter(Vector3.zero, Beach.GrandePlage, new System.Random(1));
            hoppers.Tick(0.3f);
            hoppers.Forget();
            Assert.AreEqual(0, hoppers.Alive);
            for (int i = 0; i < host.transform.childCount; i++) Assert.IsFalse(host.transform.GetChild(i).gameObject.activeSelf);
        }

        [Test]
        public void Sandhopper_Mesh_IsUnitLong_WithNormalsAndOutwardFaces()
        {
            var m = CreatureMeshes.Sandhopper();
            try
            {
                Assert.AreEqual(m.vertexCount, m.normals.Length);
                var body = m.vertices; float zMin = float.MaxValue, zMax = float.MinValue;
                for (int i = 0; i < CreatureMeshes.HopperSides * (CreatureMeshes.HopperSegments + 1); i++) { zMin = Mathf.Min(zMin, body[i].z); zMax = Mathf.Max(zMax, body[i].z); }
                Assert.That(zMax - zMin, Is.InRange(0.85f, 1.05f), "the body is a unit long along z (the bend shortens it a little)");
                Assert.That(m.bounds.size.z, Is.InRange(1.2f, 1.6f), "the antennae reach 0.5 past the head");
                // Winding: the body's shell faces outward (normals point away from the axis they hug).
                var v = m.vertices; var n = m.normals;
                int outward = 0, total = 0;
                for (int r = 0; r <= CreatureMeshes.HopperSegments; r++)
                {
                    var c = Vector3.zero;
                    for (int j = 0; j < CreatureMeshes.HopperSides; j++) c += v[r * CreatureMeshes.HopperSides + j];
                    c /= CreatureMeshes.HopperSides;
                    for (int j = 0; j < CreatureMeshes.HopperSides; j++)
                    {
                        int i = r * CreatureMeshes.HopperSides + j;
                        var radial = v[i] - c; radial.z = 0f;   // across the ring, ignoring the taper along z
                        total++; if (Vector3.Dot(radial, n[i]) > 0f) outward++;
                    }
                }
                Assert.AreEqual(total, outward);
            }
            finally { UnityEngine.Object.DestroyImmediate(m); }
        }
    }
}
