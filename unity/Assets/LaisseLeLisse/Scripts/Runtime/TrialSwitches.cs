using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>The things that may cost on a slow GPU, each one turned off as a whole (plan 26).</summary>
    public enum TrialSwitch { Sea, Volumetrics, Antialiasing, DepthOfField, Shadows, Skin, Decals, Reflections, Occlusion, Bloom, Postprocess }

    /// <summary>
    /// Turns the trial's switches off through the camera's own custom frame settings: one mechanism for all of them, and
    /// nothing the dresser rewrites every two seconds (volumes, quality, lights) can undo it, because a frame setting
    /// that is disabled on the camera wins over the volume. It remembers, the first time a field is touched, the
    /// field's override-mask bit and its value, so that switching back, or <see cref="Clear"/>, restores exactly what was
    /// found, not a guess at HDRP's defaults.
    /// </summary>
    public sealed class TrialSwitches
    {
        struct Found { public bool MaskBit, Value; }

        readonly HDAdditionalCameraData camera;
        readonly bool foundCustomSettings;
        readonly Dictionary<FrameSettingsField, Found> found = new Dictionary<FrameSettingsField, Found>();
        readonly HashSet<TrialSwitch> off = new HashSet<TrialSwitch>();

        public TrialSwitches(HDAdditionalCameraData camera)
        {
            this.camera = camera ?? throw new ArgumentNullException(nameof(camera));
            foundCustomSettings = camera.customRenderingSettings;
        }

        public static FrameSettingsField[] FieldsOf(TrialSwitch s)
        {
            switch (s)
            {
                case TrialSwitch.Sea: return new[] { FrameSettingsField.Water };
                case TrialSwitch.Volumetrics: return new[] { FrameSettingsField.Volumetrics, FrameSettingsField.ReprojectionForVolumetrics };
                case TrialSwitch.Antialiasing: return new[] { FrameSettingsField.Antialiasing };
                case TrialSwitch.DepthOfField: return new[] { FrameSettingsField.DepthOfField };
                case TrialSwitch.Shadows: return new[] { FrameSettingsField.ShadowMaps, FrameSettingsField.ContactShadows, FrameSettingsField.ScreenSpaceShadows };
                case TrialSwitch.Skin: return new[] { FrameSettingsField.SubsurfaceScattering, FrameSettingsField.Transmission };
                case TrialSwitch.Decals: return new[] { FrameSettingsField.Decals };
                case TrialSwitch.Reflections: return new[] { FrameSettingsField.SSR };
                case TrialSwitch.Occlusion: return new[] { FrameSettingsField.SSAO };
                case TrialSwitch.Bloom: return new[] { FrameSettingsField.Bloom };
                case TrialSwitch.Postprocess: return new[] { FrameSettingsField.Postprocess };
                default: throw new ArgumentOutOfRangeException(nameof(s));
            }
        }

        public bool IsOff(TrialSwitch s) => off.Contains(s);

        /// <summary>off: the camera uses its custom settings, the field's mask bit is set and the field disabled. On again: the bit and the value it found.</summary>
        public void Set(TrialSwitch s, bool off)
        {
            var fields = FieldsOf(s);
            if (off)
            {
                camera.customRenderingSettings = true;
                foreach (var f in fields)
                {
                    if (!found.ContainsKey(f))
                        found[f] = new Found { MaskBit = camera.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f], Value = camera.renderingPathCustomFrameSettings.IsEnabled(f) };
                    camera.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = true;
                    camera.renderingPathCustomFrameSettings.SetEnabled(f, false);
                }
                this.off.Add(s);
            }
            else
            {
                foreach (var f in fields) Restore(f);
                this.off.Remove(s);
            }
        }

        /// <summary>Everything as it was found, <c>customRenderingSettings</c> included.</summary>
        public void Clear()
        {
            foreach (var f in new List<FrameSettingsField>(found.Keys)) Restore(f);
            found.Clear();
            off.Clear();
            camera.customRenderingSettings = foundCustomSettings;
        }

        void Restore(FrameSettingsField f)
        {
            if (!found.TryGetValue(f, out var was)) return;
            camera.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = was.MaskBit;
            camera.renderingPathCustomFrameSettings.SetEnabled(f, was.Value);
        }

        /// <summary>"none", or the names of the switches that are off, in enum order, joined by commas.</summary>
        public string OffList
        {
            get
            {
                var sb = new StringBuilder();
                foreach (TrialSwitch s in Enum.GetValues(typeof(TrialSwitch)))
                {
                    if (!off.Contains(s)) continue;
                    if (sb.Length > 0) sb.Append(',');
                    sb.Append(s.ToString());
                }
                return sb.Length == 0 ? "none" : sb.ToString();
            }
        }
    }

    /// <summary>
    /// The ladder of the trial: a list of steps, each counted for a few seconds, so that one launch on the device says what
    /// costs most. The single-switch steps are read against "all" (nothing off) and "bare" (everything off).
    /// </summary>
    public static class TrialLadder
    {
        public struct Step { public string Name; public TrialSwitch[] Off; public float LinesScale; }

        public const float SettleSeconds = 2f, CountSeconds = 5f;

        /// <summary>A single-switch step saving less than this is noise, not a cost.</summary>
        const float MinSavingMs = 0.5f;

        static readonly List<Step> steps = Build();

        /// <summary>"all" (nothing off), then one step per switch named "no" + the switch, then "bare" (all off), then "halfLines" (nothing off, half the lines).</summary>
        public static IReadOnlyList<Step> Steps => steps;

        static List<Step> Build()
        {
            var all = (TrialSwitch[])Enum.GetValues(typeof(TrialSwitch));
            var list = new List<Step> { new Step { Name = "all", Off = new TrialSwitch[0], LinesScale = 1f } };
            foreach (var s in all) list.Add(new Step { Name = "no" + s, Off = new[] { s }, LinesScale = 1f });
            list.Add(new Step { Name = "bare", Off = (TrialSwitch[])all.Clone(), LinesScale = 1f });
            list.Add(new Step { Name = "halfLines", Off = new TrialSwitch[0], LinesScale = 0.5f });
            return list;
        }

        // "step=noSea avgFps=31.2 onePercentLow=24.0 p99ms=41.7 maxMs=55.0 cpuMs=6.1 rendered=960x540"
        public static string Line(Step step, FrameSummary sum, int renderedWidth, int renderedHeight)
        {
            var ci = CultureInfo.InvariantCulture;
            return "step=" + step.Name
                + " avgFps=" + sum.AverageFps.ToString("0.0", ci)
                + " onePercentLow=" + sum.OnePercentLowFps.ToString("0.0", ci)
                + " p99ms=" + sum.P99FrameMs.ToString("0.0", ci)
                + " maxMs=" + sum.MaxFrameMs.ToString("0.0", ci)
                + " cpuMs=" + sum.AvgCpuMs.ToString("0.0", ci)
                + " rendered=" + renderedWidth.ToString(ci) + "x" + renderedHeight.ToString(ci);
        }

        // "costliest=noSea savesMs=4.2 bareMs=9.8 allMs=32.0 halfLinesMs=14.1": among the single-switch steps, the one whose
        // frame is shortest; "costliest=none" (no savesMs) when no single step saves 0.5 ms or there is no "all" step.
        public static string Verdict(IReadOnlyList<string> names, IReadOnlyList<float> averageFrameMs)
        {
            var ci = CultureInfo.InvariantCulture;
            float? all = null, bare = null, half = null;
            string best = null;
            float bestMs = 0f;
            for (int i = 0; i < names.Count && i < averageFrameMs.Count; i++)
            {
                string n = names[i];
                float ms = averageFrameMs[i];
                if (n == "all") all = ms;
                else if (n == "bare") bare = ms;
                else if (n == "halfLines") half = ms;
                else if (n != null && n.StartsWith("no", StringComparison.Ordinal) && (best == null || ms < bestMs)) { best = n; bestMs = ms; }
            }

            var sb = new StringBuilder();
            if (all.HasValue && best != null && all.Value - bestMs >= MinSavingMs)
                sb.Append("costliest=").Append(best).Append(" savesMs=").Append((all.Value - bestMs).ToString("0.0", ci));
            else
                sb.Append("costliest=none");
            if (bare.HasValue) sb.Append(" bareMs=").Append(bare.Value.ToString("0.0", ci));
            if (all.HasValue) sb.Append(" allMs=").Append(all.Value.ToString("0.0", ci));
            if (half.HasValue) sb.Append(" halfLinesMs=").Append(half.Value.ToString("0.0", ci));
            return sb.ToString();
        }
    }
}
