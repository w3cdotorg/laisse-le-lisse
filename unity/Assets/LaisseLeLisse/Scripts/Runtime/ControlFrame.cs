using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// One frame of what the player does, whatever the device (plan 24): built once per frame by <see cref="Controls"/> and read by the session,
    /// the gestures and the picker instead of the devices. A struct: nothing is allocated per frame.
    /// </summary>
    public struct ControlFrame
    {
        public Vector2 Pointer, PointerDelta, DragDelta;   // DragDelta = what the gestures read (the mouse delta, or the pad's right stick)
        public bool PrimaryPressed, PrimaryHeld, PrimaryReleased, SecondaryHeld, MiddleHeld;
        public float Scroll;                                // wheel y, clamped by the reader as today
        public bool KeepPressed, PutBackPressed, PutBackHeld, BagHeld, EscapePressed, PostcardPressed;
        public bool LiePressed;                             // L, or the pad's left shoulder: lie down to look at the sky, or sit back up (plan 25)
        public int Beach;                                   // 0 none, 1..4
        public bool AnyActivity, FromPad;
        public Vector2 CarryDelta;                          // the carried hand's motion: the mouse delta, or the pad's left stick
        public bool ThrowReleased;                          // the pad's north button was let go this frame with a thing in hand: throw (plan 26d)
        public float ThrowCharge01;                         // how long it was held before, 0..1 (1 at PadMapping.ThrowFullSeconds); meaningful on that frame
        public float ThrowSide;                             // -1 or +1 when the left stick is pushed left or right beyond PadMapping.ThrowSideTilt at the release, else 0
        public bool PadSouthPressed;                        // the pad's south button pressed this frame (not a right-stick drag): the overlay's click
        public Vector2Int MenuMove;                         // one step of the menu's selection on this frame (plan 26c): x -1 left, +1 right; y +1 up, -1 down; zero otherwise
        public bool MenuCancelPressed;                      // the pad's east button went down this frame while the menu was open
        public bool HasPointer;                             // a mouse exists: without one the gestures stop and the picker hovers nothing, as before
    }
}
