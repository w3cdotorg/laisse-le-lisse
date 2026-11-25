using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class StarLookTests
    {
        static readonly float[] Bvs = { -0.3f, 0f, 0.65f, 1.2f, 1.85f };

        [Test]
        public void EveryChannelIsInRange_TheLargestIsOne_AlphaIsOne()
        {
            foreach (var bv in Bvs)
            {
                var c = StarLook.Tint(bv);
                foreach (var v in new[] { c.r, c.g, c.b }) Assert.That(v, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f), "bv " + bv);
                Assert.That(Mathf.Max(c.r, c.g, c.b), Is.EqualTo(1f).Within(1e-6f), "bv " + bv);
                Assert.That(c.a, Is.EqualTo(1f), "bv " + bv);
            }
        }

        [Test]
        public void ABlueStarIsBluish() { var c = StarLook.Tint(0f); Assert.That(c.b, Is.GreaterThanOrEqualTo(c.r)); }

        [Test]
        public void ARedStarIsReddish()
        {
            var c = StarLook.Tint(1.85f);
            Assert.That(c.r, Is.EqualTo(1f).Within(1e-6f));
            Assert.That(c.r, Is.GreaterThan(c.g));
            Assert.That(c.g, Is.GreaterThan(c.b));
        }

        [Test]
        public void RedMinusBlue_GrowsWithBv()
        {
            var last = float.NegativeInfinity;
            foreach (var bv in Bvs)
            {
                var c = StarLook.Tint(bv);
                Assert.That(c.r - c.b, Is.GreaterThan(last), "bv " + bv);
                last = c.r - c.b;
            }
        }

        [Test]
        public void NaN_IsTreatedAsTheSunsBv()
        {
            var c = StarLook.Tint(float.NaN);
            Assert.That(c, Is.EqualTo(StarLook.Tint(0.65f)));
            foreach (var v in new[] { c.r, c.g, c.b }) Assert.That(float.IsNaN(v) || float.IsInfinity(v), Is.False);
            Assert.That(Mathf.Min(c.r, c.g, c.b), Is.GreaterThan(0.5f), "white-ish");
        }

        [Test]
        public void OutOfRange_IsClamped()
        {
            Assert.That(StarLook.Tint(5f), Is.EqualTo(StarLook.Tint(2f)));
            Assert.That(StarLook.Tint(-3f), Is.EqualTo(StarLook.Tint(-0.4f)));
        }
    }
}
