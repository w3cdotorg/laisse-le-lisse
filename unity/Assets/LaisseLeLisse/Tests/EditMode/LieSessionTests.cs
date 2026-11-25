using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    /// <summary>L in the session (plan 25 task 3): who may lie down, and that anything sits one back up without doing anything else.</summary>
    public class LieSessionTests
    {
        GameObject go, camGo, bagGo, extraGo, sunGo, volGo;
        Material bagTemplate;
        VolumeProfile sharedProfile;
        BeachSession s;
        LieDown lie;
        static readonly MethodInfo Update = typeof(BeachSession).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

        [SetUp]
        public void SetUp()
        {
            camGo = new GameObject("lie-session-cam");
            camGo.transform.position = new Vector3(0f, 0.9f, 0f);
            camGo.transform.rotation = Quaternion.Euler(19f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            go = new GameObject("lie-session");
            s = go.AddComponent<BeachSession>();
            s.Camera = cam;
            lie = go.AddComponent<LieDown>();
            lie.Camera = cam;
            lie.Bind();
            s.Lie = lie;
            for (int i = 0; i < 400 && !s.Opening.Done; i++) s.Opening.Tick(0.05f, true);   // bounded
            Assert.That(s.Opening.Done, Is.True);
            s.Switch.OpeningDone = true;
        }

        [TearDown]
        public void TearDown()
        {
            Controls.Override = null;
            if (go != null) Object.DestroyImmediate(go);
            if (camGo != null) Object.DestroyImmediate(camGo);
            if (bagGo != null) Object.DestroyImmediate(bagGo);
            if (extraGo != null) Object.DestroyImmediate(extraGo);
            if (sunGo != null) Object.DestroyImmediate(sunGo);
            if (volGo != null) Object.DestroyImmediate(volGo);
            if (bagTemplate != null) Object.DestroyImmediate(bagTemplate);
            if (sharedProfile != null) Object.DestroyImmediate(sharedProfile);
        }

        void Frame(ControlFrame f)
        {
            Controls.Override = () => f;
            Update.Invoke(s, null);
        }

        /// <summary>Lets the move finish (the session's clock is the test's: EditMode frames have no time).</summary>
        void Finish()
        {
            for (int i = 0; i < 100 && (lie.Logic.Current == LieLogic.Phase.GoingDown || lie.Logic.Current == LieLogic.Phase.GettingUp); i++) lie.Tick(0.2f, Vector2.zero);
        }

        [Test]
        public void L_LiesDown_AndLAgainSitsUp()
        {
            Assert.That(s.Seated, Is.True);
            Frame(new ControlFrame { LiePressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GoingDown));
            Assert.That(s.Seated, Is.False);
            Finish();
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            Frame(new ControlFrame { LiePressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp));
            Finish();
            Assert.That(s.Seated, Is.True);
        }

        [Test]
        public void L_OnTheWayUp_GoesDownAgainFromWhereItIs()
        {
            s.LieDown(); Finish();
            Assert.That(s.SitUp(), Is.True);
            lie.Tick(1.2f, Vector2.zero);
            float at = lie.Logic.Down01;
            Assert.That(at, Is.InRange(0.01f, 0.99f));
            Frame(new ControlFrame { LiePressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GoingDown));
            Assert.That(lie.Logic.Down01, Is.InRange(at - 1e-4f, at + 0.05f), "no jump: at or just past where it was (Update may tick a real, tiny dt), on the way down");
        }

        [Test]
        public void L_Refused_WithAPebbleInHand()
        {
            typeof(BeachSession).GetProperty("Held").GetSetMethod(true).Invoke(s, new object[] { new HeldObject() });
            s.LieStep(new ControlFrame { LiePressed = true });   // not a whole Update: a held thing has no view in this test
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Sitting));
            Assert.That(s.LieDown(), Is.False);
        }

        [Test]
        public void L_Refused_BeforeTheOpeningIsDone()
        {
            Controls.Override = null;
            var other = new GameObject("lie-session-early");
            try
            {
                var early = other.AddComponent<BeachSession>();
                var l = other.AddComponent<LieDown>();
                early.Lie = l;
                Assert.That(early.LieDown(), Is.False);
                Assert.That(l.Logic.Current, Is.EqualTo(LieLogic.Phase.Sitting));
            }
            finally { Object.DestroyImmediate(other); }
        }

        [Test]
        public void Seated_WithoutALie_IsTrue_AndTheCallsAreFalse()
        {
            s.Lie = null;
            Assert.That(s.Seated, Is.True);
            Assert.That(s.LieDown(), Is.False);
            Assert.That(s.SitUp(), Is.False);
            Frame(new ControlFrame { LiePressed = true });   // never throws
        }

        /// <summary>A real satchel on the session, bound as Start binds it (data, a save callback): Update ticks it with the session's gates.</summary>
        SatchelController GiveTheSessionABag()
        {
            bagGo = new GameObject("lie-bag");
            var lining = new GameObject("Lining").transform; lining.SetParent(bagGo.transform, false);
            bagTemplate = new Material(Shader.Find("HDRP/LayeredLit"));
            var view = bagGo.AddComponent<SatchelView>();
            view.Lining = lining; view.Materials = bagGo.AddComponent<FoundMaterials>();
            view.Materials.Stone = bagTemplate; view.Materials.Reveal = bagTemplate; view.Materials.Glass = bagTemplate; view.TextureSize = 64;
            var c = bagGo.AddComponent<SatchelController>(); c.View = view;
            c.Bind(new SatchelData(), d => true);
            s.Satchel = c;
            return c;
        }

        [Test]
        public void NotSitting_BlocksBagOverlayAndPicking()
        {
            var picker = go.AddComponent<FoundPicker>();
            s.Picker = picker;
            var bag = GiveTheSessionABag();
            Assert.That(bag.State.Current, Is.EqualTo(SatchelLogic.State.Closed));
            s.LieDown(); Finish();
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));

            Frame(new ControlFrame { BagHeld = true });   // a fresh B: sits up, and the bag stays shut
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp));
            Assert.That(s.OverlayState.Open, Is.False);
            Assert.That(bag.State.Current, Is.EqualTo(SatchelLogic.State.Closed), "the B that sat up did not open the bag");
            Assert.That(picker.Enabled, Is.False, "nothing is picked while one is not sitting");
            Frame(new ControlFrame { BagHeld = true });   // still held: not fresh, nothing more
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp));
            Assert.That(bag.State.Current, Is.EqualTo(SatchelLogic.State.Closed));
            Finish();
            for (int i = 0; i < 5; i++)
            {
                Frame(new ControlFrame { BagHeld = true });   // seated again, B still down: the bag does not open by itself
                Assert.That(s.Seated, Is.True);
                Assert.That(bag.State.Current, Is.EqualTo(SatchelLogic.State.Closed), "seated, B still held, frame " + i);
            }
            Frame(default);   // B up: the sit-up press was void, nothing opens on its release either
            Assert.That(bag.State.Current, Is.EqualTo(SatchelLogic.State.Closed), "its release is no tap");

            s.LieDown(); Finish();
            Frame(new ControlFrame { EscapePressed = true });   // Escape sits up; the overlay stays shut
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp));
            Assert.That(s.OverlayState.Open, Is.False);
            Assert.That(picker.Enabled, Is.False);
            Finish();
            Frame(default);
            Assert.That(s.Seated, Is.True);
            Assert.That(picker.Enabled, Is.True, "picking is back once seated");
            Frame(new ControlFrame { EscapePressed = true });
            Assert.That(s.OverlayState.Open, Is.True, "seated, Escape is the overlay's again");
            s.OverlayState.Close(); s.OverlayState.Tick(1f);
            Frame(default);
            Frame(new ControlFrame { BagHeld = true });
            Frame(default);   // a fresh press, seated: a tap (the bag toggles on release)
            Assert.That(bag.State.Current, Is.Not.EqualTo(SatchelLogic.State.Closed), "seated, a fresh B opens the bag");
        }

        [Test]
        public void HeldSecondary_AfterSittingUp_IsNotTheOverlays()
        {
            s.LieDown(); Finish();
            Frame(new ControlFrame { SecondaryHeld = true });   // the right button sits up
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp));
            Finish();
            Assert.That(s.Seated, Is.True);
            for (int i = 0; i < 4; i++)
            {
                var held = new ControlFrame { SecondaryHeld = true };
                Frame(held);
                Assert.That(s.SecondaryForOverlay(held), Is.False, "still the same press, frame " + i);
                Assert.That(s.OverlayState.Open, Is.False);
            }
            Frame(default);
            var again = new ControlFrame { SecondaryHeld = true };
            Frame(again);
            Assert.That(s.SecondaryForOverlay(again), Is.True, "released, then pressed again: a new press is the overlay's");
        }

        [Test]
        public void SecondaryAlreadyHeld_WhenLyingDown_DoesNotSitUp()
        {
            Frame(new ControlFrame { SecondaryHeld = true, LiePressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GoingDown));
            Frame(new ControlFrame { SecondaryHeld = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GoingDown), "the button was already down: not a press");
            Finish();
            Frame(new ControlFrame { SecondaryHeld = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying), "still held, still lying");
            Frame(default);
            Frame(new ControlFrame { SecondaryHeld = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp), "released then pressed: sits up");
        }

        [Test]
        public void LookDelta_MouseCountsOnce_PadAddsTheRightStick()
        {
            var mouse = new ControlFrame { CarryDelta = new Vector2(5f, 2f), DragDelta = new Vector2(5f, 2f) };
            Assert.That(BeachSession.LookDelta(mouse), Is.EqualTo(new Vector2(5f, 2f)), "one motion, not two");
            var pad = new ControlFrame { FromPad = true, CarryDelta = new Vector2(5f, 2f), DragDelta = new Vector2(60f, -4f) };
            Assert.That(BeachSession.LookDelta(pad), Is.EqualTo(new Vector2(65f, -2f)), "the left stick and the right stick");
        }

        [Test]
        public void PadRightStick_WhileLying_TurnsTheGaze_DoesNotSitUp()
        {
            s.LieDown(); Finish();
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            Frame(new ControlFrame { FromPad = true, PrimaryPressed = true, PrimaryHeld = true, DragDelta = new Vector2(60f, 0f) });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying), "a stick is no click");
            lie.Tick(0.5f, Vector2.zero);
            Assert.That(lie.Look.Side, Is.GreaterThan(0f), "the right stick turned the gaze");
        }

        [Test]
        public void PadSouth_WhileLying_SitsUp()
        {
            s.LieDown(); Finish();
            Frame(new ControlFrame { FromPad = true, PrimaryPressed = true, PadSouthPressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp));
        }

        [Test]
        public void EveryPlayPress_SitsUp()
        {
            var presses = new System.Func<ControlFrame>[]
            {
                () => new ControlFrame { PrimaryPressed = true }, () => new ControlFrame { KeepPressed = true }, () => new ControlFrame { PutBackPressed = true },
                () => new ControlFrame { SecondaryHeld = true }, () => new ControlFrame { EscapePressed = true }, () => new ControlFrame { BagHeld = true },
            };
            for (int i = 0; i < presses.Length; i++)
            {
                Frame(default);   // B released between two presses
                s.LieDown(); Finish();
                Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying), "press " + i);
                Frame(presses[i]());
                Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.GettingUp), "press " + i);
                Finish();
            }
        }

        [Test]
        public void PostcardAndBeachKeys_DoNotSitUp()
        {
            s.LieDown(); Finish();
            Frame(new ControlFrame { PostcardPressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            Frame(new ControlFrame { Beach = 2 });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
        }

        static readonly MethodInfo DressMethod = typeof(BeachSession).GetMethod("Dress", BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void BeachSwitch_WhileLying_StaysDown()
        {
            // a dresser with a runtime profile and a sun, wired to the session and to the lying eye
            volGo = new GameObject("lie-volume");
            var volume = volGo.AddComponent<Volume>();
            sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            sharedProfile.Add<Exposure>(true); sharedProfile.Add<VisualEnvironment>(true); sharedProfile.Add<DepthOfField>(true);
            volume.sharedProfile = sharedProfile;
            sunGo = new GameObject("lie-sun");
            var sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional;
            sunGo.transform.rotation = Quaternion.Euler(6f, 180f, 0f);
            extraGo = new GameObject("lie-dresser");
            var dresser = extraGo.AddComponent<BeachDresser>(); dresser.Volume = volume; dresser.Sun = sun;
            dresser.ApplyLight(BeachPresets.For(Beach.GreveDuSoir).Light);
            s.Dresser = dresser; lie.Dresser = dresser; lie.Volume = volume; lie.Sun = sun;

            s.LieDown(); Finish();
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            Assert.That(s.RequestBeach(Beach.GrandePlage, true), Is.True, "the switch is accepted while lying");
            bool dressed = false, sawDressing = false; int steps = 0;
            // Driven by hand, not through Update: Update's dt is the Editor's (tiny, uneven), this one is the test's. Dress is the session's own private call.
            do
            {
                if (s.Switch.CurrentPhase == BeachSwitchLogic.Phase.Dressing) sawDressing = true;
                if (s.Switch.Tick(0.1f, true)) { dressed = true; DressMethod.Invoke(s, new object[] { s.Switch.Current }); }
                lie.Tick(0.1f, Vector2.zero);
                Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying), "step " + steps);
                Assert.That(camGo.transform.position.y, Is.LessThan(0.6f), "the eye stays low, step " + steps);
                steps++;
            } while (steps < 200 && !(dressed && s.Switch.CurrentPhase == BeachSwitchLogic.Phase.Idle));
            Assert.That(dressed && sawDressing, Is.True, "the switch went through Dressing and Dress ran");
            Assert.That(s.Switch.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.Idle));
            Assert.That(s.Switch.Current, Is.EqualTo(Beach.GrandePlage));
            Assert.That(dresser.Light.ZenithEv, Is.EqualTo(1.5f).Within(1e-4f), "la grande plage's light is on");

            volume.profile.TryGet<Exposure>(out var exposure);
            Assert.That(exposure.compensation.value, Is.EqualTo(1.5f * lie.Sky01).Within(1e-3f));
            Assert.That(exposure.compensation.value, Is.GreaterThan(0.5f), "the eye is open to the high sky");
            for (int i = 0; i < 50; i++) lie.Tick(0.1f, Vector2.zero);   // five more seconds: the rest gaze follows the new sun (12 degrees a second at most)
            Assert.That(lie.RestPitch, Is.GreaterThan(100f), "the high sun of la grande plage: the gaze went past 90");
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Lying));
            Assert.That(camGo.transform.position.y, Is.LessThan(0.6f));
        }

        [Test]
        public void Cursor_LockedWhileNotSeated()
        {
            Assert.That(s.CursorWanted, Is.False, "sitting, nothing held");
            s.LieDown();
            Assert.That(s.CursorWanted, Is.True, "going down");
            Finish();
            Assert.That(s.CursorWanted, Is.True, "lying");
            s.SitUp(); Finish();
            Assert.That(s.CursorWanted, Is.False, "back up");
        }

        [Test]
        public void PadContext_CarriesWhileNotSeated()
        {
            s.PublishPadContext();
            Assert.That(Controls.Carrying, Is.False);
            s.LieDown(); Finish();
            s.PublishPadContext();
            Assert.That(Controls.Carrying, Is.True, "the left stick turns the gaze");
            s.SitUp(); Finish();
            s.PublishPadContext();
            Assert.That(Controls.Carrying, Is.False);
        }

        [Test]
        public void ABeachSwitch_TakesThePasserOutOfTheSky()
        {
            var gull = new Material(Shader.Find("HDRP/Lit")); var streak = new Material(Shader.Find("HDRP/Unlit"));
            var passers = go.AddComponent<SkyPassers>();
            try
            {
                passers.Camera = s.Camera; passers.GullMaterial = gull; passers.StreakMaterial = streak;
                passers.Reseed(7); passers.Ensure();
                s.Passers = passers;
                var day = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, 14f, false, Color.white, 1000f);
                passers.Force(); passers.Tick(0.05f, true, day);
                Assert.That(passers.Passing, Is.EqualTo(PasserKind.Gull));
                s.ForgetTheOldSea();   // what a switch does behind the black, before the new tide
                Assert.That(passers.Passing.HasValue, Is.False, "the old sky's gull does not cross the new one");
                Assert.That(passers.GullRoot.gameObject.activeSelf, Is.False);
            }
            finally { passers.ReleaseMeshes(); Object.DestroyImmediate(gull); Object.DestroyImmediate(streak); }
        }

        [Test]
        public void ADisabledLie_IsSitting()
        {
            s.LieDown(); Finish();
            Assert.That(s.Seated, Is.False);
            lie.SitNow();        // what OnDisable does (EditMode does not send it)
            lie.enabled = false;
            Assert.That(s.Seated, Is.True, "a session whose lying is switched off sits: every gate is its own again");
            Frame(new ControlFrame { LiePressed = true });
            Assert.That(lie.Logic.Current, Is.EqualTo(LieLogic.Phase.Sitting), "and L is nothing");
            lie.enabled = true;
        }
    }
}
