using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class LieDownTests
    {
        const float RestStart = 2f, RestEnd = 25f;
        GameObject camHost, volumeHost, gazeHost, dresserHost, sunHost, lieHost;
        Camera cam;
        Volume volume;
        VolumeProfile shared;
        SeaGaze gaze;
        BeachDresser dresser;
        AudioLowPassFilter muffle;
        LieDown lie;
        Quaternion restRot;

        [SetUp]
        public void SetUp()
        {
            camHost = new GameObject("lie-cam");
            camHost.transform.position = new Vector3(0f, 0.9f, 0f);
            camHost.transform.rotation = Quaternion.Euler(19f, 0f, 0f);   // 19 degrees down
            restRot = camHost.transform.rotation;
            cam = camHost.AddComponent<Camera>();
            camHost.AddComponent<AudioListener>();   // the filter needs one beside it, as on the real Eye
            muffle = camHost.AddComponent<AudioLowPassFilter>();
            muffle.enabled = false;
            volumeHost = new GameObject("lie-volume");
            volume = volumeHost.AddComponent<Volume>();
            shared = ScriptableObject.CreateInstance<VolumeProfile>();
            shared.Add<Exposure>(true);
            var dof = shared.Add<DepthOfField>(true);
            dof.farFocusStart.value = RestStart; dof.farFocusEnd.value = RestEnd;
            volume.sharedProfile = shared;
            gazeHost = new GameObject("lie-gaze");
            gaze = gazeHost.AddComponent<SeaGaze>();
            gaze.Volume = volume;
            gaze.Ensure();
            dresserHost = new GameObject("lie-dresser");
            dresser = dresserHost.AddComponent<BeachDresser>();
            dresser.Volume = volume;
            var light = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, 11f, false, Color.white, 1000f);
            light.ZenithEv = 2f;
            dresser.ApplyLight(light);
            sunHost = new GameObject("lie-sun");
            sunHost.AddComponent<Light>();
            sunHost.transform.rotation = Quaternion.Euler(6f, 180f, 0f);   // a low sun over the sea (toward +z): the rest gaze stays at 78
            lieHost = new GameObject("lie-down");
            lie = lieHost.AddComponent<LieDown>();
            lie.Camera = cam; lie.Volume = volume; lie.Gaze = gaze; lie.Dresser = dresser; lie.Sun = sunHost.GetComponent<Light>(); lie.Muffle = muffle;
            lie.Bind();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(lieHost);
            Object.DestroyImmediate(sunHost);
            Object.DestroyImmediate(dresserHost);
            Object.DestroyImmediate(gazeHost);
            Object.DestroyImmediate(volumeHost);
            Object.DestroyImmediate(camHost);
            Object.DestroyImmediate(shared);
        }

        Exposure Exp() { volume.profile.TryGet<Exposure>(out var e); return e; }
        DepthOfField Dof() { volume.profile.TryGet<DepthOfField>(out var d); return d; }

        void Run(int ticks, float dt, Vector2 delta = default)
        {
            for (int i = 0; i < ticks; i++) { lie.Tick(dt, delta); gaze.Tick(dt); }
        }

        static float ElevationDeg(Vector3 f) => Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;

        [Test]
        public void Seated_WritesNothing()
        {
            camHost.transform.position = new Vector3(0.3f, 1.1f, 0.2f);
            camHost.transform.rotation = Quaternion.Euler(5f, 40f, 0f);
            var p = camHost.transform.position; var r = camHost.transform.rotation;
            Exp().compensation.overrideState = false;   // a profile where nobody claims the compensation: it must stay unclaimed
            Run(10, 0.1f);
            Assert.That(camHost.transform.position == p, Is.True);
            Assert.That(camHost.transform.rotation == r, Is.True);
            Assert.That(muffle.enabled, Is.False);
            Assert.That(lie.Seated, Is.True);
            Assert.That(lie.Sky01, Is.EqualTo(0f));
            Assert.That(Exp().compensation.overrideState, Is.False, "the compensation is not even claimed");
            Assert.That(Exp().compensation.value, Is.EqualTo(0f));
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
            Assert.That(gaze.Sky01, Is.EqualTo(0f));
        }

        [Test]
        public void Restore_Seated_TouchesNothing()
        {
            muffle.cutoffFrequency = 1234f;   // someone else's value: a component that took nothing gives nothing back
            Exp().compensation.overrideState = false;
            lie.Restore();
            Assert.That(muffle.cutoffFrequency, Is.EqualTo(1234f));
            Assert.That(Exp().compensation.overrideState, Is.False);
        }

        [Test]
        public void SitUp_LeavesTheCompensationAsItWasFound()
        {
            Exp().compensation.overrideState = false;
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Assert.That(Exp().compensation.overrideState, Is.True);
            lie.Logic.SitUp();
            Run(40, 0.1f);
            Assert.That(Exp().compensation.overrideState, Is.False, "as found: not left claimed at 0");
            Assert.That(Exp().compensation.value, Is.EqualTo(0f));
        }

        [Test]
        public void LyingDown_TakesTheRestPoseOfThatMoment()
        {
            // bound at Start, then the rest pose changes while sitting: the way back up ends where the eye was when it went down
            camHost.transform.position = new Vector3(0.3f, 0.9f, 0.2f);
            camHost.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            var p = camHost.transform.position; var r = camHost.transform.rotation;
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            lie.Logic.SitUp();
            Run(40, 0.1f);
            var np = camHost.transform.position; var nr = camHost.transform.rotation;
            Assert.AreEqual(p.x, np.x); Assert.AreEqual(p.y, np.y); Assert.AreEqual(p.z, np.z);
            Assert.AreEqual(r.x, nr.x); Assert.AreEqual(r.y, nr.y); Assert.AreEqual(r.z, nr.z); Assert.AreEqual(r.w, nr.w);
        }

        [Test]
        public void SecondLieDown_StartsFresh()
        {
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Run(100, 0.02f, new Vector2(8f, 6f));   // the gaze leant far to one side
            lie.Logic.SitUp();
            Run(40, 0.1f);
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            Assert.That(ElevationDeg(camHost.transform.forward), Is.EqualTo(78f).Within(0.5f), "the rest gaze again, nothing left of the first look");
            Assert.That(Mathf.Abs(camHost.transform.forward.x), Is.LessThan(1e-3f));
            Assert.That(Exp().compensation.value, Is.EqualTo(2f).Within(1e-3f));
            Assert.That(muffle.enabled, Is.True);
        }

        [Test]
        public void HalfWayDown_SitUp_RestoresExactly()
        {
            var p = camHost.transform.position; var r = camHost.transform.rotation;
            lie.Logic.Toggle(true);
            Run(16, 0.1f);
            lie.Logic.SitUp();
            Run(40, 0.1f);
            Assert.That(lie.Seated, Is.True);
            var np = camHost.transform.position; var nr = camHost.transform.rotation;
            Assert.AreEqual(p.x, np.x); Assert.AreEqual(p.y, np.y); Assert.AreEqual(p.z, np.z);
            Assert.AreEqual(r.x, nr.x); Assert.AreEqual(r.y, nr.y); Assert.AreEqual(r.z, nr.z); Assert.AreEqual(r.w, nr.w);
            Assert.That(Exp().compensation.value, Is.EqualTo(0f));
            Assert.That(muffle.enabled, Is.False);
        }

        [Test]
        public void PausedFrames_WhileLying_ChangeNothing()
        {
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            var p = camHost.transform.position; var r = camHost.transform.rotation;
            Run(5, 0f);
            Assert.That(camHost.transform.position == p, Is.True);
            Assert.That(camHost.transform.rotation == r, Is.True);
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
        }

        [Test]
        public void Lying_IsLowAndLooksUp()
        {
            Assert.That(lie.Logic.Toggle(true), Is.True);
            Run(40, 0.1f);
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            // 22 cm above the sand under the eye (the scene's sand is 18 cm high there, so about 0.40 in the world: the plan's "under 0.3" assumed a ground at 0)
            var at = camHost.transform.position;
            Assert.That(at.y - SandRelief.Height(at.x, at.z), Is.EqualTo(LiePose.HeadHeight).Within(0.04f));
            Assert.That(at.y, Is.LessThan(0.5f));
            Assert.That(ElevationDeg(camHost.transform.forward), Is.EqualTo(78f).Within(0.5f));
            Assert.That(lie.Sky01, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Exp().compensation.value, Is.EqualTo(2f).Within(1e-3f));
            Assert.That(Exp().compensation.overrideState, Is.True);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(SeaGaze.SkyFarStart).Within(1e-2f));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(SeaGaze.SkyFarEnd).Within(1e-2f));
            Assert.That(muffle.enabled, Is.True);
            Assert.That(muffle.cutoffFrequency, Is.EqualTo(LieDown.MuffleLyingHz).Within(1f));
        }

        [Test]
        public void TheDresser_IsToldHowFarTheEyeLooksUp()
        {
            Assert.That(dresser.Up01, Is.EqualTo(0f));
            lie.Logic.Toggle(true);
            Run(1, 0.02f);
            Assert.That(dresser.Up01, Is.EqualTo(BeachDresser.MinUp), "from the first frame of the way down the layer is drawn, unseen: it is made and baked while the eye has barely moved, not in the middle of the sweep");
            Run(16, 0.1f);
            Assert.That(dresser.Up01, Is.EqualTo(Mathf.Max(lie.Sky01, BeachDresser.MinUp)), "the clouds and the zenith's tint come with the gaze, as the exposure does");
            Run(24, 0.1f);
            Assert.That(dresser.Up01, Is.EqualTo(1f));
            lie.Logic.SitUp();
            Run(40, 0.1f);
            Assert.That(dresser.Up01, Is.EqualTo(0f), "seated: the sitting picture's sky, untouched");
        }

        [Test]
        public void Compensation_FollowsTheGaze()
        {
            lie.Logic.Toggle(true);
            Run(16, 0.1f);   // 1.6 s: halfway
            float c = Exp().compensation.value;
            Assert.That(c, Is.GreaterThan(0f));
            Assert.That(c, Is.LessThan(2f));
        }

        [Test]
        public void Look_LeansTheGaze()
        {
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Run(100, 0.02f, new Vector2(200f, 0f) * 0.02f);   // 2 s, 4 px a tick: 400 px, 18 degrees
            Assert.That(camHost.transform.forward.x, Is.GreaterThan(0.1f));
        }

        [Test]
        public void SitUp_RestoresEverythingExactly()
        {
            var p = camHost.transform.position;
            restRot = camHost.transform.rotation;
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Run(10, 0.02f, new Vector2(30f, 20f));
            lie.Logic.SitUp();
            Run(40, 0.1f);
            Assert.That(lie.Seated, Is.True);
            var np = camHost.transform.position; var nr = camHost.transform.rotation;
            Assert.AreEqual(p.x, np.x); Assert.AreEqual(p.y, np.y); Assert.AreEqual(p.z, np.z);
            Assert.AreEqual(restRot.x, nr.x); Assert.AreEqual(restRot.y, nr.y); Assert.AreEqual(restRot.z, nr.z); Assert.AreEqual(restRot.w, nr.w);
            Assert.That(Exp().compensation.value, Is.EqualTo(0f), "exactly 0");
            Assert.That(muffle.enabled, Is.False);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
            Assert.That(gaze.Sky01, Is.EqualTo(0f));
            Assert.That(lie.Look.Pitch, Is.EqualTo(0f)); Assert.That(lie.Look.Side, Is.EqualTo(0f));
        }

        [Test]
        public void Disable_WhileLying_RestoresTheProfile()
        {
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Assert.That(Exp().compensation.value, Is.GreaterThan(1f));
            lie.Restore();   // what OnDisable and OnDestroy call (EditMode components do not run them by themselves)
            gaze.Tick(0.1f);
            Assert.That(Exp().compensation.value, Is.EqualTo(0f));
            Assert.That(muffle.enabled, Is.False);
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(Dof().farFocusEnd.value, Is.EqualTo(RestEnd));
        }

        [Test]
        public void Sun_High_AimsPastTheZenith()
        {
            sunHost.transform.rotation = Quaternion.Euler(52f, 160f, 0f);
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Run(200, 0.1f);   // the re-aim goes 12 degrees a second: 20 s are plenty
            Assert.That(camHost.transform.forward.z, Is.LessThan(0f));
            Assert.That(lie.RestPitch, Is.GreaterThan(100f));
        }

        [Test]
        public void Reaim_NeverLeavesThePitchRange()
        {
            lie.Sun = null;   // no sun: rest 78
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Run(100, 0.02f, new Vector2(0f, 5000f));   // the look at its upper clamp
            sunHost.transform.rotation = Quaternion.Euler(52f, 160f, 0f);
            lie.Sun = sunHost.GetComponent<Light>();
            float worst = 0f;
            for (int i = 0; i < 250; i++)
            {
                lie.Tick(0.02f, Vector2.zero);
                worst = Mathf.Max(worst, Vector3.Angle(camHost.transform.forward, Vector3.forward));
            }
            Assert.That(worst, Is.LessThanOrEqualTo(LiePose.MaxPitch + 0.5f));
            Assert.That(worst, Is.GreaterThan(LiePose.MaxPitch - 5f), "the test did push the gaze to the top of the range");
        }

        [Test]
        public void NullReferences_NeverThrow()
        {
            var bareHost = new GameObject("lie-bare");
            var bare = bareHost.AddComponent<LieDown>();
            Assert.DoesNotThrow(() =>
            {
                bare.Bind();
                bare.Logic.Toggle(true);
                for (int i = 0; i < 50; i++) bare.Tick(0.1f, Vector2.zero);
                bare.Restore();
            });
            Object.DestroyImmediate(bareHost);
        }

        [Test]
        public void SitNow_WhileLying_PutsTheEyeBack_AndGivesEverythingBack()
        {
            // Disabled or destroyed while lying: the eye is not left on the sand under a session that goes on.
            var p = camHost.transform.position; var r = camHost.transform.rotation;
            lie.Logic.Toggle(true);
            Run(40, 0.1f);
            Run(10, 0.02f, new Vector2(30f, 20f));
            lie.SitNow();
            gaze.Tick(0.1f);
            Assert.That(lie.Seated, Is.True);
            var np = camHost.transform.position; var nr = camHost.transform.rotation;
            Assert.AreEqual(p.x, np.x); Assert.AreEqual(p.y, np.y); Assert.AreEqual(p.z, np.z);
            Assert.AreEqual(r.x, nr.x); Assert.AreEqual(r.y, nr.y); Assert.AreEqual(r.z, nr.z); Assert.AreEqual(r.w, nr.w);
            Assert.That(Exp().compensation.value, Is.EqualTo(0f));
            Assert.That(muffle.enabled, Is.False);
            Assert.That(dresser.Up01, Is.EqualTo(0f));
            Assert.That(Dof().farFocusStart.value, Is.EqualTo(RestStart));
            Assert.That(lie.Look.Pitch, Is.EqualTo(0f)); Assert.That(lie.Look.Side, Is.EqualTo(0f));
            var before = camHost.transform.position;
            Run(5, 0.1f);
            Assert.That(camHost.transform.position == before, Is.True, "seated: nothing is written after");
            lie.SitNow();   // seated: nothing happens
        }
    }
}
