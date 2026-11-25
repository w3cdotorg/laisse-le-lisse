using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>One read of a game controller, device-free (Xbox names; a DualSense has the same places). Sticks are y up.</summary>
    public struct PadSample
    {
        public Vector2 LeftStick, RightStick;
        public bool South, East, North, West, LeftShoulder, RightShoulder, Start, Select, Up, Right, Down, Left;
    }

    /// <summary>
    /// A game controller as a <see cref="ControlFrame"/> (plan 24). Pure: a <see cref="PadSample"/> in, a frame out, no device read here.
    /// The left stick is the pointer (or the carried hand), the right stick is a drag with the button held, the face buttons are the keys.
    /// </summary>
    public sealed class PadMapping
    {
        public const float DeadZone = 0.15f, DragDeadZone = 0.2f, PointerHeightsPerSecond = 0.9f, HoverSlow = 0.45f, DragHeightsPerSecond = 1.6f, ScrollNotchSeconds = 0.12f;
        /// <summary>
        /// A thing carried by the left stick goes at this share of the pointer's speed (by eye, 2026-11-25, on an Android handheld: setting a stone down at a
        /// precise place, to build a cairn for instance, was too fast). The free pointer slows over a thing (<see cref="HoverSlow"/>);
        /// a carried thing had nothing of the kind and went at the pointer's full 0.9 screen heights a second, too quick to set a stone on another. The session applies it
        /// (<see cref="BeachSession.CarryMove"/>): lying down, the same stick turns the gaze at its own speed.
        /// </summary>
        public const float CarrySlow = 0.5f;

        /// <summary>Full tilt of the right stick is at least this many px/s, so a sweep always beats FlickLogic's minimum on a short window.</summary>
        public const float DragMinPxPerSecond = 2700f;

        /// <summary>A thing in the hand (plan 26d): the north button held this long winds the throw up fully.</summary>
        public const float ThrowFullSeconds = 0.8f;
        /// <summary>The left stick pushed further than this sideways at the throw's release sends it that way.</summary>
        public const float ThrowSideTilt = 0.3f;
        /// <summary>The most one frame adds to the throw's wind-up: a hitch must not turn a tap into a hard throw (the session clamps its own ticks the same way).</summary>
        public const float MaxChargeStep = 0.05f;

        /// <summary>The pad's own pointer, screen pixels, y up.</summary>
        public Vector2 Pointer { get; private set; }

        /// <summary>The menu's selection (plan 26c): a stick pushed past this is a direction (its dominant axis only).</summary>
        public const float MenuStickThreshold = 0.5f;
        /// <summary>A menu direction held this long steps again, then every <see cref="MenuRepeatEvery"/> seconds (like a key repeating).</summary>
        public const float MenuRepeatDelay = 0.4f, MenuRepeatEvery = 0.16f;

        bool seated;
        bool prevPrimary, prevSouth, prevEast, prevNorth, prevWest, prevStart, prevShoulder, prevLeftShoulder, prevBeach;
        float scrollCarry;
        // Plan 26d: whether a thing was in the hand on the last step, and the north button's wind-up (seconds held while it counted).
        bool prevInHand, prevHolding, northWinding; float northHeld;
        // Menu (plan 26c): the direction held, for how long, whether it already waited out the delay, and whether the last step had the menu open.
        Vector2Int menuDir; float menuHeld; bool menuRepeating, prevMenuOpen, menuMuted, prevMenuDirHeld;
        // A button down when the menu closed does nothing until it is let go (A that validated must not pick, B that cancelled must not open the bag).
        bool voidSouth, voidEast, voidNorth, voidWest, voidLeftShoulder, voidRightShoulder, voidStart, voidDpad;

        /// <summary>Is the sample doing anything at all (a stick out of its dead zone, a button down)? Decides who leads the pointer.</summary>
        public static bool Active(in PadSample s) =>
            s.LeftStick.magnitude > DeadZone || s.RightStick.magnitude > DragDeadZone
            || s.South || s.East || s.North || s.West || s.LeftShoulder || s.RightShoulder || s.Start || s.Select || s.Up || s.Right || s.Down || s.Left;

        /// <summary>The pointer starts where the mouse was (the pad took the lead).</summary>
        public void Seat(Vector2 pointer) { Pointer = pointer; seated = true; }

        /// <summary>The pad went away: the next frame stepped with an empty sample has nothing held and releases a press still down.</summary>
        public void Release() { scrollCarry = 0f; northHeld = 0f; northWinding = false; ClearMenuTimers(); }

        void ClearMenuTimers() { menuDir = Vector2Int.zero; menuHeld = 0f; menuRepeating = false;  menuMuted = false; }

        /// <summary>Back to a fresh mapping (a new play session; statics survive without a domain reload).</summary>
        public void Reset() { seated = false; Pointer = Vector2.zero; prevPrimary = prevSouth = prevEast = prevNorth = prevWest = prevStart = prevShoulder = prevLeftShoulder = prevBeach = false; scrollCarry = 0f;
            prevInHand = false; prevHolding = false; northHeld = 0f; northWinding = false;
            ClearMenuTimers(); prevMenuOpen = false; prevMenuDirHeld = false;
            voidSouth = voidEast = voidNorth = voidWest = voidLeftShoulder = voidRightShoulder = voidStart = voidDpad = false;
        }

        /// <summary>True while a press is still to be released (so a vanished pad is stepped once more with an empty sample).</summary>
        public bool PrimaryDown => prevPrimary;

        static Vector2 Radial(Vector2 v, float dead)
        {
            float m = v.magnitude;
            if (m < dead) return Vector2.zero;
            return m > 1f ? v / m : v;
        }

        /// <summary>The direction the menu reads this frame: the d-pad (the vertical one wins when two are down), else the left stick past the threshold (dominant axis, a tie goes vertical). x +1 right, y +1 up.</summary>
        static Vector2Int MenuDirection(in PadSample s)
        {
            if (s.Up || s.Down) return new Vector2Int(0, s.Up ? 1 : -1);
            if (s.Right || s.Left) return new Vector2Int(s.Right ? 1 : -1, 0);
            var l = s.LeftStick;
            if (l.magnitude <= MenuStickThreshold) return Vector2Int.zero;
            if (Mathf.Abs(l.x) > Mathf.Abs(l.y)) return new Vector2Int(l.x > 0f ? 1 : -1, 0);
            return new Vector2Int(0, l.y > 0f ? 1 : -1);
        }

        /// <summary>
        /// One step when a direction is pushed from neutral (or the d-pad goes to another direction), again after the delay, then at the repeat rate. At most one per frame.
        /// A STICK that changes direction without going home does not step at once (review of plan 26c: held near a diagonal its dominant axis flips from frame to frame,
        /// and each flip was a step: the selection ran down the menu): it takes the new direction and waits the delay like a hold. <paramref name="quiet"/> takes a direction
        /// without stepping at all (the menu just opened with the stick already pushed: it was steering the pointer, not the menu).
        /// </summary>
        Vector2Int MenuStep(Vector2Int dir, float dt, bool fromStick = false, bool quiet = false)
        {
            if (dir == Vector2Int.zero) { ClearMenuTimers(); return Vector2Int.zero; }
            if (quiet) menuMuted = true;
            if (menuMuted) { menuDir = dir; menuHeld = 0f; menuRepeating = false; return Vector2Int.zero; }   // until the stick or the d-pad has gone home
            if (dir != menuDir)
            {
                bool wander = fromStick && menuDir != Vector2Int.zero;
                menuDir = dir; menuHeld = 0f; menuRepeating = false;
                return wander ? Vector2Int.zero : dir;
            }
            menuHeld += dt;
            if (!menuRepeating)
            {
                if (menuHeld < MenuRepeatDelay) return Vector2Int.zero;
                menuRepeating = true; menuHeld -= MenuRepeatDelay;
                if (menuHeld >= MenuRepeatEvery) menuHeld = 0f;
                return dir;
            }
            if (menuHeld < MenuRepeatEvery) return Vector2Int.zero;
            menuHeld -= MenuRepeatEvery;
            if (menuHeld >= MenuRepeatEvery) menuHeld = 0f;   // a long frame steps once, it does not queue steps
            return dir;
        }

        /// <param name="holding">A thing is in the hand (plan 26b): the left stick turns it, as moving the mouse without a button does, and the hidden pointer stays where it is.</param>
        /// <param name="menuOpen">The menu shows (plan 26c): the sticks and the d-pad move its selection (<see cref="ControlFrame.MenuMove"/>), nothing of the game acts, east is <see cref="ControlFrame.MenuCancelPressed"/>; south still presses.</param>
        /// <param name="inHand">A thing is in the hand, from the lift to the set down, the keep or the throw (plan 26d), the menu closed: south puts it back (held, carries it) and is no longer the primary button, west keeps it, north winds a throw up and throws on its release. A change of this voids the three buttons still down until they are let go.</param>
        public ControlFrame Step(PadSample s, float dt, Vector2 screenSize, bool hovering, bool carrying, bool bagOpen, bool holding = false, bool menuOpen = false, bool inHand = false, bool keptInHand = false)
        {
            if (!seated) { Pointer = screenSize * 0.5f; seated = true; }
            float h = screenSize.y;
            var f = new ControlFrame { HasPointer = true, FromPad = true };

            // After the menu closed, a button still down stays void until it reads up.
            bool closed = prevMenuOpen && !menuOpen;
            var menuDirNow = MenuDirection(s);
            bool openedHeld = menuOpen && !prevMenuOpen && prevMenuDirHeld;   // the menu opens on a stick or a d-pad that was already pushed: it steered the pointer or chose a beach, not the menu
            prevMenuDirHeld = menuDirNow != Vector2Int.zero;
            bool handChanged = inHand != prevInHand && !menuOpen;   // a change under the menu is the closing's business (it voids everything then)
            prevInHand = inHand;
            bool nowHolding = holding && !prevHolding;   // the lift is over: a throw button pressed during it throws nothing and winds nothing (review of plan 26d: no press is queued)
            prevHolding = holding;
            voidSouth = (closed || handChanged || voidSouth) && s.South; voidEast = (closed || voidEast) && s.East;
            voidNorth = (closed || handChanged || nowHolding || voidNorth) && s.North; voidWest = (closed || handChanged || voidWest) && s.West;
            voidLeftShoulder = (closed || voidLeftShoulder) && s.LeftShoulder; voidRightShoulder = (closed || voidRightShoulder) && s.RightShoulder;
            voidStart = (closed || voidStart) && s.Start;
            voidDpad = (closed || voidDpad) && (s.Up || s.Right || s.Down || s.Left);
            prevMenuOpen = menuOpen;
            if (voidNorth) { northHeld = 0f; northWinding = false; }   // a voided throw button had wound nothing: its going void must not read as a release
            bool south = s.South && !voidSouth, east = s.East && !voidEast, north = s.North && !voidNorth, west = s.West && !voidWest;
            bool leftShoulder = s.LeftShoulder && !voidLeftShoulder, rightShoulder = s.RightShoulder && !voidRightShoulder, start = s.Start && !voidStart;

            // left stick: response |v|^2 along its direction
            var l = Radial(s.LeftStick, DeadZone);
            var move = l * l.magnitude * (PointerHeightsPerSecond * h * dt);
            if (menuOpen) f.PointerDelta = Vector2.zero;   // the stick moves the menu's selection, not the pointer
            else if (carrying) f.CarryDelta = move;
            else if (holding) f.DragDelta = move;   // no button with it: the gestures read a rub (the right stick, below, takes over when it moves)
            else
            {
                if (hovering) move *= HoverSlow;
                var before = Pointer;
                Pointer = new Vector2(Mathf.Clamp(Pointer.x + move.x, 0f, screenSize.x), Mathf.Clamp(Pointer.y + move.y, 0f, screenSize.y));
                f.PointerDelta = Pointer - before;
            }
            f.Pointer = Pointer;

            // right stick: a drag, or the bag's wheel (neither under the menu)
            var r = Radial(s.RightStick, DragDeadZone);
            bool drag = r != Vector2.zero && !bagOpen && !menuOpen;
            if (drag) f.DragDelta = r * (Mathf.Max(DragHeightsPerSecond * h, DragMinPxPerSecond) * dt);
            if (bagOpen && !menuOpen && r.y != 0f)
            {
                scrollCarry += r.y * dt / ScrollNotchSeconds;
                int notches = (int)scrollCarry;   // toward zero
                if (notches != 0) { f.Scroll = notches; scrollCarry -= notches; }
            }
            else scrollCarry = 0f;

            bool padHand = inHand && !menuOpen;   // the face buttons are the hand's
            bool primary = (south && !padHand) || drag;
            f.PrimaryHeld = primary;
            f.PrimaryPressed = primary && !prevPrimary;
            f.PrimaryReleased = !primary && prevPrimary;
            f.PadSouthPressed = south && !prevSouth && !padHand;
            f.EscapePressed = start && !prevStart;
            int beach = 0;
            if (!voidDpad) beach = s.Up ? 1 : s.Right ? 2 : s.Down ? 3 : s.Left ? 4 : 0;
            if (menuOpen)
            {
                northHeld = 0f; northWinding = false;
                f.MenuMove = MenuStep(menuDirNow, dt, !(s.Up || s.Down || s.Left || s.Right), openedHeld);
                f.MenuCancelPressed = east && !prevEast;
            }
            else
            {
                ClearMenuTimers();
                f.SecondaryHeld = s.Select;
                f.BagHeld = east;
                if (padHand)
                {
                    if (keptInHand)
                    {
                        // A thing taken out of the bag (review of plan 26d): the button that took it puts it back where it was, in the bag (the session's "keep" key on a kept
                        // thing), and the satchel's button takes it out of the collection onto the sand (its "put back" key). The other way round, the natural second tap of A lost it.
                        f.KeepPressed = south && !prevSouth;
                        f.PutBackPressed = west && !prevWest;
                    }
                    else
                    {
                        f.PutBackHeld = south;
                        f.PutBackPressed = south && !prevSouth;
                        f.KeepPressed = west && !prevWest;
                    }
                    if (north) { northHeld += Mathf.Min(dt, MaxChargeStep); northWinding = true; }   // a hitch of a third of a second is not a third of a second of winding up
                    else if (northWinding)
                    {
                        f.ThrowReleased = true;
                        f.ThrowCharge01 = Mathf.Clamp01(northHeld / ThrowFullSeconds);
                        f.ThrowSide = Mathf.Abs(s.LeftStick.x) > ThrowSideTilt ? Mathf.Sign(s.LeftStick.x) : 0f;
                        northHeld = 0f; northWinding = false;
                    }
                }
                else { northHeld = 0f; northWinding = false; }
                f.PostcardPressed = rightShoulder && !prevShoulder;
                f.LiePressed = leftShoulder && !prevLeftShoulder;
                f.Beach = beach != 0 && !prevBeach ? beach : 0;
            }
            f.AnyActivity = Active(s);

            prevPrimary = primary; prevSouth = south; prevEast = east; prevNorth = north; prevWest = west; prevStart = start; prevShoulder = rightShoulder; prevLeftShoulder = leftShoulder; prevBeach = beach != 0;
            return f;
        }
    }

    /// <summary>Who leads the pointer, and the merge of the mouse and keyboard frame with the pad's (plan 24). Pure.</summary>
    public sealed class PointerLead
    {
        public bool PadLeads { get; private set; }

        /// <summary>A mouse move or click gives the pointer back at once; otherwise a pad that does something takes it. True on the frame the pad takes the lead.</summary>
        public bool Update(bool mouseActive, bool padActive)
        {
            if (mouseActive) { PadLeads = false; return false; }
            if (padActive && !PadLeads) { PadLeads = true; return true; }
            return false;
        }

        public void Reset() => PadLeads = false;

        /// <summary>Buttons OR'd; the pointer and the deltas from the leader; scroll added.</summary>
        public static ControlFrame Merge(in ControlFrame mk, in ControlFrame pad, bool padLeads)
        {
            var f = padLeads ? pad : mk;
            var other = padLeads ? mk : pad;
            f.HasPointer = mk.HasPointer || pad.HasPointer;
            f.FromPad = padLeads;
            f.PrimaryPressed |= other.PrimaryPressed; f.PadSouthPressed |= other.PadSouthPressed; f.PrimaryHeld |= other.PrimaryHeld; f.PrimaryReleased |= other.PrimaryReleased;
            f.SecondaryHeld |= other.SecondaryHeld; f.MiddleHeld |= other.MiddleHeld;
            f.KeepPressed |= other.KeepPressed; if (other.ThrowReleased) { f.ThrowReleased = true; f.ThrowCharge01 = other.ThrowCharge01; f.ThrowSide = other.ThrowSide; } f.PutBackPressed |= other.PutBackPressed; f.PutBackHeld |= other.PutBackHeld;
            f.BagHeld |= other.BagHeld; f.EscapePressed |= other.EscapePressed; f.PostcardPressed |= other.PostcardPressed; f.LiePressed |= other.LiePressed;
            f.AnyActivity |= other.AnyActivity;
            f.MenuCancelPressed |= other.MenuCancelPressed;
            if (f.MenuMove == Vector2Int.zero) f.MenuMove = other.MenuMove;
            f.Scroll += other.Scroll;
            if (f.Beach == 0) f.Beach = other.Beach;
            return f;
        }
    }
}
