using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class SeaGazeTests
    {
        const float RestStart = 2f, RestEnd = 25f;
        GameObject host, volumeHost, sourceHost, body;
        SeaGaze gaze;
        Volume volume;
        VolumeProfile shared;
        ThrownThings things;
        WaterRings rings;
        Material material;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("gaze-test");
            gaze = host.AddComponent<SeaGaze>();
            volumeHost = new GameObject("volume");
            volume = volumeHost.AddComponent<Volume>();
            shared = ScriptableObject.CreateInstance<VolumeProfile>();
            var dof = shared.Add<DepthOfField>(true);
            dof.farFocusStart.value = RestStart; dof.farFocusEnd.value = RestEnd;
            volume.sharedProfile = shared;
            sourceHost = new GameObject("things");
            things = sourceHost.AddComponent<ThrownThings>();
            var ringHost = new GameObject("rings");
            ringHost.transform.SetParent(sourceHost.transform, false);
            rings = ringHost.AddComponent<WaterRings>();
            material = new Material(Shader.Find("HDRP/Unlit"));
            rings.Material = material;
            rings.Ensure();
            body = new GameObject("body");
            gaze.Volume = volume; gaze.Thrown = things; gaze.Rings = rings;
        }

        [TearDown]
        public void TearDown()
        {
            rings.ReleaseMesh();
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(volumeHost);
            UnityEngine.Object.DestroyImmediate(sourceHost);
            UnityEngine.Object.DestroyImmediate(body);
            UnityEngine.Object.DestroyImmediate(material);
            UnityEngine.Object.DestroyImmediate(shared);
        }

        DepthOfField Dof() { volume.profile.TryGet<DepthOfField>(out var d); return d; }

        static SkimPath SomePath() => SkimLaw.Throw(new Vector3(0.06f, 0.75f, 0.35f), 0.5f, 1f, new SkimTraits(0.9f, false), 0f, SandRelief.Height);

        [Test]
        public void Step_GoesOutInThreeTenthsAndBackInAndAHalfSeconds_AndClamps()
        {
            Assert.That(SeaGaze.Step(0f, true, SeaGaze.InSeconds), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(SeaGaze.Step(0f, true, SeaGaze.InSeconds * 0.5f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(SeaGaze.Step(1f, false, SeaGaze.OutSeconds), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(SeaGaze.Step(1f, false, SeaGaze.OutSeconds * 0.25f), Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(SeaGaze.Step(0.9f, true, 5f), Is.EqualTo(1f), "clamped over");
            Assert.That(SeaGaze.Step(0.1f, false, 5f), Is.EqualTo(0f), "clamped under");
            Assert.That(SeaGaze.Step(0.4f, true, 0f), Is.EqualTo(0.4f).Within(1e-6f), "no time, no step");
            Assert.That(SeaGaze.Step(0.4f, true, -1f), Is.EqualTo(0.4f).Within(1e-6f), "no negative time");
            Assert.That(SeaGaze.InSeconds, Is.LessThan(SeaGaze.OutSeconds), "the eye goes out quickly and comes back slowly");
        }

        [Test]
        public void Far_IsTheRestAtZero_TheOutValueAtOne_AndASmoothBlendBetween()
        {
            Assert.That(SeaGaze.Far(25f, 90f, 0f), Is.EqualTo(25f).Within(1e-5f));
            Assert.That(SeaGaze.Far(25f, 90f, 1f), Is.EqualTo(90f).Within(1e-5f));
            Assert.That(SeaGaze.Far(25f, 90f, 0.5f), Is.EqualTo(57.5f).Within(1e-4f), "a smoothstep is half at half");
            Assert.That(SeaGaze.Far(25f, 90f, 0.25f), Is.LessThan(25f + 65f * 0.25f), "and slower than a line at the start");
            Assert.That(SeaGaze.Far(25f, 90f, -1f), Is.EqualTo(25f).Within(1e-5f), "clamped");
            Assert.That(SeaGaze.Far(25f, 90f, 2f), Is.EqualTo(90f).Within(1e-5f), "clamped");
        }

        [Test]
        public void AFlight_PullsTheFarFocusOut_AndItsEndBringsItBackExactly()
        {
            gaze.Ensure();
            var path = SomePath();
            things.Launch(body.transform, path, true);
            Assert.That(things.InFlight, Is.EqualTo(1));
            gaze.Tick(SeaGaze.InSeconds + 0.01f);
            Assert.That(gaze.Out01, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.FarStartOut).Within(1e-4f));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.FarEndOut).Within(1e-4f));
            things.Tick(100f);   // it lands or sinks: and the rings it made live on
            Assert.That(things.InFlight, Is.EqualTo(0));
            gaze.Tick(0.5f);
            Assert.That(Dof().farFocusEnd.value, Is.GreaterThan(RestEnd + 1f), "a live ring still holds the eye out");
            rings.Clear();
            for (int i = 0; i < 20; i++) gaze.Tick(0.1f);
            Assert.That(gaze.Out01, Is.EqualTo(0f));
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart), "exactly the rest values, not nearly");
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
        }

        [Test]
        public void ALiveRing_AloneHoldsTheEyeOut()
        {
            gaze.Ensure();
            rings.Show(new Vector3(0f, 0f, 12f), 0.05f, 0.5f);
            gaze.Tick(SeaGaze.InSeconds);
            Assert.That(gaze.Out01, Is.EqualTo(1f).Within(1e-5f));
            rings.Tick(WaterRings.Seconds + 0.1f);
            for (int i = 0; i < 20; i++) gaze.Tick(0.1f);
            Assert.That(gaze.Out01, Is.EqualTo(0f));
        }

        [Test]
        public void NothingFlying_NothingLive_TheFocusStaysAtRest()
        {
            gaze.Ensure();
            gaze.Tick(1f);
            Assert.That(gaze.Out01, Is.EqualTo(0f));
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
        }

        [Test]
        public void NoVolume_NoDepthOfField_NoSource_NoException()
        {
            Assert.DoesNotThrow(() =>
            {
                gaze.Volume = null; gaze.Thrown = null; gaze.Rings = null;
                gaze.Ensure(); gaze.Tick(0.1f);
                gaze.Volume = volume;   // a volume whose profile has no depth of field
                var bare = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.sharedProfile = bare;
                gaze.Thrown = things;
                gaze.Ensure(); gaze.Tick(0.1f);
                volume.sharedProfile = shared;
                UnityEngine.Object.DestroyImmediate(bare);
            });
        }

        [Test]
        public void TheSharedProfileAsset_IsNeverWritten()
        {
            gaze.Ensure();
            things.Launch(body.transform, SomePath(), true);
            gaze.Tick(SeaGaze.InSeconds + 0.01f);
            Assert.That(Dof().farFocusEnd.value, Is.GreaterThan(RestEnd + 1f));
            shared.TryGet<DepthOfField>(out var sharedDof);
            Assert.That(sharedDof.farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(sharedDof.farFocusEnd.value, Is.EqualTo(RestEnd));
            Assert.That(volume.profile, Is.Not.SameAs(shared), "the gaze writes the runtime instance");
        }

        [Test]
        public void Disabling_PutsTheRestValuesBack()
        {
            gaze.Ensure();
            things.Launch(body.transform, SomePath(), true);
            gaze.Tick(SeaGaze.InSeconds + 0.01f);
            gaze.Restore();   // what OnDisable and OnDestroy call (an EditMode component does not run them by itself)
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
        }

        [Test]
        public void AFeatherFluttering_DoesNotPullTheFocus()
        {
            gaze.Ensure();
            var feather = SkimLaw.Throw(new Vector3(0.06f, 0.75f, 0.35f), 0.5f, 1f, new SkimTraits(0f, true), 0f, SandRelief.Height);
            Assume.That(feather.End, Is.EqualTo(SkimEnd.Fluttered));
            things.Launch(body.transform, feather, false);
            Assert.That(things.InFlight, Is.EqualTo(1));
            gaze.Tick(SeaGaze.InSeconds + 0.5f);
            Assert.That(gaze.Out01, Is.EqualTo(0f), "the eye stays home for a feather two metres away");
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
        }

        [Test]
        public void Sky_PushesTheFarFocusOut()
        {
            gaze.Ensure();
            gaze.Sky01 = 1f;
            gaze.Tick(0.1f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.SkyFarStart).Within(1e-3f));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.SkyFarEnd).Within(1e-3f));
            gaze.Sky01 = 0f;
            gaze.Tick(0.1f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart), "exactly the rest values again");
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
        }

        [Test]
        public void Near_ALick_BringsTheNearBlurIn_AndGoneItIsBackExactly()
        {
            // Plan 27: for a lick the hand brings the thing to 28 cm and a tongue comes nearer still; the rest (sharp from 0.3 m) would blur both.
            Dof().nearFocusStart.value = 0.1f; Dof().nearFocusEnd.value = 0.3f;
            gaze.Ensure();
            gaze.Near01 = 1f;
            gaze.Tick(0.1f);
            Assert.That(Dof().nearFocusStart.value, Is.EqualTo(SeaGaze.NearStartLick).Within(1e-5f));
            Assert.That(Dof().nearFocusEnd.value, Is.EqualTo(SeaGaze.NearEndLick).Within(1e-5f));
            Assert.That(Dof().nearFocusEnd.overrideState, Is.True);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart), "the far range is not its business");
            gaze.Near01 = 0.5f;
            gaze.Tick(0.1f);
            Assert.That(Dof().nearFocusEnd.value, Is.EqualTo((0.3f + SeaGaze.NearEndLick) * 0.5f).Within(1e-4f));
            gaze.Near01 = 0f;
            gaze.Tick(0.1f);
            Assert.That(Dof().nearFocusStart.value, Is.EqualTo(0.1f), "exactly the rest values again");
            Assert.That(Dof().nearFocusEnd.value, Is.EqualTo(0.3f));
        }

        [Test]
        public void Near_Restore_PutsTheRestBack_AnotherVolumeToo_AndNoVolumeIsNoException()
        {
            Dof().nearFocusStart.value = 0.1f; Dof().nearFocusEnd.value = 0.3f;
            gaze.Ensure();
            gaze.Near01 = 1f;
            gaze.Tick(0.1f);
            gaze.Restore();   // what OnDisable and OnDestroy call
            Assert.That(Dof().nearFocusEnd.value, Is.EqualTo(0.3f));
            gaze.Near01 = 1f;
            gaze.Tick(0.1f);
            var left = Dof();
            var otherHost = new GameObject("other volume");
            try
            {
                var other = otherHost.AddComponent<Volume>();
                other.sharedProfile = shared;
                gaze.Volume = other;
                gaze.Near01 = 0f;
                gaze.Tick(0.1f);
                Assert.That(left.nearFocusEnd.value, Is.EqualTo(0.3f), "the volume it left got its near range back");
            }
            finally { UnityEngine.Object.DestroyImmediate(otherHost); }
            gaze.Volume = null;
            Assert.DoesNotThrow(() => gaze.Tick(0.1f));
        }

        [Test]
        public void Sky_AndSea_TakeTheFarther()
        {
            gaze.Ensure();
            rings.Show(new Vector3(0f, 0f, 12f), 0.05f, 0.5f);
            gaze.Tick(SeaGaze.InSeconds);
            float sea = Dof().farFocusStart.value;
            Assert.That(sea, Is.EqualTo(SeaGaze.FarStartOut).Within(1e-3f));
            gaze.Sky01 = 0.001f;   // a gaze barely on the sky: its own range is a hair above the rest, the sea's must win
            gaze.Tick(0.001f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.FarStartOut).Within(0.05f));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.FarEndOut).Within(0.05f));
            gaze.Sky01 = 1f;       // and full on the sky, the sky's wins
            gaze.Tick(0.001f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.SkyFarStart).Within(1e-2f));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.SkyFarEnd).Within(1e-2f));
        }

        [Test]
        public void Sky_Gone_KeepsTheSeasShare()
        {
            gaze.Ensure();
            rings.Show(new Vector3(0f, 0f, 12f), 0.05f, 0.5f);
            gaze.Tick(SeaGaze.InSeconds);
            gaze.Sky01 = 1f;
            gaze.Tick(0.001f);
            gaze.Sky01 = 0f;       // the eye sat back up while the rings still run: the focus stays out at sea, it does not pop to the rest
            gaze.Tick(0.001f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.FarStartOut).Within(0.05f));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.FarEndOut).Within(0.05f));
        }

        [Test]
        public void Sky_NightRestAlreadyFarther_Stays()
        {
            gaze.Ensure();
            gaze.SetRest(30f, 4000f);
            gaze.Sky01 = 1f;
            gaze.Tick(0.1f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.SkyFarStart).Within(1e-3f), "the sky's start is farther than the night's 30");
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.SkyFarEnd).Within(1e-3f), "9000 is farther than the night's 4000");
            gaze.Sky01 = 0f;
            gaze.Tick(0.1f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(30f)); Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f));
        }

        [Test]
        public void SetRest_AtRest_WritesAtOnce()
        {
            gaze.Ensure();
            gaze.SetRest(30f, 4000f);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(30f)); Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f));
            gaze.Tick(1f);
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f), "and it stays");
            gaze.Restore();
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f), "the new rest is what a restore puts back");
        }

        [Test]
        public void SetRest_BeforeEnsure_IsKeptAndAppliedWhenTheDepthOfFieldIsFound()
        {
            gaze.SetRest(30f, 4000f);
            gaze.Ensure();
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(30f)); Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f), "Ensure does not take the profile's 25 as the rest");
            gaze.Ensure();
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f));
        }

        [Test]
        public void SetRest_WhileOut_ComesBackToTheNewRest()
        {
            gaze.Ensure();
            rings.Show(new Vector3(0f, 0f, 12f), 0.05f, 0.5f);
            gaze.Tick(SeaGaze.InSeconds);
            Assert.That(gaze.Out01, Is.EqualTo(1f).Within(1e-5f));
            gaze.SetRest(10f, 60f);
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.FarEndOut).Within(1e-4f), "still out: nothing written at once");
            rings.Tick(WaterRings.Seconds + 0.1f);
            for (int i = 0; i < 30; i++) gaze.Tick(0.1f);
            Assert.That(gaze.Out01, Is.EqualTo(0f));
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(10f)); Assert.That(Dof().farFocusEnd.value, Is.EqualTo(60f));
        }

        [Test]
        public void ARestFartherThanTheOutValue_IsNeverPulledIn()
        {
            gaze.Ensure();
            gaze.SetRest(30f, 4000f);
            rings.Show(new Vector3(0f, 0f, 12f), 0.05f, 0.5f);
            gaze.Tick(SeaGaze.InSeconds);
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(4000f), "the night's horizon stays sharp while a stone skips");
        }

        // The meter of ThrownThingsTests, with its control: nothing allocates in Tick.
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
        public void Tick_AllocatesNothing()
        {
            if (!MeterWorks()) Assert.Ignore("the Mono heap meter does not move in this runtime: the measure would prove nothing");
            gaze.Ensure();
            things.Launch(body.transform, SomePath(), true);
            for (int i = 0; i < 100; i++) gaze.Tick(0.00001f);
            long grew = Grew(() => { for (int i = 0; i < 25000; i++) gaze.Tick(0.00001f); });
            Assert.That(grew, Is.Not.EqualTo(long.MinValue), "a window without a collection");
            Assert.That(grew, Is.LessThan(MeterNoise));
        }
    }
}
