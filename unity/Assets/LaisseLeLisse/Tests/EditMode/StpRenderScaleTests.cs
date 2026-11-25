using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class StpRenderScaleTests
    {
        // Plan 19, task 7: the STP comparison app renders -renderLines lines and presents at the window's size.

        [Test]
        public void RenderedSize_IsTheScreenTimesThePercentage()
        {
            Assert.That(StpRenderScale.RenderedSize(1920, 1200, 66.67f), Is.EqualTo(new Vector2Int(1280, 800)));
            Assert.That(StpRenderScale.RenderedSize(1920, 1200, float.NaN), Is.EqualTo(new Vector2Int(1920, 1200)), "off");
            Assert.That(StpRenderScale.RenderedSize(1920, 1200, 100f), Is.EqualTo(new Vector2Int(1920, 1200)));
        }

        [Test]
        public void EightHundredLinesOnTwelveHundredIsTwoThirds()
        {
            Assert.That(StpRenderScale.Percent(new[] { "/app", "-renderLines", "800" }, 1200), Is.EqualTo(66.6667f).Within(0.001f));
        }

        [Test]
        public void EightHundredLinesOnEightHundredIsFull()
        {
            Assert.That(StpRenderScale.Percent(new[] { "-renderLines", "800" }, 800), Is.EqualTo(100f));
        }

        [Test]
        public void TooFewLinesClampToHalf()
        {
            Assert.That(StpRenderScale.Percent(new[] { "-renderLines", "400" }, 1600), Is.EqualTo(50f));
        }

        [Test]
        public void TooManyLinesClampToFull()
        {
            Assert.That(StpRenderScale.Percent(new[] { "-renderLines", "2000" }, 1000), Is.EqualTo(100f));
        }

        [Test]
        public void WithoutTheArgumentThereIsNoPercent()
        {
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "/app", "-smoke", "fps" }, 1200)), Is.True);
            Assert.That(float.IsNaN(StpRenderScale.Percent(null, 1200)), Is.True);
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "-renderLines" }, 1200)), Is.True);   // no value after it
        }

        [Test]
        public void GarbageAndNonsenseGiveNoPercent()
        {
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "-renderLines", "lots" }, 1200)), Is.True);
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "-renderLines", "NaN" }, 1200)), Is.True);
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "-renderLines", "0" }, 1200)), Is.True);
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "-renderLines", "-800" }, 1200)), Is.True);
            Assert.That(float.IsNaN(StpRenderScale.Percent(new[] { "-renderLines", "800" }, 0)), Is.True);
        }

        [Test]
        public void TheArgumentMayRideInsideOneString()
        {
            // `open --args` can hand "fps -renderLines 800" over as one element, as SmokeTest.Args flattens.
            Assert.That(StpRenderScale.Percent(new[] { "/app", "-smoke", "fps -renderLines 800" }, 1200), Is.EqualTo(66.6667f).Within(0.001f));
        }
    }
}
