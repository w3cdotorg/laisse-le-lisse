using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class LieLookTests
    {
        static void Run(LieLook l, int ticks, float dt) { for (int i = 0; i < ticks; i++) l.Tick(dt); }

        [Test]
        public void Turn_ThenTick_ApproachesTheTarget()
        {
            var l = new LieLook();
            l.Turn(new Vector2(100f, 0f), 78f);
            l.Tick(0.18f);
            Assert.Greater(l.Side, 2.7f);
            Assert.Less(l.Side, 3.0f);
            l.Reset(); l.Turn(new Vector2(100f, 0f), 78f);
            Run(l, 100, 0.02f);
            Assert.AreEqual(4.5f, l.Side, 0.01f);
        }

        [Test]
        public void Turn_ClampsToTheLimits()
        {
            var l = new LieLook();
            l.Turn(new Vector2(1e6f, 1e6f), 78f);
            Run(l, 150, 0.02f);
            Assert.AreEqual(118f, 78f + l.Pitch, 0.01f);
            Assert.AreEqual(42f, l.Side, 0.01f);
            l.Reset(); l.Turn(new Vector2(-1e6f, -1e6f), 78f);
            Run(l, 150, 0.02f);
            Assert.AreEqual(58f, 78f + l.Pitch, 0.01f);
            Assert.AreEqual(-42f, l.Side, 0.01f);
        }

        [Test]
        public void Home_ComesBack()
        {
            var l = new LieLook();
            l.Turn(new Vector2(500f, 500f), 78f);
            Run(l, 150, 0.02f);
            l.Home();
            Run(l, 150, 0.02f);
            Assert.Less(Mathf.Abs(l.Pitch), 0.01f);
            Assert.Less(Mathf.Abs(l.Side), 0.01f);
        }

        [Test]
        public void Reset_IsImmediate()
        {
            var l = new LieLook();
            l.Turn(new Vector2(500f, 500f), 78f);
            Run(l, 50, 0.02f);
            l.Reset();
            Assert.AreEqual(0f, l.Pitch);
            Assert.AreEqual(0f, l.Side);
            Run(l, 50, 0.02f);
            Assert.AreEqual(0f, l.Pitch);
            Assert.AreEqual(0f, l.Side);
        }

        [Test]
        public void Turn_NotANumber_IsIgnored()
        {
            var l = new LieLook();
            l.Turn(new Vector2(float.NaN, 0f), 78f);
            l.Turn(new Vector2(0f, float.PositiveInfinity), 78f);
            l.Turn(new Vector2(10f, 10f), float.NaN);
            Run(l, 50, 0.02f);
            Assert.AreEqual(0f, l.Pitch);
            Assert.AreEqual(0f, l.Side);
        }
    }
}
