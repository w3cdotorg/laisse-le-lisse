using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PadMappingTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector2 Screen1280 = new Vector2(1280f, 800f);

        static ControlFrame Run(PadMapping m, PadSample s, float seconds, Vector2 screen, bool hov = false, bool carry = false, bool bag = false)
        {
            ControlFrame last = default;
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++) last = m.Step(s, Dt, screen, hov, carry, bag);
            return last;
        }

        static PadMapping Seated(Vector2 at) { var m = new PadMapping(); m.Seat(at); return m; }

        /// <summary>One step with the menu closed and a thing in the hand or not (plan 26d).</summary>
        static ControlFrame Hand(PadMapping m, PadSample s, bool inHand = true) => m.Step(s, Dt, Screen1280, false, false, false, false, false, inHand);

        /// <summary>A mapping already in the "thing in hand" state, nothing down (the change of state voided nothing).</summary>
        static PadMapping InHandSeated() { var m = Seated(Vector2.zero); Hand(m, default); return m; }

        [Test]
        public void DeadZone_NoMotion()
        {
            var m = Seated(new Vector2(100f, 100f));
            var f = Run(m, new PadSample { LeftStick = new Vector2(0.14f, 0f) }, 1f, Screen1280);
            Assert.That(m.Pointer, Is.EqualTo(new Vector2(100f, 100f)));
            Assert.That(f.PointerDelta, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void FullTilt_MovesPointHeightsPerSecond()
        {
            var m = Seated(new Vector2(100f, 400f));
            Run(m, new PadSample { LeftStick = Vector2.right }, 1f, Screen1280);
            Assert.That(m.Pointer.x - 100f, Is.EqualTo(720f).Within(1f));
            var h = Seated(new Vector2(100f, 400f));
            Run(h, new PadSample { LeftStick = new Vector2(0.5f, 0f) }, 1f, Screen1280);
            Assert.That(h.Pointer.x - 100f, Is.EqualTo(180f).Within(1f), "response |v|^2");
        }

        [Test]
        public void Hovering_Slows()
        {
            var m = Seated(new Vector2(100f, 400f));
            Run(m, new PadSample { LeftStick = Vector2.right }, 1f, Screen1280, hov: true);
            Assert.That(m.Pointer.x - 100f, Is.EqualTo(720f * PadMapping.HoverSlow).Within(1f));
        }

        [Test]
        public void Pointer_ClampedToScreen()
        {
            var m = Seated(new Vector2(1200f, 790f));
            Run(m, new PadSample { LeftStick = new Vector2(1f, 1f) }, 3f, Screen1280);
            Assert.That(m.Pointer, Is.EqualTo(new Vector2(1280f, 800f)));
            Run(m, new PadSample { LeftStick = new Vector2(-1f, -1f) }, 6f, Screen1280);
            Assert.That(m.Pointer, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Unseated_StartsAtTheCentre()
        {
            var m = new PadMapping();
            m.Step(default, Dt, Screen1280, false, false, false);
            Assert.That(m.Pointer, Is.EqualTo(new Vector2(640f, 400f)));
        }

        [Test]
        public void RightStick_IsADrag()
        {
            var m = Seated(Vector2.zero);
            var s = new PadSample { RightStick = new Vector2(0.5f, 0f) };
            var f1 = m.Step(s, Dt, Screen1280, false, false, false);
            Assert.That(f1.PrimaryPressed, Is.True);
            Assert.That(f1.PrimaryHeld, Is.True);
            Assert.That(f1.DragDelta.x, Is.EqualTo(0.5f * PadMapping.DragMinPxPerSecond * Dt).Within(0.001f));
            var f2 = m.Step(s, Dt, Screen1280, false, false, false);
            Assert.That(f2.PrimaryPressed, Is.False);
            Assert.That(f2.PrimaryHeld, Is.True);
            var f3 = m.Step(new PadSample { RightStick = new Vector2(0.19f, 0f) }, Dt, Screen1280, false, false, false);
            Assert.That(f3.PrimaryReleased, Is.True);
            Assert.That(f3.PrimaryHeld, Is.False);
            Assert.That(f3.DragDelta, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void RightStickSweep_FlicksThroughGestures()
        {
            var go = new GameObject("pad-gestures");
            try
            {
                var g = go.AddComponent<HoldGestures>();
                g.Enabled = true;
                bool flicked = false; g.Flicked += v => flicked = true;
                var screen = Screen1280;   // a short window: the drag's minimum speed still throws
                var m = Seated(new Vector2(500f, 500f));
                Feed(g, m.Step(default, Dt, screen, false, false, false));
                for (int i = 0; i < 7; i++) Feed(g, m.Step(new PadSample { RightStick = Vector2.right }, Dt, screen, false, false, false));
                for (int i = 0; i < 3; i++) Feed(g, m.Step(default, Dt, screen, false, false, false));
                Assert.That(flicked, Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void Feed(HoldGestures g, ControlFrame f) => g.Feed(f.PrimaryPressed, f.PrimaryHeld, f.Pointer, f.DragDelta, Dt);

        [Test]
        public void RightStickBackAndForth_Polishes()
        {
            var go = new GameObject("pad-gestures");
            try
            {
                var g = go.AddComponent<HoldGestures>();
                g.Enabled = true;
                float work = 0f; g.Polished += w => work += w;
                var m = Seated(new Vector2(500f, 500f));
                for (int i = 0; i < 180; i++)
                {
                    float x = ((i / 12) % 2 == 0) ? 0.8f : -0.8f;   // a stroke every fifth of a second
                    Feed(g, m.Step(new PadSample { RightStick = new Vector2(x, 0f) }, Dt, Screen1280, false, false, false));
                }
                Assert.That(work, Is.GreaterThan(0.5f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void RightStickDown_Licks()
        {
            var go = new GameObject("pad-gestures");
            try
            {
                var g = go.AddComponent<HoldGestures>();
                g.Enabled = true;
                bool licked = false; g.LickStarted += () => licked = true;
                var m = Seated(new Vector2(500f, 500f));
                for (int i = 0; i < 30 && !licked; i++)
                    Feed(g, m.Step(new PadSample { RightStick = new Vector2(0f, -0.6f) }, Dt, Screen1280, false, false, false));
                Assert.That(licked, Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SouthPressed_OnlyForTheButton_NotForADrag()
        {
            var m = Seated(Vector2.zero);
            var f = m.Step(new PadSample { RightStick = new Vector2(1f, 0f) }, Dt, Screen1280, false, false, false);
            Assert.That(f.PrimaryPressed, Is.True, "a right-stick drag presses the gestures' button");
            Assert.That(f.PadSouthPressed, Is.False, "but it is not the south button");
            m.Step(default, Dt, Screen1280, false, false, false);
            f = m.Step(new PadSample { South = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.PadSouthPressed, Is.True);
            f = m.Step(new PadSample { South = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.PadSouthPressed, Is.False, "pressed only on the edge");
        }

        [Test]
        public void Buttons_MapAsPlanned()
        {
            var m = Seated(Vector2.zero);
            var f = m.Step(new PadSample { South = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.PrimaryPressed && f.PrimaryHeld, Is.True);
            f = m.Step(new PadSample { East = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.BagHeld, Is.True);
            Assert.That(f.PrimaryReleased, Is.True);
            // Plan 26d: with an empty hand west and north do nothing; with a thing in hand west keeps and south puts back.
            f = m.Step(new PadSample { North = true, West = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.KeepPressed || f.PutBackPressed || f.PutBackHeld || f.ThrowReleased, Is.False, "an empty hand: west and north are nothing");
            Hand(m, default, inHand: true);
            f = Hand(m, new PadSample { West = true });
            Assert.That(f.KeepPressed, Is.True);
            f = Hand(m, new PadSample { South = true });
            Assert.That(f.PutBackPressed && f.PutBackHeld, Is.True);
            Assert.That(f.PrimaryHeld, Is.False, "in hand south is not the primary button");
            f = Hand(m, default, inHand: false);
            Assert.That(f.Beach, Is.EqualTo(0));
            f = m.Step(new PadSample { Up = true }, Dt, Screen1280, false, false, false); Assert.That(f.Beach, Is.EqualTo(1));
            m.Step(default, Dt, Screen1280, false, false, false);
            f = m.Step(new PadSample { Right = true }, Dt, Screen1280, false, false, false); Assert.That(f.Beach, Is.EqualTo(2));
            m.Step(default, Dt, Screen1280, false, false, false);
            f = m.Step(new PadSample { Down = true }, Dt, Screen1280, false, false, false); Assert.That(f.Beach, Is.EqualTo(3));
            m.Step(default, Dt, Screen1280, false, false, false);
            f = m.Step(new PadSample { Left = true }, Dt, Screen1280, false, false, false); Assert.That(f.Beach, Is.EqualTo(4));
            f = m.Step(new PadSample { Start = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.EscapePressed, Is.True);
            f = m.Step(new PadSample { Select = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.SecondaryHeld, Is.True);
            f = m.Step(new PadSample { RightShoulder = true }, Dt, Screen1280, false, false, false);
            Assert.That(f.PostcardPressed, Is.True);
            Assert.That(f.HasPointer && f.FromPad, Is.True);
        }

        [Test]
        public void PressedOnlyOnTheEdge()
        {
            // With a thing in hand (plan 26d: south puts back, west keeps; north winds up and is let go later).
            var m = InHandSeated();
            var s = new PadSample { North = true, South = true, West = true, Start = true, RightShoulder = true, Up = true };
            var a = Hand(m, s);
            var b = Hand(m, s);
            Assert.That(a.KeepPressed && a.PutBackPressed && a.EscapePressed && a.PostcardPressed && a.Beach == 1, Is.True);
            Assert.That(a.PrimaryPressed || a.PadSouthPressed || a.ThrowReleased, Is.False);
            Assert.That(b.KeepPressed || b.PrimaryPressed || b.PutBackPressed || b.EscapePressed || b.PostcardPressed || b.Beach != 0 || b.ThrowReleased, Is.False);
            Assert.That(b.PutBackHeld, Is.True);
            Assert.That(b.PrimaryHeld, Is.False);
            // And with an empty hand south alone is the primary button, on its edge only.
            var e = Seated(Vector2.zero);
            var ea = e.Step(new PadSample { South = true }, Dt, Screen1280, false, false, false);
            var eb = e.Step(new PadSample { South = true }, Dt, Screen1280, false, false, false);
            Assert.That(ea.PrimaryPressed && ea.PadSouthPressed, Is.True);
            Assert.That(eb.PrimaryPressed || eb.PadSouthPressed, Is.False);
            Assert.That(eb.PrimaryHeld, Is.True);
        }

        [Test]
        public void BagOpen_RightStickScrolls()
        {
            var m = Seated(Vector2.zero);
            float total = 0f; bool pressed = false;
            for (int i = 0; i < 60; i++)
            {
                var f = m.Step(new PadSample { RightStick = Vector2.up }, Dt, Screen1280, false, false, true);
                total += f.Scroll; pressed |= f.PrimaryPressed;
            }
            Assert.That(total, Is.EqualTo(1f / PadMapping.ScrollNotchSeconds).Within(1.01f), "one notch per 0.12 s at full tilt");
            Assert.That(pressed, Is.False, "no drag while the bag is open");
        }

        [Test]
        public void Carrying_LeftStickIsCarryDelta()
        {
            var m = Seated(new Vector2(300f, 300f));
            var f = m.Step(new PadSample { LeftStick = Vector2.right }, Dt, Screen1280, false, true, false);
            Assert.That(f.CarryDelta.x, Is.EqualTo(0.9f * 800f * Dt).Within(0.001f));
            Assert.That(m.Pointer, Is.EqualTo(new Vector2(300f, 300f)));
        }

        [Test]
        public void PadGone_ReleasesEverything()
        {
            var m = Seated(Vector2.zero);
            m.Step(new PadSample { South = true, West = true, East = true, RightStick = Vector2.right }, Dt, Screen1280, false, false, false);
            Assert.That(m.PrimaryDown, Is.True);
            m.Release();
            var f = m.Step(default, Dt, Screen1280, false, false, false);
            Assert.That(f.PrimaryReleased, Is.True);
            Assert.That(f.PrimaryHeld || f.PutBackHeld || f.BagHeld || f.SecondaryHeld, Is.False);
            Assert.That(m.PrimaryDown, Is.False);
        }

        [Test]
        public void MouseMove_TakesThePointerBack()
        {
            var lead = new PointerLead();
            Assert.That(lead.Update(false, true), Is.True, "the pad takes the lead (and is seated)");
            var mk = new ControlFrame { HasPointer = true, Pointer = new Vector2(10f, 20f), PointerDelta = new Vector2(3f, 0f) };
            var pad = new ControlFrame { HasPointer = true, FromPad = true, Pointer = new Vector2(500f, 400f) };
            var f = PointerLead.Merge(mk, pad, lead.PadLeads);
            Assert.That(f.FromPad && f.Pointer == pad.Pointer, Is.True);
            lead.Update(true, true);   // the mouse moved, the pad is still held
            f = PointerLead.Merge(mk, pad, lead.PadLeads);
            Assert.That(f.FromPad, Is.False);
            Assert.That(f.Pointer, Is.EqualTo(mk.Pointer));
            Assert.That(f.PointerDelta, Is.EqualTo(mk.PointerDelta));
        }

        [Test]
        public void Controls_PadStickEveryFrame_MouseAwayFromTheWarpsLeads_LateReadbackDoesNot()
        {
            Controls.ResetStatics();
            try
            {
                var mk = new ControlFrame { HasPointer = true };
                var stick = new PadSample { LeftStick = Vector2.right };
                var mouse = new Controls.MouseProbe { Present = true, Position = new Vector2(100f, 100f) };
                var f = Controls.Merged(mk, mouse, false, stick, Dt, Screen1280, out bool warp);
                Assert.That(f.FromPad && warp, Is.True, "the pad takes the lead and the cursor follows");
                var targets = new System.Collections.Generic.List<Vector2>();
                targets.Add(f.Pointer); Controls.NoteWarp(f.Pointer);
                for (int i = 0; i < 8; i++)
                {
                    // the cursor reads back the target of two frames before (the first frames read the seat)
                    mouse.Position = targets.Count >= 3 ? targets[targets.Count - 3] : new Vector2(100f, 100f);
                    f = Controls.Merged(mk, mouse, false, stick, Dt, Screen1280, out warp);
                    Assert.That(f.FromPad, Is.True, "a late readback does not hand the lead over (frame " + i + ")");
                    if (warp) { targets.Add(f.Pointer); Controls.NoteWarp(f.Pointer); }
                }
                mouse.Position = f.Pointer + new Vector2(0f, 40f);   // 40 px from all three targets
                f = Controls.Merged(mk, mouse, false, stick, Dt, Screen1280, out warp);
                Assert.That(f.FromPad, Is.False, "the mouse leads that frame");
                Assert.That(warp, Is.False);
                Assert.That(f.Pointer, Is.EqualTo(mk.Pointer));
            }
            finally { Controls.ResetStatics(); }
        }

        [Test]
        public void MouseTakesLead_ClickOrWheelWhilePadLeads()
        {
            Controls.ResetStatics();
            try
            {
                Controls.NoteWarp(new Vector2(50f, 50f));
                var m = new Controls.MouseProbe { Present = true, Position = new Vector2(50f, 50f), Delta = new Vector2(9f, 0f) };
                Assert.That(Controls.MouseTakesLead(true, m, false), Is.False, "a delta alone never decides while the pad leads");
                m.Pressed = true;
                Assert.That(Controls.MouseTakesLead(true, m, false), Is.True);
                m.Pressed = false; m.Wheel = 1f;
                Assert.That(Controls.MouseTakesLead(true, m, false), Is.True);
            }
            finally { Controls.ResetStatics(); }
        }

        [Test]
        public void MouseTakesLead_LockedCursor_UsesTheDelta()
        {
            Controls.ResetStatics();
            try
            {
                Controls.NoteWarp(new Vector2(50f, 50f));
                var m = new Controls.MouseProbe { Present = true, Position = new Vector2(50f, 50f), Delta = new Vector2(0.4f, 0f) };
                Assert.That(Controls.MouseTakesLead(true, m, true), Is.False);
                m.Delta = new Vector2(2f, 0f);
                Assert.That(Controls.MouseTakesLead(true, m, true), Is.True, "locked: nothing is warped, a real delta takes the lead");
            }
            finally { Controls.ResetStatics(); }
        }

        [Test]
        public void Merge_OrsTheButtons()
        {
            var mk = new ControlFrame { HasPointer = true, KeepPressed = true, Beach = 2 };
            var pad = new ControlFrame { HasPointer = true, PrimaryHeld = true, PutBackHeld = true, Beach = 3 };
            var f = PointerLead.Merge(mk, pad, false);
            Assert.That(f.KeepPressed && f.PrimaryHeld && f.PutBackHeld, Is.True);
            Assert.That(f.Beach, Is.EqualTo(2));
        }

        [Test]
        public void Reset_ForgetsTheLeftShoulder()
        {
            var m = Seated(Vector2.zero);
            var s = new PadSample { LeftShoulder = true };
            Assert.That(m.Step(s, Dt, Screen1280, false, false, false).LiePressed, Is.True);
            m.Reset();
            m.Seat(Vector2.zero);
            Assert.That(m.Step(s, Dt, Screen1280, false, false, false).LiePressed, Is.True, "held through a Reset: a press again");
        }

        [Test]
        public void Merge_OrsLiePressed()
        {
            var lying = new ControlFrame { HasPointer = true, LiePressed = true };
            var other = new ControlFrame { HasPointer = true };
            Assert.That(PointerLead.Merge(other, lying, true).LiePressed, Is.True, "the pad leads");
            Assert.That(PointerLead.Merge(other, lying, false).LiePressed, Is.True, "the pad does not lead: still its press");
            Assert.That(PointerLead.Merge(lying, other, true).LiePressed, Is.True, "the keyboard's L, the pad leading");
            Assert.That(PointerLead.Merge(other, other, false).LiePressed, Is.False);
        }

        [Test]
        public void LeftShoulder_IsLie_OnTheEdge()
        {
            var m = Seated(Vector2.zero);
            var s = new PadSample { LeftShoulder = true };
            Assert.That(m.Step(s, Dt, Screen1280, false, false, false).LiePressed, Is.True, "the press frame");
            Assert.That(m.Step(s, Dt, Screen1280, false, false, false).LiePressed, Is.False, "held");
            Assert.That(m.Step(default, Dt, Screen1280, false, false, false).LiePressed, Is.False, "released");
            Assert.That(m.Step(s, Dt, Screen1280, false, false, false).LiePressed, Is.True, "pressed again");
            var right = Seated(Vector2.zero).Step(new PadSample { RightShoulder = true }, Dt, Screen1280, false, false, false);
            Assert.That(right.LiePressed, Is.False, "the right shoulder is the postcard");
        }
    
        [Test]
        public void MouseTakesLead_NeverForAMouseThatHasNotMoved_WhereverItIs()
        {
            // Review of plan 26b: under Wine a warp may do nothing. The cursor then stays at P0 while the pad's pointer travels; once P0 had fallen out of the remembered
            // warp targets the mouse took the pointer back, the pad retook it from P0, and the controller could point at nothing.
            Controls.ResetStatics();
            try
            {
                var p0 = new Vector2(300f, 300f);
                for (int i = 1; i <= 12; i++) Controls.NoteWarp(p0 + new Vector2(20f * i, 0f));   // twelve warps that did nothing: P0 is none of the remembered targets
                var still = new Controls.MouseProbe { Present = true, Position = p0, HasBefore = true, PositionBefore = p0 };
                Assert.That(Controls.MouseTakesLead(true, still, false), Is.False, "the cursor did not move: no hand");
                var moved = new Controls.MouseProbe { Present = true, Position = p0 + new Vector2(30f, 0f), HasBefore = true, PositionBefore = p0 };
                Assert.That(Controls.MouseTakesLead(true, moved, false), Is.True, "a real move away from every target still takes the pointer");
                var landed = new Controls.MouseProbe { Present = true, Position = p0 + new Vector2(240f, 0f), HasBefore = true, PositionBefore = p0 };
                Assert.That(Controls.MouseTakesLead(true, landed, false), Is.False, "a move onto a warp target is the warp landing");
            }
            finally { Controls.ResetStatics(); }
        }

        [Test]
        public void Holding_TheLeftStickTurnsTheThing_AndThePointerStays()
        {
            // Review of plan 26b: with a controller nothing turned a held thing (the right stick always holds the button: it polishes). The left stick, idle while the
            // pointer is hidden, now gives a drag without the button: the gestures read a rub, as for a mouse moved with no button.
            var m = new PadMapping();
            m.Seat(new Vector2(400f, 300f));
            var s = new PadSample { LeftStick = new Vector2(1f, 0f) };
            var f = m.Step(s, 1f / 60f, new Vector2(1280f, 800f), false, false, false, true);
            Assert.That(f.DragDelta.x, Is.GreaterThan(1f)); Assert.That(f.DragDelta.y, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(f.PrimaryHeld, Is.False, "no button: a rub, not a polish");
            Assert.That(m.Pointer, Is.EqualTo(new Vector2(400f, 300f)), "the hidden pointer does not wander");
            Assert.That(f.CarryDelta, Is.EqualTo(Vector2.zero));
            var both = m.Step(new PadSample { LeftStick = new Vector2(1f, 0f), RightStick = new Vector2(0f, -1f) }, 1f / 60f, new Vector2(1280f, 800f), false, false, false, true);
            Assert.That(both.PrimaryHeld, Is.True, "the right stick takes over: its drag holds the button");
            Assert.That(both.DragDelta.y, Is.LessThan(-1f)); Assert.That(both.DragDelta.x, Is.EqualTo(0f).Within(1e-4f));
            var free = m.Step(s, 1f / 60f, new Vector2(1280f, 800f), false, false, false, false);
            Assert.That(free.DragDelta, Is.EqualTo(Vector2.zero), "nothing held: the stick is the pointer again"); Assert.That(m.Pointer.x, Is.GreaterThan(400f));
        }

        // Plan 26c: the menu without the pointer.

        static ControlFrame Menu(PadMapping m, PadSample s, bool menuOpen = true, float dt = Dt, bool inHand = false) => m.Step(s, dt, Screen1280, false, false, false, false, menuOpen, inHand);

        /// <summary>The steps seen over this many seconds of the same sample, as (time, move) pairs counted in a list of times.</summary>
        static System.Collections.Generic.List<float> MenuStepTimes(PadMapping m, PadSample s, float seconds)
        {
            var times = new System.Collections.Generic.List<float>();
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++)
                if (Menu(m, s).MenuMove != Vector2Int.zero) times.Add((i + 1) * Dt);
            return times;
        }

        [Test]
        public void Menu_DpadPress_OneStepAndNoBeach()
        {
            var m = Seated(new Vector2(300f, 300f));
            var f = Menu(m, new PadSample { Down = true });
            Assert.That(f.MenuMove, Is.EqualTo(new Vector2Int(0, -1)));
            Assert.That(f.Beach, Is.EqualTo(0), "the d-pad moves the selection, not the beach");
            f = Menu(m, new PadSample { Down = true });
            Assert.That(f.MenuMove, Is.EqualTo(Vector2Int.zero), "held: no second step yet");
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { Up = true }).MenuMove, Is.EqualTo(new Vector2Int(0, 1)));
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { Left = true }).MenuMove, Is.EqualTo(new Vector2Int(-1, 0)));
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { Right = true }).MenuMove, Is.EqualTo(new Vector2Int(1, 0)));
        }

        [Test]
        public void Menu_DpadHeld_RepeatsAfterTheDelayThenAtTheRate()
        {
            var m = Seated(Vector2.zero);
            var times = MenuStepTimes(m, new PadSample { Down = true }, 1.0f);
            Assert.That(times.Count, Is.GreaterThanOrEqualTo(5), "the first step, the delayed one, then the rate");
            Assert.That(times[0], Is.EqualTo(Dt).Within(1e-4f), "a new direction steps at once");
            Assert.That(times[1], Is.EqualTo(PadMapping.MenuRepeatDelay).Within(Dt * 1.5f), "then once the delay has passed");
            Assert.That(times[2] - times[1], Is.EqualTo(PadMapping.MenuRepeatEvery).Within(Dt * 1.5f));
            Assert.That(times[3] - times[2], Is.EqualTo(PadMapping.MenuRepeatEvery).Within(Dt * 1.5f));
            Assert.That(times.Count, Is.EqualTo(1 + 1 + Mathf.FloorToInt((1.0f - PadMapping.MenuRepeatDelay) / PadMapping.MenuRepeatEvery)).Within(1));
        }

        [Test]
        public void Menu_StickDiagonal_TheDominantAxisOnly()
        {
            var m = Seated(Vector2.zero);
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(0.9f, 0.6f) }).MenuMove, Is.EqualTo(new Vector2Int(1, 0)));
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(-0.6f, -0.9f) }).MenuMove, Is.EqualTo(new Vector2Int(0, -1)));
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(0.7f, 0.7f) }).MenuMove, Is.EqualTo(new Vector2Int(0, 1)), "a tie goes vertical");
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(0.4f, 0f) }).MenuMove, Is.EqualTo(Vector2Int.zero), "under the threshold");
        }

        [Test]
        public void Menu_DpadBeatsTheStick_AndVerticalBeatsHorizontal()
        {
            var m = Seated(Vector2.zero);
            Assert.That(Menu(m, new PadSample { Up = true, Right = true }).MenuMove, Is.EqualTo(new Vector2Int(0, 1)), "two d-pad directions: the vertical one");
            Menu(m, default);
            Assert.That(Menu(m, new PadSample { Left = true, LeftStick = new Vector2(0f, -1f) }).MenuMove, Is.EqualTo(new Vector2Int(-1, 0)), "the d-pad leads the stick");
        }

        [Test]
        public void Menu_StickBackUnderTheThreshold_ThenOutAgain_IsANewStep()
        {
            var m = Seated(Vector2.zero);
            var out1 = new PadSample { LeftStick = new Vector2(0f, -1f) };
            Assert.That(Menu(m, out1).MenuMove, Is.EqualTo(new Vector2Int(0, -1)));
            Assert.That(Menu(m, out1).MenuMove, Is.EqualTo(Vector2Int.zero));
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(0f, -0.3f) }).MenuMove, Is.EqualTo(Vector2Int.zero));
            Assert.That(Menu(m, out1).MenuMove, Is.EqualTo(new Vector2Int(0, -1)), "back out: a step at once, no delay");
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(1f, 0f) }).MenuMove, Is.EqualTo(Vector2Int.zero), "a stick that goes to another direction without going home does not step at once (it would near a diagonal: the review of plan 26c)");
            Assert.That(Menu(m, default).MenuMove, Is.EqualTo(Vector2Int.zero));
            Assert.That(Menu(m, new PadSample { LeftStick = new Vector2(1f, 0f) }).MenuMove, Is.EqualTo(new Vector2Int(1, 0)), "home, then another direction: a step");
        }

        [Test]
        public void Menu_East_IsCancelOnceAndNoBag_AndStaysVoidAfterTheMenuClosed()
        {
            var m = Seated(Vector2.zero);
            var east = new PadSample { East = true };
            var f = Menu(m, east);
            Assert.That(f.MenuCancelPressed, Is.True);
            Assert.That(f.BagHeld, Is.False, "B does not open the bag under the menu");
            f = Menu(m, east);
            Assert.That(f.MenuCancelPressed, Is.False, "once");
            for (int i = 0; i < 5; i++)
            {
                f = Menu(m, east, menuOpen: false);
                Assert.That(f.BagHeld, Is.False, "east still held after the menu closed (frame " + i + ")");
            }
            f = Menu(m, default, menuOpen: false);
            Assert.That(f.BagHeld, Is.False);
            f = Menu(m, east, menuOpen: false);
            Assert.That(f.BagHeld, Is.True, "released, then a new press: the bag again");
        }

        [Test]
        public void Menu_DpadHeldAcrossTheClosing_ChangesNoBeach()
        {
            var m = Seated(Vector2.zero);
            var up = new PadSample { Up = true };
            Menu(m, up);
            for (int i = 0; i < 4; i++) Assert.That(Menu(m, up, menuOpen: false).Beach, Is.EqualTo(0), "frame " + i);
            Menu(m, default, menuOpen: false);
            Assert.That(Menu(m, new PadSample { Right = true }, menuOpen: false).Beach, Is.EqualTo(2), "let go, then a new press: a beach");
        }

        [Test]
        public void Menu_SouthHeldAcrossTheClosing_PressesNothing_UntilReleasedAndPressedAgain()
        {
            var m = Seated(Vector2.zero);
            var south = new PadSample { South = true };
            var f = Menu(m, south);
            Assert.That(f.PrimaryPressed && f.PrimaryHeld && f.PadSouthPressed, Is.True, "under the menu south is the click");
            f = Menu(m, south, menuOpen: false);
            Assert.That(f.PrimaryHeld || f.PrimaryPressed || f.PadSouthPressed, Is.False, "the closing frame: void");
            Assert.That(f.PrimaryReleased, Is.True, "the press that was down is let go");
            f = Menu(m, south, menuOpen: false);
            Assert.That(f.PrimaryHeld || f.PrimaryPressed || f.PadSouthPressed || f.PrimaryReleased, Is.False);
            f = Menu(m, default, menuOpen: false);
            Assert.That(f.PrimaryHeld || f.PrimaryPressed || f.PadSouthPressed || f.PrimaryReleased, Is.False, "the release of a void button is no event");
            Assert.That(Menu(m, south, menuOpen: false).PrimaryPressed, Is.True, "a new press counts");
        }

        [Test]
        public void Menu_OtherButtonsHeldAcrossTheClosing_AreVoidUntilReleased()
        {
            var m = Seated(Vector2.zero);
            // With a thing in hand (plan 26d: west keeps, south puts back, north throws on its release).
            var all = new PadSample { West = true, North = true, South = true, LeftShoulder = true, RightShoulder = true, Start = true };
            Menu(m, default, menuOpen: false, inHand: true);
            Menu(m, all, inHand: true);
            var f = Menu(m, all, menuOpen: false, inHand: true);
            Assert.That(f.PutBackHeld || f.PutBackPressed || f.KeepPressed || f.LiePressed || f.PostcardPressed || f.EscapePressed, Is.False);
            f = Menu(m, all, menuOpen: false, inHand: true);
            Assert.That(f.PutBackHeld || f.PutBackPressed || f.KeepPressed || f.LiePressed || f.PostcardPressed || f.EscapePressed, Is.False);
            f = Menu(m, default, menuOpen: false, inHand: true);
            Assert.That(f.ThrowReleased, Is.False, "the north button that was void winds nothing up and throws nothing");
            f = Menu(m, all, menuOpen: false, inHand: true);
            Assert.That(f.PutBackPressed && f.KeepPressed && f.LiePressed && f.PostcardPressed && f.EscapePressed, Is.True, "all of them work again after a release");
        }

        [Test]
        public void Menu_NothingOfTheGameActs_AndStartStillCloses()
        {
            var m = Seated(new Vector2(300f, 300f));
            var s = new PadSample { LeftStick = Vector2.right, RightStick = Vector2.up, West = true, North = true, LeftShoulder = true, RightShoulder = true, Select = true, Start = true };
            var f = m.Step(s, Dt, Screen1280, false, false, true, false, true);
            Assert.That(f.PointerDelta, Is.EqualTo(Vector2.zero), "the pointer does not move with the stick");
            Assert.That(m.Pointer, Is.EqualTo(new Vector2(300f, 300f)));
            Assert.That(f.CarryDelta, Is.EqualTo(Vector2.zero));
            Assert.That(f.DragDelta, Is.EqualTo(Vector2.zero));
            Assert.That(f.Scroll, Is.EqualTo(0f));
            Assert.That(f.PrimaryHeld || f.PrimaryPressed, Is.False, "the right stick holds no button");
            Assert.That(f.PutBackHeld || f.PutBackPressed || f.KeepPressed || f.LiePressed || f.PostcardPressed || f.SecondaryHeld || f.BagHeld, Is.False);
            Assert.That(f.Beach, Is.EqualTo(0));
            Assert.That(f.EscapePressed, Is.True, "Start closes, as today");
            Assert.That(f.AnyActivity, Is.True);
            var carried = Seated(new Vector2(300f, 300f)).Step(new PadSample { LeftStick = Vector2.right }, Dt, Screen1280, false, true, false, true, true);
            Assert.That(carried.CarryDelta, Is.EqualTo(Vector2.zero), "no carried hand either");
            Assert.That(carried.DragDelta, Is.EqualTo(Vector2.zero), "no turning either");
        }

        [Test]
        public void Menu_SouthReleasedWhileOpen_StillReleases()
        {
            var m = Seated(Vector2.zero);
            Assert.That(Menu(m, new PadSample { South = true }).PrimaryPressed, Is.True);
            var f = Menu(m, default);
            Assert.That(f.PrimaryReleased, Is.True);
            Assert.That(f.PrimaryHeld, Is.False);
        }

        [Test]
        public void Menu_ClosedLeavesEverythingAsBefore()
        {
            var m = Seated(new Vector2(100f, 100f));
            var f = Menu(m, new PadSample { LeftStick = Vector2.right, Down = true, East = true }, menuOpen: false);
            Assert.That(f.MenuMove, Is.EqualTo(Vector2Int.zero));
            Assert.That(f.MenuCancelPressed, Is.False);
            Assert.That(f.Beach, Is.EqualTo(3));
            Assert.That(f.BagHeld, Is.True);
            Assert.That(m.Pointer.x, Is.GreaterThan(100f));
        }

        [Test]
        public void Menu_ResetAndRelease_ClearTheTimers()
        {
            var m = Seated(Vector2.zero);
            var down = new PadSample { Down = true };
            Menu(m, down);
            m.Release();
            Assert.That(Menu(m, down).MenuMove, Is.EqualTo(new Vector2Int(0, -1)), "after Release the same direction is new again");
            m.Reset(); m.Seat(Vector2.zero);
            Assert.That(Menu(m, down).MenuMove, Is.EqualTo(new Vector2Int(0, -1)), "and after Reset");
        }

        [Test]
        public void Merge_CarriesTheMenuFrameFromThePad()
        {
            var mk = new ControlFrame { HasPointer = true };
            var pad = new ControlFrame { HasPointer = true, MenuMove = new Vector2Int(0, -1), MenuCancelPressed = true };
            var f = PointerLead.Merge(mk, pad, false);
            Assert.That(f.MenuMove, Is.EqualTo(new Vector2Int(0, -1)));
            Assert.That(f.MenuCancelPressed, Is.True);
        }

        [Test]
        public void Controls_MenuOpen_IsPassedAndReset()
        {
            Controls.ResetStatics();
            try
            {
                var mk = new ControlFrame { HasPointer = true };
                var mouse = new Controls.MouseProbe { Present = true, Position = new Vector2(100f, 100f) };
                Controls.MenuOpen = true;
                var f = Controls.Merged(mk, mouse, false, new PadSample { Down = true }, Dt, Screen1280, out _);
                Assert.That(f.MenuMove, Is.EqualTo(new Vector2Int(0, -1)));
                Assert.That(f.Beach, Is.EqualTo(0));
                Controls.ResetStatics();
                Assert.That(Controls.MenuOpen, Is.False);
            }
            finally { Controls.ResetStatics(); }
        }
    
        [Test]
        public void Menu_AStickNearADiagonal_DoesNotRunDownTheMenu()
        {
            // Review of plan 26c: held near 45 degrees the stick's dominant axis flips from frame to frame; each flip was a new direction and a step.
            var m = new PadMapping();
            var screen = new Vector2(1280f, 800f);
            var first = m.Step(new PadSample { LeftStick = new Vector2(0.69f, -0.71f) }, 1f / 60f, screen, false, false, false, false, true);
            Assert.That(first.MenuMove, Is.EqualTo(new Vector2Int(0, -1)), "the push from neutral is one step");
            int steps = 0;
            for (int i = 0; i < 12; i++)   // 0.2 s of wobble about the diagonal, under the repeat delay
            {
                var wobble = i % 2 == 0 ? new Vector2(0.71f, -0.69f) : new Vector2(0.69f, -0.71f);
                if (m.Step(new PadSample { LeftStick = wobble }, 1f / 60f, screen, false, false, false, false, true).MenuMove != Vector2Int.zero) steps++;
            }
            Assert.That(steps, Is.EqualTo(0), "a wander between two axes is no new push");
            m.Step(default, 1f / 60f, screen, false, false, false, false, true);
            Assert.That(m.Step(new PadSample { LeftStick = new Vector2(1f, 0f) }, 1f / 60f, screen, false, false, false, false, true).MenuMove, Is.EqualTo(new Vector2Int(1, 0)), "home, then out: a step");
            Assert.That(m.Step(new PadSample { Down = true }, 1f / 60f, screen, false, false, false, false, true).MenuMove, Is.EqualTo(new Vector2Int(0, -1)), "the d-pad going to another direction steps at once");
        }

        [Test]
        public void Menu_OpenedWithTheStickAlreadyPushed_WaitsForItToGoHome()
        {
            // Review of plan 26c: Start pressed while steering the pointer moved the selection at once and kept repeating.
            var m = new PadMapping();
            var screen = new Vector2(1280f, 800f);
            var down = new PadSample { LeftStick = new Vector2(0f, -1f) };
            m.Step(down, 1f / 60f, screen, false, false, false, false, false);
            int steps = 0;
            for (int i = 0; i < 60; i++) if (m.Step(down, 1f / 60f, screen, false, false, false, false, true).MenuMove != Vector2Int.zero) steps++;   // a whole second held
            Assert.That(steps, Is.EqualTo(0));
            m.Step(default, 1f / 60f, screen, false, false, false, false, true);
            Assert.That(m.Step(down, 1f / 60f, screen, false, false, false, false, true).MenuMove, Is.EqualTo(new Vector2Int(0, -1)), "home, then a push");
        }
    
        [Test]
        public void ACarriedThing_GoesSlowerOnAController_AndAsTheHandMovesOnAMouse()
        {
            // 2026-11-25, building a cairn on a handheld: the carried stone moved too fast to be set down on another.
            var d = new Vector2(12f, -8f);
            Assert.That(BeachSession.CarryMove(new ControlFrame { CarryDelta = d, FromPad = true }), Is.EqualTo(d * PadMapping.CarrySlow));
            Assert.That(BeachSession.CarryMove(new ControlFrame { CarryDelta = d, FromPad = false }), Is.EqualTo(d), "a mouse is its own measure");
            Assert.That(PadMapping.CarrySlow, Is.InRange(0.3f, 0.7f));
            Assert.That(BeachSession.LookDelta(new ControlFrame { CarryDelta = d, FromPad = true }), Is.EqualTo(d), "lying down, the stick turns the gaze as before");
        }

        // Plan 26d: the buttons of a thing in the hand.

        static void Hold(PadMapping m, PadSample s, float seconds, bool inHand = true)
        {
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++) Assert.That(Hand(m, s, inHand).ThrowReleased, Is.False, "no throw while the button is down (frame " + i + ")");
        }

        [Test]
        public void InHand_South_PutsBack_AndIsNotThePrimaryButton()
        {
            var m = InHandSeated();
            var south = new PadSample { South = true };
            var f = Hand(m, south);
            Assert.That(f.PutBackPressed && f.PutBackHeld, Is.True);
            Assert.That(f.PrimaryPressed || f.PrimaryHeld || f.PadSouthPressed, Is.False);
            f = Hand(m, south);
            Assert.That(f.PutBackPressed, Is.False, "on the edge only");
            Assert.That(f.PutBackHeld, Is.True, "held: the carry reads it");
            f = Hand(m, default);
            Assert.That(f.PutBackHeld || f.PutBackPressed || f.PrimaryReleased, Is.False);
        }

        [Test]
        public void InHand_RightStickDrag_StillHoldsThePrimaryButton()
        {
            var m = InHandSeated();
            var f = Hand(m, new PadSample { RightStick = new Vector2(0.5f, 0f) });
            Assert.That(f.PrimaryPressed && f.PrimaryHeld, Is.True);
            Assert.That(f.PadSouthPressed || f.PutBackHeld, Is.False);
            f = Hand(m, new PadSample { RightStick = new Vector2(0.5f, 0f), South = true });
            Assert.That(f.PrimaryHeld, Is.True);
            Assert.That(f.PutBackPressed, Is.True, "south puts back whatever the stick does");
            f = Hand(m, new PadSample { South = true });
            Assert.That(f.PrimaryHeld, Is.False, "south does not hold the button once the drag stops");
            Assert.That(f.PrimaryReleased, Is.True);
        }

        [Test]
        public void InHand_West_Keeps_OnTheEdge_AndPutsNothingBack()
        {
            var m = InHandSeated();
            var west = new PadSample { West = true };
            var f = Hand(m, west);
            Assert.That(f.KeepPressed, Is.True);
            Assert.That(f.PutBackPressed || f.PutBackHeld || f.PrimaryHeld, Is.False);
            f = Hand(m, west);
            Assert.That(f.KeepPressed, Is.False);
        }

        [Test]
        public void InHand_North_HeldHalfOfTheFullTime_ThrowsOnceWithHalfTheCharge()
        {
            var m = InHandSeated();
            var north = new PadSample { North = true };
            var f = Hand(m, north);
            Assert.That(f.KeepPressed, Is.False, "north does not keep");
            Hold(m, north, 0.4f - Dt);   // the first frame above counts too: 0.4 s in all
            f = Hand(m, default);
            Assert.That(f.ThrowReleased, Is.True);
            Assert.That(f.ThrowCharge01, Is.EqualTo(0.5f).Within(0.03f));
            Assert.That(f.ThrowSide, Is.EqualTo(0f));
            f = Hand(m, default);
            Assert.That(f.ThrowReleased, Is.False, "once");
        }

        [Test]
        public void InHand_North_PastTheFullTime_IsFullCharge_AndATapIsWeak()
        {
            var m = InHandSeated();
            var north = new PadSample { North = true };
            Hold(m, north, 1.5f);
            var f = Hand(m, default);
            Assert.That(f.ThrowReleased, Is.True);
            Assert.That(f.ThrowCharge01, Is.EqualTo(1f));
            Hand(m, north);
            f = Hand(m, default);
            Assert.That(f.ThrowReleased, Is.True, "a quick tap is a throw too");
            Assert.That(f.ThrowCharge01, Is.GreaterThan(0f).And.LessThan(0.1f));
            Assert.That(PadMapping.ThrowFullSeconds, Is.EqualTo(0.8f));
        }

        [Test]
        public void InHand_Throw_TakesItsSideFromTheLeftStickAtTheRelease()
        {
            var north = new PadSample { North = true };
            var m = InHandSeated();
            Hand(m, north);
            Assert.That(Hand(m, new PadSample { LeftStick = new Vector2(0.5f, 0f) }).ThrowSide, Is.EqualTo(1f));
            Hand(m, north);
            Assert.That(Hand(m, new PadSample { LeftStick = new Vector2(-0.9f, 0.4f) }).ThrowSide, Is.EqualTo(-1f));
            Hand(m, north);
            Assert.That(Hand(m, new PadSample { LeftStick = new Vector2(PadMapping.ThrowSideTilt, 0f) }).ThrowSide, Is.EqualTo(0f), "not beyond the tilt");
            Hand(m, new PadSample { North = true, LeftStick = Vector2.right });
            var f = Hand(m, new PadSample { LeftStick = new Vector2(0.1f, 1f) });
            Assert.That(f.ThrowReleased && f.ThrowSide == 0f, Is.True, "only the stick at the release counts, and only its sideways tilt");
        }

        [Test]
        public void EmptyHand_South_IsThePrimaryButton_WestAndNorthAreNothing()
        {
            var m = Seated(Vector2.zero);
            var f = Hand(m, new PadSample { South = true }, inHand: false);
            Assert.That(f.PrimaryPressed && f.PrimaryHeld && f.PadSouthPressed, Is.True);
            Assert.That(f.PutBackPressed || f.PutBackHeld, Is.False);
            Hand(m, default, inHand: false);
            var s = new PadSample { West = true, North = true };
            Hold(m, s, 0.5f, inHand: false);
            f = Hand(m, s, inHand: false);
            Assert.That(f.KeepPressed || f.PutBackPressed || f.PutBackHeld || f.ThrowReleased, Is.False);
            f = Hand(m, default, inHand: false);
            Assert.That(f.ThrowReleased, Is.False, "an empty hand throws nothing");
        }

        [Test]
        public void SouthHeldAcrossThePick_PutsNothingBack_UntilLetGoAndPressedAgain()
        {
            var m = Seated(Vector2.zero);
            var south = new PadSample { South = true };
            Assert.That(Hand(m, south, inHand: false).PrimaryPressed, Is.True, "the click that takes");
            var f = Hand(m, south, inHand: true);   // the session sees the thing in the hand
            Assert.That(f.PutBackPressed || f.PutBackHeld || f.PrimaryPressed || f.PrimaryHeld || f.PadSouthPressed, Is.False, "void on the change");
            f = Hand(m, south, inHand: true);
            Assert.That(f.PutBackPressed || f.PutBackHeld || f.PrimaryPressed || f.PrimaryHeld || f.PadSouthPressed, Is.False, "and while it stays down");
            f = Hand(m, default, inHand: true);
            Assert.That(f.PutBackPressed || f.PutBackHeld || f.PrimaryPressed || f.PadSouthPressed, Is.False, "the release of a void button is no event");
            f = Hand(m, south, inHand: true);
            Assert.That(f.PutBackPressed, Is.True, "a new press puts back");
        }

        [Test]
        public void SouthHeldAcrossThePutBack_PressesNothing_UntilLetGoAndPressedAgain()
        {
            var m = InHandSeated();
            var south = new PadSample { South = true };
            Assert.That(Hand(m, south).PutBackPressed, Is.True);
            var f = Hand(m, south, inHand: false);   // the thing was set down
            Assert.That(f.PrimaryPressed || f.PrimaryHeld || f.PadSouthPressed || f.PutBackHeld || f.PutBackPressed, Is.False, "the A that put it back takes nothing again");
            f = Hand(m, south, inHand: false);
            Assert.That(f.PrimaryPressed || f.PrimaryHeld || f.PadSouthPressed || f.PutBackHeld, Is.False);
            f = Hand(m, default, inHand: false);
            Assert.That(f.PrimaryPressed || f.PrimaryHeld || f.PadSouthPressed || f.PutBackPressed, Is.False);
            f = Hand(m, south, inHand: false);
            Assert.That(f.PrimaryPressed && f.PadSouthPressed, Is.True, "a new press takes");
        }

        [Test]
        public void WestHeldAcrossThePick_KeepsNothing_UntilPressedAgain()
        {
            var m = Seated(Vector2.zero);
            var west = new PadSample { West = true };
            Hand(m, west, inHand: false);
            var f = Hand(m, west, inHand: true);
            Assert.That(f.KeepPressed, Is.False);
            f = Hand(m, west, inHand: true);
            Assert.That(f.KeepPressed, Is.False);
            Hand(m, default, inHand: true);
            Assert.That(Hand(m, west, inHand: true).KeepPressed, Is.True);
        }

        [Test]
        public void NorthHeldAcrossTheHandsEmptying_ThrowsNothingLater()
        {
            var north = new PadSample { North = true };
            var m = InHandSeated();
            Hold(m, north, 0.4f);
            Assert.That(Hand(m, north, inHand: false).ThrowReleased, Is.False, "the hand emptied while it was down");
            Assert.That(Hand(m, default, inHand: false).ThrowReleased, Is.False, "and its release throws nothing");
            Assert.That(Hand(m, default, inHand: true).ThrowReleased, Is.False, "nor does a hand that fills again");
            // The other way: down before the thing came, still down once it is in the hand.
            var m2 = Seated(Vector2.zero);
            Hold(m2, north, 0.3f, inHand: false);
            Hold(m2, north, 0.5f, inHand: true);
            var f = Hand(m2, default, inHand: true);
            Assert.That(f.ThrowReleased, Is.False, "a void north accumulates no charge and releases no throw");
            Hand(m2, north, inHand: true);
            f = Hand(m2, default, inHand: true);
            Assert.That(f.ThrowReleased, Is.True, "pressed again it is a tap");
            Assert.That(f.ThrowCharge01, Is.LessThan(0.1f), "and its charge starts from nothing");
        }

        [Test]
        public void Menu_WithAThingInHand_ChangesNothing()
        {
            var m = InHandSeated();
            var s = new PadSample { South = true, West = true, North = true };
            var f = Menu(m, s, inHand: true);
            Assert.That(f.PrimaryPressed && f.PadSouthPressed, Is.True, "under the menu south is the click, as today");
            Assert.That(f.PutBackPressed || f.PutBackHeld || f.KeepPressed || f.ThrowReleased, Is.False);
            f = Menu(m, default, inHand: true);
            Assert.That(f.PrimaryReleased, Is.True);
            Assert.That(f.ThrowReleased, Is.False, "north let go under the menu throws nothing");
            // A wind-up begun before the menu opened is dropped by it.
            Hand(m, default);   // the menu closed, nothing down
            Hold(m, new PadSample { North = true }, 0.3f);
            Menu(m, new PadSample { North = true }, inHand: true);
            Menu(m, default, inHand: true);
            Assert.That(Menu(m, default, menuOpen: false, inHand: true).ThrowReleased, Is.False);
        }

        [Test]
        public void Reset_And_Release_ClearTheWindUp()
        {
            var north = new PadSample { North = true };
            var m = InHandSeated();
            Hold(m, north, 0.4f);
            m.Release();
            m.Step(default, Dt, Screen1280, false, false, false);   // the pad went away: an empty sample, hand state of the session
            Assert.That(Hand(m, default).ThrowReleased, Is.False, "nothing left to release");
            var r = InHandSeated();
            Hold(r, north, 0.4f);
            r.Reset(); r.Seat(Vector2.zero);
            Hand(r, default);
            Assert.That(Hand(r, default).ThrowReleased, Is.False);
        }

        [Test]
        public void Merge_CarriesTheThrowFromThePad()
        {
            var mk = new ControlFrame { HasPointer = true };
            var pad = new ControlFrame { HasPointer = true, ThrowReleased = true, ThrowCharge01 = 0.5f, ThrowSide = -1f };
            foreach (var padLeads in new[] { false, true })
            {
                var f = PointerLead.Merge(mk, pad, padLeads);
                Assert.That(f.ThrowReleased, Is.True);
                Assert.That(f.ThrowCharge01, Is.EqualTo(0.5f));
                Assert.That(f.ThrowSide, Is.EqualTo(-1f));
            }
            Assert.That(PointerLead.Merge(mk, new ControlFrame { HasPointer = true }, true).ThrowReleased, Is.False);
        }

        [Test]
        public void Controls_InHand_IsPassedAndReset()
        {
            Controls.ResetStatics();
            try
            {
                var mk = new ControlFrame { HasPointer = true };
                var mouse = new Controls.MouseProbe { Present = true, Position = new Vector2(100f, 100f) };
                var f = Controls.Merged(mk, mouse, false, new PadSample { South = true }, Dt, Screen1280, out _);
                Assert.That(f.PutBackPressed, Is.False, "an empty hand: south is the click");
                Controls.Merged(mk, mouse, false, default, Dt, Screen1280, out _);
                Controls.InHand = true;
                Controls.Merged(mk, mouse, false, new PadSample { LeftStick = Vector2.right }, Dt, Screen1280, out _);   // the change of state; the pad leads
                f = Controls.Merged(mk, mouse, false, new PadSample { South = true }, Dt, Screen1280, out _);
                Assert.That(f.PutBackPressed, Is.True);
                Assert.That(f.PrimaryPressed, Is.False);
                Controls.ResetStatics();
                Assert.That(Controls.InHand, Is.False);
            }
            finally { Controls.ResetStatics(); }
        }
    
        [Test]
        public void AKeptThingInHand_SouthPutsItBackInTheBag_WestSetsItOnTheSand()
        {
            // Review of plan 26d: taken out of the bag with A, a kept stone was "put back" by a second A onto the sand, out of the collection.
            // The session reads its keep key as "back in the bag" and its put-back key as "onto the sand" for a kept thing: the pad swaps what its buttons say.
            var m = new PadMapping();
            var screen = new Vector2(1280f, 800f);
            m.Step(default, 1f / 60f, screen, false, false, false, true, false, true, true);
            var a = m.Step(new PadSample { South = true }, 1f / 60f, screen, false, false, false, true, false, true, true);
            Assert.That(a.KeepPressed, Is.True, "A: back where it was, the bag"); Assert.That(a.PutBackPressed, Is.False); Assert.That(a.PutBackHeld, Is.False, "nothing to carry");
            m.Step(default, 1f / 60f, screen, false, false, false, true, false, true, true);
            var x = m.Step(new PadSample { West = true }, 1f / 60f, screen, false, false, false, true, false, true, true);
            Assert.That(x.PutBackPressed, Is.True, "X: out of the satchel, onto the sand"); Assert.That(x.KeepPressed, Is.False);
        }

        [Test]
        public void TheThrowButton_PressedDuringTheLift_ThrowsNothing_AndWindsNothing()
        {
            // Review of plan 26d: Y pressed while the hand lifts and let go once it holds threw, with the lift counted in the charge.
            var m = new PadMapping();
            var screen = new Vector2(1280f, 800f);
            var y = new PadSample { North = true };
            m.Step(default, 1f / 60f, screen, false, false, false, false, false, true);            // in hand, lifting
            for (int i = 0; i < 30; i++) m.Step(y, 1f / 60f, screen, false, false, false, false, false, true);   // Y down during the lift
            for (int i = 0; i < 30; i++) m.Step(y, 1f / 60f, screen, false, false, false, true, false, true);    // the hand holds now, Y still down
            var let = m.Step(default, 1f / 60f, screen, false, false, false, true, false, true);
            Assert.That(let.ThrowReleased, Is.False, "that press began before the hand held");
            for (int i = 0; i < 24; i++) m.Step(y, 1f / 60f, screen, false, false, false, true, false, true);    // a new press, 0.4 s
            var thrown = m.Step(default, 1f / 60f, screen, false, false, false, true, false, true);
            Assert.That(thrown.ThrowReleased, Is.True); Assert.That(thrown.ThrowCharge01, Is.EqualTo(0.5f).Within(0.05f));
        }

        [Test]
        public void TheThrowsCharge_DoesNotCountAHitch()
        {
            var m = new PadMapping();
            var screen = new Vector2(1280f, 800f);
            m.Step(default, 1f / 60f, screen, false, false, false, true, false, true);
            m.Step(new PadSample { North = true }, 0.33f, screen, false, false, false, true, false, true);   // one long frame
            var thrown = m.Step(default, 1f / 60f, screen, false, false, false, true, false, true);
            Assert.That(thrown.ThrowReleased, Is.True);
            Assert.That(thrown.ThrowCharge01, Is.LessThan(0.1f), "a tap through a hitch is still a tap");
        }
    }
}
