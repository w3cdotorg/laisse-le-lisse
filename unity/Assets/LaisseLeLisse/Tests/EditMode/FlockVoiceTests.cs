using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FlockVoiceTests
    {
        const float Dt = 1f / 60f;

        static FlockLogic.Bird Bird(float x, float z, FlockLogic.Act act)
            => new FlockLogic.Bird { Position = new Vector3(x, act == FlockLogic.Act.Fly ? 1f : 0f, z), Act = act };

        static List<FlockLogic.Bird> Grounded(int n = 5)
        {
            var l = new List<FlockLogic.Bird>();
            for (int i = 0; i < n; i++) l.Add(Bird(-1f + 0.5f * i, 6f + 0.3f * i, FlockLogic.Act.Run));
            return l;
        }

        struct Heard { public float T; public FlockVoice.Call Call; }

        static List<Heard> Run(FlockVoice v, List<FlockLogic.Bird> birds, float seconds, float from = 0f)
        {
            var heard = new List<Heard>();
            var buf = new FlockVoice.Call[4];
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int s = 0; s < steps; s++)
            {
                int n = v.Step(Dt, birds, buf);
                for (int i = 0; i < n; i++) heard.Add(new Heard { T = from + (s + 1) * Dt, Call = buf[i] });
            }
            return heard;
        }

        [Test]
        public void GainDbAt_Values()
        {
            Assert.AreEqual(-20f, FlockVoice.GainDbAt(4f), 1e-4f);
            Assert.AreEqual(-26.02f, FlockVoice.GainDbAt(8f), 0.01f);
            Assert.AreEqual(-20f, FlockVoice.GainDbAt(2f), 1e-4f);
            Assert.AreEqual(-20f, FlockVoice.GainDbAt(0f), 1e-4f);
        }

        [Test]
        public void PanOf_LeftRightCentre()
        {
            Assert.AreEqual(0f, FlockVoice.PanOf(new Vector3(0f, 0f, 8f)), 1e-4f);
            Assert.Less(FlockVoice.PanOf(new Vector3(-2f, 0f, 8f)), 0f);
            Assert.Greater(FlockVoice.PanOf(new Vector3(2f, 0f, 8f)), 0f);
            Assert.AreEqual(0.8f, FlockVoice.PanOf(new Vector3(50f, 0f, 8f)), 1e-4f);
            Assert.AreEqual(-0.8f, FlockVoice.PanOf(new Vector3(-50f, 0f, 8f)), 1e-4f);
            float edge = 8f * Mathf.Tan(36.8f * Mathf.Deg2Rad);
            Assert.AreEqual(0.8f, FlockVoice.PanOf(new Vector3(edge, 0f, 8f)), 1e-3f);
            Assert.AreEqual(0.4f, FlockVoice.PanOf(new Vector3(edge / 2f, 0f, 8f)), 1e-3f);
        }

        [Test]
        public void CutoffAt_Floors()
        {
            Assert.AreEqual(9000f - 400f * 5f, FlockVoice.CutoffAt(5f), 1e-2f);
            Assert.AreEqual(3000f, FlockVoice.CutoffAt(20f), 1e-2f);
            Assert.AreEqual(3000f, FlockVoice.CutoffAt(100f), 1e-2f);
        }

        [Test]
        public void OnTheGround_CallsEvery2p5To8Seconds()
        {
            var v = new FlockVoice(7, 6, 1);
            var heard = Run(v, Grounded(), 600f);
            var firsts = new List<float>();
            int pairs = 0;
            for (int i = 0; i < heard.Count; i++)
            {
                Assert.IsFalse(heard[i].Call.Flush);
                if (i > 0 && heard[i].T - heard[i - 1].T < 0.5f)
                {
                    float gap = heard[i].T - heard[i - 1].T;
                    Assert.That(gap, Is.InRange(0.15f - 0.03f, 0.35f + 0.03f));
                    Assert.AreNotEqual(heard[i - 1].Call.Bird, heard[i].Call.Bird, "a pair is two birds");
                    pairs++;
                }
                else firsts.Add(heard[i].T);
            }
            Assert.Greater(firsts.Count, 60);
            for (int i = 1; i < firsts.Count; i++) Assert.That(firsts[i] - firsts[i - 1], Is.InRange(2.5f - 0.03f, 8.5f), "gap " + i);
            float share = pairs / (float)firsts.Count;
            Assert.That(share, Is.InRange(0.12f, 0.40f), "about a quarter");
        }

        [Test]
        public void CallsAreHeardFromWhereTheBirdIs()
        {
            var v = new FlockVoice(3, 6, 1);
            var all = Run(v, Grounded(), 120f);
            Assert.Greater(all.Count, 10);
            foreach (var h in all)
            {
                var b = Grounded()[h.Call.Bird];
                float d = b.Position.magnitude;
                Assert.That(h.Call.GainDb, Is.InRange(FlockVoice.GainDbAt(d) - 4f - 1e-3f, FlockVoice.GainDbAt(d) + 1e-3f));
                Assert.AreEqual(FlockVoice.PanOf(b.Position), h.Call.Pan, 1e-4f);
                Assert.AreEqual(FlockVoice.CutoffAt(d), h.Call.CutoffHz, 1e-2f);
                Assert.That(h.Call.Pitch, Is.InRange(0.95f, 1.05f));
                Assert.That(h.Call.Clip, Is.InRange(0, 5));
            }
        }

        [Test]
        public void NeverTheSameClipTwice()
        {
            var v = new FlockVoice(11, 6, 1);
            var heard = Run(v, Grounded(), 600f);
            Assert.Greater(heard.Count, 50);
            for (int i = 1; i < heard.Count; i++) Assert.AreNotEqual(heard[i - 1].Call.Clip, heard[i].Call.Clip, "call " + i);
        }

        [Test]
        public void TakeOff_FlushThenCalls()
        {
            var v = new FlockVoice(5, 6, 1);
            var birds = Grounded();
            var quiet = Run(v, birds, 0.5f);   // the first call is not due that early (at least 2.5 s)
            Assert.AreEqual(0, quiet.Count);
            birds[1] = Bird(-0.5f, 6.3f, FlockLogic.Act.Fly);
            birds[3] = Bird(0.5f, 6.9f, FlockLogic.Act.Fly);
            var heard = Run(v, birds, 7f);
            Assert.GreaterOrEqual(heard.Count, 2);
            Assert.IsTrue(heard[0].Call.Flush, "the flush comes first");
            Assert.LessOrEqual(heard[0].T, Dt * 1.5f, "at once");
            int singles = 0;
            for (int i = 1; i < heard.Count; i++)
            {
                Assert.IsFalse(heard[i].Call.Flush);
                Assert.That(heard[i].T, Is.InRange(0.1f - 0.03f, 0.5f), "the singles follow within 0.5 s (the ground is quiet for 6 s)");
                singles++;
            }
            Assert.That(singles, Is.InRange(1, 2));
        }

        [Test]
        public void TakeOff_OneBirdAlone_IsNoFlush()
        {
            var v = new FlockVoice(5, 6, 1);
            var birds = Grounded();
            Run(v, birds, 0.5f);
            birds[2] = Bird(0f, 6.6f, FlockLogic.Act.Fly);
            foreach (var h in Run(v, birds, 60f)) Assert.IsFalse(h.Call.Flush);
        }

        [Test]
        public void AfterLeaving_Silent()
        {
            var v = new FlockVoice(5, 6, 1);
            var birds = Grounded();
            Run(v, birds, 1f);
            for (int i = 0; i < birds.Count; i++) birds[i] = Bird(birds[i].Position.x, birds[i].Position.z, FlockLogic.Act.Fly);
            Run(v, birds, 2f);   // the flush and its singles
            for (int i = 0; i < birds.Count; i++) birds[i] = Bird(birds[i].Position.x, birds[i].Position.z, FlockLogic.Act.Away);
            Assert.AreEqual(0, Run(v, birds, 300f).Count);
            for (int i = 0; i < birds.Count; i++) birds[i] = Bird(birds[i].Position.x, birds[i].Position.z, FlockLogic.Act.Gone);
            Assert.AreEqual(0, Run(v, birds, 300f).Count);
        }

        [Test]
        public void NoClips_Silent()
        {
            var v = new FlockVoice(5, 0, 0);
            var birds = Grounded();
            Assert.AreEqual(0, Run(v, birds, 300f).Count);
            birds[0] = Bird(0f, 6f, FlockLogic.Act.Fly); birds[1] = Bird(1f, 6f, FlockLogic.Act.Fly);
            Assert.AreEqual(0, Run(v, birds, 60f).Count);
        }

        [Test]
        public void OnlyFlushClips_TheGroundStaysSilent_ButTheFlushIsHeard()
        {
            var v = new FlockVoice(5, 0, 1);
            var birds = Grounded();
            Assert.AreEqual(0, Run(v, birds, 60f).Count);
            birds[0] = Bird(0f, 6f, FlockLogic.Act.Fly); birds[1] = Bird(1f, 6f, FlockLogic.Act.Fly);
            var heard = Run(v, birds, 10f);
            Assert.AreEqual(1, heard.Count);
            Assert.IsTrue(heard[0].Call.Flush);
        }

        [Test]
        public void IsDeterministic()
        {
            var a = Run(new FlockVoice(9, 6, 1), Grounded(), 200f);
            var b = Run(new FlockVoice(9, 6, 1), Grounded(), 200f);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].T, b[i].T);
                Assert.AreEqual(a[i].Call.Clip, b[i].Call.Clip);
                Assert.AreEqual(a[i].Call.GainDb, b[i].Call.GainDb);
                Assert.AreEqual(a[i].Call.Bird, b[i].Call.Bird);
            }
        }
    }
}
