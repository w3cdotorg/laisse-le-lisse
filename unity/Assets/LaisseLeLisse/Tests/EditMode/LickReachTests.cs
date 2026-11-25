using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class LickReachTests
    {
        [Test]
        public void AtRest_TheThingIsWhereTheHandHoldsIt()
        {
            var r = new LickReach();
            Assert.That(r.Blend, Is.EqualTo(0f));
            r.Tick(1f, false);
            Assert.That(r.Blend, Is.EqualTo(0f));
        }

        [Test]
        public void Licking_ItComesToTheMouth_InItsTime_WithoutAJump()
        {
            var r = new LickReach();
            float last = 0f, biggestStep = 0f;
            for (float t = 0f; t < LickReach.InSeconds + 0.02f; t += 1f / 60f)
            {
                r.Tick(1f / 60f, true);
                Assert.That(r.Blend, Is.GreaterThanOrEqualTo(last), "never back while licking");
                biggestStep = Mathf.Max(biggestStep, r.Blend - last);
                last = r.Blend;
            }
            Assert.That(r.Blend, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(biggestStep, Is.LessThan(0.12f), "eased: no frame carries more than an eighth of the way at 60 Hz");
        }

        [Test]
        public void TheLickOver_ItGoesBack_Slower()
        {
            var r = new LickReach();
            r.Tick(1f, true);
            Assert.That(r.Blend, Is.EqualTo(1f));
            r.Tick(LickReach.OutSeconds * 0.5f, false);
            Assert.That(r.Blend, Is.EqualTo(0.5f).Within(1e-4f), "half the time: half the way (the ease is symmetric)");
            r.Tick(LickReach.OutSeconds, false);
            Assert.That(r.Blend, Is.EqualTo(0f));
            Assert.That(LickReach.OutSeconds, Is.GreaterThan(LickReach.InSeconds));
        }

        [Test]
        public void Reset_IsAtRest()
        {
            var r = new LickReach();
            r.Tick(1f, true);
            r.Reset();
            Assert.That(r.Blend, Is.EqualTo(0f));
        }

        [Test]
        public void Position_MirrorsForTheLeftHand()
        {
            var hold = new Vector3(0.06f, -0.03f, 0.35f); var lick = new Vector3(0.02f, -0.095f, 0.28f);
            Assert.That(LickReach.Offset(hold, lick, 0f, false), Is.EqualTo(hold));
            Assert.That(LickReach.Offset(hold, lick, 1f, false), Is.EqualTo(lick));
            var left = LickReach.Offset(hold, lick, 1f, true);
            Assert.That(left.x, Is.EqualTo(-0.02f).Within(1e-6f));
            Assert.That(left.y, Is.EqualTo(-0.095f).Within(1e-6f));
            Assert.That(left.z, Is.EqualTo(0.28f).Within(1e-6f));
            Assert.That(LickReach.Offset(hold, lick, 0f, true).x, Is.EqualTo(-0.06f).Within(1e-6f));
        }
    }
}
