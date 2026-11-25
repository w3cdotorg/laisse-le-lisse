using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse.Tests
{
    public class SailTests
    {
        GameObject host;
        Sail sail;
        Material hull, cloth;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("sail-test");
            sail = host.AddComponent<Sail>();
            hull = new Material(Shader.Find("HDRP/Lit"));
            cloth = new Material(Shader.Find("HDRP/Lit"));
            sail.Hull = hull; sail.Cloth = cloth;
            sail.Ensure();
        }

        [TearDown]
        public void TearDown()
        {
            sail.ReleaseMesh();
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(hull); Object.DestroyImmediate(cloth);
        }

        static LifeDraw.Plan PlanOf(Beach b, bool underWay, int seed = 11) => new LifeDraw.Plan(b, 1, 0, underWay, 2, seed, 3);

        [Test]
        public void Ensure_HasNoCollider_AndNoShadow()
        {
            Assert.AreEqual(1, host.transform.childCount);
            var child = host.transform.GetChild(0);
            Assert.AreEqual("Sail", child.name);
            Assert.IsFalse(child.gameObject.activeSelf);
            Assert.AreEqual(0, host.GetComponentsInChildren<Collider>(true).Length);
            Assert.AreEqual(0, host.GetComponentsInChildren<Collider2D>(true).Length);
            Assert.AreEqual(ShadowCastingMode.Off, child.GetComponent<MeshRenderer>().shadowCastingMode);
            Assert.IsNotNull(child.GetComponent<MeshFilter>().sharedMesh);
            sail.Ensure();
            Assert.AreEqual(1, host.transform.childCount, "idempotent");
        }

        [Test]
        public void Visit_AtNight_NeverShows()
        {
            sail.Visit(Beach.MerDeLait, PlanOf(Beach.MerDeLait, true), 0);
            foreach (double t in new[] { 0.0, 500, 5000 }) { sail.Tick(t); Assert.IsFalse(sail.Visible, "at " + t); }
        }

        [Test]
        public void Tick_PutsItOnTheSea()
        {
            sail.Visit(Beach.GrandePlage, PlanOf(Beach.GrandePlage, true), 100);
            sail.Tick(100);
            Assert.IsTrue(sail.Visible);
            var p = host.transform.GetChild(0).position;
            Assert.AreEqual(0f, p.y, 0.4f);
            float d = new Vector2(p.x, p.z).magnitude;
            Assert.GreaterOrEqual(d, SailCourse.MinDistance); Assert.LessOrEqual(d, SailCourse.MaxDistance / Mathf.Cos(SailCourse.EdgeDeg * Mathf.Deg2Rad) + 0.5f);
        }

        [Test]
        public void Tick_DoesNotReadRendererMaterial()
        {
            sail.Visit(Beach.GrandePlage, PlanOf(Beach.GrandePlage, true), 0);
            for (int i = 0; i < 10; i++) sail.Tick(i * 3.0);
            var r = host.transform.GetChild(0).GetComponent<MeshRenderer>();
            var shared = r.sharedMaterials;
            Assert.AreSame(hull, shared[0]);
            Assert.AreSame(cloth, shared[1]);
        }

        [Test]
        public void Tick_DyesTheClothWithABlock()
        {
            // a tanned seed shows the tan, a white one the white
            Color seen = default;
            for (int seed = 0; seed < 60; seed++)
            {
                sail.Visit(Beach.GrandePlage, PlanOf(Beach.GrandePlage, true, seed), 0);
                sail.Tick(0);
                var block = new MaterialPropertyBlock();
                host.transform.GetChild(0).GetComponent<MeshRenderer>().GetPropertyBlock(block, 1);
                seen = block.GetColor("_BaseColor");
                Assert.IsTrue(seen == Sail.White || seen == Sail.Tan, "seed " + seed);
                bool tanned = new SailCourse(seed, true).At(0).Tanned;
                Assert.IsTrue(seen == (tanned ? Sail.Tan : Sail.White), "seed " + seed);   // Color == is approximate (the block stores it converted)
            }
        }

        [Test]
        public void OnLaGreve_NoNewCrossingAfterTheLastStart()
        {
            float minutes = 25f;     // past SailLastStartMinutes
            sail.EveningMinutes = () => minutes;
            sail.Visit(Beach.GreveDuSoir, PlanOf(Beach.GreveDuSoir, false, 4), 0);
            for (double t = 0; t < 400; t += 10) { sail.Tick(t); Assert.IsFalse(sail.Visible, "at " + t); }
            minutes = 0f;
            sail.Visit(Beach.GreveDuSoir, PlanOf(Beach.GreveDuSoir, false, 4), 1000);
            bool seen = false;
            for (double t = 1000; t < 1400; t += 5) { sail.Tick(t); seen |= sail.Visible; }
            Assert.IsTrue(seen);
        }

        [Test]
        public void SailMesh_HasTheBoatsMeasures()
        {
            var mesh = SailMesh.Build();
            try
            {
                Assert.AreEqual(2, mesh.subMeshCount);
                var hullBounds = mesh.GetSubMesh(0).bounds;
                Assert.AreEqual(7f, hullBounds.size.z, 0.01f);
                Assert.AreEqual(2.4f, hullBounds.size.x, 0.01f);
                Assert.AreEqual(0.8f, hullBounds.max.y, 0.01f);
                Assert.Greater(hullBounds.max.z, 0f, "the bow points along +z");
                Assert.Greater(mesh.GetSubMesh(1).bounds.max.y, 8f, "the sails stand on a 9 m mast");
            }
            finally { Object.DestroyImmediate(mesh); }
        }
    }
}
