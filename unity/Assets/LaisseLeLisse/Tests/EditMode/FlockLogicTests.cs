using System;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FlockLogicTests
    {
        const float Peak = 0.07f, Dt = 1f / 60f;

        // The test owns the clock: the front delegate reads `t`, which each Advance moves before the step.
        float t;
        Func<float, float> shore;
        FlockLogic flock;

        [SetUp]
        public void SetUp()
        {
            t = 0f;
            shore = x => ShoreFront.Z(x, t, Peak);
        }

        FlockLogic Make(int seed = 7, int count = 6, float centreX = 0f, Func<float, float> front = null)
        {
            flock = new FlockLogic(seed, count, centreX, front ?? shore);
            return flock;
        }

        void Advance(float dt = Dt) { t += dt; flock.Step(dt); }

        static bool OnGround(FlockLogic.Bird b) => b.Act == FlockLogic.Act.Run || b.Act == FlockLogic.Act.Probe;

        // Smallest dry margin (front - z) over the grounded birds right now.
        float Margin(Func<float, float> front)
        {
            float m = float.MaxValue;
            foreach (var b in flock.Birds)
                if (OnGround(b)) m = Mathf.Min(m, front(b.Position.x) - b.Position.z);
            return m;
        }

        float MeanZ()
        {
            float s = 0f;
            foreach (var b in flock.Birds) s += b.Position.z;
            return s / flock.Birds.Count;
        }

        [Test]
        public void Birds_StartOnTheSand_AtTheirGapFromTheFront()
        {
            Make(centreX: 2f);
            Assert.That(flock.Birds.Count, Is.EqualTo(6));
            foreach (var b in flock.Birds)
            {
                Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Run));
                Assert.That(b.Position.y, Is.EqualTo(0f));
                Assert.That(Mathf.Abs(b.Position.x - 2f), Is.LessThanOrEqualTo(0.8f + 1e-4f));
                Assert.That(b.Gap, Is.InRange(FlockLogic.MinGap, FlockLogic.MaxGap));
                Assert.That(b.Position.z, Is.EqualTo(shore(b.Position.x) - b.Gap).Within(1e-3f));
            }
        }

        [Test]
        public void Birds_StayDry_OverTenSurges()
        {
            Make();
            float worst = float.MaxValue;
            for (int i = 0; i < 90 * 60; i++) { Advance(); worst = Mathf.Min(worst, Margin(shore)); }
            Assert.That(worst, Is.GreaterThan(0.01f), "a grounded bird was wet or on the edge");
        }

        [Test]
        public void Birds_FollowTheWaterOut()
        {
            Make();
            // Run past the first rush to the top of the second (t = 9 + 2.7), then through its backwash.
            while (t < 9f + 2.7f) Advance();
            float before = MeanZ();
            while (t < 9f + 9f - 0.01f) Advance();
            Assert.That(MeanZ() - before, Is.GreaterThanOrEqualTo(1f));
        }

        [Test]
        public void Birds_RunAheadOfTheRush()
        {
            Make();
            while (t < 9f) Advance();
            float fastest = 0f;
            while (t < 9f + 2.7f)
            {
                var before = new Vector3[flock.Birds.Count];
                for (int i = 0; i < before.Length; i++) before[i] = flock.Birds[i].Position;
                Advance();
                for (int i = 0; i < before.Length; i++)
                    fastest = Mathf.Max(fastest, (flock.Birds[i].Position - before[i]).magnitude / Dt);
            }
            Assert.That(fastest, Is.GreaterThan(1f));
        }

        [Test]
        public void Birds_KeepApart()
        {
            Make(count: 8);
            for (int i = 0; i < 30 * 60; i++) Advance();
            float closest = float.MaxValue;
            for (int s = 0; s < 60 * 60; s++)
            {
                Advance();
                for (int i = 0; i < flock.Birds.Count; i++)
                    for (int j = i + 1; j < flock.Birds.Count; j++)
                    {
                        var a = flock.Birds[i].Position; var b = flock.Birds[j].Position;
                        closest = Mathf.Min(closest, new Vector2(a.x - b.x, a.z - b.z).magnitude);
                    }
            }
            Assert.That(closest, Is.GreaterThanOrEqualTo(0.1f));
        }

        [Test]
        public void Birds_StayInTheirStretch()
        {
            Make(centreX: 1.5f);
            float worst = 0f;
            for (int i = 0; i < 400 * 30; i++)
            {
                if (i == 20 * 30) flock.Scare(flock.Birds[0].Position);
                Advance(1f / 30f);
                foreach (var b in flock.Birds)
                    if (OnGround(b)) worst = Mathf.Max(worst, Mathf.Abs(b.Position.x - 1.5f));
            }
            Assert.That(worst, Is.LessThanOrEqualTo(FlockLogic.HalfRangeX + 0.2f));
        }

        [Test]
        public void Birds_Probe()
        {
            Make();
            var probed = new bool[flock.Birds.Count];
            for (int i = 0; i < 90 * 60; i++)
            {
                Advance();
                for (int k = 0; k < probed.Length; k++)
                {
                    var b = flock.Birds[k];
                    if (b.Act == FlockLogic.Act.Probe)
                    {
                        probed[k] = true;
                        Assert.That(b.Bob, Is.InRange(0f, 1f));
                    }
                }
            }
            for (int k = 0; k < probed.Length; k++) Assert.That(probed[k], Is.True, "bird " + k + " never probed");
        }

        [Test]
        public void Bob_GoesUpAndDownThreeTimes_InOneProbe()
        {
            Make(count: 1);
            int peaks = 0; bool rising = false; float last = 0f; bool seen = false;
            for (int i = 0; i < 60 * 60 && !(seen && flock.Birds[0].Act != FlockLogic.Act.Probe); i++)
            {
                Advance();
                var b = flock.Birds[0];
                if (b.Act != FlockLogic.Act.Probe) continue;
                if (!seen) { seen = true; last = b.Bob; continue; }
                if (b.Bob > last) rising = true;
                else if (b.Bob < last && rising) { peaks++; rising = false; }
                last = b.Bob;
            }
            Assert.That(seen, Is.True);
            Assert.That(peaks, Is.GreaterThanOrEqualTo(2), "bob should peak three times (the third peak ends with the probe)");
        }

        [Test]
        public void Legs_FollowTheDistance()
        {
            Make();
            for (int i = 0; i < 10 * 60; i++) Advance();
            var prev = new Vector3[flock.Birds.Count]; var leg = new float[prev.Length];
            var walked = new float[prev.Length];
            for (int k = 0; k < prev.Length; k++) { prev[k] = flock.Birds[k].Position; leg[k] = flock.Birds[k].LegPhase; }
            for (int i = 0; i < 30 * 60; i++)
            {
                Advance();
                for (int k = 0; k < prev.Length; k++)
                {
                    var p = flock.Birds[k].Position;
                    float d = new Vector2(p.x - prev[k].x, p.z - prev[k].z).magnitude;
                    if (d >= FlockLogic.IdleStep) walked[k] += d;
                    prev[k] = p;
                }
            }
            float total = 0f;
            for (int k = 0; k < prev.Length; k++)
            {
                total += walked[k];
                Assert.That(flock.Birds[k].LegPhase - leg[k], Is.EqualTo(walked[k] / FlockLogic.StrideMetres).Within(0.05f));
            }
            Assert.That(total, Is.GreaterThan(1f), "the flock should have walked");
        }

        [Test]
        public void Heading_FollowsTheMotion_AndHoldsWhenStill()
        {
            Make(count: 1);
            // Find a step where the bird is probing (still): the heading must not change across it.
            bool checkedStill = false; bool checkedMoving = false;
            float prevHeading = flock.Birds[0].HeadingDeg;
            for (int i = 0; i < 90 * 60 && !(checkedStill && checkedMoving); i++)
            {
                var before = flock.Birds[0].Position;
                Advance();
                var b = flock.Birds[0];
                var d = new Vector2(b.Position.x - before.x, b.Position.z - before.z);
                if (d.magnitude < 1e-6f) { Assert.That(b.HeadingDeg, Is.EqualTo(prevHeading)); checkedStill = true; }
                else if (d.magnitude > 0.005f)
                {
                    float expected = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                    Assert.That(Mathf.DeltaAngle(b.HeadingDeg, expected), Is.EqualTo(0f).Within(0.5f));
                    checkedMoving = true;
                }
                prevHeading = b.HeadingDeg;
            }
            Assert.That(checkedStill && checkedMoving, Is.True);
        }

        [Test]
        public void Scare_Near_TheyFly_AndComeBack()
        {
            Make();
            for (int i = 0; i < 5 * 60; i++) Advance();
            Assert.That(flock.Scare(flock.Birds[0].Position), Is.True);
            foreach (var b in flock.Birds) Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Fly));
            float scaredAt = t;

            bool allAway = false; float awayBy = 0f;
            var back = new float[flock.Birds.Count];
            while (t - scaredAt < 200f)
            {
                Advance();
                if (!allAway)
                {
                    bool all = true;
                    foreach (var b in flock.Birds) all &= b.Act == FlockLogic.Act.Away;
                    if (all) { allAway = true; awayBy = t - scaredAt; }
                }
                for (int k = 0; k < back.Length; k++)
                    if (back[k] == 0f && OnGround(flock.Birds[k])) back[k] = t - scaredAt;
                if (allAway) Assert.That(Margin(shore), Is.GreaterThan(0.01f).Or.EqualTo(float.MaxValue), "a landed bird was wet: t=" + t + " " + string.Join(" | ", System.Linq.Enumerable.Select(flock.Birds, q => q.Act + " m=" + (shore(q.Position.x) - q.Position.z) + " gap=" + q.Gap + " x=" + q.Position.x)));
            }
            Assert.That(allAway, Is.True);
            Assert.That(awayBy, Is.LessThanOrEqualTo(5f));
            for (int k = 0; k < back.Length; k++)
                Assert.That(back[k], Is.InRange(60f, 160f), "bird " + k + " came back at " + back[k]);
        }

        [Test]
        public void Flying_IsHighAndFlapping_AndFliesAlongX()
        {
            Make();
            float x0 = flock.Birds[0].Position.x;
            flock.Scare(new Vector3(x0 - 0.5f, 0f, flock.Birds[0].Position.z));
            float wing0 = flock.Birds[0].WingPhase;
            for (int i = 0; i < 60; i++) Advance();
            var b = flock.Birds[0];
            Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Fly));
            Assert.That(b.Position.y, Is.InRange(0.6f, 1.2f));
            Assert.That(b.Position.x, Is.GreaterThan(x0 + 3f), "scared from the left, it flies off to the right");
            Assert.That(b.WingPhase - wing0, Is.EqualTo(12f).Within(0.5f), "12 beats a second");
        }

        [Test]
        public void Scare_Far_NothingHappens()
        {
            Make();
            for (int i = 0; i < 60; i++) Advance();
            var at = new Vector3(4f, 0f, flock.Birds[0].Position.z);
            foreach (var b in flock.Birds)
                Assert.That(new Vector2(b.Position.x - at.x, b.Position.z - at.z).magnitude, Is.GreaterThan(3f));
            Assert.That(flock.Scare(at), Is.False);
            for (int i = 0; i < 60; i++)
            {
                Advance();
                foreach (var b in flock.Birds) Assert.That(OnGround(b), Is.True);
            }
        }

        [Test]
        public void Leave_TheyNeverComeBack()
        {
            Make();
            for (int i = 0; i < 3 * 60; i++) Advance();
            flock.Leave();
            foreach (var b in flock.Birds) Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Fly));
            for (int i = 0; i < 400 * 30; i++) Advance(1f / 30f);
            foreach (var b in flock.Birds) Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Gone));
        }

        [Test]
        public void Leave_WhileAway_OrComingBack_StillEndsGone()
        {
            Make();
            flock.Scare(flock.Birds[0].Position);
            for (int i = 0; i < 10 * 60; i++) Advance();           // all Away
            flock.Leave();
            foreach (var b in flock.Birds) Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Gone));
            Make(seed: 8);
            flock.Scare(flock.Birds[0].Position);
            float scared = t;
            // Step until the first bird is on its way back, then leave.
            FlockLogic f = flock;
            for (int i = 0; i < 400 * 30 && !(f.Birds[0].Act == FlockLogic.Act.Fly && t - scared > 20f); i++) Advance(1f / 30f);
            f.Leave();
            for (int i = 0; i < 100 * 30; i++) Advance(1f / 30f);
            foreach (var b in f.Birds) Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Gone));
        }

        [Test]
        public void Step_IsDeterministic()
        {
            var a = new FlockLogic(3, 6, 0f, shore);
            var b = new FlockLogic(3, 6, 0f, shore);
            var c = new FlockLogic(4, 6, 0f, shore);
            for (int i = 0; i < 40 * 60; i++)
            {
                t += Dt;
                if (i == 15 * 60) { a.Scare(a.Birds[0].Position); b.Scare(b.Birds[0].Position); c.Scare(c.Birds[0].Position); }
                a.Step(Dt); b.Step(Dt); c.Step(Dt);
            }
            bool differs = false;
            for (int k = 0; k < 6; k++)
            {
                Assert.That(a.Birds[k].Position, Is.EqualTo(b.Birds[k].Position));
                Assert.That(a.Birds[k].Act, Is.EqualTo(b.Birds[k].Act));
                Assert.That(a.Birds[k].LegPhase, Is.EqualTo(b.Birds[k].LegPhase));
                differs |= a.Birds[k].Position != c.Birds[k].Position;
            }
            Assert.That(differs, Is.True, "another seed, another flock");
        }

        [Test]
        public void Step_ClampsALongFrame()
        {
            Make(count: 1, front: x => 5f);
            var before = flock.Birds[0].Position;
            t += 5f;
            flock.Step(5f);
            Assert.That((flock.Birds[0].Position - before).magnitude, Is.LessThan(FlockLogic.RunSpeed * 0.05f + 0.01f), "a 5 s frame moves it like 0.05 s");
        }

        [Test]
        public void AFrontThatMeanders_StillDry()
        {
            Func<float, float> meander = x =>
                4f + 0.8f * Mathf.Sin(x * 1.3f) - (3f / 1.3f) * SeaSurge.Level(t, Peak) / Peak;
            Make(front: meander);
            float worst = float.MaxValue;
            for (int i = 0; i < 90 * 60; i++) { Advance(); worst = Mathf.Min(worst, Margin(meander)); }
            Assert.That(worst, Is.GreaterThan(0.01f));
        }

        [Test]
        public void AProbingBird_RunsBeforeTheWaterIsWithinMinGap()
        {
            // The front first draws back (so the bird probes), then rushes in at 1.5 m/s.
            float clock = 0f, rushFrom = -1f;
            Func<float, float> front = x => rushFrom < 0f ? 5f + 0.3f * clock : 5f + 0.3f * rushFrom - 1.5f * (clock - rushFrom);
            Make(count: 1, front: front);
            for (int i = 0; i < 60 * 60 && flock.Birds[0].Act != FlockLogic.Act.Probe; i++) { clock += Dt; flock.Step(Dt); }
            Assert.That(flock.Birds[0].Act, Is.EqualTo(FlockLogic.Act.Probe));
            rushFrom = clock;
            for (int i = 0; i < 2; i++) { clock += Dt; flock.Step(Dt); }
            Assert.That(flock.Birds[0].Act, Is.EqualTo(FlockLogic.Act.Run), "still probing with the rush on it");
            Assert.That(front(flock.Birds[0].Position.x) - flock.Birds[0].Position.z, Is.GreaterThan(0.01f));
        }

        [Test]
        public void ASlopedSteadyFront_FakesNoRecedeAndNoRush()
        {
            Func<float, float> sloped = x => 4f + 0.5f * x;
            Make(count: 12, front: sloped);   // crowded enough that the separation pushes along x
            for (int i = 0; i < 30 * 60; i++)
            {
                Advance();
                foreach (var b in flock.Birds)
                {
                    Assert.That(b.Act, Is.EqualTo(FlockLogic.Act.Run), "a steady front never lets a bird probe");
                    Assert.That(b.Position.z, Is.EqualTo(sloped(b.Position.x) - b.Gap).Within(0.005f), "nor flee");
                }
            }
        }

        [Test]
        public void AStandingBird_KeepsItsHeadingAndLegs()
        {
            Make(count: 4, front: x => 5f);
            var heading = new float[4]; var leg = new float[4];
            for (int k = 0; k < 4; k++) { heading[k] = flock.Birds[k].HeadingDeg; leg[k] = flock.Birds[k].LegPhase; }
            for (int i = 0; i < 10 * 60; i++) Advance();
            for (int k = 0; k < 4; k++)
            {
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(heading[k], flock.Birds[k].HeadingDeg)), Is.LessThan(10f), "bird " + k);
                Assert.That(flock.Birds[k].LegPhase - leg[k], Is.LessThan(0.5f), "bird " + k);
            }
        }
    }
}
