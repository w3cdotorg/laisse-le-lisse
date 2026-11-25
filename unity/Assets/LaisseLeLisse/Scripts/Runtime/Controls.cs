using UnityEngine;
using UnityEngine.InputSystem;

namespace LaisseLeLisse
{
    /// <summary>The one place the mouse and the keyboard are read for play (plan 24). <see cref="Current"/> is built on the first read of each frame.</summary>
    public static class Controls
    {
        /// <summary>Tests and the smoke may pin a frame here; tests reset it to null in TearDown.</summary>
        public static System.Func<ControlFrame> Override;

        /// <summary>Set each frame by the picker and the session: the pad's pointer slows over a thing, the left stick carries, the right stick scrolls the bag (one frame late: fine).</summary>
        public static bool Hovering, Carrying, BagOpen;

        /// <summary>Set each frame by the session (plan 26b): a thing is in the hand, so the pad's left stick turns it (the pointer is hidden then and has nothing to do).</summary>
        public static bool Holding;

        /// <summary>Set each frame by the session (plan 26d): a thing is in the hand, from the lift to the set down, the keep or the throw. The pad's south button then puts it back, west keeps it and north throws.</summary>
        public static bool InHand;

        /// <summary>Set each frame by the session (plan 26d): the thing in the hand came out of the bag. A controller's A then puts it back in the bag and its X sets it on the sand.</summary>
        public static bool KeptInHand;

        /// <summary>Set each frame by the session (plan 26c): the menu shows. The pad's sticks and d-pad then move its selection instead of the pointer or the beach, and nothing of the game acts.</summary>
        public static bool MenuOpen;

        static ControlFrame cached;
        static int cachedFrame = -1;
        static readonly PadMapping pad = new PadMapping();
        static readonly PointerLead lead = new PointerLead();
        static readonly PadRumble rumble = new PadRumble();
        static Gamepad lastPad;
        static bool mouseKeyboardSeen;   // the mouse or the keyboard did something since the session began: the words stop assuming the controller
        static Gamepad labelsPad; static bool labelsBuilt; static PadLabels labels = PadLabels.Xbox; static int labelsVersion;
        /// <summary>A seam for tests: pins whether a controller counts as connected (null = ask the Input System).</summary>
        internal static bool? PadConnectedForTests;
        static readonly Vector2[] warpTargets = new Vector2[8];   // the last warp targets: the position may read back a frame or two late
        static int warpCount, warpNext;

        internal static void NoteWarp(Vector2 p) { warpTargets[warpNext] = p; warpNext = (warpNext + 1) % warpTargets.Length; if (warpCount < warpTargets.Length) warpCount++; }
        /// <summary>The session moved the OS cursor itself (the unlock return): the pad's pointer goes there and the warp is a known target, so it never hands the lead to the mouse.</summary>
        internal static void SessionWarped(Vector2 p) { pad.Seat(p); ForgetWarps(p); }
        static void ForgetWarps(Vector2 p) { warpCount = 0; warpNext = 0; NoteWarp(p); }
        static Vector2 LastWarp => warpCount == 0 ? new Vector2(float.NaN, float.NaN) : warpTargets[(warpNext + warpTargets.Length - 1) % warpTargets.Length];

        static Controls() { Hook(); }

        /// <summary>The controller has the pointer (<see cref="PointerLead.PadLeads"/>): the last device touched is a controller.</summary>
        public static bool PadLeads => lead.PadLeads;

        /// <summary>
        /// The words name the controller's buttons: it leads, or one is connected and neither the mouse nor the keyboard has done anything since the session began
        /// (a handheld's first frame, before a thumb has moved). Before the controller has led, a mouse move or a key gives the keys back; once it leads, the mouse does (a click, the wheel, a move). With no controller it is false.
        /// </summary>
        public static bool PadHelp => PadHelpFor(lead.PadLeads, PadConnectedForTests ?? (Gamepad.current != null), mouseKeyboardSeen);

        internal static bool PadHelpFor(bool padLeads, bool padConnected, bool mouseKeyboardActive) => padLeads || (padConnected && !mouseKeyboardActive);

        /// <summary>The connected controller's names for its buttons (the Xbox ones with none); read again only when the device is another one than last time.</summary>
        public static PadLabels Labels
        {
            get
            {
                var g = Gamepad.current;
                if (!labelsBuilt || !ReferenceEquals(g, labelsPad)) RebuildLabels(g);
                return labels;
            }
        }

        /// <summary>Counts each time <see cref="Labels"/> changed (the session sets its words again when it moves).</summary>
        internal static int LabelsVersion { get { _ = Labels; return labelsVersion; } }

