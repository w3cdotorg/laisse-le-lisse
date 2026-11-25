using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A pick is a click: a press and a release on the same pebble, within <see cref="SlopPixels"/> and
    /// <see cref="MaxSeconds"/>. Picking on the press made a drag that started on a pebble pick it (plan 9). Pure.
    /// </summary>
    public sealed class ClickDetector
    {
        public const float SlopPixels = 8f, MaxSeconds = 0.6f;

        bool pending;
        Vector2 pressPosition;
        int pressId;
        float pressTime;

        /// <summary>Forgets a press in progress (the picker was disabled mid-click).</summary>
        public void Reset() => pending = false;

        /// <summary>One frame of the left button over <paramref name="hoveredId"/> (0 = none); returns the picked id, or 0.</summary>
        public int Step(bool pressed, bool released, Vector2 position, int hoveredId, float time)
        {
            if (pressed) { pending = hoveredId != 0; pressPosition = position; pressId = hoveredId; pressTime = time; }
            if (!released || !pending) return 0;
            pending = false;
            bool click = hoveredId == pressId && (position - pressPosition).sqrMagnitude <= SlopPixels * SlopPixels && time - pressTime <= MaxSeconds;
            return click ? pressId : 0;
        }
    }

    /// <summary>
    /// macOS pins a locked cursor to the window centre, so it reappeared there when a pebble was released (plan 9). The
    /// position when the lock starts (the click on the pebble) is where the cursor goes back when it ends. Pure.
    /// </summary>
    public sealed class CursorReturn
    {
        Vector2 stored;
        bool has;

        public void Locking(Vector2 position) { stored = position; has = true; }

        /// <summary>The lock ends somewhere else than where it started (a released pebble lands on the sand): go there instead. Nothing without a lock.</summary>
        public void Retarget(Vector2 position) { if (has) stored = position; }

        /// <summary>Where to warp the cursor as the lock ends, once; null if no lock started.</summary>
        public Vector2? Unlocking()
        {
            if (!has) return null;
            has = false;
            return stored;
        }
    }

    /// <summary>
    /// Keeping a pebble, over the keep phase (plan 9): the flap opens while the pebble rises over the bag, the pebble sinks
    /// into it and is hidden, then the flap closes behind it. Before, the pebble stopped above the closed flap and vanished.
    /// </summary>
    public static class KeepChoreography
    {
        public const float OpenEnd = 0.35f, OverEnd = 0.55f, SinkEnd = 0.75f, CloseStart = 0.75f;

        public static float Flap(float phase)
        {
            if (phase < OpenEnd) return Mathf.SmoothStep(0f, 1f, phase / OpenEnd);
            if (phase < CloseStart) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (phase - CloseStart) / (1f - CloseStart));
        }

        public static Vector3 Position(float phase, Vector3 hold, Vector3 over, Vector3 inside)
        {
            if (phase < OverEnd) return Vector3.Lerp(hold, over, Mathf.SmoothStep(0f, 1f, phase / OverEnd));
            if (phase < SinkEnd) return Vector3.Lerp(over, inside, Mathf.SmoothStep(0f, 1f, (phase - OverEnd) / (SinkEnd - OverEnd)));
            return inside;
        }

        public static bool Visible(float phase) => phase <= SinkEnd;
        /// <summary>
        /// How much the hand follows the pebble: it carries it over the bag, then lets go and goes back to rest while the
        /// pebble sinks in alone (review of plan 9: it followed the hidden pebble into the bag and jumped out at the end).
        /// </summary>
        public static float HandReach(float phase)
            => phase < OverEnd ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (phase - OverEnd) / (1f - OverEnd));
    }

    /// <summary>How a hand holds a thing that is too thin to be seen edge-on: a shell (plan 15, task 7a). Pure.</summary>
    public static class Handling
    {
        /// <summary>The top is turned toward the eye and a little up, so the light rakes the ribs (by eye, 2026-11-10).</summary>
        public const float PresentTiltDegrees = 30f;
        /// <summary>The thumb holds a shown top this far below its middle, as a fraction of its extent along the eye's up (by eye, 2026-11-10).</summary>
        public const float ThumbDrop = 0.3f;

        /// <summary>The thumb slides this far to each side of a shown top's middle with the stroke, as a fraction of its extent along the hand's side (by eye, 2026-11-11).</summary>
        public const float ThumbSweep = 0.25f;

        /// <summary>
        /// Where the thumb's line passes, from the middle of a shown top: low on the face, sliding along <paramref name="side"/>
        /// with the stroke (-1..1). A thumb that stood still while the mouse rubbed read as a thumb that could not rub a shell (2026-11-11).
        /// </summary>
        public static Vector3 ThumbOffset(Vector3 eyeUp, Vector3 side, float extentUp, float extentSide, float stroke)
            => -eyeUp * (ThumbDrop * extentUp) + side * (ThumbSweep * extentSide * Mathf.Clamp(stroke, -1f, 1f));

        /// <summary>
        /// The rotation that turns <paramref name="rest"/> so that its up axis points from the thing toward the eye, raised by
        /// <paramref name="tiltDegrees"/> toward the eye's up; the least rotation that does it (the yaw about the top is kept).
        /// </summary>
        public static Quaternion Present(Quaternion rest, Vector3 eyeForward, Vector3 eyeUp, float tiltDegrees)
        {
            Vector3 toEye = -eyeForward.normalized;
            Vector3 axis = Vector3.Cross(toEye, eyeUp);
            Vector3 wanted = axis.sqrMagnitude > 1e-8f ? Quaternion.AngleAxis(tiltDegrees, axis.normalized) * toEye : toEye;   // eye looking straight up or down: no side to tilt toward
            return Quaternion.FromToRotation(rest * Vector3.up, wanted) * rest;
        }

        /// <summary>The width of a box of this size, turned by <paramref name="rotation"/>, along <paramref name="dir"/>.</summary>
        public static float ExtentAlong(Vector3 size, Quaternion rotation, Vector3 dir)
        {
            dir = dir.normalized;
            return Mathf.Abs(Vector3.Dot(rotation * Vector3.right, dir)) * size.x
                 + Mathf.Abs(Vector3.Dot(rotation * Vector3.up, dir)) * size.y
                 + Mathf.Abs(Vector3.Dot(rotation * Vector3.forward, dir)) * size.z;
        }

        /// <summary>
        /// What <see cref="HandRig.PoseFor"/> closes on: a pebble's own size; a shell seen top-on is pinched along its height,
        /// whatever its length and width.
        /// </summary>
        public static Vector3 PinchSize(Vector3 size, bool showsItsTop) => showsItsTop ? Vector3.one * size.y : size;
    }
}
