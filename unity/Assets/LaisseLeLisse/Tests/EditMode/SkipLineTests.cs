using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class SkipLineTests
    {
        [Test]
        public void AlphaAt_RisesHoldsFallsAndIsGone()
        {
            Assert.That(SkipLine.AlphaAt(-1f), Is.EqualTo(0f));
            Assert.That(SkipLine.AlphaAt(0f), Is.EqualTo(0f));
            Assert.That(SkipLine.AlphaAt(0.1f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(SkipLine.AlphaAt(0.2f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(SkipLine.AlphaAt(1.0f), Is.EqualTo(1f));
            Assert.That(SkipLine.AlphaAt(1.6f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(SkipLine.AlphaAt(1.8f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(SkipLine.AlphaAt(2.0f), Is.EqualTo(0f));
            Assert.That(SkipLine.AlphaAt(5f), Is.EqualTo(0f));
            Assert.That(SkipLine.AlphaAt(float.NaN), Is.EqualTo(0f));
        }

        [Test]
        public void Best_IsTheLarger_ClampedToWhatAStoneCanDo()
        {
            Assert.That(SkipLine.Best(3, 5), Is.EqualTo(5));
            Assert.That(SkipLine.Best(6, 5), Is.EqualTo(6));
            Assert.That(SkipLine.Best(-2, -4), Is.EqualTo(0));
            Assert.That(SkipLine.Best(99, 1), Is.EqualTo(12));
        }

        [Test]
        public void AfterThrow_SaysTheNumbers()
        {
            Assert.That(SkipLine.AfterThrow(3, 5, "fr"), Is.EqualTo("Ricochets : 3 · max : 5"));
            Assert.That(SkipLine.AfterThrow(3, 5, "en"), Is.EqualTo("Skips: 3 · max: 5"));
            foreach (var s in new[] { SkipLine.AfterThrow(3, 5, "fr"), SkipLine.AfterThrow(3, 5, "en") })
                Assert.That(s, Does.Not.Contain("{"));
        }
    }
}
