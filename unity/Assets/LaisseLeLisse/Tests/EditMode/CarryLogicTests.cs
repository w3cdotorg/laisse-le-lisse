using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 4: the pure side of the carry (R held).
    public class CarryLogicTests
    {
        [Test]
        public void ATap_NeverCarries()
        {
            var c = new CarryLogic();
            c.Press(new Vector2(100f, 100f));
            Assert.That(c.Pressed, Is.True);
            Assert.That(c.Tick(0.1f, true), Is.False);
            Assert.That(c.Tick(0.1f, false), Is.False);
            Assert.That(c.Pressed, Is.False, "a key let go before the hold ends the press");
            Assert.That(c.Carrying, Is.False);
            Assert.That(c.Tick(1f, true), Is.False, "nothing is pressed any more");
        }

        [Test]
        public void AHold_BecomesACarry_Once()
        {
            var c = new CarryLogic();
            c.Press(Vector2.zero);
            int trues = 0; float at = -1f, t = 0f;
            for (int i = 0; i < 60; i++)
            {
                t += 0.01f;
                if (c.Tick(0.01f, true)) { trues++; at = t; }
            }
            Assert.That(trues, Is.EqualTo(1));
            Assert.That(at, Is.EqualTo(CarryLogic.HoldSeconds).Within(0.011f), "at the first tick past the hold");
            Assert.That(c.Carrying, Is.True);
            Assert.That(c.Pressed, Is.True);
        }

        [Test]
        public void Move_FollowsTheMouse()
        {
            var c = new CarryLogic();
            c.Press(new Vector2(10f, 20f));
            c.Tick(CarryLogic.HoldSeconds + 0.01f, true);
            c.Move(new Vector2(5f, -3f), p => true);
            Assert.That(c.Pointer, Is.EqualTo(new Vector2(15f, 17f)));
        }

        [Test]
        public void Move_CannotLeaveTheReach()
        {
            var c = new CarryLogic();
            c.Press(new Vector2(80f, 0f));
            c.Tick(CarryLogic.HoldSeconds + 0.01f, true);
            c.Move(new Vector2(50f, 10f), p => p.x < 100f);
            Assert.That(c.Pointer, Is.EqualTo(new Vector2(80f, 10f)), "the x alone is refused, the y goes");
            c.Move(new Vector2(50f, 10f), p => p.y < 15f);
            Assert.That(c.Pointer, Is.EqualTo(new Vector2(130f, 10f)), "the y alone is refused, the x goes");
            c.Move(new Vector2(5f, 5f), p => false);
            Assert.That(c.Pointer, Is.EqualTo(new Vector2(130f, 10f)), "nothing is allowed: nothing moves");
        }

        [Test]
        public void Move_NothingBeforeTheCarry()
        {
            var c = new CarryLogic();
            c.Press(new Vector2(10f, 10f));
            c.Move(new Vector2(5f, 5f), p => true);
            Assert.That(c.Pointer, Is.EqualTo(new Vector2(10f, 10f)));
            var d = new CarryLogic();
            d.Move(new Vector2(5f, 5f), p => true);
            Assert.That(d.Pointer, Is.EqualTo(Vector2.zero), "never pressed");
        }

        [Test]
        public void End_ForgetsEverything()
        {
            var c = new CarryLogic();
            c.Press(new Vector2(10f, 10f));
            c.Tick(1f, true);
            c.End();
            Assert.That(c.Pressed, Is.False);
            Assert.That(c.Carrying, Is.False);
            Assert.That(c.Pointer, Is.EqualTo(Vector2.zero));
            c.Press(Vector2.zero);
            Assert.That(c.Tick(0.1f, true), Is.False, "the time held is forgotten too");
        }

        [Test]
        public void Follow_IsFrameRateFair()
        {
            float one = CarryLogic.Follow(1f / 60f);
            float two = 1f - (1f - CarryLogic.Follow(1f / 120f)) * (1f - CarryLogic.Follow(1f / 120f));
            Assert.That(two, Is.EqualTo(one).Within(1e-4f));
            Assert.That(CarryLogic.Follow(0f), Is.EqualTo(0f));
        }

        [Test]
        public void Offset_IsAcrossToTheHandsSide_AndMoreBeyond()
        {
            float side = CarryLogic.Side(0.06f);
            var right = CarryLogic.Offset(0.06f, false);
            Assert.That(right.x, Is.EqualTo(0.62f * side).Within(1e-6f));
            Assert.That(right.y, Is.EqualTo(1.1f * side).Within(1e-6f));
            var left = CarryLogic.Offset(0.06f, true);
            Assert.That(left.x, Is.EqualTo(-right.x).Within(1e-6f), "the left hand holds it on the other side");
            Assert.That(left.y, Is.EqualTo(right.y).Within(1e-6f), "and as far beyond");
            Assert.That(right.y, Is.GreaterThan(right.x), "the landing place lies in front of the thing more than beside it");
        }

        [Test]
        public void Side_IsHalfTheThing_HalfItsShadow_AndAGap()
        {
            Assert.That(CarryLogic.Side(0.06f), Is.EqualTo(0.04f + 0.03f * 2.3f).Within(1e-5f));
            Assert.That(CarryLogic.Side(0f), Is.EqualTo(CarryLogic.SideGap).Within(1e-6f));
            Assert.That(CarryLogic.Side(-0.5f), Is.EqualTo(CarryLogic.SideGap).Within(1e-6f), "a negative width counts as none");
        }
    }
}
