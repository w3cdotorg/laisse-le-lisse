using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PolishGrainTests
    {
        const float Dt = 1f / 60f;

        static int Taps(PolishGrain g, float totalPx, float pxPerFrame, bool polishing, float s)
        {
            int n = 0;
            int frames = Mathf.RoundToInt(totalPx / Mathf.Abs(pxPerFrame));
            for (int i = 0; i < frames; i++)
                if (g.Step(pxPerFrame, polishing, s, Dt)) n++;
            return n;
        }

        [Test]
        public void Rough_TapsEvery24Px()
        {
            var g = new PolishGrain();
            Assert.That(Taps(g, 720f, 4f, true, 0f), Is.EqualTo(30).Within(1), "a rough stone catches the thumb often");
        }

        [Test]
        public void Smoother_TapsFarther()
        {
            var g = new PolishGrain();
            float spacing = Mathf.Lerp(24f, 110f, 0.8f);
            Assert.That(Taps(g, 1440f, 4f, true, 0.8f), Is.EqualTo(Mathf.FloorToInt(1440f / spacing)).Within(1), "smoother, it catches less and less");
            Assert.That(Taps(new PolishGrain(), 720f, 4f, true, 0.5f), Is.LessThan(Taps(new PolishGrain(), 720f, 4f, true, 0.1f)));
        }

        [Test]
        public void Polished_Silent()
        {
            var g = new PolishGrain();
            Assert.That(Taps(g, 2000f, 10f, true, 0.9f), Is.EqualTo(0));
            Assert.That(Taps(g, 2000f, 10f, true, 1f), Is.EqualTo(0));
        }

        [Test]
        public void Pattern_LightensAsItSmooths()
        {
            Assert.That(PolishGrain.PatternFor(0f), Is.EqualTo(HapticPattern.LevelChange), "rough: the firmest tap");
            Assert.That(PolishGrain.PatternFor(0.34f), Is.EqualTo(HapticPattern.LevelChange));
            Assert.That(PolishGrain.PatternFor(0.35f), Is.EqualTo(HapticPattern.Generic));
            Assert.That(PolishGrain.PatternFor(0.69f), Is.EqualTo(HapticPattern.Generic));
            Assert.That(PolishGrain.PatternFor(0.7f), Is.EqualTo(HapticPattern.Alignment), "nearly smooth: the lightest");
        }

        [Test]
        public void NotPolishing_NoTapAndNoCarry()
        {
            var g = new PolishGrain();
            Assert.That(Taps(g, 2000f, 10f, false, 0f), Is.EqualTo(0));
            Assert.That(g.Step(10f, true, 0f, Dt), Is.False, "travel while not polishing does not count later");
        }

        [Test]
        public void NeverCloserThanMinGap()
        {
            var g = new PolishGrain();
            Assert.That(g.Step(200f, true, 0f, Dt), Is.True);
            Assert.That(g.Step(200f, true, 0f, Dt), Is.False, "0.017 s later: too soon");
            Assert.That(g.Step(200f, true, 0f, Dt), Is.False);
            Assert.That(g.Step(200f, true, 0f, Dt), Is.True, "0.067 s after the first");
        }

        [Test]
        public void Reset_ForgetsTravel()
        {
            var g = new PolishGrain();
            Assert.That(g.Step(20f, true, 0f, Dt), Is.False);
            g.Reset();
            Assert.That(g.Step(10f, true, 0f, Dt), Is.False, "20 + 10 would have passed 24");
        }

        [Test]
        public void NegativeTravel_CountsAsDistance()
        {
            var g = new PolishGrain();
            int n = 0;
            for (int i = 0; i < 180; i++) if (g.Step(-4f, true, 0f, Dt)) n++;
            Assert.That(n, Is.EqualTo(30).Within(1));
        }
    }
}
