using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class PadRumbleTests
    {
        const float Dt = 1f / 60f;

        static void Check(HapticPattern p, float low, float high, float seconds)
        {
            var r = new PadRumble();
            Assert.That(r.Step(Dt), Is.EqualTo((0f, 0f)), "silent before a pulse");
            r.Pulse(p);
            float t = 0f; int guard = 0;
            while (guard++ < 100)
            {
                var v = r.Step(Dt);
                if (v == (0f, 0f)) break;
                Assert.That(v, Is.EqualTo((low, high)));
                t += Dt;
            }
            Assert.That(t, Is.EqualTo(seconds).Within(Dt + 0.001f));
            Assert.That(r.Step(Dt), Is.EqualTo((0f, 0f)), "back to zero when the pulse ends");
        }

        [Test] public void Pulse_LastsItsTime()
        {
            PolishGrain.Smoothness = 0f;
            Check(HapticPattern.Alignment, 0f, 0.10f, 0.02f);
            Check(HapticPattern.LevelChange, 0.28f, 0.10f, 0.08f);
            Check(HapticPattern.Generic, 0.12f, 0.12f, 0.06f);
        }

        [Test] public void Stop_ZeroesAtOnce()
        {
            var r = new PadRumble();
            r.Pulse(HapticPattern.LevelChange);
            r.Stop();
            Assert.That(r.Step(Dt), Is.EqualTo((0f, 0f)));
        }

        [Test]
        public void GrainPulse_IsTheGrainWhateverItsPattern()
        {
            var r = new PadRumble();
            r.Pulse(HapticPattern.LevelChange, grain: true);
            var v = r.Step(Dt);
            Assert.That(v.low, Is.EqualTo(0f), "a rough grain is not a landing knock");
            Assert.That(v.high, Is.EqualTo(PadRumble.OfGrain().high).Within(1e-5f));
            r.Pulse(HapticPattern.LevelChange, grain: false);
            Assert.That(r.Step(Dt).low, Is.EqualTo(0.28f).Within(1e-5f), "a landing is still a landing");
        }
    }
}
