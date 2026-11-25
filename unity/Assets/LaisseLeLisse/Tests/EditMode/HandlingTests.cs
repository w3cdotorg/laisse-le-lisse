using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HandlingTests
    {
        // Plan 9 (2026-11-06): the handling defects deferred since plans 3b-5b.

        [Test]
        public void Click_IsAPressAndReleaseOnTheSamePebbleWithoutDragging()
        {
            var c = new ClickDetector();
            Assert.That(c.Step(true, false, new Vector2(100, 100), 7, 0f), Is.EqualTo(0), "a press alone picks nothing");
            Assert.That(c.Step(false, true, new Vector2(103, 102), 7, 0.2f), Is.EqualTo(7), "released on the same pebble, 4 px away");

            var drag = new ClickDetector();
            drag.Step(true, false, new Vector2(100, 100), 7, 0f);
            Assert.That(drag.Step(false, true, new Vector2(140, 100), 7, 0.3f), Is.EqualTo(0), "a drag that started on a pebble is not a pick");

            var slow = new ClickDetector();
            slow.Step(true, false, new Vector2(100, 100), 7, 0f);
            Assert.That(slow.Step(false, true, new Vector2(100, 100), 7, 1.5f), Is.EqualTo(0), "a long press is not a click");

            var other = new ClickDetector();
            other.Step(true, false, new Vector2(100, 100), 7, 0f);
            Assert.That(other.Step(false, true, new Vector2(101, 100), 9, 0.2f), Is.EqualTo(0), "released on another pebble");
        }

        [Test]
        public void CursorReturn_WarpsBackToWhereTheLockStarted()
        {
            var r = new CursorReturn();
            Assert.That(r.Unlocking().HasValue, Is.False, "nothing to return to before a lock");
            r.Locking(new Vector2(812f, 377f));
            var back = r.Unlocking();
            Assert.That(back.HasValue, Is.True);
            Assert.That(back.Value, Is.EqualTo(new Vector2(812f, 377f)));
            Assert.That(r.Unlocking().HasValue, Is.False, "once");
        }

        [Test]
        public void CursorReturn_RetargetMovesWhereTheLockEnds()
        {
            // Plan 13 task 5: a released pebble lands away from where it was clicked in the open bag; the cursor goes onto it.
            var r = new CursorReturn();
            r.Retarget(new Vector2(5f, 5f));
            Assert.That(r.Unlocking().HasValue, Is.False, "no lock, nothing to move");
            r.Locking(new Vector2(812f, 377f));
            r.Retarget(new Vector2(640f, 300f));
            Assert.That(r.Unlocking(), Is.EqualTo((Vector2?)new Vector2(640f, 300f)));
        }

        [Test]
        public void Keep_OpensTheFlapDropsThePebbleInAndClosesIt()
        {
            Assert.That(KeepChoreography.Flap(0f), Is.EqualTo(0f));
            Assert.That(KeepChoreography.Flap(KeepChoreography.SinkEnd), Is.EqualTo(1f).Within(1e-4f), "open while the pebble goes in");
            Assert.That(KeepChoreography.Flap(1f), Is.EqualTo(0f).Within(1e-4f), "closed at the end");
            Assert.That(KeepChoreography.Flap(KeepChoreography.OverEnd * 0.5f), Is.GreaterThan(0.3f), "already opening as the pebble comes");

            var hold = new Vector3(0.1f, 1f, 0.4f); var over = new Vector3(0.4f, 0.4f, 0.6f); var inside = new Vector3(0.4f, 0.1f, 0.6f);
            Assert.That(KeepChoreography.Position(0f, hold, over, inside), Is.EqualTo(hold));
            Assert.That(Vector3.Distance(KeepChoreography.Position(KeepChoreography.OverEnd, hold, over, inside), over), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(KeepChoreography.Position(KeepChoreography.SinkEnd, hold, over, inside), inside), Is.LessThan(1e-4f));
            Assert.That(KeepChoreography.Visible(KeepChoreography.SinkEnd - 0.01f), Is.True);
            Assert.That(KeepChoreography.Visible(KeepChoreography.SinkEnd + 0.01f), Is.False, "inside the bag, under the closing flap");
            Assert.That(KeepChoreography.Flap(KeepChoreography.CloseStart - 1e-3f), Is.EqualTo(1f).Within(1e-4f), "still open just before it closes");
        }

        [Test]
        public void Keep_TheHandLetsGoOverTheBag()
        {
            // Review of plan 9: the hand followed the hidden pebble into the bag, then jumped out of frame.
            Assert.That(KeepChoreography.HandReach(0f), Is.EqualTo(1f));
            Assert.That(KeepChoreography.HandReach(KeepChoreography.OverEnd), Is.EqualTo(1f).Within(1e-4f), "it carries the pebble over the bag");
            Assert.That(KeepChoreography.HandReach(1f), Is.EqualTo(0f).Within(1e-4f), "back to rest when the keep ends");
            float prev = 1f;
            for (float p = KeepChoreography.OverEnd; p <= 1f; p += 0.05f) { float r = KeepChoreography.HandReach(p); Assert.That(r, Is.LessThanOrEqualTo(prev + 1e-5f)); prev = r; }
        }

        [Test]
        public void Click_ResetForgetsAPendingPress()
        {
            var c = new ClickDetector();
            c.Step(true, false, new Vector2(100, 100), 7, 0f);
            c.Reset();
            Assert.That(c.Step(false, true, new Vector2(100, 100), 7, 0.1f), Is.EqualTo(0));
        }

        // Plan 15, task 7a: a shell in the hand shows its top to the eye.
        static void Eye(out Vector3 forward, out Vector3 up)
        {
            forward = new Vector3(0f, -0.3f, 0.95f).normalized;
            up = Vector3.Cross(Vector3.Cross(forward, Vector3.up), forward).normalized;   // the matching perpendicular
        }

        static Vector3 Wanted(Vector3 forward, Vector3 up, float tilt)
        {
            Vector3 toEye = -forward;
            return (Quaternion.AngleAxis(tilt, Vector3.Cross(toEye, up).normalized) * toEye).normalized;
        }

        [Test]
        public void Present_TurnsTheTopTowardTheEye([Values(0f, 77f, 200f)] float yaw)
        {
            Eye(out var f, out var u);
            var rest = Quaternion.Euler(0f, yaw, 0f);
            var r = Handling.Present(rest, f, u, Handling.PresentTiltDegrees);
            Assert.That(Vector3.Dot(r * Vector3.up, Wanted(f, u, Handling.PresentTiltDegrees)), Is.GreaterThan(0.999f));
            Assert.That(Vector3.Dot(r * Vector3.up, -f), Is.GreaterThan(0.8f), "the top looks at the eye");
            Assert.That(Vector3.Dot(r * Vector3.up, u), Is.GreaterThan(0f), "and a little up");
        }

        [Test]
        public void Present_IsTheLeastRotation([Values(0f, 77f, 200f)] float yaw)
        {
            Eye(out var f, out var u);
            var rest = Quaternion.Euler(0f, yaw, 0f);
            var r = Handling.Present(rest, f, u, Handling.PresentTiltDegrees);
            float wanted = Vector3.Angle(rest * Vector3.up, Wanted(f, u, Handling.PresentTiltDegrees));
            Assert.That(Quaternion.Angle(rest, r), Is.EqualTo(wanted).Within(0.1f));
        }

        [Test]
        public void Present_OfAThingAlreadyFacing_IsItself()
        {
            Eye(out var f, out var u);
            var facing = Quaternion.AngleAxis(33f, Wanted(f, u, Handling.PresentTiltDegrees)) * Quaternion.FromToRotation(Vector3.up, Wanted(f, u, Handling.PresentTiltDegrees));
            var r = Handling.Present(facing, f, u, Handling.PresentTiltDegrees);
            Assert.That(Quaternion.Angle(facing, r), Is.LessThan(0.01f));
        }

        [Test]
        public void ExtentAlong_IsTheBoxsWidthInThatDirection()
        {
            var size = new Vector3(0.04f, 0.015f, 0.03f);
            Assert.That(Handling.ExtentAlong(size, Quaternion.identity, Vector3.up), Is.EqualTo(0.015f).Within(1e-6f));
            Assert.That(Handling.ExtentAlong(size, Quaternion.Euler(90f, 0f, 0f), Vector3.up), Is.EqualTo(0.03f).Within(1e-6f));
            Assert.That(Handling.ExtentAlong(size, Quaternion.Euler(0f, 0f, 45f), Vector3.up), Is.EqualTo((0.04f + 0.015f) * Mathf.Sqrt(0.5f)).Within(1e-6f));
        }

        [Test]
        public void PinchSize_ClosesOnAShellsHeight_AndLeavesAPebbleAlone()
        {
            var size = new Vector3(0.04f, 0.015f, 0.03f);
            Assert.That(Handling.PinchSize(size, true), Is.EqualTo(Vector3.one * 0.015f));
            Assert.That(Handling.PinchSize(size, false), Is.EqualTo(size));
        }

        [Test]
        public void ThumbOffset_HoldsLow_AndSlidesWithTheStroke()
        {
            Vector3 up = Vector3.up, side = Vector3.right;
            Assert.That(Handling.ThumbOffset(up, side, 0.04f, 0.05f, 0f), Is.EqualTo(new Vector3(0f, -Handling.ThumbDrop * 0.04f, 0f)), "at rest: low on the face, in its middle");
            var right = Handling.ThumbOffset(up, side, 0.04f, 0.05f, 1f);
            var left = Handling.ThumbOffset(up, side, 0.04f, 0.05f, -1f);
            Assert.That((right - left).x, Is.EqualTo(2f * Handling.ThumbSweep * 0.05f).Within(1e-6f), "a full stroke crosses the sweep");
            Assert.That(right.y, Is.EqualTo(left.y).Within(1e-6f), "and stays as low");
            Assert.That(Handling.ThumbSweep, Is.GreaterThanOrEqualTo(0.15f), "a sweep too small to see is no rubbing");
            Assert.That(Handling.ThumbOffset(up, side, 0.04f, 0.05f, 5f), Is.EqualTo(right), "the stroke is clamped");
        }
    }
}
