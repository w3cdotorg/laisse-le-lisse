using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class HoldToTipTests
    {
        const float Dt = 1f / 60f;

        // Steps for `seconds` with the key held; returns (tapped, fired) counts.
        static (int tapped, int fired) Hold(HoldToTip h, float seconds)
        {
            int tapped = 0, fired = 0;
            for (float t = 0f; t < seconds - 1e-4f; t += Dt) { h.Step(true, Dt); if (h.Tapped) tapped++; if (h.Fired) fired++; }
            return (tapped, fired);
        }

        static (int tapped, int fired) Release(HoldToTip h, int frames = 3)
        {
            int tapped = 0, fired = 0;
            for (int i = 0; i < frames; i++) { h.Step(false, Dt); if (h.Tapped) tapped++; if (h.Fired) fired++; }
            return (tapped, fired);
        }

        [Test]
        public void HoldToTip_TapTogglesHoldTips()
        {
            var h = new HoldToTip();
            var held = Hold(h, 0.2f); var rel = Release(h);
            Assert.That(held.tapped + rel.tapped, Is.EqualTo(1), "tap");
            Assert.That(held.fired + rel.fired, Is.EqualTo(0));

            h.Reset();
            var a = Hold(h, 0.4f);
            Assert.That(h.Progress01, Is.EqualTo(0f).Within(0.02f));
            var b = Hold(h, 0.55f);
            Assert.That(h.Progress01, Is.EqualTo(0.5f).Within(0.03f));
            var c = Hold(h, 0.65f); var d = Release(h);
            Assert.That(a.fired + b.fired + c.fired + d.fired, Is.EqualTo(1), "fired exactly once");
            Assert.That(a.tapped + b.tapped + c.tapped + d.tapped, Is.EqualTo(0), "no tap after a tip");

            h.Reset();
            var mid = Hold(h, 1.0f); var after = Release(h);
            Assert.That(mid.tapped + after.tapped + mid.fired + after.fired, Is.EqualTo(0), "a release between does nothing");
            Assert.That(h.Progress01, Is.EqualTo(0f));
        }

        [Test]
        public void Flags_LastOneFrame_AndFiredDoesNotRepeatWhileHeld()
        {
            var h = new HoldToTip();
            Hold(h, HoldToTip.TipSeconds + 0.05f);
            Assert.That(h.Progress01, Is.EqualTo(1f));
            h.Step(true, Dt); Assert.That(h.Fired, Is.False);

            var t = new HoldToTip();
            t.Step(true, 0.1f); t.Step(false, Dt); Assert.That(t.Tapped, Is.True);
            t.Step(false, Dt); Assert.That(t.Tapped, Is.False);
        }

        [Test]
        public void HoldToTip_FiredIsTrueForExactlyOneFrame()
        {
            var h = new HoldToTip(); int firedFrames = 0, firstFired = -1, tapped = 0;
            for (int i = 0; i < 180; i++)
            {
                h.Step(true, Dt);
                if (h.Fired) { firedFrames++; if (firstFired < 0) firstFired = i; }
                if (h.Tapped) tapped++;
            }
            Assert.That(firedFrames, Is.EqualTo(1));
            Assert.That(firstFired, Is.InRange(88, 91), "about 1.5 s in");
            h.Step(false, Dt); Assert.That(h.Tapped, Is.False, "no tap after a tip"); Assert.That(h.Fired, Is.False);
            Assert.That(tapped, Is.EqualTo(0));

            var g = new HoldToTip();
            int i2 = 0; while (i2++ < 1000) { g.Step(true, Dt); if (g.Fired) break; }
            g.Step(true, Dt); Assert.That(g.Fired, Is.False, "false again on the next Step");
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            var h = new HoldToTip();
            Hold(h, 1.0f); h.Reset();
            Assert.That(h.Progress01, Is.EqualTo(0f));
            h.Step(false, Dt); Assert.That(h.Tapped, Is.False, "a release after Reset is not a tap");
            Hold(h, 0.2f); Assert.That(Release(h).tapped, Is.EqualTo(1));
        }
    }
}
