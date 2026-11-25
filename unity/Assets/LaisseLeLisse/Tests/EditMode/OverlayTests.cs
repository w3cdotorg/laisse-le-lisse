using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class OverlayTests
    {
        static void Run(OverlayLogic o, float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += 1f / 60f) o.Tick(1f / 60f); }

        [Test]
        public void Overlay_IgnoredWhileHolding()
        {
            var o = new OverlayLogic();
            Assert.That(o.ToggleRequested(holdingNothing: false, openingDone: true), Is.False);
            Assert.That(o.ToggleRequested(true, openingDone: false), Is.False);
            Assert.That(o.ToggleRequested(true, true), Is.True); Assert.That(o.Open, Is.True);
            Assert.That(o.ToggleRequested(true, true), Is.True); Assert.That(o.Open, Is.False);
        }

        [Test]
        public void Overlay_NeverClosesOnItsOwn_HoweverLongItStays()
        {
            var o = new OverlayLogic();
            o.ToggleRequested(true, true);
            Run(o, 600f);   // ten minutes: the list of the controls is read at one's own pace (plan 26b)
            Assert.That(o.Open, Is.True);
            Assert.That(o.Alpha, Is.EqualTo(1f).Within(1e-3f));
            o.ToggleRequested(true, true); Run(o, 0.5f);
            Assert.That(o.Open, Is.False, "Escape closes it, as it opens it");
            Assert.That(o.Alpha, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Overlay_OpensOnALongRightPress()
        {
            var o = new OverlayLogic();
            for (int i = 0; i < 30; i++) o.RightButton(true, 1f / 60f, holdingNothing: true);   // 0.5 s: not yet
            Assert.That(o.Open, Is.False);
            for (int i = 0; i < 12; i++) o.RightButton(true, 1f / 60f, true);
            Assert.That(o.Open, Is.True);
            var h = new OverlayLogic(); for (int i = 0; i < 60; i++) h.RightButton(true, 1f / 60f, holdingNothing: false);
            Assert.That(h.Open, Is.False, "a right drag while holding is a rub");
        }
    }
}
