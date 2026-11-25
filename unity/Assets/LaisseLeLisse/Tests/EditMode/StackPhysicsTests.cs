using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 1: the physics ground. A real FoundView is made as FoundViewTests makes it; physics goes through
    // StackPhysics.Settle or Tick. Tolerances are millimetres; PhysX is not bit-deterministic, no exact resting pose is asserted.
    public class StackPhysicsTests
    {
        GameObject root, ground, host;
        Material template;
        StackPhysics physics;
        readonly List<GameObject> extras = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            FoundView.ResetLandingBudget();
            FoundBakery.ForceSynchronous = true;
            root = new GameObject("Root");
            template = new Material(Shader.Find("HDRP/LayeredLit"));
            ground = new GameObject("Ground");
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.AddComponent<BoxCollider>().size = new Vector3(4f, 1f, 4f);
            host = new GameObject("Physics");
            physics = host.AddComponent<StackPhysics>();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            FoundBakery.ForceSynchronous = null;
            physics.Clear();
            foreach (var go in extras) if (go != null) Object.DestroyImmediate(go);
            extras.Clear();
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(ground);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(template);
        }

        FoundView NewView(int seed, Vector3 position)
        {
            var go = new GameObject("Pebble" + seed);
            go.transform.SetParent(root.transform, false);
            var view = go.AddComponent<FoundView>();
            view.Materials = go.AddComponent<FoundMaterials>();
            view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.Materials.Shell = template;
            view.TextureSize = 64;
            view.Show(new FoundKey(seed, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
            Assert.That(view.Ready, Is.True, "a view made synchronously is Ready");
            go.transform.position = position;
            Physics.SyncTransforms();
            return view;
        }

        static Collider ColliderOf(FoundView v) => v.GetComponent<MeshCollider>();

        /// <summary>Puts the view where its collider's lowest point is at the given height, over x, z.</summary>
        static void PlaceBottomAt(FoundView v, float x, float z, float bottom)
        {
            v.transform.position = new Vector3(x, 1f, z);
            Physics.SyncTransforms();
            var dy = bottom - ColliderOf(v).bounds.min.y;
            v.transform.position += new Vector3(0f, dy, 0f);
            Physics.SyncTransforms();
        }

        [Test]
        public void Settings_AreThePlans()
        {
            Assert.That(Physics.simulationMode, Is.EqualTo(SimulationMode.Script));
#pragma warning disable CS0618
            Assert.That(Physics.autoSyncTransforms, Is.True);
#pragma warning restore CS0618
            Assert.That(Physics.defaultContactOffset, Is.EqualTo(0.002f).Within(1e-6f));
            Assert.That(Physics.bounceThreshold, Is.EqualTo(0.3f).Within(1e-6f));
            Assert.That(Physics.defaultSolverIterations, Is.EqualTo(12));
            Assert.That(Physics.defaultSolverVelocityIterations, Is.EqualTo(4));
            Assert.That(Physics.defaultMaxDepenetrationVelocity, Is.EqualTo(1f).Within(1e-6f));
        }

        [Test]
        public void Mass_FollowsTheSize()
        {
            Assert.That(StackSettings.Mass(new Vector3(0.06f, 0.02f, 0.04f)), Is.EqualTo(2600f * 0.5f * 4.8e-5f).Within(2600f * 0.5f * 4.8e-5f * 0.01f));
            Assert.That(StackSettings.Mass(new Vector3(0.001f, 0.001f, 0.001f)), Is.EqualTo(0.005f));
            Assert.That(StackSettings.Mass(Vector3.one), Is.EqualTo(2f));
        }

        [Test]
        public void ShouldRest_SleepingSlowOrLate()
        {
            Assert.That(StackSettings.ShouldRest(true, 0f, 9f), Is.True);
            Assert.That(StackSettings.ShouldRest(false, 4.1f, 0.04f), Is.True);
            Assert.That(StackSettings.ShouldRest(false, 8.1f, 3f), Is.True);
            Assert.That(StackSettings.ShouldRest(false, 3.9f, 0.04f), Is.False);
            Assert.That(StackSettings.ShouldRest(false, 4.1f, 0.06f), Is.False);
        }

        [Test]
        public void NothingFalling_NothingIsStepped()
        {
            var go = new GameObject("Bare");
            extras.Add(go);
            go.transform.position = new Vector3(0f, 1f, 0f);
            go.AddComponent<BoxCollider>();
            go.AddComponent<Rigidbody>();
            for (int i = 0; i < 20; i++) physics.Tick(0.05f);
            Assert.That(go.transform.position.y, Is.EqualTo(1f).Within(1e-6f));
            Assert.That(physics.Falling, Is.EqualTo(0));
        }

        [Test]
        public void ADroppedPebble_ComesToRest_AndIsStaticAgain()
        {
            var view = NewView(3, Vector3.zero);
            PlaceBottomAt(view, 0f, 0f, 0.05f);
            int rested = 0; FoundView who = null;
            physics.CameToRest += v => { rested++; who = v; };
            var body = physics.Drop(view);
            Assert.That(body, Is.Not.Null);
            Assert.That(physics.Falling, Is.EqualTo(1));
            Assert.That(view.GetComponent<Rigidbody>(), Is.Not.Null);
            Assert.That(((MeshCollider)ColliderOf(view)).convex, Is.True);
            Assert.That(((MeshCollider)ColliderOf(view)).sharedMaterial, Is.SameAs(StackSettings.Stone));
            var steps = physics.Settle(8f);
            Assert.That(steps, Is.GreaterThan(0));
            Assert.That(physics.Falling, Is.EqualTo(0));
            Assert.That(view.GetComponent<Rigidbody>() == null, Is.True, "no body at rest");
            Assert.That(ColliderOf(view).enabled, Is.True);
            Assert.That(((MeshCollider)ColliderOf(view)).convex, Is.True);
            Physics.SyncTransforms();
            Assert.That(ColliderOf(view).bounds.min.y, Is.EqualTo(0f).Within(0.003f));
            Assert.That(rested, Is.EqualTo(1));
            Assert.That(who, Is.SameAs(view));
        }

        [Test]
        public void ItDoesNotFallThroughAThingAtRest()
        {
            var big = NewView(5, Vector3.zero);
            PlaceBottomAt(big, 0f, 0f, 0f);
            var small = NewView(9, Vector3.zero);
            var bigBounds = ColliderOf(big).bounds;
            PlaceBottomAt(small, bigBounds.center.x, bigBounds.center.z, bigBounds.max.y + 0.03f);
            var bigPose = big.transform.position;
            physics.Drop(small);
            physics.Settle(8f);
            Physics.SyncTransforms();
            Assert.That(physics.Falling, Is.EqualTo(0));
            var a = ColliderOf(small); var b = ColliderOf(big);
            bool pen = Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out var dist);
            Assert.That(!pen || dist < 0.002f, Is.True, "penetration " + dist);
            Assert.That((big.transform.position - bigPose).magnitude, Is.LessThan(1e-5f), "the one at rest did not move");
        }

        [Test]
        public void Release_StopsTheFall_WithoutSayingItCameToRest()
        {
            var view = NewView(3, Vector3.zero);
            PlaceBottomAt(view, 0f, 0f, 0.1f);
            int rested = 0;
            physics.CameToRest += v => rested++;
            physics.Drop(view);
            physics.Release(view);
            Assert.That(physics.Falling, Is.EqualTo(0));
            Assert.That(view.GetComponent<Rigidbody>() == null, Is.True);
            Assert.That(ColliderOf(view).enabled, Is.True);
            physics.Settle(1f);
            Assert.That(rested, Is.EqualTo(0));
        }

        [Test]
        public void Drop_Twice_IsOneBody()
        {
            var view = NewView(3, Vector3.zero);
            PlaceBottomAt(view, 0f, 0f, 0.1f);
            var a = physics.Drop(view);
            var b = physics.Drop(view);
            Assert.That(b, Is.SameAs(a));
            Assert.That(physics.Falling, Is.EqualTo(1));
            Assert.That(view.GetComponents<Rigidbody>().Length, Is.EqualTo(1));
        }

        [Test]
        public void ADestroyedView_IsForgotten()
        {
            var view = NewView(3, Vector3.zero);
            PlaceBottomAt(view, 0f, 0f, 0.1f);
            physics.Drop(view);
            physics.Tick(0.01f);
            Object.DestroyImmediate(view.gameObject);
            Assert.DoesNotThrow(() => physics.Tick(0.05f));
            Assert.DoesNotThrow(() => physics.Settle(1f));
            Assert.That(physics.Falling, Is.EqualTo(0));
        }

        [Test]
        public void Clear_ReleasesEveryBody()
        {
            var a = NewView(3, Vector3.zero); PlaceBottomAt(a, -0.3f, 0f, 0.1f);
            var b = NewView(8, Vector3.zero); PlaceBottomAt(b, 0.3f, 0f, 0.1f);
            physics.Drop(a); physics.Drop(b);
            Assert.That(physics.Falling, Is.EqualTo(2));
            physics.Clear();
            Assert.That(physics.Falling, Is.EqualTo(0));
            Assert.That(a.GetComponent<Rigidbody>() == null && b.GetComponent<Rigidbody>() == null, Is.True);
        }

        [Test]
        public void ANotReadyView_DoesNotFall()
        {
            var go = new GameObject("Empty");
            go.transform.SetParent(root.transform, false);
            var view = go.AddComponent<FoundView>();
            Assert.That(view.Ready, Is.False);
            Assert.That(physics.Drop(view), Is.Null);
            Assert.That(physics.Falling, Is.EqualTo(0));
            Assert.That(FoundBody.Fall(view), Is.Null);
            Assert.DoesNotThrow(() => FoundBody.Prepare(view));
            Assert.That(go.GetComponent<Rigidbody>(), Is.Null);
        }

        [Test]
        public void Tick_TakesAtMostMaxStepsPerTick()
        {
            var view = NewView(3, Vector3.zero);
            PlaceBottomAt(view, 0f, 0f, 1f);
            var y0 = view.transform.position.y;
            physics.Drop(view);
            physics.Tick(1f);
            var dropped = y0 - view.transform.position.y;
            // PhysX integrates semi-implicitly: n steps of free fall drop g * dt^2 * n(n+1)/2, a little more than 1/2 g t^2.
            int n = StackSettings.MaxStepsPerTick;
            var limit = 0.5f * 9.81f * StackSettings.Step * StackSettings.Step * n * (n + 1) + 0.001f;
            Assert.That(dropped, Is.GreaterThan(0f), "it did fall");
            Assert.That(dropped, Is.LessThan(limit));
        }
    }
}
