using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class Noise3Tests
    {
        static Vector3 RandomPoint(System.Random rng) =>
            new Vector3((float)(rng.NextDouble() * 100 - 50), (float)(rng.NextDouble() * 100 - 50), (float)(rng.NextDouble() * 100 - 50));

        [Test]
        public void Gradient_IsDeterministic()
        {
            var p = new Vector3(0.3f, 0.7f, 1.9f);
            Assert.That(Noise3.Gradient(p, 5), Is.EqualTo(Noise3.Gradient(p, 5)));
            Assert.That(Noise3.Gradient(p, 5), Is.Not.EqualTo(Noise3.Gradient(p, 6)));
        }

        [Test]
        public void Gradient_StaysInRange()
        {
            var rng = new System.Random(1);
            for (int i = 0; i < 10000; i++)
            {
                float n = Noise3.Gradient(RandomPoint(rng), 3);
                Assert.That(n, Is.InRange(-1f, 1f));
            }
        }

        [Test]
        public void Gradient_IsContinuous()
        {
            var rng = new System.Random(2);
            for (int i = 0; i < 1000; i++)
            {
                var p = RandomPoint(rng);
                float a = Noise3.Gradient(p, 3);
                float b = Noise3.Gradient(p + new Vector3(1e-3f, 0f, 0f), 3);
                Assert.That(Mathf.Abs(a - b), Is.LessThan(0.02f), "jump at " + p);
            }
        }

        [Test]
        public void Fbm_ThreeOctavesStaysInRange()
        {
            var rng = new System.Random(3);
            for (int i = 0; i < 10000; i++)
            {
                float n = Noise3.Fbm(RandomPoint(rng), 7, 3);
                Assert.That(n, Is.InRange(-1f, 1f));
            }
        }
    }
}
