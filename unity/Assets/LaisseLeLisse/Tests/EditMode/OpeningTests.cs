using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class OpeningTests
    {
        static void Run(OpeningLogic o, float seconds, bool ready = true) { for (float t = 0f; t < seconds - 1e-4f; t += 1f / 60f) o.Tick(1f / 60f, ready); }

        [Test]
        public void Opening_FadesInAndRampsAmbient()
        {
            var o = new OpeningLogic { ShowTitle = false };
            Assert.That(o.BlackAlpha, Is.EqualTo(1f));
            Run(o, 1.25f); Assert.That(o.BlackAlpha, Is.EqualTo(0.5f).Within(0.05f)); Assert.That(o.Ambient01, Is.EqualTo(0.3125f).Within(0.05f));
            Run(o, 3f); Assert.That(o.BlackAlpha, Is.EqualTo(0f)); Assert.That(o.Ambient01, Is.EqualTo(1f)); Assert.That(o.Done, Is.True);
        }

        [Test]
        public void TitleCard_ShowsThreeSecondsOnFirstLaunchOnly()
        {
            var first = new OpeningLogic { ShowTitle = true };
            Run(first, 1.3f); Assert.That(first.TitleAlpha, Is.GreaterThan(0f), "starts once the black is half gone");
            Run(first, 1.2f); Assert.That(first.TitleAlpha, Is.EqualTo(1f).Within(0.05f)); Assert.That(first.Done, Is.False, "not done while the card is up");
            Run(first, 1.8f); Assert.That(first.TitleAlpha, Is.EqualTo(0f).Within(0.05f)); Assert.That(first.Done, Is.True);   // card: 1.25 s to 4.25 s
            var again = new OpeningLogic { ShowTitle = false };
            Run(again, 6f); Assert.That(again.TitleAlpha, Is.EqualTo(0f));
        }

        [Test]
        public void TitleCard_MarkedShownWhenItStarts()
        {
            var o = new OpeningLogic { ShowTitle = true };
            int starts = 0; for (int i = 0; i < 360; i++) { o.Tick(1f / 60f); if (o.TitleStarted) starts++; }
            Assert.That(starts, Is.EqualTo(1));
        }

        [Test]
        public void Tick_WhileNotReady_StaysBlackAndSilent()
        {
            var o = new OpeningLogic { ShowTitle = true };
            Run(o, 5f, ready: false);
            Assert.That(o.BlackAlpha, Is.EqualTo(1f)); Assert.That(o.Ambient01, Is.EqualTo(0f));
            Assert.That(o.TitleAlpha, Is.EqualTo(0f)); Assert.That(o.TitleStarted, Is.False); Assert.That(o.Done, Is.False);
            Run(o, 1.25f);   // then it runs as before: the clock starts when the beach is ready
            Assert.That(o.BlackAlpha, Is.EqualTo(0.5f).Within(0.05f)); Assert.That(o.Ambient01, Is.EqualTo(0.3125f).Within(0.05f));
            Run(o, 3f); Assert.That(o.BlackAlpha, Is.EqualTo(0f));
        }
    }
}
