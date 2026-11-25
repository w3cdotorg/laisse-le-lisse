using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class CloudStateTests
    {
        [Test]
        public void None_HasNoCloud()
        {
            var n = CloudState.None;
            Assert.That(n.Any, Is.False);
            Assert.That(n.Cumulus + n.Stratus + n.Cirrus + n.Veil, Is.EqualTo(0f));
            Assert.That(n.Tint, Is.EqualTo(Color.white));
            Assert.That(n.Lit, Is.True);
            Assert.That(n.WindKmh, Is.EqualTo(0f));
        }

        [Test]
        public void Any_WithOneOpacity()
        {
            foreach (var s in new[]
            {
                new CloudState { Cumulus = 0.1f }, new CloudState { Stratus = 0.1f },
                new CloudState { Cirrus = 0.1f }, new CloudState { Veil = 0.1f },
            })
                Assert.That(s.Any, Is.True);
        }

        [Test]
        public void Lerp_Blends_AndKeepsLitOfAUntilOne()
        {
            var a = new CloudState { Cumulus = 1f, Cirrus = 0.2f, Tint = Color.white, Ev = 0f, WindKmh = 10f, WindTowardDeg = 350f, Lit = true };
            var b = new CloudState { Cumulus = 0.5f, Cirrus = 1f, Tint = Color.black, Ev = 2f, WindKmh = 30f, WindTowardDeg = 10f, Lit = false };
            var m = CloudState.Lerp(a, b, 0.5f);
            Assert.That(m.Cumulus, Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(m.Cirrus, Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(m.Tint.r, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(m.Ev, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(m.WindKmh, Is.EqualTo(20f).Within(1e-5f));
            Assert.That(Mathf.DeltaAngle(m.WindTowardDeg, 0f), Is.EqualTo(0f).Within(1e-3f), "350 to 10 goes through 0, the short way");
            Assert.That(m.Lit, Is.True, "a's until t reaches 1");
            Assert.That(CloudState.Lerp(a, b, 0.999f).Lit, Is.True);
            Assert.That(CloudState.Lerp(a, b, 1f).Lit, Is.False);
            Assert.That(CloudState.Lerp(a, b, 2f).Cumulus, Is.EqualTo(0.5f), "t is clamped");
        }

        [Test]
        public void Lerp_WindAngle_TakesTheShortArc_AndStaysIn0To360()
        {
            var a = new CloudState { Cumulus = 1f, Tint = Color.white, WindTowardDeg = 350f };
            var b = new CloudState { Cumulus = 1f, Tint = Color.white, WindTowardDeg = 10f };
            float mid = CloudState.Lerp(a, b, 0.5f).WindTowardDeg;
            Assert.That(mid, Is.InRange(0f, 359.999f), "inside [0, 360)");
            Assert.That(Mathf.DeltaAngle(mid, 0f), Is.EqualTo(0f).Within(1e-3f), "0, the short way");
            Assert.That(CloudState.Lerp(b, a, 0.25f).WindTowardDeg, Is.EqualTo(5f).Within(1e-3f), "10 toward 350 goes down through 0");
        }

        [Test]
        public void Lerp_OutsideTheRange_GivesTheEnds()
        {
            var a = new CloudState { Cumulus = 0.2f, Cirrus = 0.4f, Tint = Color.white, Ev = 1f, WindKmh = 10f, WindTowardDeg = 40f, Lit = true };
            var b = new CloudState { Cumulus = 0.9f, Cirrus = 0.1f, Tint = Color.black, Ev = 3f, WindKmh = 30f, WindTowardDeg = 100f, Lit = false };
            var lo = CloudState.Lerp(a, b, -1f); var hi = CloudState.Lerp(a, b, 2f);
            Assert.That(lo.Cumulus, Is.EqualTo(a.Cumulus)); Assert.That(lo.Cirrus, Is.EqualTo(a.Cirrus)); Assert.That(lo.Ev, Is.EqualTo(a.Ev));
            Assert.That(lo.WindKmh, Is.EqualTo(a.WindKmh)); Assert.That(lo.WindTowardDeg, Is.EqualTo(a.WindTowardDeg).Within(1e-3f)); Assert.That(lo.Lit, Is.True);
            Assert.That(lo.Tint, Is.EqualTo(a.Tint));
            Assert.That(hi.Cumulus, Is.EqualTo(b.Cumulus)); Assert.That(hi.Cirrus, Is.EqualTo(b.Cirrus)); Assert.That(hi.Ev, Is.EqualTo(b.Ev));
            Assert.That(hi.WindKmh, Is.EqualTo(b.WindKmh)); Assert.That(hi.WindTowardDeg, Is.EqualTo(b.WindTowardDeg).Within(1e-3f)); Assert.That(hi.Lit, Is.False);
            Assert.That(hi.Tint, Is.EqualTo(b.Tint));
        }

        [Test]
        public void Lerp_FromNone_TakesTheLookOfTheSideWithClouds()
        {
            var b = new CloudState { Cirrus = 1f, Tint = new Color(0.5f, 0.6f, 0.7f), Ev = 1.5f, WindKmh = 20f, WindTowardDeg = 290f, Lit = false };
            var fadeIn = CloudState.Lerp(CloudState.None, b, 0.25f);
            Assert.That(fadeIn.Cirrus, Is.EqualTo(0.25f).Within(1e-5f), "the opacities fade in from 0");
            Assert.That(fadeIn.Tint, Is.EqualTo(b.Tint)); Assert.That(fadeIn.Ev, Is.EqualTo(1.5f));
            Assert.That(fadeIn.WindKmh, Is.EqualTo(20f)); Assert.That(fadeIn.WindTowardDeg, Is.EqualTo(290f));
            Assert.That(fadeIn.Lit, Is.False, "the lit flag of the side that has clouds");
            var fadeOut = CloudState.Lerp(b, CloudState.None, 0.75f);
            Assert.That(fadeOut.Cirrus, Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(fadeOut.Tint, Is.EqualTo(b.Tint)); Assert.That(fadeOut.WindKmh, Is.EqualTo(20f)); Assert.That(fadeOut.Lit, Is.False);
            Assert.That(CloudState.Lerp(CloudState.None, CloudState.None, 0.5f).Any, Is.False);
        }
    }
}
