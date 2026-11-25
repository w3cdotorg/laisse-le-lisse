using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class FrameStatsTests
    {
        [Test]
        public void Summarize_EmptyWindowIsZeros()
        {
            var s = FrameStats.Summarize(new float[0]);
            Assert.That(s.Frames, Is.EqualTo(0));
            Assert.That(s.AverageFps, Is.EqualTo(0f));
            Assert.That(s.OnePercentLowFps, Is.EqualTo(0f));
        }

        [Test]
        public void Summarize_ConstantSixtyFps()
        {
            var times = Enumerable.Repeat(16.6667f, 600).ToArray();
            var s = FrameStats.Summarize(times);
            Assert.That(s.AverageFps, Is.EqualTo(60f).Within(0.1f));
            Assert.That(s.OnePercentLowFps, Is.EqualTo(60f).Within(0.1f));
        }

        [Test]
        public void Summarize_OnePercentLowUsesP99FrameTime()
        {
            var times = Enumerable.Repeat(10f, 99).Concat(new[] { 50f }).ToArray();
            var s = FrameStats.Summarize(times);
            Assert.That(s.P99FrameMs, Is.EqualTo(50f).Within(0.01f));
            Assert.That(s.OnePercentLowFps, Is.EqualTo(20f).Within(0.01f));
        }

        [Test]
        public void Summarize_ExcludesSuspendedFramesFromTheMean()
        {
            var times = Enumerable.Repeat(10f, 100).Concat(new[] { 22000f }).ToArray();
            var s = FrameStats.Summarize(times);
            Assert.That(s.SuspendedFrames, Is.EqualTo(1));
            Assert.That(s.Frames, Is.EqualTo(100));
            Assert.That(s.AverageFps, Is.EqualTo(100f).Within(0.1f));
            Assert.That(s.OnePercentLowFps, Is.EqualTo(100f).Within(0.1f));
        }

        [Test]
        public void Summarize_MaxFrameMsIsTheLongestRenderedFrame()
        {
            var times = Enumerable.Repeat(10f, 99).Concat(new[] { 50f }).ToArray();
            Assert.That(FrameStats.Summarize(times).MaxFrameMs, Is.EqualTo(50f).Within(0.01f));
        }

        [Test]
        public void Summarize_MaxFrameMsIgnoresSuspendedFrames()
        {
            var times = Enumerable.Repeat(10f, 100).Concat(new[] { 22000f, 30f }).ToArray();
            var s = FrameStats.Summarize(times);
            Assert.That(s.SuspendedFrames, Is.EqualTo(1));
            Assert.That(s.MaxFrameMs, Is.EqualTo(30f).Within(0.01f));
        }

        [Test]
        public void ToJson_ReportsAppliedScaleAndSuspendedFrames()
        {
            var w = FrameStats.Summarize(new[] { 10f, 22000f });
            var json = FrameStats.ToJson(new[] { w }, "Some GPU", 2560, 1664, 0.75f, 0.74f, "HDRP", "{}");
            StringAssert.Contains("\"appliedRenderScale\":0.74", json);
            StringAssert.Contains("\"suspendedFrames\":1", json);
        }

        [Test]
        public void Mean_EmptyIsZero()
        {
            Assert.That(FrameStats.Mean(new float[0]), Is.EqualTo(0f));
        }

        [Test]
        public void Mean_Averages()
        {
            Assert.That(FrameStats.Mean(new[] { 10f, 20f, 30f }), Is.EqualTo(20f).Within(0.001f));
        }

        [Test]
        public void ToJson_ContainsStateAndGpuCpu()
        {
            var w = FrameStats.Summarize(new[] { 10f, 10f });
            w.AvgGpuMs = 8.5f;
            w.AvgCpuMs = 4.25f;
            var json = FrameStats.ToJson(new[] { w }, "Some GPU", 2560, 1664, 1f, 1f, "HDRP", "{\"water\":true}");
            StringAssert.Contains("\"state\":{\"water\":true}", json);
            StringAssert.Contains("\"avgGpuMs\":8.5", json);
            StringAssert.Contains("\"avgCpuMs\":4.25", json);
        }

        [Test]
        public void FrameStatsWriter_SecondWriteReplacesTheFile()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lll-" + Guid.NewGuid());
            var path = Path.Combine(dir, "stats.json");
            FrameStats.WriteAtomic(path, "{\"n\":1}");
            FrameStats.WriteAtomic(path, "{\"n\":2}");
            Assert.That(File.ReadAllText(path), Is.EqualTo("{\"n\":2}"));
            Assert.That(Directory.GetFiles(dir).Length, Is.EqualTo(1));
            Directory.Delete(dir, true);
        }

        [Test]
        public void FrameStatsWriter_CreatesDirectoryAndWritesAtomically()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lll-" + Guid.NewGuid());
            var path = Path.Combine(dir, "sub", "stats.json");
            FrameStats.WriteAtomic(path, "{\"ok\":true}");
            Assert.That(File.ReadAllText(path), Is.EqualTo("{\"ok\":true}"));
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(path)).Length, Is.EqualTo(1), "no temp file left");
            Directory.Delete(dir, true);
        }

        [Test]
        public void ToJson_ContainsMetadataAndWindows()
        {
            var json = FrameStats.ToJson(new[] { FrameStats.Summarize(new[] { 16.6667f }) }, "Some GPU", 2560, 1664, 0.75f, 0.75f, "HDRP", "{}");
            StringAssert.Contains("\"device\":\"Some GPU\"", json);
            StringAssert.Contains("\"renderScale\":0.75", json);
            StringAssert.Contains("\"windows\":[", json);
        }
    }
}
