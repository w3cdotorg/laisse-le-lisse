using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PickAssistTests
    {
        static readonly Bounds Razor = new Bounds(Vector3.zero, new Vector3(0.07f, 0.004f, 0.01f));    // 7 cm by 1 cm
        static readonly Bounds Cowrie = new Bounds(Vector3.zero, new Vector3(0.02f, 0.009f, 0.015f));

        static Matrix4x4 At(Vector3 position, float yawDegrees = 0f) => Matrix4x4.TRS(position, Quaternion.Euler(0f, yawDegrees, 0f), Vector3.one);

        static int Nearest(float[] gaps, float[] centres) => PickAssist.Nearest(gaps, centres, PickAssist.SlopMetres);

        [Test]
        public void Gap_IsTheHorizontalDistanceToTheFootprint()
        {
            var cowrie = At(Vector3.zero);
            Assert.That(PickAssist.Gap(new Vector3(0.018f, 0f, 0f), cowrie, Cowrie), Is.EqualTo(0.008f).Within(1e-6f), "8 mm past its end");
            Assert.That(PickAssist.Gap(new Vector3(0f, 0f, 0.0275f), cowrie, Cowrie), Is.EqualTo(0.02f).Within(1e-6f), "20 mm past its side");
            Assert.That(PickAssist.Gap(new Vector3(0.004f, 0f, 0.003f), cowrie, Cowrie), Is.EqualTo(0f).Within(1e-7f), "inside the footprint");
            Assert.That(PickAssist.Gap(new Vector3(0.018f, -0.3f, 0f), cowrie, Cowrie), Is.EqualTo(0.008f).Within(1e-6f), "height does not count");
        }

        [Test]
        public void Gap_FollowsAThinShell_WhicheverWayItLies()
        {
            // Review of task 6: a circle round a razor's longest side reached 4 cm from its narrow side and half a centimetre from its tips.
            foreach (float yaw in new[] { 0f, 45f, 90f, 130f })
            {
                var m = At(new Vector3(0.2f, 0.01f, -0.1f), yaw);
                Vector3 side = m.MultiplyVector(Vector3.forward).normalized, along = m.MultiplyVector(Vector3.right).normalized;
                Vector3 centre = new Vector3(0.2f, 0f, -0.1f);
                Assert.That(PickAssist.Gap(centre + side * 0.035f, m, Razor), Is.EqualTo(0.03f).Within(1e-5f), "3 cm off its side, yaw " + yaw);
                Assert.That(PickAssist.Gap(centre + side * 0.013f, m, Razor), Is.EqualTo(0.008f).Within(1e-5f), "8 mm off its side, yaw " + yaw);
                Assert.That(PickAssist.Gap(centre + along * 0.043f, m, Razor), Is.EqualTo(0.008f).Within(1e-5f), "8 mm off its tip, yaw " + yaw);
            }
        }

        [Test]
        public void Nearest_TakesTheSmallestGap_WithinTheSlop()
        {
            Assert.That(Nearest(new[] { 0.008f }, new[] { 0.02f }), Is.EqualTo(0));
            Assert.That(Nearest(new[] { 0.02f }, new[] { 0.03f }), Is.EqualTo(-1), "past the slop");
            Assert.That(Nearest(new[] { PickAssist.SlopMetres }, new[] { 0.03f }), Is.EqualTo(0), "the slop itself is within");
            Assert.That(Nearest(new float[0], new float[0]), Is.EqualTo(-1));
            Assert.That(Nearest(new[] { float.NaN, 0.01f }, new[] { 0f, 0.05f }), Is.EqualTo(1), "a NaN gap is no candidate");
        }

        [Test]
        public void Nearest_TheNearerEdgeWins_NotTheNearerCentre()
        {
            // a big pebble whose edge is 5 mm away (centre 25 mm) against a shell whose edge is 11 mm away (centre 15 mm)
            Assert.That(Nearest(new[] { 0.005f, 0.011f }, new[] { 0.025f, 0.015f }), Is.EqualTo(0));
            // a razor 3 cm away does not steal from a cowrie 1 cm away (it did, through its circle)
            float razor = PickAssist.Gap(new Vector3(0f, 0f, 0.035f), At(Vector3.zero, 0f), Razor);
            float cowrie = PickAssist.Gap(new Vector3(0f, 0f, 0.035f), At(new Vector3(0f, 0f, 0.0525f)), Cowrie);
            Assert.That(Nearest(new[] { razor, cowrie }, new[] { 0.035f, 0.0175f }), Is.EqualTo(1));
        }

        [Test]
        public void Nearest_InsideTwoFootprints_TakesTheNearerCentre()
        {
            Assert.That(Nearest(new[] { 0f, 0f }, new[] { 0.02f, 0.006f }), Is.EqualTo(1));
            Assert.That(Nearest(new[] { 0f, 0.001f }, new[] { 0.02f, 0.006f }), Is.EqualTo(0), "inside one beats just outside another");
        }
    }
}
