using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PadPointerTests
    {
        const int Size = 128;

        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        public void Wanted_WhileThePadLeadsAndTheCursorIsFree(bool pad, bool locked, bool expected)
        {
            Assert.AreEqual(expected, PadPointerLook.Wanted(pad, locked));
        }

        [TestCase(true, true, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(false, false, false)]
        public void TheArrowIsHiddenOnlyInAFocusedWindow(bool wanted, bool focused, bool expected)
        {
            // The ring itself does not wait for the focus (Wine's word on it is not trusted); the arrow of another app is never hidden.
            Assert.AreEqual(expected, PadPointerLook.ArrowHidden(wanted, focused));
        }

        [TestCase(540f)]
        [TestCase(1080f)]
        [TestCase(2148f)]
        public void DiameterPx_RestAndOverFollowTheHeight(float h)
        {
            Assert.AreEqual(Mathf.Max(14f, PadPointerLook.RestDiameter * h), PadPointerLook.DiameterPx(0f, h), 0.001f);
            Assert.AreEqual(Mathf.Max(14f, PadPointerLook.OverDiameter * h), PadPointerLook.DiameterPx(1f, h), 0.001f);
            Assert.GreaterOrEqual(PadPointerLook.DiameterPx(0f, h), PadPointerLook.DiameterPx(1f, h));
        }

        [Test]
        public void DiameterPx_NeverUnder14AndMidwayIsBetween()
        {
            Assert.AreEqual(14f, PadPointerLook.DiameterPx(1f, 100f), 0.001f);
            float mid = PadPointerLook.DiameterPx(0.5f, 1080f);
            Assert.Less(mid, PadPointerLook.DiameterPx(0f, 1080f));
            Assert.Greater(mid, PadPointerLook.DiameterPx(1f, 1080f));
        }

        [Test]
        public void Step_ReachesTheTargetAndNeverOvershoots()
        {
            float v = 0f;
            for (int i = 0; i < 100; i++)
            {
                v = PadPointerLook.Step(v, 1f, 0.016f, 0.15f);
                Assert.LessOrEqual(v, 1f);
            }
            Assert.AreEqual(1f, v);
            for (int i = 0; i < 100; i++)
            {
                v = PadPointerLook.Step(v, 0f, 0.016f, 0.15f);
                Assert.GreaterOrEqual(v, 0f);
            }
            Assert.AreEqual(0f, v);
        }

        [Test]
        public void Step_MovesLinearlyAndAHugeStepClamps()
        {
            Assert.AreEqual(0.1f, PadPointerLook.Step(0f, 1f, 0.015f, 0.15f), 1e-5f);
            Assert.AreEqual(0.9f, PadPointerLook.Step(1f, 0f, 0.015f, 0.15f), 1e-5f);
            Assert.AreEqual(1f, PadPointerLook.Step(0f, 1f, 10f, 0.15f));
        }

        [Test]
        public void Step_ZeroOrNegativeSecondsJumpsToTheTarget()
        {
            Assert.AreEqual(1f, PadPointerLook.Step(0f, 1f, 0.016f, 0f));
            Assert.AreEqual(0f, PadPointerLook.Step(1f, 0f, 0.016f, -1f));
        }

        static Color32 At(Color32[] p, int x, int y) { return p[y * Size + x]; }

        [TestCase(true)]
        [TestCase(false)]
        public void Pictures_AreSquareWithTransparentCorners(bool ring)
        {
            var p = ring ? PadPointerLook.RingPixels(Size) : PadPointerLook.DotPixels(Size);
            Assert.AreEqual(Size * Size, p.Length);
            Assert.AreEqual(0, At(p, 0, 0).a);
            Assert.AreEqual(0, At(p, Size - 1, 0).a);
            Assert.AreEqual(0, At(p, 0, Size - 1).a);
            Assert.AreEqual(0, At(p, Size - 1, Size - 1).a);
        }

        [Test]
        public void Ring_IsOpaqueWhiteOnItsMiddleRadius()
        {
            var p = PadPointerLook.RingPixels(Size);
            float c = (Size - 1) * 0.5f;
            int x = Mathf.RoundToInt(c + 0.40f * Size), y = Mathf.RoundToInt(c);
            var px = At(p, x, y);
            Assert.AreEqual(255, px.a);
            Assert.GreaterOrEqual(px.r, 254);
            Assert.GreaterOrEqual(px.g, 254);
            Assert.GreaterOrEqual(px.b, 254);
        }

        [Test]
        public void Ring_HasADarkHaloJustInsideAndJustOutside()
        {
            var p = PadPointerLook.RingPixels(Size);
            float c = (Size - 1) * 0.5f;
            int inside = Mathf.RoundToInt(c + 0.34f * Size), outside = Mathf.RoundToInt(c + 0.46f * Size), y = Mathf.RoundToInt(c);
            foreach (int x in new[] { inside, outside })
            {
                var px = At(p, x, y);
                Assert.That(px.a, Is.InRange(1, 200), "alpha at x=" + x);
                Assert.Less(px.r, 40, "dark at x=" + x);
            }
        }

        [Test]
        public void Ring_CentreIsTransparent()
        {
            var p = PadPointerLook.RingPixels(Size);
            Assert.Less(At(p, Size / 2, Size / 2).a, 8);
            Assert.Less(At(p, Size / 2 - 1, Size / 2 - 1).a, 8);
        }

        [Test]
        public void Dot_CentreIsOpaqueWhite()
        {
            var p = PadPointerLook.DotPixels(Size);
            foreach (var px in new[] { At(p, Size / 2, Size / 2), At(p, Size / 2 - 1, Size / 2 - 1) })
            {
                Assert.AreEqual(255, px.a);
                Assert.GreaterOrEqual(px.r, 254);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Pictures_AreSymmetricLeftRightAndTopBottom(bool ring)
        {
            var p = ring ? PadPointerLook.RingPixels(Size) : PadPointerLook.DotPixels(Size);
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int a = At(p, x, y).a;
                    Assert.LessOrEqual(Mathf.Abs(a - At(p, Size - 1 - x, y).a), 1, "left-right at " + x + "," + y);
                    Assert.LessOrEqual(Mathf.Abs(a - At(p, x, Size - 1 - y).a), 1, "top-bottom at " + x + "," + y);
                }
            }
        }
    
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        public void NoRingInTheMenu(bool wanted, bool menuOpen, bool expected)
        {
            // Plan 26c: in the menu a controller moves a selection; the ring would be a second thing to look at.
            Assert.AreEqual(expected, PadPointerLook.RingShown(wanted, menuOpen));
        }
    }
}
