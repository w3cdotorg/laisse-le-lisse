using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SunPathTests
    {
        [Test]
        public void Elevation_IsZeroAtMinuteZero()
        {
            Assert.That(SunPath.ElevationDeg(0f), Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void Elevation_TenMinutesBefore_IsAboutADegreeAndAHalf()
        {
            Assert.That(SunPath.ElevationDeg(-10f), Is.InRange(1.50f, 1.66f));
        }

        [Test]
        public void Elevation_FallsMonotonically()
        {
            var previous = SunPath.ElevationDeg(-10f);
            for (var m = -9.5f; m <= 40f; m += 0.5f)
            {
                var e = SunPath.ElevationDeg(m);
                Assert.That(e, Is.LessThan(previous), $"the sun is still sinking at minute {m}");
                previous = e;
            }
        }

        [Test]
        public void Elevation_AtPlusThirtyEight_IsCivilDusk()
        {
            Assert.That(SunPath.ElevationDeg(38f), Is.InRange(-6.4f, -5.6f));
        }

        [Test]
        public void TheSunSlidesRight()
        {
            var previous = SunPath.SunDirection(-10f).x;
            for (var m = -9f; m <= 40f; m += 1f)
            {
                var x = SunPath.SunDirection(m).x;
                Assert.That(x, Is.GreaterThan(previous), $"the sun still slides right at minute {m}");
                previous = x;
            }
            Assert.That(SunPath.AzimuthOffsetDeg(0f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(SunPath.AzimuthOffsetDeg(10f), Is.EqualTo(1.85f).Within(0.15f));
        }

        [Test]
        public void Direction_KeepsItsAngleToThePole()
        {
            var expected = Vector3.Angle(SunPath.SunDirection(0f), SunPath.Pole);
            for (var m = -10f; m <= 40f; m += 2.5f)
                Assert.That(Vector3.Angle(SunPath.SunDirection(m), SunPath.Pole), Is.EqualTo(expected).Within(0.01f), $"minute {m}");
        }

        [Test]
        public void LightRotation_PointsAwayFromTheSun()
        {
            foreach (var m in new[] { -10f, 0f, 12f, 38f })
            {
                var forward = SunPath.LightRotation(m) * Vector3.forward;
                Assert.That(Vector3.Dot(forward, -SunPath.SunDirection(m)), Is.EqualTo(1f).Within(1e-4f), $"minute {m}");
            }
        }

        [Test]
        public void Turn_AtZeroIsIdentity()
        {
            Assert.That(Quaternion.Angle(SunPath.Turn(0f), Quaternion.identity), Is.EqualTo(0f).Within(1e-4f));
        }

        [Test]
        public void LastLight_IsWhenTheUpperLimbLeaves()
        {
            Assert.That(SunPath.LastLightMinutes, Is.InRange(1.5f, 1.9f));
            Assert.That(SunPath.ElevationDeg(SunPath.LastLightMinutes), Is.EqualTo(-SunPath.DiscRadiusDeg).Within(1e-3f));
        }
    }
}
