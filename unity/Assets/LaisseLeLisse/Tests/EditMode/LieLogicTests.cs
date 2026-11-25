using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class LieLogicTests
    {
        static void Run(LieLogic l, int ticks, float dt) { for (int i = 0; i < ticks; i++) l.Tick(dt); }

        [Test]
        public void Starts_Sitting()
        {
            var l = new LieLogic();
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);
            Assert.AreEqual(0f, l.Down01);
        }

        [Test]
        public void Toggle_RefusedWhenNotAllowed()
        {
            var l = new LieLogic();
            Assert.IsFalse(l.Toggle(false));
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);
        }

        [Test]
        public void GoesDown_In3_2Seconds()
        {
            var l = new LieLogic();
            Assert.IsTrue(l.Toggle(true));
            Run(l, 31, 0.1f);
            Assert.AreEqual(LieLogic.Phase.GoingDown, l.Current);
            Run(l, 1, 0.1f);
            Assert.AreEqual(LieLogic.Phase.Lying, l.Current);
            Assert.AreEqual(1f, l.Down01);
        }

        [Test]
        public void GetsUp_In2_4Seconds()
        {
            var l = new LieLogic();
            l.Toggle(true); Run(l, 40, 0.1f);
            Assert.AreEqual(LieLogic.Phase.Lying, l.Current);
            Assert.IsTrue(l.Toggle(false));
            Assert.AreEqual(LieLogic.Phase.GettingUp, l.Current);
            Run(l, 23, 0.1f);
            Assert.AreEqual(LieLogic.Phase.GettingUp, l.Current);
            Run(l, 1, 0.1f);
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);
            Assert.AreEqual(0f, l.Down01);
        }

        [Test]
        public void Down01_IsLinearInTime()
        {
            // the easing is the pose's business: a quarter of the way down in time is a quarter in Down01 (0.5 would not tell an eased value apart)
            var l = new LieLogic();
            l.Toggle(true); Run(l, 8, 0.1f);
            Assert.AreEqual(0.25f, l.Down01, 1e-4f);
        }

        [Test]
        public void OneHugeTick_Arrives()
        {
            var l = new LieLogic();
            l.Toggle(true); l.Tick(100f);
            Assert.AreEqual(LieLogic.Phase.Lying, l.Current);
            Assert.AreEqual(1f, l.Down01);
            l.SitUp(); l.Tick(100f);
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);
            Assert.AreEqual(0f, l.Down01);
        }

        [Test]
        public void Toggle_MidMove_TurnsRoundFromWhereItIs()
        {
            var l = new LieLogic();
            l.Toggle(true); Run(l, 16, 0.1f);
            Assert.AreEqual(0.5f, l.Down01, 1e-4f);
            Assert.IsTrue(l.Toggle(false));
            Assert.AreEqual(LieLogic.Phase.GettingUp, l.Current);
            Assert.AreEqual(0.5f, l.Down01, 1e-4f);
            Run(l, 12, 0.1f);
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);

            // the mirror: on the way up at 0.5, going down again goes from 0.5
            l.Reset(); l.Toggle(true); Run(l, 40, 0.1f); l.Toggle(false); Run(l, 12, 0.1f);
            Assert.AreEqual(0.5f, l.Down01, 1e-4f);
            Assert.IsTrue(l.Toggle(true));
            Assert.AreEqual(LieLogic.Phase.GoingDown, l.Current);
            Assert.AreEqual(0.5f, l.Down01, 1e-4f);
            // going down there, Toggle(false) turns round again; on the way up Toggle(false) is refused and keeps getting up
            Assert.IsTrue(l.Toggle(false));
            Assert.AreEqual(LieLogic.Phase.GettingUp, l.Current);
            Assert.IsFalse(l.Toggle(false));
            Assert.AreEqual(LieLogic.Phase.GettingUp, l.Current);
        }

        [Test]
        public void SitUp_FromSitting_IsNothing()
        {
            var l = new LieLogic();
            Assert.IsFalse(l.SitUp());
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);
        }

        [Test]
        public void Tick_IgnoresBadDt()
        {
            var l = new LieLogic();
            l.Toggle(true);
            l.Tick(0f); l.Tick(-1f); l.Tick(float.NaN);
            Assert.AreEqual(0f, l.Down01);
            Assert.AreEqual(LieLogic.Phase.GoingDown, l.Current);
        }

        [Test]
        public void Reset_Sits()
        {
            var l = new LieLogic();
            l.Toggle(true); Run(l, 10, 0.1f);
            l.Reset();
            Assert.AreEqual(LieLogic.Phase.Sitting, l.Current);
            Assert.AreEqual(0f, l.Down01);
        }
    }
}
