using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class LiePoseTests
    {
        static readonly Vector3 Rest = new Vector3(0f, 0.9f, 0f);

        [Test]
        public void Ease_Ends()
        {
            Assert.AreEqual(0f, LiePose.Ease(0f), 1e-6f);
            Assert.AreEqual(1f, LiePose.Ease(1f), 1e-6f);
            Assert.AreEqual(0.5f, LiePose.Ease(0.5f), 1e-6f);
            Assert.AreEqual(0f, LiePose.Ease(-3f), 1e-6f);
            Assert.AreEqual(1f, LiePose.Ease(3f), 1e-6f);
        }

        [Test]
        public void Eye_AtZero_IsTheRestEyeExactly()
        {
            // component by component: Unity's == on vectors is approximate, and "exactly" is the point
            var rest = new Vector3(0.137f, 0.9f, -0.211f);
            var eye = LiePose.Eye(rest, 0.18f, 0f);
            Assert.AreEqual(rest.x, eye.x); Assert.AreEqual(rest.y, eye.y); Assert.AreEqual(rest.z, eye.z);
        }

        [Test]
        public void Eye_IsAnArcAboutTheHips()
        {
            // a rest eye off the origin over a ground that is not 0: the distance to the pivot never changes, x never moves
            var rest = new Vector3(0.4f, 1.08f, -0.3f);
            const float ground = 0.18f;
            var pivot = new Vector3(rest.x, ground + LiePose.PivotHeight, rest.z + LiePose.PivotForward);
            float r = (rest - pivot).magnitude;
            for (int i = 1; i <= 10; i++)
            {
                var eye = LiePose.Eye(rest, ground, i / 10f);
                Assert.AreEqual(r, (eye - pivot).magnitude, 1e-4f, "sample " + i);
                Assert.AreEqual(rest.x, eye.x, 1e-6f, "sample " + i);
            }
            Assert.AreEqual(ground + LiePose.HeadHeight, LiePose.Eye(rest, ground, 1f).y, 1e-3f);
        }

        [Test]
        public void Eye_AtOne_Is22cmUp_AndBehind()
        {
            var eye = LiePose.Eye(Rest, 0f, 1f);
            Assert.AreEqual(0.22f, eye.y, 1e-3f);
            Assert.Greater(eye.z, -0.72f);
            Assert.Less(eye.z, -0.64f);
            Assert.AreEqual(0f, eye.x, 1e-6f);
        }

        [Test]
        public void Eye_NeverUnderHeadHeight_OnTheWay()
        {
            float lastZ = float.MaxValue;
            for (int i = 0; i <= 20; i++)
            {
                var eye = LiePose.Eye(Rest, 0f, i / 20f);
                Assert.GreaterOrEqual(eye.y, 0.22f - 1e-3f, "sample " + i);
                Assert.LessOrEqual(eye.z, lastZ + 1e-6f, "sample " + i);
                lastZ = eye.z;
            }
        }

        [Test]
        public void Direction_PitchAndSide()
        {
            Assert.AreEqual(0f, (LiePose.Direction(0f, 0f) - Vector3.forward).magnitude, 1e-5f);
            Assert.AreEqual(0f, (LiePose.Direction(90f, 0f) - Vector3.up).magnitude, 1e-5f);
            Assert.Less(LiePose.Direction(120f, 0f).z, 0f);
            var d = LiePose.Direction(90f, 30f);
            Assert.Greater(d.x, 0.49f);
            Assert.Less(d.x, 0.51f);
        }

        [Test]
        public void Rotation_AtZero_IsRestExactly()
        {
            var rest = Quaternion.Euler(19f, 30f, 0f);
            var q = LiePose.Rotation(rest, 78f, 10f, 0f);
            Assert.AreEqual(rest.x, q.x); Assert.AreEqual(rest.y, q.y); Assert.AreEqual(rest.z, q.z); Assert.AreEqual(rest.w, q.w);
        }

        [Test]
        public void Rotation_KeepsTheRestsYaw_AndLeansToTheSide()
        {
            var rest = Quaternion.Euler(19f, 30f, 0f);
            var yaw = Quaternion.Euler(0f, 30f, 0f);
            var q = LiePose.Rotation(rest, 90f, 30f, 1f);
            Assert.AreEqual(0f, (q * Vector3.forward - yaw * LiePose.Direction(90f, 30f)).magnitude, 1e-4f);
            Assert.Greater(Vector3.Dot(q * Vector3.forward, yaw * Vector3.right), 0.49f, "the lean goes to the body's right, wherever the body faces");
        }

        [Test]
        public void Rotation_OnTheWay_IsContinuous_AndUpStaysAcrossTheGaze()
        {
            var rest = Quaternion.Euler(19f, 0f, 0f);
            var last = rest;
            for (int i = 1; i <= 40; i++)
            {
                var q = LiePose.Rotation(rest, 118f, 42f, i / 40f);   // the farthest gaze there is
                Assert.Less(Quaternion.Angle(last, q), 8f, "sample " + i);
                Assert.AreEqual(0f, Vector3.Dot(q * Vector3.forward, q * Vector3.up), 1e-4f, "sample " + i);
                last = q;
            }
        }

        [Test]
        public void RestPitch_NotADirection_Is78()
        {
            Assert.AreEqual(78f, LiePose.RestPitchFor(Vector3.zero));
            Assert.AreEqual(78f, LiePose.RestPitchFor(new Vector3(float.NaN, 0f, 0f)));
            Assert.AreEqual(78f, LiePose.RestPitchFor(new Vector3(float.PositiveInfinity, 0f, 0f)));
        }

        [Test]
        public void Rotation_AtOne_LooksAlongDirection()
        {
            var rest = Quaternion.Euler(19f, 0f, 0f);
            var q = LiePose.Rotation(rest, 78f, 0f, 1f);
            Assert.AreEqual(0f, (q * Vector3.forward - LiePose.Direction(78f, 0f)).magnitude, 1e-4f);
            var q2 = LiePose.Rotation(rest, 100f, 0f, 1f);
            Assert.Less((q2 * Vector3.up).z, 0f);
        }

        [Test]
        public void RestPitch_LowSun_Is78()
        {
            Assert.AreEqual(78f, LiePose.RestPitchFor(new Vector3(0f, 0.03f, 1f).normalized), 1e-4f);
        }

        [Test]
        public void RestPitch_SunUnderTheHorizon_Is78()
        {
            Assert.AreEqual(78f, LiePose.RestPitchFor(new Vector3(0.3f, -0.2f, 0.9f).normalized), 1e-4f);
        }

        [Test]
        public void RestPitch_GrandePlage_GoesBackOverTheZenith()
        {
            var sun = Quaternion.Euler(52f, 160f, 0f) * Vector3.back;
            float p = LiePose.RestPitchFor(sun);
            Assert.GreaterOrEqual(p, 100f);
            Assert.LessOrEqual(p, 112f);
            Assert.GreaterOrEqual(Vector3.Angle(LiePose.Direction(p, 0f), sun), 55f);
        }

        [Test]
        public void RestPitch_NeverOver112() => Assert.AreEqual(112f, LiePose.RestPitchFor(Vector3.up), 1e-4f);

        [Test]
        public void Sky01_Thresholds()
        {
            Assert.AreEqual(0f, LiePose.Sky01(-19f), 1e-6f);
            Assert.AreEqual(0f, LiePose.Sky01(8f), 1e-6f);
            Assert.AreEqual(1f, LiePose.Sky01(45f), 1e-6f);
            Assert.AreEqual(1f, LiePose.Sky01(90f), 1e-6f);
            Assert.AreEqual(0.5f, LiePose.Sky01(26.5f), 1e-4f);
        }
    }
}
