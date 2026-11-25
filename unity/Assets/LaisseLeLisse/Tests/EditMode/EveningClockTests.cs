using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class EveningClockTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void StartsAtMinusTen() => Assert.That(new EveningClock().Minutes, Is.EqualTo(-10f));

        [Test]
        public void OneMinuteOfTicks_IsOneMinute()
        {
            var c = new EveningClock();
            for (var i = 0; i < 3600; i++) c.Tick(Dt);
            Assert.That(c.Minutes, Is.EqualTo(-9f).Within(1e-3f));
        }

        [Test]
        public void Scale120_AsksForAWriteEveryFrameAt60Hz()
        {
            var c = new EveningClock();
            c.Restart();
            c.Scale = 120f;
            for (var i = 0; i < 600; i++) Assert.That(c.Tick(Dt), Is.True, "tick " + i);
            Assert.That(c.Minutes, Is.LessThan(EveningClock.EndMinutes));
        }

        [Test]
        public void Tick_SaysWhenAStepIsCrossed()
        {
            var c = new EveningClock();
            Assert.That(c.Tick(Dt), Is.True, "the first tick");
            var trues = 0;
            for (var i = 1; i < 3600; i++) if (c.Tick(Dt)) trues++;
            Assert.That(trues, Is.InRange(28, 31), "about one per two seconds");
        }

        [Test]
        public void ALongFrame_AddsAtMostATenthOfASecond()
        {
            var c = new EveningClock();
            c.Tick(3600f);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.StartMinutes + EveningClock.MaxTickSeconds / 60f).Within(1e-5f));
        }

        [Test]
        public void StopsAtPlusForty_AndStaysForHours()
        {
            var c = new EveningClock();
            c.Restart(EveningClock.EndMinutes - 0.01f);
            c.Tick(Dt);
            for (var i = 0; i < 100; i++) c.Tick(0.1f);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.EndMinutes));
            for (var i = 0; i < 1000; i++) Assert.That(c.Tick(0.1f), Is.False);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.EndMinutes));
        }

        [Test]
        public void Nudge_ClampsAtBothEnds_AndAsksForAWrite()
        {
            var c = new EveningClock();
            c.Tick(Dt);
            c.Nudge(-5f);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.StartMinutes));
            Assert.That(c.Tick(Dt), Is.True);
            c.Nudge(1000f);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.EndMinutes));
            Assert.That(c.Tick(Dt), Is.True, "a nudge asks for a write even at the end");
            Assert.That(c.Tick(Dt), Is.False);
        }

        [Test]
        public void Restart_GoesBackToTheStart()
        {
            var c = new EveningClock();
            c.Nudge(20f); c.Tick(Dt);
            c.Restart();
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.StartMinutes));
            Assert.That(c.Tick(Dt), Is.True);
        }

        [Test]
        public void Scale_SpeedsTheEvening()
        {
            var c = new EveningClock { Scale = 10f };
            for (var i = 0; i < 3600; i++) c.Tick(Dt);
            Assert.That(c.Minutes, Is.EqualTo(0f).Within(1e-2f));
        }

        [Test]
        public void NegativeScale_StopsAtTheStart()
        {
            var c = new EveningClock { Scale = -5f };
            c.Restart(EveningClock.StartMinutes + 0.01f);
            for (var i = 0; i < 600; i++) c.Tick(0.1f);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.StartMinutes));
        }

        [Test]
        public void NaNTick_ChangesNothing()
        {
            var c = new EveningClock();
            c.Tick(Dt);
            c.Tick(float.NaN);
            Assert.That(float.IsNaN(c.Minutes), Is.False);
            Assert.That(c.Minutes, Is.EqualTo(EveningClock.StartMinutes + Dt / 60f).Within(1e-6f));
        }
    }
}
