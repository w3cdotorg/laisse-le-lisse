using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 2: where a thing set down stays. Tolerances are millimetres.
    public class StackSeatTests
    {
        StackRig rig;

        [SetUp] public void SetUp() => rig = new StackRig();
        [TearDown] public void TearDown() => rig.Dispose();

        static readonly Vector3 Size = new Vector3(0.08f, 0.02f, 0.04f);

        [Test]
        public void Seats_OverTheMiddle()
        {
            Assert.That(StackSeat.Seats(Vector3.zero, Vector3.zero, Quaternion.identity, Size), Is.True);
            Assert.That(StackSeat.Seats(new Vector3(0.4f * 0.04f, 0f, 0f), Vector3.zero, Quaternion.identity, Size), Is.True);
            Assert.That(StackSeat.Seats(new Vector3(0f, 0f, 0.4f * 0.02f), Vector3.zero, Quaternion.identity, Size), Is.True);
        }

        [Test]
        public void Seats_NotNearTheEdge()
        {
            Assert.That(StackSeat.Seats(new Vector3(0.5f * 0.04f, 0f, 0f), Vector3.zero, Quaternion.identity, Size), Is.False);
            Assert.That(StackSeat.Seats(new Vector3(0f, 0f, 0.5f * 0.02f), Vector3.zero, Quaternion.identity, Size), Is.False);
        }

        [Test]
        public void Seats_FollowsTheSupportsYaw()
        {
            var turned = Quaternion.Euler(0f, 90f, 0f);
            Assert.That(StackSeat.Seats(new Vector3(0.015f, 0f, 0f), Vector3.zero, turned, Size), Is.False, "along world x it is the narrow side");
            Assert.That(StackSeat.Seats(new Vector3(0f, 0f, 0.015f), Vector3.zero, turned, Size), Is.True, "along world z it is the long side");
        }

        [Test]
        public void Seats_NeverOnALeaningSupport()
        {
            Assert.That(StackSeat.Seats(Vector3.zero, Vector3.zero, Quaternion.Euler(25f, 30f, 0f), Size), Is.False);
            Assert.That(StackSeat.Seats(Vector3.zero, Vector3.zero, Quaternion.Euler(15f, 30f, 0f), Size), Is.True);
        }

        [Test]
        public void Reaches_IsWiderThanSeats()
        {
            var at07 = new Vector3(0.7f * 0.04f, 0f, 0f);   // 0.7 of the half size along x
            Assert.That(StackSeat.Seats(at07, Vector3.zero, Quaternion.identity, Size), Is.False);
            Assert.That(StackSeat.Reaches(at07, Vector3.zero, Quaternion.identity, Size), Is.True);
            var at09 = new Vector3(0.9f * 0.04f, 0f, 0f);
            Assert.That(StackSeat.Seats(at09, Vector3.zero, Quaternion.identity, Size), Is.False);
            Assert.That(StackSeat.Reaches(at09, Vector3.zero, Quaternion.identity, Size), Is.False);
            var tilted = Quaternion.Euler(25f, 0f, 0f);
            Assert.That(StackSeat.Seats(Vector3.zero, Vector3.zero, tilted, Size), Is.False);
            Assert.That(StackSeat.Reaches(Vector3.zero, Vector3.zero, tilted, Size), Is.False, "a leaning support is never reached");
        }

        [Test]
        public void IntoSeat_BringsACentreOntoTheSeat()
        {
            var support = new Vector3(0.1f, 0.01f, 0.2f);
            foreach (var rot in new[] { Quaternion.identity, Quaternion.Euler(0f, 40f, 0f) })
            foreach (var offset in new[] { new Vector3(0.7f * 0.04f, 0f, 0f), new Vector3(0.5f * 0.04f, 0f, 0.5f * 0.02f), new Vector3(-0.3f * 0.04f, 0f, 0.7f * 0.02f) })
            {
                var centre = support + rot * offset;
                Assert.That(StackSeat.Seats(centre, support, rot, Size), Is.False, "start outside the seat");
                var moved = StackSeat.IntoSeat(centre, support, rot, Size);
                Assert.That(StackSeat.Seats(moved, support, rot, Size), Is.True, "seated");
                var toSupport = support - centre; toSupport.y = 0f;
                var shift = moved - centre;
                Assert.That(Vector3.Cross(toSupport.normalized, shift.normalized).magnitude, Is.LessThan(1e-3f), "on the segment to the support's centre");
                Assert.That(Vector3.Dot(toSupport, shift), Is.GreaterThan(0f));
                Assert.That(shift.magnitude, Is.LessThan(toSupport.magnitude + 1e-6f), "not past the centre");
                Assert.That(moved.y, Is.EqualTo(centre.y).Within(1e-6f));
            }
            var seated = support + new Vector3(0.2f * 0.04f, 0.05f, 0f);
            Assert.That(StackSeat.IntoSeat(seated, support, Quaternion.identity, Size), Is.EqualTo(seated), "already seated: unchanged");
        }

        [Test]
        public void Gap_IsNegativeWhenOverlapping_AndTheDistanceWhenApart()
        {
            var a = rig.NewView(5, new Vector3(0f, 0.5f, 0f));
            var b = rig.NewView(9, new Vector3(0f, 0.5f, 0f));
            var ca = a.GetComponent<MeshCollider>(); var cb = b.GetComponent<MeshCollider>();
            Assert.That(StackSeat.Gap(ca, cb), Is.LessThan(0f), "one in the other");
            b.transform.position = new Vector3(1f, 0.5f, 0f);
            Physics.SyncTransforms();
            Assert.That(StackSeat.Gap(ca, cb), Is.InRange(0.5f, 1f), "a metre apart, less their widths");
            Assert.That(StackSeat.Touching(a), Is.Null, "touching nothing");
            b.transform.position = a.transform.position + new Vector3(0.0005f, 0f, 0f);
            Physics.SyncTransforms();
            Assert.That(StackSeat.Touching(a), Is.SameAs(b), "overlapping counts as touching");
        }

        [Test]
        public void Seats_IgnoresHeight()
        {
            Assert.That(StackSeat.Seats(new Vector3(0f, 0.3f, 0f), Vector3.zero, Quaternion.identity, Size), Is.True);
        }

        [Test]
        public void Flat_KeepsTheYawOnly()
        {
            var flat = StackSeat.Flat(Quaternion.Euler(20f, 37f, 10f));
            Assert.That(Quaternion.Angle(flat, Quaternion.Euler(0f, 37f, 0f)), Is.LessThan(0.01f));
            Assert.That(Vector3.Angle(flat * Vector3.up, Vector3.up), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(StackSeat.Flat(Quaternion.identity), Quaternion.identity), Is.LessThan(0.01f));
        }

        [Test]
        public void SweepDown_OnBareGround_TouchesIt()
        {
            var thing = rig.NewView(3, Vector3.zero);
            var p = StackSeat.SweepDown(thing, new Vector3(0.5f, 0f, 0.5f), Quaternion.Euler(0f, 20f, 0f));
            Assert.That(p.Hit, Is.True);
            Assert.That(p.Support, Is.Null);
            var was = thing.transform.position;
            thing.transform.SetPositionAndRotation(new Vector3(0.5f, p.Y, 0.5f), Quaternion.Euler(0f, 20f, 0f));
            Physics.SyncTransforms();
            Assert.That(StackRig.ColliderOf(thing).bounds.min.y, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void SweepDown_OnAThing_NamesIt_AndStandsOnIt()
        {
            var under = rig.NewView(5, Vector3.zero);
            StackRig.PlaceBottomAt(under, 0f, 0f, 0f);
            var ub = StackRig.ColliderOf(under).bounds;
            var thing = rig.NewView(9, new Vector3(1f, 0.5f, 1f));

            var ground = StackSeat.SweepDown(thing, new Vector3(1f, 0f, 1f), Quaternion.identity);
            var onIt = StackSeat.SweepDown(thing, new Vector3(ub.center.x, 0f, ub.center.z), Quaternion.identity);
            Assert.That(onIt.Hit, Is.True);
            Assert.That(onIt.Support, Is.SameAs(under));
            Assert.That(onIt.Y, Is.GreaterThan(ground.Y + 0.5f * ub.size.y));

            thing.transform.SetPositionAndRotation(new Vector3(ub.center.x, onIt.Y, ub.center.z), Quaternion.identity);
            Physics.SyncTransforms();
            var a = StackRig.ColliderOf(thing); var b = StackRig.ColliderOf(under);
            bool pen = Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out var dist);
            Assert.That(!pen || dist < 0.001f, Is.True, "penetration " + dist);
        }

        [Test]
        public void SweepDown_LeavesTheThingAsItWas([Values(true, false)] bool enabled)
        {
            var thing = rig.NewView(3, new Vector3(0.7f, 0.3f, -0.2f));
            thing.transform.rotation = Quaternion.Euler(5f, 70f, 9f);
            var col = StackRig.ColliderOf(thing);
            col.enabled = enabled;
            var pos = thing.transform.position; var rot = thing.transform.rotation;
            StackSeat.SweepDown(thing, new Vector3(0f, 0f, 0f), Quaternion.identity);
            Assert.That((thing.transform.position - pos).magnitude, Is.LessThan(1e-6f));
            Assert.That(Quaternion.Angle(thing.transform.rotation, rot), Is.LessThan(1e-4f));
            Assert.That(col.enabled, Is.EqualTo(enabled));
            Assert.That(thing.GetComponent<Rigidbody>() == null, Is.True);
        }

        [Test]
        public void Under_NamesWhatItLiesOn_ElseNull()
        {
            var under = rig.NewView(5, Vector3.zero);
            StackRig.PlaceBottomAt(under, 0f, 0f, 0f);
            var ub = StackRig.ColliderOf(under).bounds;
            var thing = rig.NewView(9, Vector3.zero);
            StackRig.PlaceBottomAt(thing, ub.center.x, ub.center.z, ub.max.y);
            Assert.That(StackSeat.Under(thing), Is.SameAs(under));
            StackRig.PlaceBottomAt(thing, 1f, 1f, 0f);
            Assert.That(StackSeat.Under(thing), Is.Null, "the ground is not a thing");
            StackRig.PlaceBottomAt(thing, 1f, 1f, 0.2f);
            Assert.That(StackSeat.Under(thing), Is.Null, "in the air");
        }

        [Test]
        public void TopUnder_IsTheHighestPointMetBelow_SandIncluded()
        {
            rig.UseSand();
            var sand = SandRelief.Height(0f, 0.9f);
            Assert.That(StackSeat.TopUnder(new Vector3(0f, sand, 0.9f), new Vector2(0.03f, 0.02f)), Is.EqualTo(sand).Within(0.005f), "bare sand");
            var stone = rig.NewView(5, new Vector3(0.0f, 0f, 0.9f));
            stone.transform.position = new Vector3(0f, sand + stone.RestHeight, 0.9f);
            Physics.SyncTransforms();
            var top = StackRig.ColliderOf(stone).bounds.max.y;
            Assert.That(StackSeat.TopUnder(new Vector3(0f, sand, 0.9f), Vector2.zero), Is.GreaterThan(sand + 0.002f), "a stone under the middle");
            Assert.That(StackSeat.TopUnder(new Vector3(0f, sand, 0.9f), new Vector2(0.03f, 0.02f)), Is.LessThanOrEqualTo(top + 0.001f));
            Assert.That(StackSeat.TopUnder(new Vector3(0f, sand, 0.9f), new Vector2(0.03f, 0.02f)), Is.GreaterThan(sand + 0.002f), "a stone under any of the five rays counts");
        }
    }
}