        static void RebuildLabels(Gamepad g)
        {
            var next = g == null ? PadLabels.Xbox : PadLabels.From(
                NameOf(g.buttonSouth), NameOf(g.buttonEast), NameOf(g.buttonNorth), NameOf(g.buttonWest),
                NameOf(g.startButton), NameOf(g.selectButton), NameOf(g.leftShoulder), NameOf(g.rightShoulder));
            labelsPad = g; labelsBuilt = true;
            if (!next.Same(labels)) { labels = next; labelsVersion++; }
        }

        static string NameOf(UnityEngine.InputSystem.Controls.ButtonControl c) => string.IsNullOrEmpty(c.shortDisplayName) ? c.displayName : c.shortDisplayName;

        static void Hook()
        {
            Haptics.Listener = (p, grain) => { if (lead.PadLeads && Gamepad.current != null) rumble.Pulse(p, grain); };
            Application.focusChanged -= OnFocus; Application.focusChanged += OnFocus;
            Application.quitting -= OnQuit; Application.quitting += OnQuit;
        }

        static void OnFocus(bool focused) { if (!focused) Silence(); }
        static void OnQuit() => Silence();
        static void Silence() { rumble.Stop(); PadMotors.Silence(lastPad); }

        public static ControlFrame Current
        {
            get
            {
                if (Override != null) return Override();
                int f = Time.frameCount;
                if (f != cachedFrame || !Application.isPlaying)
                {
                    cached = Build(Time.deltaTime);
                    cachedFrame = f;
                }
                return cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            Override = null; cachedFrame = -1; cached = default; Hovering = Carrying = BagOpen = false;
            lead.Reset(); lastPad = null; rumble.Stop(); pad.Reset(); PadMotors.Reset();
            mouseKeyboardSeen = false; PadConnectedForTests = null; labelsPad = null; labelsBuilt = false; labels = PadLabels.Xbox; labelsVersion = 0;
            warpCount = 0; warpNext = 0; hasMouseBefore = false; mouseBefore = Vector2.zero; Holding = false; InHand = false; KeptInHand = false; MenuOpen = false; Hook();
        }

        /// <summary>The mouse and keyboard frame merged with the pad's (plan 24). Without a pad this is exactly <see cref="FromMouseAndKeyboard"/>.</summary>
        static ControlFrame Build(float dt)
        {
            var mouse = Mouse.current;
            var mk = FromMouseAndKeyboard(mouse, Keyboard.current);
            if (mk.AnyActivity && !lead.PadLeads) mouseKeyboardSeen = true;   // while the pad leads, the cursor it warps moves the mouse: the probe in Merged tells a hand from a warp
            var g = Gamepad.current;
            if (g == null)
            {
                if (lastPad != null)   // the pad went away: nothing stays pressed, the motors stop
                {
                    PadMotors.Silence(lastPad); rumble.Stop(); lastPad = null; pad.Release();
                    var gone = pad.Step(default, dt, ScreenSize(), false, false, false, false, false, false);   // an empty sample: a press still down is released now
                    var merged = PointerLead.Merge(mk, gone, false);
                    lead.Reset();
                    return merged;
                }
                return mk;
            }
            lastPad = g;
            var s = ReadPad(g);
            var probe = new MouseProbe
            {
                Present = mouse != null,
                Position = mouse != null ? mouse.position.ReadValue() : Vector2.zero,
                Delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero,
                Pressed = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame),
                Wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f,
                HasBefore = hasMouseBefore, PositionBefore = mouseBefore,
            };
            hasMouseBefore = mouse != null; if (mouse != null) mouseBefore = probe.Position;
            var f = Merged(mk, probe, Cursor.lockState == CursorLockMode.Locked, s, dt, ScreenSize(), out bool warp);
            if (warp && Application.isFocused) { mouse.WarpCursorPosition(pad.Pointer); NoteWarp(pad.Pointer); }   // the OS cursor follows the pad's pointer; only a warp that happened is a target
            PadMotors.Apply(g, rumble.Step(dt));   // a pulse already playing finishes whoever leads, then stops (new ones start only while the pad leads)
            return f;
        }

        /// <summary>What the mouse did this frame, for the lead decision (a seam: tests fake it).</summary>
        internal struct MouseProbe
        {
            public bool Present, Pressed; public Vector2 Position, Delta; public float Wheel;
            /// <summary>Where the mouse read the frame before (plan 26b). False (the default) means "not known": the position alone decides, as before.</summary>
            public bool HasBefore; public Vector2 PositionBefore;
        }

        static Vector2 mouseBefore; static bool hasMouseBefore;

