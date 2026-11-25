using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    // Plan 25, task 6: when something crosses the sky of one who lies down.
    public class PasserScheduleTests
    {
        const float Dt = 0.05f;

        [Test]
        public void FirstGull_Between14And40Seconds_OfLying()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var s = new PasserSchedule(seed);
                float t = 0f; bool fired = false;
                for (int i = 0; i < 2000 && !fired; i++)
                {
                    t += Dt;
                    fired = s.Tick(Dt, true, PasserKind.Gull);
                }
                Assert.That(fired, Is.True, "seed " + seed);
                Assert.That(t, Is.GreaterThanOrEqualTo(PasserSchedule.GullFirstMin - Dt).And.LessThanOrEqualTo(PasserSchedule.GullFirstMax + Dt), "seed " + seed);
            }
        }

        [Test]
        public void FirstStar_Between10And30Seconds_OfLying()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var s = new PasserSchedule(seed);
                float t = 0f; bool fired = false;
                for (int i = 0; i < 2000 && !fired; i++) { t += Dt; fired = s.Tick(Dt, true, PasserKind.Star); }
                Assert.That(fired, Is.True, "seed " + seed);
                Assert.That(t, Is.GreaterThanOrEqualTo(PasserSchedule.StarFirstMin - Dt).And.LessThanOrEqualTo(PasserSchedule.StarFirstMax + Dt), "seed " + seed);
            }
        }

        [Test]
        public void NotLying_NeverFires_AndStartsOver()
        {
            var s = new PasserSchedule(7);
            for (int i = 0; i < 4000; i++) Assert.That(s.Tick(Dt, false, PasserKind.Gull), Is.False);
            // Lying 13.5 s, a break of one tick, 13.5 s again: a first gap never ends before 14 s, and the break starts it over.
            for (int seed = 0; seed < 200; seed++)
            {
                var p = new PasserSchedule(seed);
                for (int i = 0; i < 270; i++) Assert.That(p.Tick(Dt, true, PasserKind.Gull), Is.False, "seed " + seed);
                Assert.That(p.Tick(Dt, false, PasserKind.Gull), Is.False);
                for (int i = 0; i < 270; i++) Assert.That(p.Tick(Dt, true, PasserKind.Gull), Is.False, "seed " + seed + " after the break");
            }
        }

        [Test]
        public void Gaps_AreClamped()
        {
            var rng = new System.Random(3);
            for (int i = 0; i < 500; i++)
            {
                float g = PasserSchedule.DrawGap(rng, PasserKind.Gull);
                Assert.That(g, Is.GreaterThanOrEqualTo(PasserSchedule.GullMin).And.LessThanOrEqualTo(PasserSchedule.GullMax));
                float k = PasserSchedule.DrawGap(rng, PasserKind.Star);
                Assert.That(k, Is.GreaterThanOrEqualTo(PasserSchedule.StarMin).And.LessThanOrEqualTo(PasserSchedule.StarMax));
            }
            // And through Tick: the gaps between the fires after the first.
            foreach (var kind in new[] { PasserKind.Gull, PasserKind.Star })
            {
                float min = kind == PasserKind.Gull ? PasserSchedule.GullMin : PasserSchedule.StarMin, max = kind == PasserKind.Gull ? PasserSchedule.GullMax : PasserSchedule.StarMax;
                var s = new PasserSchedule(11);
                float last = -1f, t = 0f; int seen = 0;
                for (int i = 0; i < 40000 && seen < 30; i++)
                {
                    t += 0.5f;
                    if (!s.Tick(0.5f, true, kind)) continue;
                    if (last >= 0f) { Assert.That(t - last, Is.GreaterThanOrEqualTo(min - 0.5f).And.LessThanOrEqualTo(max + 0.5f)); seen++; }
                    last = t;
                }
                Assert.That(seen, Is.GreaterThan(10), kind.ToString());
            }
        }

        [Test]
        public void Force_FiresOnTheNextLyingTick()
        {
            var s = new PasserSchedule(5);
            s.Force();
            Assert.That(s.Tick(Dt, false, PasserKind.Gull), Is.False, "not lying: not yet");
            Assert.That(s.Tick(Dt, true, PasserKind.Gull), Is.True);
            Assert.That(s.Tick(Dt, true, PasserKind.Gull), Is.False, "once");
        }

        [Test]
        public void SameSeed_SameTimes()
        {
            var a = new PasserSchedule(1234); var b = new PasserSchedule(1234);
            int fires = 0;
            for (int i = 0; i < 8000; i++)
            {
                bool x = a.Tick(0.05f, true, PasserKind.Gull), y = b.Tick(0.05f, true, PasserKind.Gull);
                Assert.That(x, Is.EqualTo(y), "tick " + i);
                if (x) fires++;
            }
            Assert.That(fires, Is.GreaterThan(0));
        }

        [Test]
        public void TheStarsComeOut_TheWaitIsAStarsFirstGap()
        {
            // Lying on la greve as the dusk comes: a wait drawn for a gull (up to 200 s after a first one) must not hold the first star back.
            for (int seed = 0; seed < 100; seed++)
            {
                var s = new PasserSchedule(seed);
                int fired = 0;
                for (int i = 0; i < 20 * 300 && fired == 0; i++) if (s.Tick(0.05f, true, PasserKind.Gull)) fired++;   // a first gull: the next wait is a long gap
                Assert.That(fired, Is.EqualTo(1), "seed " + seed);
                float t = 0f; bool star = false;
                for (int i = 0; i < 20 * 40 && !star; i++) { t += 0.05f; star = s.Tick(0.05f, true, PasserKind.Star); }
                Assert.That(star, Is.True, "seed " + seed);
                Assert.That(t, Is.InRange(PasserSchedule.StarFirstMin - 0.1f, PasserSchedule.StarFirstMax + 0.1f), "seed " + seed);
            }
        }

        [Test]
        public void FramesThatAreNoTime_DoNotCount()
        {
            var s = new PasserSchedule(3);
            for (int i = 0; i < 1000; i++) Assert.That(s.Tick(0f, true, PasserKind.Gull), Is.False);
            for (int i = 0; i < 10; i++) Assert.That(s.Tick(float.NaN, true, PasserKind.Gull), Is.False, "not a number is no time, and fires nothing");
        }
    }
}
