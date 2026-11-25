using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class CoarseHeightGridTests
    {
        [Test]
        public void Grid_InterpolatesBetweenNodesAndClampsOutside()
        {
            var g = new CoarseHeightGrid(-1f, 1f, 2f, 4f, 3, 3);   // nodes at x -1, 0, 1 and z 2, 3, 4
            Assert.That(g.NodeX(1), Is.EqualTo(0f)); Assert.That(g.NodeZ(2), Is.EqualTo(4f));
            g.Set(0, 0, 0f); g.Set(1, 0, 1f); g.Set(0, 1, 2f); g.Set(1, 1, 3f);
            Assert.That(g.Sample(-0.5f, 2.5f), Is.EqualTo(1.5f).Within(1e-5f), "bilinear in the first cell");
            Assert.That(g.Sample(-1f, 2f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(g.Sample(-5f, 0f), Is.EqualTo(0f).Within(1e-5f), "clamped to the nearest node outside");
        }
    }
}
