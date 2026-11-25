using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class SmokeTests
    {
        [Test]
        public void TestFrameworkRuns() => Assert.That(1 + 1, Is.EqualTo(2));
    }
}
