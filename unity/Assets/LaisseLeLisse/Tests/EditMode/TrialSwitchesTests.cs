using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class TrialSwitchesTests
    {
        // Plan 26 (2026-11-25): the ladder's steps and the switches that make them. The camera tests use a camera made here:
        // the point is that Set then Clear leaves the camera's own settings as found, not that HDRP renders anything.

        readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
            made.Clear();
        }

        HDAdditionalCameraData NewCamera(bool custom)
        {
            var go = new GameObject("TrialCamera");
            made.Add(go);
            go.AddComponent<Camera>();
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.customRenderingSettings = custom;
            return hd;
        }

        static void AssertSame(HDAdditionalCameraData hd, bool custom, FrameSettingsOverrideMask mask, FrameSettings settings)
        {
            Assert.That(hd.customRenderingSettings, Is.EqualTo(custom));
            Assert.That(hd.renderingPathCustomFrameSettingsOverrideMask.mask == mask.mask, Is.True, "the mask is as found");
            Assert.That(hd.renderingPathCustomFrameSettings == settings, Is.True, "the settings are as found");
        }

        [Test]
        public void Steps_AreAllThenOneNoPerSwitchThenBareThenHalfLines()
        {
            var names = new List<string>();
            foreach (var s in TrialLadder.Steps) names.Add(s.Name);
            var expected = new List<string> { "all" };
            foreach (var s in System.Enum.GetValues(typeof(TrialSwitch))) expected.Add("no" + s);
            expected.Add("bare");
            expected.Add("halfLines");
            Assert.That(names, Is.EqualTo(expected));
            Assert.That(names[1], Is.EqualTo("noSea"));
            Assert.That(names.Count, Is.EqualTo(11 + 3));

            var steps = TrialLadder.Steps;
            Assert.That(steps[0].Off, Is.Empty);
            Assert.That(steps[1].Off, Is.EqualTo(new[] { TrialSwitch.Sea }));
            Assert.That(steps[steps.Count - 2].Off.Length, Is.EqualTo(11), "bare has every switch off");
            Assert.That(steps[steps.Count - 1].Off, Is.Empty, "halfLines turns nothing off");
            for (int i = 0; i < steps.Count - 1; i++) Assert.That(steps[i].LinesScale, Is.EqualTo(1f), steps[i].Name);
            Assert.That(steps[steps.Count - 1].LinesScale, Is.EqualTo(0.5f));
        }

        [Test]
        public void EverySwitchHasFields_AndNoFieldBelongsToTwoSwitches()
        {
            var seen = new HashSet<FrameSettingsField>();
            foreach (TrialSwitch s in System.Enum.GetValues(typeof(TrialSwitch)))
            {
                var fields = TrialSwitches.FieldsOf(s);
                Assert.That(fields.Length, Is.GreaterThan(0), s.ToString());
                foreach (var f in fields) Assert.That(seen.Add(f), Is.True, $"{f} is in two switches");
            }
        }

        [Test]
        public void Line_IsOneDecimalWithInvariantCulture()
        {
            var sum = new FrameSummary { AverageFps = 31.24f, OnePercentLowFps = 24f, P99FrameMs = 41.66f, MaxFrameMs = 55f, AvgCpuMs = 6.1f };
            var step = new TrialLadder.Step { Name = "noSea", Off = new[] { TrialSwitch.Sea }, LinesScale = 1f };
            var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                Assert.That(TrialLadder.Line(step, sum, 960, 540),
                    Is.EqualTo("step=noSea avgFps=31.2 onePercentLow=24.0 p99ms=41.7 maxMs=55.0 cpuMs=6.1 rendered=960x540"));
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = saved; }
        }

        [Test]
        public void Verdict_NamesTheSingleSwitchWithTheShortestFrame()
        {
            var names = new[] { "all", "noSea", "noBloom", "bare", "halfLines" };
            var ms = new[] { 32.0f, 27.8f, 31.0f, 9.8f, 14.1f };
            Assert.That(TrialLadder.Verdict(names, ms), Is.EqualTo("costliest=noSea savesMs=4.2 bareMs=9.8 allMs=32.0 halfLinesMs=14.1"));
        }

        [Test]
        public void Verdict_IgnoresBareAndHalfLinesWhenLookingForTheCostliest()
        {
            // "bare" has the shortest frame of all, but it is not one switch.
            var v = TrialLadder.Verdict(new[] { "all", "noSea", "bare" }, new[] { 20f, 18f, 5f });
            Assert.That(v, Does.StartWith("costliest=noSea savesMs=2.0"));
        }

        [Test]
        public void Verdict_SaysNoneWhenNoSingleStepSavesHalfAMillisecond()
        {
            var v = TrialLadder.Verdict(new[] { "all", "noSea", "noBloom" }, new[] { 16.6f, 16.3f, 16.5f });
            Assert.That(v, Is.EqualTo("costliest=none allMs=16.6"));
        }

        [Test]
        public void Verdict_OmitsWhatIsMissing()
        {
            Assert.That(TrialLadder.Verdict(new[] { "noSea", "bare" }, new[] { 10f, 5f }), Is.EqualTo("costliest=none bareMs=5.0"), "no all step: no saving can be told");
            Assert.That(TrialLadder.Verdict(new string[0], new float[0]), Is.EqualTo("costliest=none"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SetThenClear_LeavesTheCameraAsFound(bool beganCustom)
        {
            var hd = NewCamera(beganCustom);
            var mask = hd.renderingPathCustomFrameSettingsOverrideMask;
            var settings = hd.renderingPathCustomFrameSettings;
            var sw = new TrialSwitches(hd);
            foreach (TrialSwitch s in System.Enum.GetValues(typeof(TrialSwitch))) sw.Set(s, true);

            Assert.That(hd.customRenderingSettings, Is.True);
            foreach (TrialSwitch s in System.Enum.GetValues(typeof(TrialSwitch)))
                foreach (var f in TrialSwitches.FieldsOf(s))
                {
                    Assert.That(hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f], Is.True, f.ToString());
                    Assert.That(hd.renderingPathCustomFrameSettings.IsEnabled(f), Is.False, f.ToString());
                }

            sw.Clear();
            AssertSame(hd, beganCustom, mask, settings);
            Assert.That(sw.OffList, Is.EqualTo("none"));
        }

        [Test]
        public void SetThenClear_PutsBackAMaskBitAndValueThatWereAlreadySet()
        {
            var hd = NewCamera(true);
            hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Bloom] = true;
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.Bloom, true);
            hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.SSAO, false);
            var mask = hd.renderingPathCustomFrameSettingsOverrideMask;
            var settings = hd.renderingPathCustomFrameSettings;
            var sw = new TrialSwitches(hd);

            sw.Set(TrialSwitch.Bloom, true);
            sw.Set(TrialSwitch.Occlusion, true);
            Assert.That(hd.renderingPathCustomFrameSettings.IsEnabled(FrameSettingsField.Bloom), Is.False);
            sw.Set(TrialSwitch.Bloom, false);
            Assert.That(hd.renderingPathCustomFrameSettings.IsEnabled(FrameSettingsField.Bloom), Is.True, "the value it found");
            Assert.That(hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Bloom], Is.True, "the bit it found");

            sw.Clear();
            AssertSame(hd, true, mask, settings);
        }

        [Test]
        public void TwoSwitchesOff_OneOnAgain_LeavesTheOtherOff()
        {
            var hd = NewCamera(false);
            var sw = new TrialSwitches(hd);
            sw.Set(TrialSwitch.Sea, true);
            sw.Set(TrialSwitch.Bloom, true);
            Assert.That(sw.OffList, Is.EqualTo("Sea,Bloom"));
            sw.Set(TrialSwitch.Sea, false);

            Assert.That(sw.IsOff(TrialSwitch.Sea), Is.False);
            Assert.That(sw.IsOff(TrialSwitch.Bloom), Is.True);
            Assert.That(sw.OffList, Is.EqualTo("Bloom"));
            Assert.That(hd.renderingPathCustomFrameSettings.IsEnabled(FrameSettingsField.Bloom), Is.False);
            Assert.That(hd.customRenderingSettings, Is.True, "still needed by the switch that is off");
        }

        [Test]
        public void OffList_IsInEnumOrderWhateverTheOrderOfSetting()
        {
            var sw = new TrialSwitches(NewCamera(false));
            Assert.That(sw.OffList, Is.EqualTo("none"));
            sw.Set(TrialSwitch.Postprocess, true);
            sw.Set(TrialSwitch.Sea, true);
            Assert.That(sw.OffList, Is.EqualTo("Sea,Postprocess"));
        }
    }
}
