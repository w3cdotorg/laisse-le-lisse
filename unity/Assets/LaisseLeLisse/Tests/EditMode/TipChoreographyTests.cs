using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class TipChoreographyTests
    {
        [Test]
        public void Tilt_RisesHoldsAndReturns()
        {
            Assert.That(TipChoreography.Tilt01(0f), Is.EqualTo(0f));
            Assert.That(TipChoreography.Tilt01(0.25f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(TipChoreography.Tilt01(0.7f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(TipChoreography.Tilt01(1f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(TipChoreography.Degrees(0f, 6f), Is.EqualTo(6f).Within(1e-4f), "the tip starts from the lean of the long press");
            Assert.That(TipChoreography.Degrees(0.5f, 6f), Is.EqualTo(TipChoreography.TiltDegrees).Within(1e-4f));
            Assert.That(TipChoreography.Degrees(1f, 6f), Is.EqualTo(0f).Within(1e-4f), "upright at the end");
            Assert.That(TipChoreography.Flap(0.5f), Is.EqualTo(1f), "open while the pebbles pour");
            Assert.That(TipChoreography.Flap(1f), Is.EqualTo(0f).Within(1e-5f), "closed at the end");
        }

        [Test]
        public void Pebbles_LeaveNewestFirstAndEndOnTheirSpot()
        {
            const int count = 9;
            Assert.That(TipChoreography.Leaves(0, count), Is.LessThan(TipChoreography.Leaves(8, count)), "newest (index 0) first");
            var inBag = new Vector3(0.45f, 0.25f, 1.0f); var lip = new Vector3(0.48f, 0.18f, 0.88f); var onSand = new Vector3(0.40f, 0.15f, 0.70f);
            for (int i = 0; i < count; i++)
            {
                float leaves = TipChoreography.Leaves(i, count);
                Assert.That(leaves, Is.InRange(0.25f, 0.65f), "pebble " + i);
                if (i > 0) Assert.That(leaves, Is.GreaterThan(TipChoreography.Leaves(i - 1, count)), "one after the other");
                Assert.That(TipChoreography.Position(0f, i, count, inBag, lip, onSand), Is.EqualTo(inBag));
                Assert.That(Vector3.Distance(TipChoreography.Position(1f, i, count, inBag, lip, onSand), onSand), Is.LessThan(1e-5f));
                Assert.That(TipChoreography.Position(leaves - 0.01f, i, count, inBag, lip, onSand), Is.EqualTo(inBag), "in the bag until it leaves");
                Assert.That(TipChoreography.Position(leaves + 0.07f, i, count, inBag, lip, onSand).y, Is.GreaterThan(lip.y), "over the lip");
                Assert.That(Vector3.Distance(TipChoreography.Position(TipChoreography.Lands(i, count), i, count, inBag, lip, onSand), onSand), Is.LessThan(1e-5f), "landed");
                Assert.That(TipChoreography.Lands(i, count) - leaves, Is.EqualTo(TipChoreography.FlightSeconds / TipChoreography.Seconds).Within(1e-5f));
            }
            Assert.That(TipChoreography.Lands(count - 1, count), Is.LessThanOrEqualTo(TipChoreography.RightStart), "every pebble is out before the bag rights itself");
            Assert.That(TipChoreography.Leaves(0, 1), Is.InRange(0.25f, 0.65f), "a single pebble");
        }
    }
}
