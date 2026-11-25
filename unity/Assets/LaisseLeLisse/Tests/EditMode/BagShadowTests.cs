using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class BagShadowTests
    {
        // The game's numbers: the camera at rest, and the bag as the builder places it (BeachSceneBuilder: x 0.45, z 1.04).
        static readonly Vector3 Eye = new Vector3(0f, 0.9f, 0f);
        static readonly Bounds Bag = new Bounds(new Vector3(0.45f, 0.06f, 1.04f), new Vector3(0.34f, 0.12f, 0.29f));   // z from 0.895 to 1.185

        [Test]
        public void Hides_ASpotJustBehindTheFarEdge() =>
            Assert.That(BagShadow.Hides(Bag, Eye, new Vector3(0.45f, 0.02f, 1.285f)), Is.True, "10 cm behind the far edge, the bag stands between");

        [Test]
        public void Hides_NotASpotFarBehind() =>
            Assert.That(BagShadow.Hides(Bag, Eye, new Vector3(0.45f, 0.02f, 1.585f)), Is.False, "40 cm behind, the camera looks over the bag");

        [Test]
        public void Hides_NotASpotInFront() =>
            Assert.That(BagShadow.Hides(Bag, Eye, new Vector3(0.45f, 0.02f, 0.795f)), Is.False, "10 cm in front of the near edge");

        [Test]
        public void Hides_NotASpotBeside()
        {
            Assert.That(BagShadow.Hides(Bag, Eye, new Vector3(0.80f, 0.02f, 1.04f)), Is.False, "to its right, at the same z");
            Assert.That(BagShadow.Hides(Bag, Eye, new Vector3(0.10f, 0.02f, 1.04f)), Is.False, "to its left, at the same z");
        }

        [Test]
        public void Hides_APointInside() =>
            Assert.That(BagShadow.Hides(Bag, Eye, new Vector3(0.45f, 0.06f, 1.04f)), Is.True);
    }
}
