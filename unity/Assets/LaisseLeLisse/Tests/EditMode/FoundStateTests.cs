using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FoundStateTests
    {
        [Test]
        public void Polish_ThirtySecondsSaturates()
        {
            var s = new FoundState();
            s.Polish(30f);
            Assert.That(s.Smoothness, Is.GreaterThanOrEqualTo(0.95f));
        }

        [Test]
        public void Polish_NeverDecreasesAndLastStrokesBarelyMove()
        {
            var s = new FoundState();
            float previous = 0f, at59 = 0f;
            for (int second = 1; second <= 60; second++)
            {
                s.Polish(1f);
                Assert.That(s.Smoothness, Is.GreaterThanOrEqualTo(previous));
                previous = s.Smoothness;
                if (second == 59) at59 = s.Smoothness;
            }
            Assert.That(s.Smoothness - at59, Is.LessThan(0.005f));
            Assert.That(s.Smoothness, Is.LessThanOrEqualTo(1f));
        }

        [Test]
        public void Polish_IgnoresNegativeOrNaN()
        {
            var s = new FoundState { Smoothness = 0.5f };
            s.Polish(-3f);
            s.Polish(float.NaN);
            Assert.That(s.Smoothness, Is.EqualTo(0.5f));
        }

        [Test]
        public void WetMask_PaintThenDry()
        {
            var m = new WetMask(64);
            m.Paint(new Vector2(0.5f, 0.5f), 0.1f, 0f);
            Assert.That(m.Weight(32, 32, 0f), Is.EqualTo(1f));
            Assert.That(m.AnyWet(0f), Is.True);
            Assert.That(m.Weight(32, 32, 37.5f), Is.EqualTo(0.5f).Within(0.02f));
            Assert.That(m.Weight(32, 32, 75f), Is.EqualTo(0f));
            Assert.That(m.AnyWet(75f), Is.False);
        }

        [Test]
        public void WetMask_EdgeFallsOff()
        {
            var m = new WetMask(64);
            m.Paint(new Vector2(0.5f, 0.5f), 0.1f, 0f);
            // Texel 37 is 0.086 from the centre: inside the disc (0.1), past the full-weight core (0.06).
            float w = m.Weight(37, 32, 0f);
            Assert.That(w, Is.GreaterThan(0f).And.LessThan(1f));
        }

        [Test]
        public void WetMask_PaintWrapsHorizontally()
        {
            var m = new WetMask(64);
            m.Paint(new Vector2(0.02f, 0.5f), 0.1f, 0f);
            Assert.That(m.Weight(63, 32, 0f), Is.GreaterThan(0.5f));
        }

        [Test]
        public void WetMask_WriteR8MatchesWeight()
        {
            var m = new WetMask(64);
            m.Paint(new Vector2(0.5f, 0.5f), 0.1f, 0f);
            var bytes = new byte[64 * 64];
            m.WriteR8(0f, bytes);
            Assert.That(bytes[32 * 64 + 32], Is.EqualTo(255));
            Assert.That(bytes[0], Is.EqualTo(0));
            Assert.That(bytes[5 * 64 + 60], Is.EqualTo(0));
        }

        static int WetCount(WetMask m, float now) { int n = 0; for (int y = 0; y < m.Size; y++) for (int x = 0; x < m.Size; x++) if (m.Weight(x, y, now) > 0.5f) n++; return n; }

        /// <summary>Fraction of the sphere's area wet (weight > 0.5), each texel weighted by cos(latitude).</summary>
        static float WetFractionOfSphere(WetMask m, float now)
        {
            double wet = 0, total = 0;
            for (int y = 0; y < m.Size; y++)
            {
                float lat = ((y + 0.5f) / m.Size - 0.5f) * Mathf.PI; float w = Mathf.Cos(lat);
                for (int x = 0; x < m.Size; x++) { total += w; if (m.Weight(x, y, now) > 0.5f) wet += w; }
            }
            return total > 0 ? (float)(wet / total) : 0f;
        }

        [Test]
        public void PaintDirection_SameAreaAtPoleAndEquator()
        {
            var pole = new WetMask(128); pole.PaintDirection(Vector3.up, 0.6f, 0f);
            var equator = new WetMask(128); equator.PaintDirection(Vector3.forward, 0.6f, 0f);
            int np = WetCount(pole, 0f), ne = WetCount(equator, 0f);
            Assert.That(np, Is.GreaterThan(0)); Assert.That(ne, Is.GreaterThan(0));
            // UV texels are not equal areas (the poles are stretched): compare the fraction of the sphere's area instead.
            Assert.That(WetFractionOfSphere(pole, 0f), Is.EqualTo(WetFractionOfSphere(equator, 0f)).Within(0.25f * WetFractionOfSphere(equator, 0f)));
            // Weight > 0.5 is reached where cos(angle) > (cos 0.6 + cos 0.36) / 2: a cap of that half-weight radius.
            float halfWeightRadius = Mathf.Acos((Mathf.Cos(0.6f) + Mathf.Cos(0.36f)) / 2f);
            Assert.That(WetFractionOfSphere(equator, 0f), Is.EqualTo((1f - Mathf.Cos(halfWeightRadius)) / 2f).Within(0.006f), "a cap of the half-weight radius");
            Assert.That(equator.Weight(3 * equator.Size / 4, equator.Size / 2, 0f), Is.EqualTo(1f).Within(1e-3f), "the contact texel (+z: u = 0.75) is fully wet");
            Assert.That(equator.Weight(equator.Size / 4, equator.Size / 2, 0f), Is.EqualTo(0f), "the antipode (-z: u = 0.25) stays dry");
        }
    }
}