        /// <summary>
        /// Does the mouse take the pointer? While the pad is not leading, any move, click or wheel does. While the pad leads, a click or the wheel does, and so does a position more than
        /// 2 px away from where the cursor was last warped (a warp lands on it, a real move leaves it); the delta alone never decides then, unless nothing was warped (the cursor is locked).
        /// </summary>
        internal static bool MouseTakesLead(bool padLeads, in MouseProbe m, bool cursorLocked)
        {
            if (!m.Present) return false;
            if (m.Pressed || m.Wheel != 0f) return true;
            if (!padLeads || cursorLocked || warpCount == 0) return m.Delta.sqrMagnitude > 0.25f;
            // Plan 26b: a mouse that has not moved since the last frame is nobody's hand, wherever it is. Under Wine a warp may do nothing (or land frames late): the cursor
            // then stays off every target, and by the old rule the mouse took the pointer back every few frames, the pad retook it from where the cursor was, and so on.
            if (m.HasBefore && (m.Position - m.PositionBefore).sqrMagnitude <= 4f) return false;
            for (int i = 0; i < warpCount; i++) if ((m.Position - warpTargets[i]).sqrMagnitude <= 4f) return false;   // on one of the warp targets: the cursor, not the hand
            return true;
        }

        /// <summary>The device-free core of the merge: a mouse and keyboard frame, a mouse probe and a pad sample in, the frame out (and whether the OS cursor must be warped to the pad's pointer).</summary>
        internal static ControlFrame Merged(in ControlFrame mk, in MouseProbe mouse, bool cursorLocked, in PadSample s, float dt, Vector2 screen, out bool warp)
        {
            warp = false;
            bool wasLeading = lead.PadLeads;
            bool mouseActive = MouseTakesLead(wasLeading, mouse, cursorLocked);
            if (mouseActive || (mk.AnyActivity && !wasLeading)) mouseKeyboardSeen = true;
            if (lead.Update(mouseActive, PadMapping.Active(s)) && mouse.Present) { pad.Seat(mouse.Position); ForgetWarps(mouse.Position); }   // the cursor is already there
            var pf = pad.Step(s, dt, screen, Hovering, Carrying, BagOpen, Holding, MenuOpen, InHand, KeptInHand);
            var f = PointerLead.Merge(mk, pf, lead.PadLeads);
            if (lead.PadLeads && mouse.Present && !cursorLocked && pad.Pointer != LastWarp) warp = true;   // Build records the target once the warp happened
            return f;
        }

        static Vector2 ScreenSize() => new Vector2(Screen.width, Screen.height);

        /// <summary>The thin device read: a Gamepad into a PadSample.</summary>
        static PadSample ReadPad(Gamepad g) => new PadSample
        {
            LeftStick = g.leftStick.ReadValue(), RightStick = g.rightStick.ReadValue(),
            South = g.buttonSouth.isPressed, East = g.buttonEast.isPressed, North = g.buttonNorth.isPressed, West = g.buttonWest.isPressed,
            LeftShoulder = g.leftShoulder.isPressed, RightShoulder = g.rightShoulder.isPressed,
            Start = g.startButton.isPressed, Select = g.selectButton.isPressed,
            Up = g.dpad.up.isPressed, Right = g.dpad.right.isPressed, Down = g.dpad.down.isPressed, Left = g.dpad.left.isPressed,
        };

        /// <summary>Exactly what the old direct reads gave; null devices give an empty frame.</summary>
        public static ControlFrame FromMouseAndKeyboard(Mouse m, Keyboard k)
        {
            var f = new ControlFrame();
            if (k != null)
            {
                f.KeepPressed = k.kKey.wasPressedThisFrame;
                f.PutBackPressed = k.rKey.wasPressedThisFrame;
                f.PutBackHeld = k.rKey.isPressed;
                f.BagHeld = k.bKey.isPressed;
                f.EscapePressed = k.escapeKey.wasPressedThisFrame;
                f.PostcardPressed = k.pKey.wasPressedThisFrame;
                f.LiePressed = k.lKey.wasPressedThisFrame;
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) f.Beach = 1;
                else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) f.Beach = 2;
                else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) f.Beach = 3;
                else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) f.Beach = 4;
                if (k.anyKey.isPressed) f.AnyActivity = true;
            }
            if (m != null)
            {
                f.HasPointer = true;
                f.Pointer = m.position.ReadValue();
                f.PointerDelta = m.delta.ReadValue();
                f.DragDelta = f.PointerDelta;
                f.CarryDelta = f.PointerDelta;
                f.PrimaryPressed = m.leftButton.wasPressedThisFrame;
                f.PrimaryHeld = m.leftButton.isPressed;
                f.PrimaryReleased = m.leftButton.wasReleasedThisFrame;
                f.SecondaryHeld = m.rightButton.isPressed;
                f.MiddleHeld = m.middleButton.isPressed;
                f.Scroll = m.scroll.ReadValue().y;
                if (f.PointerDelta.sqrMagnitude > 0.25f || m.scroll.ReadValue() != Vector2.zero || f.PrimaryHeld || f.SecondaryHeld || f.MiddleHeld) f.AnyActivity = true;
            }
            return f;
        }
    }
}
