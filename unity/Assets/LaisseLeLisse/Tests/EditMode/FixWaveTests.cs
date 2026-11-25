using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LaisseLeLisse.Tests
{
    /// <summary>The fix wave after plan 24's final review.</summary>
    public class FixWaveTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector2 Screen1280 = new Vector2(1280f, 800f);

        [TearDown] public void TearDown() { Controls.Override = null; Controls.ResetStatics(); }

        // ---- I1: the pad's A clicks the UI under its pointer ----

        static (GameObject root, Overlay overlay, Button lang, EventSystem es, int[] count) OverlayRig()
        {
            var root = new GameObject("overlay-rig");
            var esGo = new GameObject("es"); esGo.transform.SetParent(root.transform);
            var es = esGo.AddComponent<EventSystem>();
            var canvasGo = new GameObject("canvas"); canvasGo.transform.SetParent(root.transform);
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<GraphicRaycaster>();
            var group = canvasGo.AddComponent<CanvasGroup>();
            var btnGo = new GameObject("lang"); btnGo.transform.SetParent(canvasGo.transform, false);
            var rt = btnGo.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero; rt.anchoredPosition = new Vector2(100f, 100f); rt.sizeDelta = new Vector2(200f, 60f);
            var image = btnGo.AddComponent<Image>();
            var button = btnGo.AddComponent<Button>(); button.targetGraphic = image;
            var overlay = canvasGo.AddComponent<Overlay>();
            overlay.Group = group; overlay.LanguageButton = button;
            typeof(Overlay).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(overlay, null);   // edit mode does not call it
            var count = new int[1];
            overlay.LanguageToggled += () => count[0]++;
            overlay.SetAlpha(1f);
            overlay.RaycastAll = (ped, list) =>
            {
                var r = (RectTransform)button.transform;
                if (RectTransformUtility.RectangleContainsScreenPoint(r, ped.position, null)) list.Add(new RaycastResult { gameObject = button.gameObject });
            };
            return (root, overlay, button, es, count);
        }

        [Test]
        public void PadA_OverTheLanguageButton_Clicks_MouseFrameDoesNot()
        {
            var (root, overlay, _, es, count) = OverlayRig();
            var go = new GameObject("pad-click-session");
            try
            {
                var s = go.AddComponent<BeachSession>();
                s.Overlay = overlay;
                s.OverlayState.ToggleRequested(true, true);   // the menu is open: the pad's click acts on nothing else (plan 26c)
                var over = new Vector2(180f, 130f);
                s.PadClick(new ControlFrame { HasPointer = true, FromPad = false, Pointer = over, PrimaryPressed = true });
                Assert.That(count[0], Is.EqualTo(0), "a mouse frame does not go through this path");
                s.PadClick(new ControlFrame { HasPointer = true, FromPad = true, Pointer = new Vector2(900f, 700f), PrimaryPressed = true, PadSouthPressed = true });
                Assert.That(count[0], Is.EqualTo(0), "off the button");
                s.PadClick(new ControlFrame { HasPointer = true, FromPad = true, Pointer = over, PrimaryHeld = true });
                Assert.That(count[0], Is.EqualTo(0), "held is not a press");
                s.PadClick(new ControlFrame { HasPointer = true, FromPad = true, Pointer = over, PrimaryPressed = true });
                Assert.That(count[0], Is.EqualTo(0), "a right-stick drag onset is not A");
                s.PadClick(new ControlFrame { HasPointer = true, FromPad = true, Pointer = over, PrimaryPressed = true, PadSouthPressed = true });
                Assert.That(count[0], Is.EqualTo(1), "A over the button presses it");
                overlay.SetAlpha(0f);
                s.PadClick(new ControlFrame { HasPointer = true, FromPad = true, Pointer = over, PrimaryPressed = true, PadSouthPressed = true });
                Assert.That(count[0], Is.EqualTo(1), "not while the overlay is hidden");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(root); }
        }

        // ---- I2: the right stick is the bag's wheel only while the bag listens ----

        static (GameObject go, SatchelController c) OpenBag()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
            var c = go.AddComponent<SatchelController>(); c.View = view;
            Assert.That(c.Toggle(true), Is.True);
            for (int i = 0; i < 400 && (c.State.Current != SatchelLogic.State.Open || c.State.Gliding); i++) c.Tick(Dt, false, false, true, default);
            Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Open));
            return (go, c);
        }

        [Test]
        public void BagOpen_OnlyWithAnEmptyHand_SoTheStickStillRubsWhileHolding()
        {
            var (bagGo, bag) = OpenBag();
            var go = new GameObject("bag-session");
            try
            {
                var s = go.AddComponent<BeachSession>();
                s.Satchel = bag;
                s.PublishPadContext();
                Assert.That(Controls.BagOpen, Is.True, "open, hand empty: the stick is the wheel");
                typeof(BeachSession).GetProperty("Held").GetSetMethod(true).Invoke(s, new object[] { new HeldObject() });
                s.PublishPadContext();
                Assert.That(Controls.BagOpen, Is.False, "a thing in hand: the stick drags");
                var m = new PadMapping(); m.Seat(new Vector2(640f, 400f));
                var f = m.Step(new PadSample { RightStick = new Vector2(0.8f, 0f) }, Dt, Screen1280, false, false, Controls.BagOpen);
                Assert.That(f.DragDelta.x, Is.GreaterThan(0f));
                Assert.That(f.PrimaryHeld, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(bagGo); }
        }

        // ---- M1: the session's own warps seat the pad pointer and are known targets ----

        [Test]
        public void SessionWarped_SeatsThePadPointer_AndIsNoNewWarp()
        {
            Controls.ResetStatics();
            var mk = new ControlFrame { HasPointer = true };
            var mouse = new Controls.MouseProbe { Present = true, Position = new Vector2(100f, 100f) };
            var f = Controls.Merged(mk, mouse, false, new PadSample { LeftStick = Vector2.right }, Dt, Screen1280, out bool warp);
            Assert.That(f.FromPad, Is.True);
            Controls.SessionWarped(new Vector2(300f, 300f));   // the unlock return
            mouse.Position = new Vector2(300f, 300f);
            f = Controls.Merged(mk, mouse, false, new PadSample { South = true }, Dt, Screen1280, out warp);
            Assert.That(f.FromPad, Is.True, "the session's warp never hands the lead to the mouse");
            Assert.That(f.Pointer, Is.EqualTo(new Vector2(300f, 300f)), "the pad pointer is where the cursor is");
            Assert.That(warp, Is.False, "nothing to warp: they agree");
        }

        // ---- M3 and M6: the postcard ----

        [Test]
        public void Postcard_DisabledMidCapture_IsNotBusyAndRestores()
        {
            var root = new GameObject("canvas-root");
            var c1 = new GameObject("c1").AddComponent<Canvas>(); c1.transform.SetParent(root.transform);
            var go = new GameObject("postcard-disable");
            try
            {
                var p = go.AddComponent<Postcard>();
                typeof(Postcard).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, null);
                Assert.That(p.Take(), Is.True);
                Assert.That(Postcard.Capturing, Is.True, "the readout is hidden for the captured frame");
                Assert.That(c1.enabled, Is.False);
                typeof(Postcard).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, null);
                Assert.That(p.Busy, Is.False, "a later P works");
                Assert.That(Postcard.Capturing, Is.False);
                Assert.That(c1.enabled, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(root); }
        }

        // ---- M5: the veil is drawn only while it shows ----

        [Test]
        public void Veil_IsOffAtRest_OnWhileItShows_OffAgain()
        {
            var vGo = new GameObject("veil"); vGo.AddComponent<Canvas>();
            var group = vGo.AddComponent<CanvasGroup>();
            var go = new GameObject("postcard-veil");
            try
            {
                var p = go.AddComponent<Postcard>(); p.Veil = group;
                var start = typeof(Postcard).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
                start.Invoke(p, null);
                Assert.That(vGo.activeSelf, Is.False, "off at rest");
                p.StartVeil(10f);
                p.Step(10f + PostcardLogic.VeilRise);   // at its peak
                Assert.That(vGo.activeSelf, Is.True);
                Assert.That(group.alpha, Is.GreaterThan(0f));
                p.Step(20f);   // long gone
                Assert.That(vGo.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(vGo); }
        }

        // ---- M4: the smoke's canvas comparison ignores the order ----

        [Test]
        public void CanvasSnapshot_IgnoresTheOrder_NotTheState()
        {
            var a = new GameObject("a").AddComponent<Canvas>(); var b = new GameObject("b").AddComponent<Canvas>(); b.enabled = false;
            try
            {
                Assert.That(SmokeTest.CanvasSnapshot(new[] { a, b }), Is.EqualTo(SmokeTest.CanvasSnapshot(new[] { b, a })));
                string before = SmokeTest.CanvasSnapshot(new[] { a, b });
                b.enabled = true;
                Assert.That(SmokeTest.CanvasSnapshot(new[] { a, b }), Is.Not.EqualTo(before));
            }
            finally { Object.DestroyImmediate(a.gameObject); Object.DestroyImmediate(b.gameObject); }
        }

        // ---- Milestone 2: the grain's rumble ----

        [Test]
        public void GrainRumble_IsOneShortPulse_AndScalesWithSmoothness()
        {
            PolishGrain.Smoothness = 0f;
            var rough = PadRumble.Of(HapticPattern.Alignment);
            Assert.That(rough.low, Is.EqualTo(0f)); Assert.That(rough.high, Is.EqualTo(0.10f).Within(1e-5f)); Assert.That(rough.seconds, Is.EqualTo(0.02f).Within(1e-5f));
            PolishGrain.Smoothness = 0.5f;
            Assert.That(PadRumble.Of(HapticPattern.Alignment).high, Is.EqualTo(0.05f).Within(1e-5f));
            PolishGrain.Smoothness = 0f;
            Assert.That(PadRumble.Of(HapticPattern.LevelChange), Is.EqualTo((0.28f, 0.10f, 0.08f)), "landing unchanged");
            Assert.That(PadRumble.Of(HapticPattern.Generic), Is.EqualTo((0.12f, 0.12f, 0.06f)), "postcard unchanged");
            var r = new PadRumble(); r.Pulse(HapticPattern.Alignment);
            int on = 0; for (int i = 0; i < 10; i++) if (r.Step(Dt) != (0f, 0f)) on++;
            Assert.That(on, Is.EqualTo(1), "one frame at 60 fps, never three");
        }
    }
}
