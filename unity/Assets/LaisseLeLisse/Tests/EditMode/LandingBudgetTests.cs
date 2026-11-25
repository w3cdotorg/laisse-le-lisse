using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class LandingBudgetTests
    {
        [Test]
        public void Take_AllowsPerFrameThenRefuses()
        {
            var budget = new LandingBudget(2);
            Assert.That(budget.Take(10), Is.True);
            Assert.That(budget.Take(10), Is.True);
            Assert.That(budget.Take(10), Is.False);
            Assert.That(budget.Take(10), Is.False);
        }

        [Test]
        public void Take_ANewFrameRefills()
        {
            var budget = new LandingBudget(1);
            Assert.That(budget.Take(10), Is.True);
            Assert.That(budget.Take(10), Is.False);
            Assert.That(budget.Take(11), Is.True);
            Assert.That(budget.Take(11), Is.False);
        }
    }
}
