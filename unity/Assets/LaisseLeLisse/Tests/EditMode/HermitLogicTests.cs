using System.Collections.Generic;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class HermitLogicTests
    {
        const float Dt = 0.05f;

        static void Run(HermitLogic h, float seconds, bool mayWalk = true, bool covered = false)
        {
            int n = (int)(seconds / Dt + 0.5f);
            for (int i = 0; i < n; i++) h.Step(Dt, mayWalk, covered);
        }

        /// <summary>Steps until the mood is reached; fails after the limit.</summary>
        static void Until(HermitLogic h, HermitLogic.Mood mood, float limitSeconds, bool mayWalk = true)
        {
            for (float t = 0f; t < limitSeconds; t += Dt)
            {
                if (h.Current == mood) return;
                h.Step(Dt, mayWalk, false);
            }
            Assert.Fail("never reached " + mood + " (stopped at " + h.Current + ")");
        }

        [Test]
        public void Hidden_PeeksNowAndThen()
        {
            var h = new HermitLogic(5);
            int peeks = 0;
            float top = 0f;
            var was = h.Current;
            for (int i = 0; i < 6000; i++)
            {
                h.Step(Dt, true, false);
                if (h.Current == HermitLogic.Mood.Peeking && was != HermitLogic.Mood.Peeking) peeks++;
                was = h.Current;
                if (h.Emerge > top) top = h.Emerge;
                Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Hidden).Or.EqualTo(HermitLogic.Mood.Peeking));
            }
            Assert.That(peeks, Is.InRange(3, 9));
            Assert.That(top, Is.GreaterThan(0.4f), "a peek does come out");
            Assert.That(top, Is.LessThanOrEqualTo(HermitLogic.PeekEmerge + 1e-4f));
        }

        [Test]
        public void Picked_PullsIn_Fast()
        {
            var h = new HermitLogic(9);
            int pulled = 0;
            h.PulledIn += () => pulled++;
            Until(h, HermitLogic.Mood.Peeking, 100f);
            while (h.Emerge < 0.3f) h.Step(Dt, true, false);
            h.Picked();
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held));
            Assert.That(pulled, Is.EqualTo(1));
            h.Step(0.065f, true, false); h.Step(0.065f, true, false);
            Assert.That(h.Emerge, Is.EqualTo(0f).Within(1e-6f), "in 0.13 s");
            Assert.That(pulled, Is.EqualTo(1), "once");
        }

        [Test]
        public void Held_Still_ComesHalfOut()
        {
            var h = new HermitLogic(3);
            h.Picked();
            Run(h, HermitLogic.StillMax + 0.2f, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.HeldOut));
            float gait0 = h.Gait;
            Run(h, 2.1f, false);
            Assert.That(h.Emerge, Is.EqualTo(HermitLogic.HeldEmerge).Within(1e-4f));
            Assert.That(h.Gait, Is.GreaterThan(gait0 + 2f), "1.5 cycles a second for two seconds or more");
            Assert.That(h.Feel, Is.GreaterThan(0.5f), "the antennae wave");
        }

        [Test]
        public void Held_StillBefore_StillMin_StaysIn()
        {
            var h = new HermitLogic(3);
            h.Picked();
            Run(h, HermitLogic.StillMin - 0.3f, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held));
            Assert.That(h.Emerge, Is.EqualTo(0f));
        }

        [Test]
        public void Held_Disturbed_PullsIn_AndWaitsAgain()
        {
            var h = new HermitLogic(4);
            int pulled = 0;
            h.PulledIn += () => pulled++;
            h.Picked();
            Assert.That(pulled, Is.EqualTo(1));
            Run(h, 5f, false);
            h.Disturbed();
            Assert.That(pulled, Is.EqualTo(1), "in Held it only restarts the stillness");
            Run(h, HermitLogic.StillMin - 0.3f, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held), "the stillness began again");
            Run(h, 5f, false);   // past the longest wait
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.HeldOut));
            Run(h, 1.0f, false);
            Assert.That(h.Emerge, Is.GreaterThan(0.1f));
            h.Disturbed();
            Assert.That(pulled, Is.EqualTo(2));
            Run(h, 0.13f, false);
            Assert.That(h.Emerge, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held));
            Run(h, HermitLogic.StillMin - 0.3f, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held), "it waits again");
            Assert.That(h.Emerge, Is.EqualTo(0f));
            Run(h, 4.5f, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.HeldOut), "and comes out again");
        }

        [Test]
        public void SetDown_Waits_ThenWalks()
        {
            var h = new HermitLogic(6);
            h.Picked(); Run(h, 0.2f, false);
            h.SetDown(true);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Waiting));
            Run(h, HermitLogic.WaitMin - 0.2f);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Waiting));
            Assert.That(h.Emerge, Is.EqualTo(0f).Within(1e-6f));
            Until(h, HermitLogic.Mood.Emerging, HermitLogic.WaitMax);
            Run(h, 0.6f);
            Assert.That(h.Emerge, Is.EqualTo(0.5f).Within(0.06f));
            Until(h, HermitLogic.Mood.Walking, HermitLogic.EmergeSeconds + 0.3f);
            Assert.That(h.Emerge, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(h.Course, Is.InRange(-40f, 40f));
            float g = h.Gait;
            Run(h, 2f);
            Assert.That(h.Gait - g, Is.EqualTo(2f * HermitLogic.Speed / 0.06f * 2f).Within(0.05f), "two cycles per six centimetres walked");
            Until(h, HermitLogic.Mood.Pausing, HermitLogic.WalkMax + 0.2f);
            g = h.Gait;
            Run(h, 0.5f);
            Assert.That(h.Gait, Is.EqualTo(g), "still while pausing");
            Until(h, HermitLogic.Mood.Walking, HermitLogic.PauseMax + 0.2f);
        }

        [Test]
        public void SetDown_OnAStone_NeverWalks()
        {
            var h = new HermitLogic(7);
            h.Picked();
            h.SetDown(false);
            for (int i = 0; i < 600 / Dt; i++)
            {
                h.Step(Dt, true, false);
                Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Waiting));
                Assert.That(h.Emerge, Is.EqualTo(0f));
            }
        }

        [Test]
        public void MayWalkFalse_Pauses()
        {
            var h = new HermitLogic(8);
            h.SetDown(true);
            Until(h, HermitLogic.Mood.Walking, 20f);
            float g = h.Gait;
            h.Step(Dt, false, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Pausing));
            Run(h, 20f, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Pausing), "re-asked at every step, still not allowed");
            Assert.That(h.Gait, Is.EqualTo(g));
            Run(h, 0.1f, true);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Walking), "allowed again: it goes on");
        }

        [Test]
        public void Covered_TakesIt_ThenGone()
        {
            var h = new HermitLogic(10);
            h.SetDown(true);
            Until(h, HermitLogic.Mood.Walking, 20f);
            h.Step(Dt, true, true);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Taken));
            Run(h, 0.2f, true, true);
            Assert.That(h.Emerge, Is.EqualTo(0f).Within(1e-6f));
            Run(h, 2.4f, true, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Taken), "even when the water has gone back");
            Assert.That(h.Sunk, Is.InRange(0.5f, 1f));
            Run(h, 0.6f, true, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Gone));
            Run(h, 5f, true, false);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Gone));
        }

        [Test]
        public void Covered_InTheHand_IsIgnored()
        {
            var h = new HermitLogic(11);
            h.Picked();
            Run(h, 1f, false, true);
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held));
        }

        [Test]
        public void PickedMidWalk_PullsIn()
        {
            var h = new HermitLogic(12);
            h.SetDown(true);
            Until(h, HermitLogic.Mood.Walking, 20f);
            int pulled = 0;
            h.PulledIn += () => pulled++;
            h.Picked();
            Assert.That(h.Current, Is.EqualTo(HermitLogic.Mood.Held));
            Assert.That(pulled, Is.EqualTo(1));
            h.Step(0.065f, true, false); h.Step(0.065f, true, false);
            Assert.That(h.Emerge, Is.EqualTo(0f).Within(1e-6f));
        }

        static List<float> Trace(int seed)
        {
            var h = new HermitLogic(seed);
            var t = new List<float>();
            for (int i = 0; i < 20000; i++)
            {
                if (i == 3000) h.Picked();
                if (i == 3200) h.Disturbed();
                if (i == 5000) h.SetDown(true);
                h.Step(Dt, i % 997 != 0, false);
                t.Add((float)h.Current); t.Add(h.Emerge); t.Add(h.Gait); t.Add(h.Feel); t.Add(h.Course);
            }
            return t;
        }

        [Test]
        public void IsDeterministic()
        {
            Assert.That(Trace(77), Is.EqualTo(Trace(77)));
            Assert.That(Trace(77), Is.Not.EqualTo(Trace(78)));
        }
    }
}
