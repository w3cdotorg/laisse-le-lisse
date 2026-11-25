using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LaisseLeLisse
{
    public struct FrameSummary
    {
        public int Frames;           // rendered frames, suspended ones excluded
        public int SuspendedFrames;  // frames longer than the suspension threshold (app paused by the OS)
        public float AverageFps;
        public float OnePercentLowFps;
        public float P99FrameMs;
        public float MaxFrameMs;  // the longest rendered frame (suspended ones excluded, like the rest)
        public float AvgGpuMs;  // from FrameTimingManager, 0 when unavailable
        public float AvgCpuMs;  // main thread, same source
    }

    /// <summary>Pure helpers for the frame-time harness: summaries, JSON, atomic file writes.</summary>
    public static class FrameStats
    {
        /// <summary>A frame longer than this did not render for that long: the OS paused the app.</summary>
        public const float SuspendThresholdMs = 500f;

        public static FrameSummary Summarize(IReadOnlyList<float> frameTimesMs)
        {
            int suspended = 0;
            for (int i = 0; i < frameTimesMs.Count; i++) if (frameTimesMs[i] > SuspendThresholdMs) suspended++;
            int n = frameTimesMs.Count - suspended;
            if (n == 0) return new FrameSummary { SuspendedFrames = suspended };

            double sum = 0;
            var sorted = new float[n];
            int k = 0;
            for (int i = 0; i < frameTimesMs.Count; i++)
            {
                float t = frameTimesMs[i];
                if (t > SuspendThresholdMs) continue;
                sum += t;
                sorted[k++] = t;
            }
            Array.Sort(sorted);

            // Slowest 1 % of frames starts at index floor(0.99 n); its first (fastest) frame is the P99.
            int p99Index = (int)Math.Floor(0.99 * n);
            float p99 = sorted[Math.Max(0, Math.Min(n - 1, p99Index))];
            float mean = (float)(sum / n);

            return new FrameSummary
            {
                Frames = n,
                SuspendedFrames = suspended,
                AverageFps = mean > 0f ? 1000f / mean : 0f,
                P99FrameMs = p99,
                MaxFrameMs = sorted[n - 1],
                OnePercentLowFps = p99 > 0f ? 1000f / p99 : 0f,
            };
        }

        public static float Mean(IReadOnlyList<float> values)
        {
            if (values.Count == 0) return 0f;
            double sum = 0;
            for (int i = 0; i < values.Count; i++) sum += values[i];
            return (float)(sum / values.Count);
        }

        /// <param name="stateJson">An already-formatted JSON object describing the launch state, inserted verbatim.</param>
        public static string ToJson(IReadOnlyList<FrameSummary> windows, string device, int width, int height, float renderScale, float appliedRenderScale, string pipeline, string stateJson)
        {
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("{\"device\":").Append(Quote(device))
              .Append(",\"width\":").Append(width.ToString(ci))
              .Append(",\"height\":").Append(height.ToString(ci))
              .Append(",\"renderScale\":").Append(renderScale.ToString("0.###", ci))
              .Append(",\"appliedRenderScale\":").Append(appliedRenderScale.ToString("0.###", ci))
              .Append(",\"pipeline\":").Append(Quote(pipeline))
              .Append(",\"state\":").Append(string.IsNullOrEmpty(stateJson) ? "{}" : stateJson)
              .Append(",\"windows\":[");
            for (int i = 0; i < windows.Count; i++)
            {
                var w = windows[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"frames\":").Append(w.Frames.ToString(ci))
                  .Append(",\"suspendedFrames\":").Append(w.SuspendedFrames.ToString(ci))
                  .Append(",\"averageFps\":").Append(w.AverageFps.ToString("0.##", ci))
                  .Append(",\"onePercentLowFps\":").Append(w.OnePercentLowFps.ToString("0.##", ci))
                  .Append(",\"p99FrameMs\":").Append(w.P99FrameMs.ToString("0.###", ci))
                  .Append(",\"avgGpuMs\":").Append(w.AvgGpuMs.ToString("0.###", ci))
                  .Append(",\"avgCpuMs\":").Append(w.AvgCpuMs.ToString("0.###", ci))
                  .Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static void WriteAtomic(string path, string json) => AtomicFile.Write(path, json);

        static string Quote(string s)
        {
            if (s == null) return "null";
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
