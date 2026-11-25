using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShoreWetnessTests
    {
        [Test]
        public void Wet_DriesLinearly()
        {
            var w = new ShoreWetness(8, drySeconds: 50f);
            w.Mark(3, 4, 10f);
            Assert.That(w.Weight(3, 4, 10f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(w.Weight(3, 4, 35f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(w.Weight(3, 4, 60f), Is.EqualTo(0f));
            Assert.That(w.Weight(0, 0, 10f), Is.EqualTo(0f), "untouched sand is dry");
            Assert.That(w.AnyWet(59f), Is.True); Assert.That(w.AnyWet(61f), Is.False);
        }

        [Test]
        public void Wet_RestartsOnRewet()
        {
            var w = new ShoreWetness(8, 50f);
            w.Mark(1, 1, 0f); w.Mark(1, 1, 40f);
            Assert.That(w.Weight(1, 1, 60f), Is.EqualTo(0.6f).Within(1e-4f));
        }

        [Test]
        public void WriteR8_MatchesWeights()
        {
            var w = new ShoreWetness(4, 50f);
            w.Mark(2, 1, 0f);
            var dst = new byte[16];
            w.WriteR8(25f, dst);
            Assert.That(dst[1 * 4 + 2], Is.EqualTo(128).Within(1));
            Assert.That(dst[0], Is.EqualTo(0));
        }

        [Test]
        public void MarkUnderWater_MarksWhereWaterTopsTheSand()
        {
            var w = new ShoreWetness(64, 50f, 30f, 6f);
            float Slope(float x, float z) => -(z - 6f) * 0.03f;
            // A 20 cm swash tongue between z 4 and 5, one metre wide; still water elsewhere.
            float Water(float x, float z) => (z >= 4f && z <= 5f && Mathf.Abs(x) < 1f) ? 0.2f : 0f;
            w.SetSandHeights(Slope);
            w.MarkUnderWater(Water, 2f, 11f, 0.03f, 10f);
            Vector2Int T(float x, float z) => ShoreWetness.TexelOf(new Vector2(x, z), 64, 30f, 6f);
            var tongue = T(0f, 4.5f); var sea = T(0f, 8f); var high = T(0f, 3f); var aside = T(5f, 4.5f); var outside = T(0f, 12f);
            Assert.That(w.Weight(tongue.x, tongue.y, 10f), Is.EqualTo(1f), "under the swash tongue");
            Assert.That(w.Weight(sea.x, sea.y, 10f), Is.EqualTo(1f), "below the still waterline the sand is under water");
            Assert.That(w.Weight(high.x, high.y, 10f), Is.EqualTo(0f), "9 cm above the water, dry");
            Assert.That(w.Weight(aside.x, aside.y, 10f), Is.EqualTo(0f), "beside the tongue, dry");
            Assert.That(w.Weight(outside.x, outside.y, 10f), Is.EqualTo(0f), "outside the band nothing is scanned, even 18 cm under water");
        }

        [Test]
        public void MarkUnderWater_FeathersTheEdgeByWaterMargin()
        {
            var w = new ShoreWetness(64, 50f, 30f, 6f);
            float Flat(float x, float z) => 0.10f;   // level sand 10 cm up
            // Water level rises with x: 1 cm per metre, crossing the sand (minus the 3 cm allowance) at x = 0.
            float Water(float x, float z) => 0.07f + 0.01f * x;
            w.SetSandHeights(Flat);
            w.MarkUnderWater(Water, 2f, 11f, 0.03f, 10f);
            Vector2Int T(float x, float z) => ShoreWetness.TexelOf(new Vector2(x, z), 64, 30f, 6f);
            var deep = T(4f, 6f); var edge = T(0f, 6f); var dry = T(-4f, 6f);
            Assert.That(w.Weight(deep.x, deep.y, 10f), Is.EqualTo(1f), "4 cm of water: fully wet");
            Assert.That(w.Weight(edge.x, edge.y, 10f), Is.InRange(0.3f, 0.7f), "at the water's edge, half");
            Assert.That(w.Weight(dry.x, dry.y, 10f), Is.EqualTo(0f), "4 cm above the water: dry");
            w.MarkUnderWater((x, z) => 0.07f, 2f, 11f, 0.03f, 11f);
            Assert.That(w.Weight(deep.x, deep.y, 11f), Is.EqualTo(1f).Within(0.03f), "a weaker pass never dries a wet texel");
        }

        [Test]
        public void MarkUnderWater_ReadsTheSandHeightsOnceAtSetup()
        {
            var w = new ShoreWetness(32, 50f, 30f, 6f);
            int sandCalls = 0;
            w.SetSandHeights((x, z) => { sandCalls++; return -(z - 6f) * 0.03f; });
            Assert.That(sandCalls, Is.EqualTo(32 * 32), "every texel's sand height is tabulated at setup");
            w.MarkUnderWater((x, z) => 0f, 2f, 11f, 0.03f, 1f);
            w.MarkUnderWater((x, z) => 0f, 2f, 11f, 0.03f, 2f);
            Assert.That(sandCalls, Is.EqualTo(32 * 32), "a pass never recomputes the relief");
            var sea = ShoreWetness.TexelOf(new Vector2(0f, 8f), 32, 30f, 6f);
            Assert.That(w.Weight(sea.x, sea.y, 2f), Is.EqualTo(1f), "and still marks from the table");
        }

        [Test]
        public void SandUv_CentreAndCorner()
        {
            Assert.That(ShoreWetness.SandUv(new Vector2(0f, 6f), 30f, 6f), Is.EqualTo(new Vector2(0.5f, 0.5f)));
            Assert.That(ShoreWetness.SandUv(new Vector2(-15f, -9f), 30f, 6f), Is.EqualTo(new Vector2(0f, 0f)));
        }
    }
}
