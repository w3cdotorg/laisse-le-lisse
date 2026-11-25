using System;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class RevealDrawTests
    {
        [Test]
        public void Quartz_HidesNothing()
        {
            foreach (double x in new[] { 0.0, 0.5, 0.999 })
                Assert.That(RevealDraw.Pick(PebbleFamily.Quartz, 0.01f, 0.0, x), Is.EqualTo(PebbleReveal.None), "which " + x);
        }

        [Test]
        public void AboveTheChance_Nothing()
        {
            Assert.That(RevealDraw.Pick(PebbleFamily.Dolerite, 0.01f, 0.08, 0.5), Is.EqualTo(PebbleReveal.None));
            Assert.That(RevealDraw.Pick(PebbleFamily.Dolerite, 0.01f, 0.0799, 0.5), Is.EqualTo(PebbleReveal.QuartzRing));
        }

        [Test]
        public void Pick_WalksTheFamilysWeights()
        {
            Assert.That(RevealDraw.Pick(PebbleFamily.Schiste, 0.01f, 0.0, 0.1), Is.EqualTo(PebbleReveal.QuartzRing));
            Assert.That(RevealDraw.Pick(PebbleFamily.Schiste, 0.01f, 0.0, 0.5), Is.EqualTo(PebbleReveal.Garnets));
            Assert.That(RevealDraw.Pick(PebbleFamily.Schiste, 0.01f, 0.0, 0.8), Is.EqualTo(PebbleReveal.Fossil));
            Assert.That(RevealDraw.Pick(PebbleFamily.Schiste, 0.01f, 0.0, 0.95), Is.EqualTo(PebbleReveal.Hole));
            Assert.That(RevealDraw.Pick(PebbleFamily.Silex, 0.01f, 0.0, 0.25), Is.EqualTo(PebbleReveal.Fossil));
            Assert.That(RevealDraw.Pick(PebbleFamily.Silex, 0.01f, 0.0, 0.75), Is.EqualTo(PebbleReveal.Hole));
        }

        [Test]
        public void AHole_NeedsAThinStone()
        {
            Assert.That(RevealDraw.Pick(PebbleFamily.Silex, RevealDraw.HoleMaxThickness + 0.01f, 0, 0.75), Is.EqualTo(PebbleReveal.Fossil));
            Assert.That(RevealDraw.Pick(PebbleFamily.Schiste, RevealDraw.HoleMaxThickness + 0.01f, 0, 0.95), Is.EqualTo(PebbleReveal.Garnets));
            Assert.That(RevealDraw.Pick(PebbleFamily.Gres, RevealDraw.HoleMaxThickness + 0.01f, 0, 0.95), Is.EqualTo(PebbleReveal.QuartzRing));
            Assert.That(RevealDraw.Pick(PebbleFamily.Silex, RevealDraw.HoleMaxThickness, 0, 0.75), Is.EqualTo(PebbleReveal.Hole), "at the limit it is still thin enough");
        }

        [Test]
        public void EveryFamily_HasWeights_SummingToOneOrZero()
        {
            foreach (PebbleFamily family in Enum.GetValues(typeof(PebbleFamily)))
            {
                var w = RevealDraw.WeightsFor(family);
                Assert.That(w.Length, Is.EqualTo(4), family.ToString());
                float sum = 0f;
                foreach (float x in w) { Assert.That(x, Is.GreaterThanOrEqualTo(0f), family.ToString()); sum += x; }
                Assert.That(sum, Is.EqualTo(1f).Within(1e-5f).Or.EqualTo(0f), family.ToString());
            }
        }

        [Test]
        public void TheStream_IsTheRevealsOwn()
        {
            Assert.That(RevealDraw.Stream(5).NextDouble(), Is.EqualTo(RevealDraw.Stream(5).NextDouble()));
            Assert.That(RevealDraw.Stream(5).NextDouble(), Is.Not.EqualTo(RevealDraw.Stream(6).NextDouble()));
            Assert.That(RevealDraw.Stream(5).NextDouble(), Is.Not.EqualTo(new System.Random(PebbleKernel.MixSeed(5)).NextDouble()), "not version 3's stream");
        }

        [Test]
        public void InsteadOfAHole_IsTheFamilysHeaviestOther()
        {
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Silex), Is.EqualTo(PebbleReveal.Fossil), "silex: the fossil (0.5) over the ring (0)");
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Gres), Is.EqualTo(PebbleReveal.QuartzRing));
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Schiste), Is.EqualTo(PebbleReveal.Garnets));
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Quartz), Is.EqualTo(PebbleReveal.None));
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Quartzite), Is.EqualTo(PebbleReveal.QuartzRing), "a family with no hole: its ring");
        }

        [Test]
        public void ATooThickHole_IsWhatInsteadOfAHoleSays()
        {
            foreach (PebbleFamily family in System.Enum.GetValues(typeof(PebbleFamily)))
            {
                var w = RevealDraw.WeightsFor(family);
                if (w[3] <= 0f) continue;
                double which = 1.0 - 1e-6;   // the last weighted reveal: the hole, for the families that have one
                Assert.That(RevealDraw.Pick(family, 0.01f, 0.0, which), Is.EqualTo(PebbleReveal.Hole), family.ToString());
                Assert.That(RevealDraw.Pick(family, RevealDraw.HoleMaxThickness + 0.01f, 0.0, which), Is.EqualTo(RevealDraw.InsteadOfAHole(family)), family.ToString());
            }
        }
    }
}
