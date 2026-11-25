using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class NightClockTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void StartsAtZero() => Assert.That(new NightClock().Minutes, Is.EqualTo(0f));

        [Test]
        public void OneMinuteOfTicks_IsOneMinute()
        {
            var c = new NightClock();
            for (var i = 0; i < 3600; i++) c.Tick(Dt);
            Assert.That(c.Minutes, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void ScaleOver120_AsksForAWriteEveryFrameAt60Hz()
        {
            var c = new NightClock();
            c.Restart();
            c.Scale = 150f;   // 2.5 s of night per frame: a step every frame, whatever the rounding
            for (var i = 0; i < 600; i++) Assert.That(c.Tick(Dt), Is.True, "tick " + i);
            Assert.That(c.Minutes, Is.LessThan(NightClock.EndMinutes));
        }

        [Test]
        public void Scale120_OverOneTickOfATenthAdvancesTwoTenthsOfAMinute()
        {
            var c = new NightClock { Scale = 120f };
            c.Tick(0.1f);
            Assert.That(c.Minutes, Is.EqualTo(0.2f).Within(1e-5f));
        }

        [Test]
        public void Tick_SaysWhenAStepIsCrossed()
        {
            var c = new NightClock();
            Assert.That(c.Tick(Dt), Is.True, "the first tick");
            var trues = 0;
            for (var i = 1; i < 3600; i++) if (c.Tick(Dt)) trues++;
            Assert.That(trues, Is.InRange(28, 31), "about one per two seconds");
        }

        [Test]
        public void ALongFrame_AddsAtMostATenthOfASecond()
        {
            var c = new NightClock();
            c.Tick(3600f);
            Assert.That(c.Minutes, Is.EqualTo(NightClock.MaxTickSeconds / 60f).Within(1e-5f));
        }

        [Test]
        public void StopsAtTheEnd_AndStaysForHours()
        {
            var c = new NightClock();
            c.Restart(NightClock.EndMinutes - 0.01f);
            c.Tick(Dt);
            for (var i = 0; i < 100; i++) c.Tick(0.1f);
            Assert.That(c.Minutes, Is.EqualTo(NightClock.EndMinutes));
            for (var i = 0; i < 1000; i++) Assert.That(c.Tick(0.1f), Is.False);
            Assert.That(c.Minutes, Is.EqualTo(NightClock.EndMinutes));
        }

        [Test]
        public void Nudge_ClampsAtBothEnds_AndAsksForAWrite()
        {
            var c = new NightClock();
            c.Tick(Dt);
            c.Nudge(-5f);
            Assert.That(c.Minutes, Is.EqualTo(0f));
            Assert.That(c.Tick(Dt), Is.True);
            c.Nudge(1000f);
            Assert.That(c.Minutes, Is.EqualTo(NightClock.EndMinutes));
            Assert.That(c.Tick(Dt), Is.True, "a nudge asks for a write even at the end");
            Assert.That(c.Tick(Dt), Is.False);
        }

        [Test]
        public void Restart_GoesBackToTheStart()
        {
            var c = new NightClock();
            c.Nudge(20f); c.Tick(Dt);
            c.Restart();
            Assert.That(c.Minutes, Is.EqualTo(0f));
            Assert.That(c.Tick(Dt), Is.True);
        }

        [Test]
        public void Scale_SpeedsTheNight()
        {
            var c = new NightClock { Scale = 10f };
            for (var i = 0; i < 3600; i++) c.Tick(Dt);
            Assert.That(c.Minutes, Is.EqualTo(10f).Within(1e-2f));
        }

        [Test]
        public void NegativeScale_StopsAtZero()
        {
            var c = new NightClock { Scale = -5f };
            c.Restart(0.01f);
            for (var i = 0; i < 600; i++) c.Tick(0.1f);
            Assert.That(c.Minutes, Is.EqualTo(0f));
        }

        [Test]
        public void NaNTick_ChangesNothing()
        {
            var c = new NightClock();
            c.Tick(Dt);
            c.Tick(float.NaN);
            Assert.That(float.IsNaN(c.Minutes), Is.False);
            Assert.That(c.Minutes, Is.EqualTo(Dt / 60f).Within(1e-6f));
        }

        [Test]
        public void NegativeTick_CountsAsZero()
        {
            var c = new NightClock();
            c.Tick(Dt);
            c.Tick(-5f);
            Assert.That(c.Minutes, Is.EqualTo(Dt / 60f).Within(1e-6f));
        }
    }
}
