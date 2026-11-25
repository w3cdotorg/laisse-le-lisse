using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShootingStarTests
    {
        static float Elevation(Vector3 d) => Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;

        [Test]
        public void Streak_StaysInTheSky()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var r = new System.Random(seed * 31 + 1);
                float elev = Mathf.Lerp(45f, 85f, (float)r.NextDouble()), az = (float)r.NextDouble() * 360f;
                var gaze = Quaternion.Euler(-elev, az, 0f) * Vector3.forward;
                var s = StarStreak.Draw(new System.Random(seed), gaze);
                Assert.That(Elevation(s.From), Is.GreaterThanOrEqualTo(25f - 0.01f), "seed " + seed);
                Assert.That(Elevation(s.To), Is.GreaterThanOrEqualTo(10f - 0.01f), "seed " + seed);
                Assert.That(Vector3.Angle(s.From, gaze), Is.LessThanOrEqualTo(35f + 0.01f), "seed " + seed);
                Assert.That(Vector3.Angle(s.From, s.To), Is.InRange(StarStreak.MinLengthDeg - 0.01f, StarStreak.MaxLengthDeg + 0.01f), "seed " + seed);
                Assert.That(s.Seconds, Is.InRange(StarStreak.MinSeconds, StarStreak.MaxSeconds), "seed " + seed);
                Assert.That(s.From.magnitude, Is.EqualTo(1f).Within(1e-3f));
                Assert.That(Vector3.Angle(s.Head(0f), s.From), Is.LessThan(0.01f));
                Assert.That(Vector3.Angle(s.Head(1f), s.To), Is.LessThan(0.01f));
            }
        }

        [Test]
        public void Streak_FromALowGaze_StillStaysUp()
        {
            for (int seed = 0; seed < 100; seed++)
            {
                var s = StarStreak.Draw(new System.Random(seed), Quaternion.Euler(-30f, seed * 3f, 0f) * Vector3.forward);
                Assert.That(Elevation(s.From), Is.GreaterThanOrEqualTo(25f - 0.01f));
                Assert.That(Elevation(s.To), Is.GreaterThanOrEqualTo(10f - 0.01f));
            }
        }

        [Test]
        public void Brightness_RisesThenFades()
        {
            var s = StarStreak.Draw(new System.Random(1), Vector3.up);
            Assert.That(s.Brightness(0f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(s.Brightness(1f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(s.Brightness(0.15f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(s.Brightness(0.07f), Is.InRange(0.01f, 0.99f));
            float prev = 1f;
            for (int i = 1; i <= 17; i++)
            {
                float b = s.Brightness(0.15f + i * 0.05f);
                Assert.That(b, Is.LessThanOrEqualTo(prev + 1e-5f));
                prev = b;
            }
        }
    }
}
