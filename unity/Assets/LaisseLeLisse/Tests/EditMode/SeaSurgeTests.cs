using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SeaSurgeTests
    {
        // Plan 8c (2026-11-06): the sea comes toward us and goes back as one mass. The whole surface rises
        // and falls; the shore-wave decal dies out at sea and the swell is flattened near the shore.

        [Test]
        public void Level_SpansLowToPeakOverAPeriod()
        {
            float min = 9f, max = -9f;
            for (float t = 0f; t < SeaSurge.PeriodSeconds; t += 0.01f)
            {
                float l = SeaSurge.Level(t, 0.07f);
                min = Mathf.Min(min, l); max = Mathf.Max(max, l);
            }
            Assert.That(max, Is.EqualTo(0.07f).Within(1e-3f), "the peak is the beach's swash height above still water");
            Assert.That(min, Is.EqualTo(-SeaSurge.LowFraction * 0.07f).Within(1e-3f), "the backwash draws the sea a little below still water");
        }

        [Test]
        public void Level_RisesFasterThanItDrains()
        {
            float tMin = 0f, tMax = 0f, min = 9f, max = -9f;
            for (float t = 0f; t < SeaSurge.PeriodSeconds; t += 0.01f)
            {
                float l = SeaSurge.Level(t, 0.07f);
                if (l < min) { min = l; tMin = t; }
                if (l > max) { max = l; tMax = t; }
            }
            float rise = Mathf.Repeat(tMax - tMin, SeaSurge.PeriodSeconds), fall = SeaSurge.PeriodSeconds - rise;
            Assert.That(rise, Is.LessThan(fall * 0.6f), "the uprush is quick, the backwash slow");
        }

        [Test]
        public void Level_IsContinuousAcrossPeriods()
        {
            float before = SeaSurge.Level(SeaSurge.PeriodSeconds - 1e-3f, 0.07f), after = SeaSurge.Level(SeaSurge.PeriodSeconds + 1e-3f, 0.07f);
            Assert.That(Mathf.Abs(after - before), Is.LessThan(1e-3f));
        }
    }
}
