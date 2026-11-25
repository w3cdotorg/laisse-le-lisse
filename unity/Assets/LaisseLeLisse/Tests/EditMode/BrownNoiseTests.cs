using System.Linq;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class BrownNoiseTests
    {
        [Test]
        public void Generate_ReturnsRequestedLengthWithinRange()
        {
            var s = BrownNoise.Generate(44100, seed: 3);
            Assert.That(s.Length, Is.EqualTo(44100));
            Assert.That(s.Min(), Is.GreaterThanOrEqualTo(-1f));
            Assert.That(s.Max(), Is.LessThanOrEqualTo(1f));
            Assert.That(s.Max() - s.Min(), Is.GreaterThan(0.1f), "not a flat signal");
        }

        [Test]
        public void Generate_IsDeterministicPerSeed()
        {
            CollectionAssert.AreEqual(BrownNoise.Generate(1000, 7), BrownNoise.Generate(1000, 7));
        }
    }
}
