using System;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class WaterRingsTests
    {
        static readonly Vector3 From = new Vector3(0.06f, 0.75f, 0.35f);
        GameObject host, sourceHost, body;
        WaterRings rings;
        ThrownThings things;
        Material material;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("rings-test");
            rings = host.AddComponent<WaterRings>();
            material = new Material(Shader.Find("HDRP/Unlit"));
            rings.Material = material;
        }

        [TearDown]
        public void TearDown()
        {
            rings.ReleaseMesh();
            UnityEngine.Object.DestroyImmediate(host);
            if (sourceHost != null) UnityEngine.Object.DestroyImmediate(sourceHost);
            if (body != null) UnityEngine.Object.DestroyImmediate(body);
            UnityEngine.Object.DestroyImmediate(material);
        }

        int ActiveQuads()
        {
            int n = 0;
            foreach (Transform c in host.transform) if (c.gameObject.activeSelf) n++;
            return n;
        }

        void UseSource()
        {
            sourceHost = new GameObject("source");
            things = sourceHost.AddComponent<ThrownThings>();
            body = new GameObject("body");
            rings.Source = things;
            rings.Ensure();
        }

        static SkimPath Sinking(float strength, float quality)
            => SkimLaw.Throw(From, strength, 1f, new SkimTraits(quality, false), 0f, SandRelief.Height);

        [Test]
        public void RadiusAndAlpha_StartSmallAndClear_EndWideAndGone()
        {
            Assert.That(WaterRings.RadiusAt(0f, 0.1f, 1f), Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(WaterRings.RadiusAt(1f, 0.1f, 1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(WaterRings.RadiusAt(0.5f, 0.1f, 1f), Is.GreaterThan(0.55f), "fast then slow: more than half the way by half the time");
            Assert.That(WaterRings.AlphaAt(0f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(WaterRings.AlphaAt(0.08f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(WaterRings.AlphaAt(1f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(WaterRings.AlphaAt(0.5f), Is.InRange(0.01f, 0.99f));
        }

        [Test]
        public void EndRadiusFor_GrowsWithDistance_WithinItsBounds()
        {
            Assert.That(WaterRings.EndRadiusFor(7f), Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(WaterRings.EndRadiusFor(25f), Is.EqualTo(2.2f).Within(1e-5f));
            Assert.That(WaterRings.EndRadiusFor(1f), Is.EqualTo(0.6f).Within(1e-5f), "clamped under");
            Assert.That(WaterRings.EndRadiusFor(80f), Is.EqualTo(2.2f).Within(1e-5f), "clamped over");
            Assert.That(WaterRings.EndRadiusFor(16f), Is.GreaterThan(WaterRings.EndRadiusFor(10f)));
        }

        [Test]
        public void Show_UsesAQuadOfThePool_AndTickFreesIt()
        {
            rings.Ensure();
            Assert.That(rings.Live, Is.EqualTo(0));
            Assert.That(ActiveQuads(), Is.EqualTo(0));
            rings.Show(new Vector3(1f, 0.3f, 9f), 0.05f, 0.5f);
            Assert.That(rings.Live, Is.EqualTo(1));
            Assert.That(ActiveQuads(), Is.EqualTo(1));
            rings.Tick(WaterRings.Seconds * 0.5f);
            Assert.That(rings.Live, Is.EqualTo(1));
            rings.Tick(WaterRings.Seconds * 0.5f + 0.01f);
            Assert.That(rings.Live, Is.EqualTo(0));
            Assert.That(ActiveQuads(), Is.EqualTo(0));
        }

        [Test]
        public void ARing_LiesAboveThePointItIsGiven_AndGrows()
        {
            rings.Ensure();
            rings.Show(new Vector3(1f, 0.3f, 9f), 0.05f, 0.5f);
            Transform quad = null;
            foreach (Transform c in host.transform) if (c.gameObject.activeSelf) quad = c;
            Assert.That(quad, Is.Not.Null);
            Assert.That(quad.position.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(quad.position.z, Is.EqualTo(9f).Within(1e-4f));
            Assert.That(quad.position.y, Is.EqualTo(0.3f + WaterRings.Lift).Within(1e-4f));
            rings.Tick(WaterRings.Seconds * 0.5f);
            Assert.That(quad.localScale.x, Is.GreaterThan(0.2f), "its diameter has grown");
            Assert.That(quad.GetComponent<MeshRenderer>().shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            Assert.That(quad.GetComponent<MeshRenderer>().receiveShadows, Is.False);
            Assert.That(quad.GetComponent<MeshRenderer>().motionVectorGenerationMode, Is.EqualTo(MotionVectorGenerationMode.ForceNoMotion));
        }

        [Test]
        public void ADelayedRing_WaitsHidden()
        {
            rings.Ensure();
            rings.Show(new Vector3(0f, 0f, 9f), 0.05f, 0.5f, 0.25f);
            Assert.That(rings.Live, Is.EqualTo(1));
            Assert.That(ActiveQuads(), Is.EqualTo(0), "not yet");
            rings.Tick(0.3f);
            Assert.That(ActiveQuads(), Is.EqualTo(1));
        }

        [Test]
        public void SeventeenRings_TakeTheOldest_NoException()
        {
            rings.Ensure();
            Assert.DoesNotThrow(() =>
            {
                for (int i = 0; i < WaterRings.Pool + 1; i++) rings.Show(new Vector3(i, 0f, 9f), 0.05f, 0.5f);
            });
            Assert.That(rings.Live, Is.EqualTo(WaterRings.Pool));
            Assert.That(ActiveQuads(), Is.EqualTo(WaterRings.Pool));
        }

        [Test]
        public void ASkip_ShowsOneRing_ASink_Two()
        {
            UseSource();
            var path = Sinking(0.5f, 0.9f);
            Assume.That(path.End, Is.EqualTo(SkimEnd.Sank));
            Assume.That(path.Skips, Is.GreaterThanOrEqualTo(1));
            things.Launch(body.transform, path, true);
            things.Tick(path.TouchTimes[0] + 0.001f);
            Assert.That(rings.Live, Is.EqualTo(1), "the first touch is a skip: one ring");
            things.Tick(100f);
            Assert.That(rings.Live, Is.EqualTo(path.Skips + 2), "a ring per skip, then two where it sank");
        }

        [Test]
        public void ASinkAtOnce_ShowsTwoRings()
        {
            UseSource();
            var path = SkimLaw.ThrowAtSpeed(From, 11f, 1f, new SkimTraits(0f, false), 0f, SandRelief.Height);
            Assume.That(path.End, Is.EqualTo(SkimEnd.Sank));
            Assume.That(path.Skips, Is.EqualTo(0));
            things.Launch(body.transform, path, false);
            things.Tick(100f);
            Assert.That(rings.Live, Is.EqualTo(2));
        }

        [Test]
        public void Ensure_Twice_MakesNoSecondPool_NorASecondSubscription()
        {
            UseSource();
            rings.Ensure();
            Assert.That(host.transform.childCount, Is.EqualTo(WaterRings.Pool));
            var path = Sinking(0.5f, 0.9f);
            Assume.That(path.Skips, Is.GreaterThanOrEqualTo(1));
            things.Launch(body.transform, path, true);
            things.Tick(path.TouchTimes[0] + 0.001f);
            Assert.That(rings.Live, Is.EqualTo(1), "subscribed once, not twice");
        }

        [Test]
        public void RingTexture_IsARing()
        {
            var t = WaterRings.RingTexture();
            try
            {
                int n = t.width;
                Assert.That(t.mipmapCount, Is.GreaterThan(1), "one mip chain");
                Assert.That(t.GetPixel(n / 2, n / 2).a, Is.LessThan(0.05f), "clear at the centre");
                Assert.That(t.GetPixel(0, 0).a, Is.EqualTo(0f).Within(1e-3f), "and at the corners");
                Assert.That(t.GetPixel(n - 1, n - 1).a, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(t.GetPixel(n / 2 + (int)(0.8f * n * 0.5f), n / 2).a, Is.GreaterThan(0.5f), "a ring at 0.8 of the half-width");
            }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }

        // GC.GetAllocatedBytesForCurrentThread answers 0 in this runtime whatever is allocated, so the meter is the Mono heap in
        // use, over a long run, with a control proving it counts (as ThrownThingsTests does).
        const string NoMeter = "the Mono heap meter does not move in this runtime: the measure would prove nothing";
        const long MeterNoise = 16384;
        static byte[][] keep;
        static long Meter() => UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        static long Grew(Action work)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int collections = GC.CollectionCount(0);
                long before = Meter();
                work();
                long after = Meter();
                if (GC.CollectionCount(0) == collections) return after - before;
            }
            return long.MinValue;
        }
        static bool MeterWorks() => Grew(() => { keep = new byte[256][]; for (int i = 0; i < keep.Length; i++) keep[i] = new byte[256]; }) >= 32768;

        [Test]
        public void AllocationMeter_Counts() => Assert.That(MeterWorks(), Is.True, "256 arrays of 256 bytes must move the Mono heap meter");

        [Test]
        public void Tick_AllocatesNothing()
        {
            if (!MeterWorks()) Assert.Ignore(NoMeter);
            rings.Ensure();
            rings.Show(new Vector3(0f, 0f, 9f), 0.05f, 0.5f);
            rings.Show(new Vector3(1f, 0f, 12f), 0.05f, 0.9f);
            rings.Show(new Vector3(2f, 0f, 12f), 0.05f, 0.9f, 0.01f);
            for (int i = 0; i < 100; i++) rings.Tick(0.00001f);   // warm-up
            long grew = Grew(() => { for (int i = 0; i < 25000; i++) rings.Tick(0.00005f); });
            Assert.That(rings.Live, Is.EqualTo(3), "still showing after the run");
            Assert.That(grew, Is.Not.EqualTo(long.MinValue), "a window without a collection");
            Assert.That(grew, Is.LessThan(MeterNoise), "more than a byte a tick would have shown");
        }

        [Test]
        public void ARing_FollowsTheSea_NotTheHeightOfTheTouch()
        {
            var sea = new GameObject("sea").transform;
            try
            {
                sea.position = new Vector3(0f, 0.10f, 0f);
                rings.Sea = sea;
                rings.Ensure();
                rings.Show(new Vector3(1f, 0.3f, 9f), 0.05f, 0.5f);
                rings.Show(new Vector3(2f, 0.3f, 9f), 0.05f, 0.5f, 0.5f);   // delayed: it rides too
                rings.Tick(0.01f);
                foreach (Transform c in host.transform) if (c.gameObject.activeSelf) Assert.That(c.position.y, Is.EqualTo(0.10f + WaterRings.Lift).Within(1e-5f));
                sea.position = new Vector3(0f, -0.08f, 0f);
                rings.Tick(0.01f);
                foreach (Transform c in host.transform) if (c.gameObject.activeSelf) Assert.That(c.position.y, Is.EqualTo(-0.08f + WaterRings.Lift).Within(1e-5f), "the sea fell, the ring fell");
                sea.position = new Vector3(0f, 0.05f, 0f);
                rings.Tick(0.6f);   // the delayed one appears at the sea's height, not the touch's
                int shown = 0;
                foreach (Transform c in host.transform) if (c.gameObject.activeSelf) { shown++; Assert.That(c.position.y, Is.EqualTo(0.05f + WaterRings.Lift).Within(1e-5f)); }
                Assert.That(shown, Is.EqualTo(2));
            }
            finally { rings.Sea = null; UnityEngine.Object.DestroyImmediate(sea.gameObject); }
        }

        [Test]
        public void Clear_LeavesNothingLive_DelayedRingsIncluded()
        {
            rings.Ensure();
            rings.Show(new Vector3(0f, 0f, 9f), 0.05f, 0.5f);
            rings.Show(new Vector3(1f, 0f, 9f), 0.05f, 0.5f, 0.25f);
            rings.Tick(0.3f);
            Assert.That(rings.Live, Is.EqualTo(2));
            rings.Clear();
            Assert.That(rings.Live, Is.EqualTo(0));
            Assert.That(ActiveQuads(), Is.EqualTo(0));
            rings.Tick(1f);
            Assert.That(ActiveQuads(), Is.EqualTo(0), "a cleared delayed ring never appears");
        }

        [Test]
        public void ARing_IsDrawnWithTheRadiusAndAlphaOfItsAge()
        {
            rings.Ensure();
            rings.Show(new Vector3(1f, 0.3f, 9f), 0.05f, 0.5f);
            rings.Tick(WaterRings.Seconds * 0.5f);
            Transform quad = null;
            foreach (Transform c in host.transform) if (c.gameObject.activeSelf) quad = c;
            Assert.That(quad.localScale.x, Is.EqualTo(2f * WaterRings.RadiusAt(0.5f, 0.05f, 0.5f)).Within(1e-5f), "the scale is a diameter: twice the radius");
            Assert.That(quad.localScale.z, Is.EqualTo(quad.localScale.x));
            var block = new MaterialPropertyBlock();
            quad.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            Assert.That(block.GetColor("_UnlitColor").a, Is.EqualTo(WaterRings.AlphaAt(0.5f)).Within(1e-5f));
            Assert.That(block.GetColor("_BaseColor").a, Is.EqualTo(WaterRings.AlphaAt(0.5f)).Within(1e-5f));
        }

        [Test]
        public void ASkipsRing_IsSizedByItsDistanceFromTheEye()
        {
            UseSource();
            var path = Sinking(0.5f, 0.9f);
            Assume.That(path.Skips, Is.GreaterThanOrEqualTo(1));
            var touch = path.Touches[0];
            var eye = new GameObject("eye").transform;
            try
            {
                foreach (var eyeAt in new[] { new Vector3(0f, 1f, 0f), new Vector3(touch.x, 1f, touch.z - 9f) })
                {
                    eye.position = eyeAt;
                    rings.Eye = eye;
                    rings.Clear();
                    things.Launch(new GameObject("b").transform, path, true);   // a fresh body each: the body of an earlier launch may still fly
                    things.Tick(path.TouchTimes[0] + 0.001f);
                    rings.Tick(WaterRings.Seconds * 0.999f - 0.001f);
                    Transform quad = null;
                    foreach (Transform c in host.transform) if (c.gameObject.activeSelf) quad = c;
                    Assert.That(quad, Is.Not.Null);
                    float distance = new Vector2(touch.x - eyeAt.x, touch.z - eyeAt.z).magnitude;
                    Assert.That(quad.localScale.x * 0.5f, Is.EqualTo(WaterRings.EndRadiusFor(distance)).Within(0.01f), "distance " + distance);
                    things.Clear();
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(eye.gameObject); }
        }

        [Test]
        public void ARing_IsTintedWarm_AndTheTintsAlphaMultipliesTheAgesAlpha()
        {
            rings.Tint = new Color(1f, 0.96f, 0.88f, 0.5f);
            rings.Ensure();
            rings.Show(new Vector3(1f, 0.3f, 9f), 0.05f, 0.5f);
            rings.Tick(WaterRings.Seconds * 0.5f);
            Transform quad = null;
            foreach (Transform c in host.transform) if (c.gameObject.activeSelf) quad = c;
            var block = new MaterialPropertyBlock();
            quad.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            foreach (var name in new[] { "_UnlitColor", "_BaseColor" })
            {
                var c = block.GetColor(name);
                Assert.That(c.r, Is.EqualTo(1f).Within(1e-5f), name);
                Assert.That(c.g, Is.EqualTo(0.96f).Within(1e-5f), name);
                Assert.That(c.b, Is.EqualTo(0.88f).Within(1e-5f), name);
                Assert.That(c.a, Is.EqualTo(0.5f * WaterRings.AlphaAt(0.5f)).Within(1e-5f), name);
            }
        }

        [Test]
        public void TheDefaultTint_IsWhiteAndOpaque()
        {
            Assert.That(rings.Tint, Is.EqualTo(Color.white));
        }

        [Test]
        public void Shown_CountsEveryRingPresented_AndNeverGoesBack()
        {
            rings.Ensure();
            Assert.That(rings.Shown, Is.EqualTo(0));
            rings.Show(new Vector3(0f, 0f, 9f), 0.05f, 0.5f);
            Assert.That(rings.Shown, Is.EqualTo(1));
            rings.Show(new Vector3(1f, 0f, 9f), 0.05f, 0.5f, 0.25f);
            Assert.That(rings.Shown, Is.EqualTo(1), "a delayed ring is not shown yet");
            rings.Tick(0.3f);
            Assert.That(rings.Shown, Is.EqualTo(2));
            rings.Show(new Vector3(2f, 0f, 9f), 0.05f, 0.5f, 0.25f);
            rings.Clear();
            rings.Tick(1f);
            Assert.That(rings.Shown, Is.EqualTo(2), "a cleared delayed ring never counts, and Clear takes nothing back");
            rings.Ensure();
            Assert.That(rings.Shown, Is.EqualTo(2), "Ensure again does not reset it");
        }

        [Test]
        public void ASkipAndASink_CountTheirRings()
        {
            UseSource();
            var path = Sinking(0.5f, 0.9f);
            Assume.That(path.Skips, Is.GreaterThanOrEqualTo(1));
            things.Launch(body.transform, path, true);
            things.Tick(100f);
            rings.Tick(0.3f);
            Assert.That(rings.Shown, Is.EqualTo(path.Skips + 2), "a ring per skip, two where it sank, the second after its delay");
        }

        [Test]
        public void APrewarmedRing_IsLiveAndDrawnForThreeFrames_ThenFree_AndNeverShown()
        {
            rings.Ensure();
            rings.Prewarm(new Vector3(0f, 0.1f, 12f));
            Assert.That(rings.Live, Is.EqualTo(1));
            Assert.That(rings.Shown, Is.EqualTo(0), "a prewarm is not a ring shown");
            Assert.That(ActiveQuads(), Is.EqualTo(1), "really rendered: its quad is active");
            Transform quad = null;
            foreach (Transform c in host.transform) if (c.gameObject.activeSelf) quad = c;
            var block = new MaterialPropertyBlock();
            quad.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            Assert.That(block.GetColor("_UnlitColor").a, Is.EqualTo(1f / 255f).Within(1e-5f), "a whisper of alpha");
            Assert.That(block.GetColor("_BaseColor").a, Is.EqualTo(1f / 255f).Within(1e-5f));
            Assert.That(quad.position.y, Is.EqualTo(0.1f + WaterRings.Lift).Within(1e-5f), "on the sea's plane");
            Assert.That(quad.position.z, Is.EqualTo(12f).Within(1e-5f));
            Assert.That(quad.localScale.x, Is.GreaterThan(0.1f));
            for (int i = 0; i < WaterRings.PrewarmFrames; i++)
            {
                rings.Tick(0.016f);   // each of the three frames renders it before the next Tick frees it
                Assert.That(rings.Live, Is.EqualTo(1), "still live after tick " + (i + 1));
                Assert.That(ActiveQuads(), Is.EqualTo(1));
            }
            rings.Tick(0.016f);
            Assert.That(rings.Live, Is.EqualTo(0));
            Assert.That(ActiveQuads(), Is.EqualTo(0));
            Assert.That(rings.Shown, Is.EqualTo(0));
            rings.Show(new Vector3(0f, 0f, 9f), 0.05f, 0.5f);
            Assert.That(rings.Live, Is.EqualTo(1), "the slot is free for a real ring");
            Assert.That(rings.Shown, Is.EqualTo(1));
        }

        [Test]
        public void Prewarm_WithThePoolFull_TakesNothingFromARealRing()
        {
            rings.Ensure();
            for (int i = 0; i < WaterRings.Pool; i++) rings.Show(new Vector3(i, 0f, 9f), 0.05f, 0.5f);
            Assert.That(rings.Live, Is.EqualTo(WaterRings.Pool));
            int shown = rings.Shown;
            rings.Prewarm(new Vector3(0f, 0f, 12f));
            Assert.That(rings.Live, Is.EqualTo(WaterRings.Pool));
            Assert.That(rings.Shown, Is.EqualTo(shown));
            rings.Tick(0.016f);
            Assert.That(rings.Live, Is.EqualTo(WaterRings.Pool), "no real ring was freed by the prewarm's tick count");
        }

        [Test]
        public void ARealRing_TakingThePrewarmedSlot_IsNotFreedAsAPrewarm()
        {
            rings.Ensure();
            rings.Prewarm(new Vector3(0f, 0f, 12f));   // the oldest of the pool
            for (int i = 0; i < WaterRings.Pool - 1; i++) rings.Show(new Vector3(i, 0f, 9f), 0.05f, 0.5f);
            Assert.That(rings.Live, Is.EqualTo(WaterRings.Pool));
            rings.Show(new Vector3(99f, 0f, 9f), 0.05f, 0.5f);   // the pool is full: the oldest goes, and it is the prewarm
            for (int i = 0; i < 10; i++) rings.Tick(0.016f);
            Assert.That(rings.Live, Is.EqualTo(WaterRings.Pool), "ten frames later every real ring still lives");
        }

        [Test]
        public void ReleaseMesh_DestroysTheSharedQuad()
        {
            rings.Ensure();
            var mesh = host.transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh, Is.Not.Null);
            Assert.That(mesh.vertexCount, Is.EqualTo(4));
            rings.ReleaseMesh();
            Assert.That(mesh == null, Is.True);
            rings.Ensure();   // and a later Ensure gives the pool a fresh one
            Assert.That(host.transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
        }

        [Test]
        public void Gleam_DimsARing_WithoutTouchingTheTint()
        {
            rings.Ensure();
            rings.Tint = new Color(1f, 0.9f, 0.8f, 0.5f);
            rings.Show(new Vector3(1f, 0.3f, 9f), 0.05f, 0.5f);
            rings.Tick(WaterRings.Seconds * 0.08f);
            MeshRenderer r = null;
            foreach (Transform c in host.transform) if (c.gameObject.activeSelf) r = c.GetComponent<MeshRenderer>();
            Assert.That(r, Is.Not.Null);
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            var full = block.GetColor("_BaseColor").a;
            Assert.That(full, Is.GreaterThan(0.1f));
            rings.Gleam = 0.2f;
            rings.Tick(0f);
            r.GetPropertyBlock(block);
            Assert.That(block.GetColor("_BaseColor").a, Is.EqualTo(full * 0.2f).Within(1e-3f));
            Assert.That(block.GetColor("_UnlitColor").a, Is.EqualTo(full * 0.2f).Within(1e-3f));
            Assert.That(rings.Tint, Is.EqualTo(new Color(1f, 0.9f, 0.8f, 0.5f)), "the tint itself is never changed");
        }
    }
}
