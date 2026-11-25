using System;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HopperFlightTests
    {
        static readonly Func<float, float, float> Flat = (x, z) => 0.2f;
        static readonly Func<float, float, float> Slope = (x, z) => 0.1f * z;
        static readonly Vector3 Origin = new Vector3(1f, 0f, 2f);

        [Test]
        public void Draw_IsDeterministic()
        {
            var a = HopperFlight.Draw(new System.Random(7), Origin, 0.012f);
            var b = HopperFlight.Draw(new System.Random(7), Origin, 0.012f);
            Assert.AreEqual(a.HopCount, b.HopCount);
            Assert.AreEqual(a.EndSeconds, b.EndSeconds);
            for (float t = 0f; t < a.EndSeconds; t += 0.037f)
            {
                Assert.IsTrue(a.Pose(t, Flat, out var pa, out var ra));
                Assert.IsTrue(b.Pose(t, Flat, out var pb, out var rb));
                Assert.AreEqual(pa, pb); Assert.AreEqual(ra, rb);
            }
        }

        [Test]
        public void Hops_AreWithinTheirRanges()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var f = HopperFlight.Draw(new System.Random(seed), Origin, 0.012f);
                Assert.That(f.HopCount, Is.InRange(2, HopperFlight.MaxHops));
                Assert.That(f.HopStart(0), Is.InRange(0f, 0.25f));
                var at = new Vector2(Origin.x, Origin.z);
                for (int i = 0; i < f.HopCount; i++)
                {
                    Assert.AreEqual(at.x, f.HopFrom(i).x, 1e-5f); Assert.AreEqual(at.y, f.HopFrom(i).y, 1e-5f);
                    Assert.That(Vector2.Distance(f.HopFrom(i), f.HopTo(i)), Is.InRange(0.04f - 1e-5f, 0.18f + 1e-5f));
                    Assert.That(f.HopDuration(i), Is.InRange(0.12f, 0.22f));
                    Assert.That(f.HopApex(i), Is.InRange(0.02f, 0.08f));
                    // The apex is the highest the body gets over the ground in that hop.
                    float mid = f.HopStart(i) + f.HopDuration(i) * 0.5f;
                    Assert.IsTrue(f.Pose(mid, Flat, out var p, out _));
                    Assert.AreEqual(0.2f + f.HopApex(i), p.y, 1e-4f);
                    if (i + 1 < f.HopCount) Assert.That(f.HopStart(i + 1) - (f.HopStart(i) + f.HopDuration(i)), Is.InRange(0.05f - 1e-5f, 0.4f + 1e-5f));
                    at = f.HopTo(i);
                }
                Assert.AreEqual(f.HopStart(f.HopCount - 1) + f.HopDuration(f.HopCount - 1) + HopperFlight.BurrowSeconds, f.EndSeconds, 1e-5f);
            }
        }

        [Test]
        public void Pose_StartsAtTheOrigin_EndsUnderTheSand()
        {
            var f = HopperFlight.Draw(new System.Random(3), Origin, 0.012f);
            Assert.IsTrue(f.Pose(0f, Flat, out var p, out _));
            Assert.AreEqual(Origin.x, p.x, 0.001f); Assert.AreEqual(Origin.z, p.z, 0.001f); Assert.AreEqual(0.2f, p.y, 0.001f);
            Assert.IsTrue(f.Pose(f.EndSeconds - 0.01f, Flat, out var q, out _));
            Assert.Greater(0.2f - q.y, 0.008f);
            Assert.IsFalse(f.Pose(f.EndSeconds + 0.01f, Flat, out _, out _));
        }

        [Test]
        public void Pose_NeverUnderTheGround_BeforeTheBurrow()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                var f = HopperFlight.Draw(new System.Random(seed), Origin, 0.012f);
                float burrow = f.EndSeconds - HopperFlight.BurrowSeconds;
                for (float t = 0f; t < burrow; t += 0.005f)
                {
                    Assert.IsTrue(f.Pose(t, Slope, out var p, out _));
                    Assert.GreaterOrEqual(p.y, Slope(p.x, p.z) - 1e-5f, "seed " + seed + " t " + t);
                }
            }
        }

        [Test]
        public void Pose_TumblesOnceInAHop()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var f = HopperFlight.Draw(new System.Random(seed), Origin, 0.012f);
                float s = f.HopStart(0), d = f.HopDuration(0);
                f.Pose(s, Flat, out _, out var r0);
                f.Pose(s + d * 0.5f, Flat, out _, out var rMid);
                f.Pose(s + d - 1e-4f, Flat, out _, out var r1);
                Assert.That(Quaternion.Angle(r0, rMid), Is.InRange(150f, 210f));
                Assert.Less(Quaternion.Angle(r0, r1), 5f, "a full turn comes back round");
            }
        }
    }
}
