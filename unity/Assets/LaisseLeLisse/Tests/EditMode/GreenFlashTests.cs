using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class GreenFlashTests
    {
        [Test]
        public void Tonight_IsOneInForty()
        {
            var n = 0;
            for (var seed = 0; seed < 40000; seed++) if (GreenFlash.Tonight(seed)) n++;
            Assert.That(n, Is.InRange(800, 1200));
        }

        [Test]
        public void Tonight_IsTheSameForTheSameSeed()
        {
            for (var seed = -50; seed < 500; seed++) Assert.That(GreenFlash.Tonight(seed), Is.EqualTo(GreenFlash.Tonight(seed)));
        }

        [Test]
        public void Intensity_IsABumpJustBeforeLastLight()
        {
            var last = SunPath.LastLightMinutes;
            Assert.That(GreenFlash.Intensity(last - 3f / 60f), Is.EqualTo(0f));
            Assert.That(GreenFlash.Intensity(last - 1f / 60f), Is.GreaterThan(0.9f));
            Assert.That(GreenFlash.Intensity(last - 0.5f / 60f), Is.GreaterThan(0.9f));
            Assert.That(GreenFlash.Intensity(last - 1.5f / 60f), Is.GreaterThan(0.9f));
            Assert.That(GreenFlash.Intensity(last + 1f / 60f), Is.EqualTo(0f));
            Assert.That(GreenFlash.Intensity(last), Is.EqualTo(0f));
        }
    }
}
