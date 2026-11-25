using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// The sea comes toward us and goes back as one mass (2026-11-06, plan 8c): the whole water surface rises
    /// quickly to <see cref="Peak"/> above still water and drains slowly to a little below it, every
    /// <see cref="PeriodSeconds"/>. On the monotone beach the waterline then moves in and out as one line; the shore-wave
    /// decal dies out at sea and the swell is flattened near the shore, so nothing runs up on its own and no basin can form.
    /// </summary>
    public sealed class SeaSurge : MonoBehaviour
    {
        public const float PeriodSeconds = 9f;
        /// <summary>Share of the period spent rising: the uprush is quick, the backwash slow.</summary>
        public const float RiseFraction = 0.3f;
        /// <summary>How far below still water the backwash draws the sea, as a share of the peak.</summary>
        public const float LowFraction = 0.3f;

        public WaterSurface Water;
        /// <summary>Metres above still water at the top of a run-up; per beach (the preset's SwashAllowance).</summary>
        public float Peak = 0.07f;

        public static float Level(float time, float peak)
        {
            float phase = Mathf.Repeat(time / PeriodSeconds, 1f);
            float s = phase < RiseFraction
                ? Mathf.SmoothStep(0f, 1f, phase / RiseFraction)
                : 1f - Mathf.SmoothStep(0f, 1f, (phase - RiseFraction) / (1f - RiseFraction));
            return Mathf.Lerp(-LowFraction * peak, peak, s);
        }

        void Update()
        {
            if (Water == null) return;
            var p = Water.transform.position;
            p.y = Level(Time.time, Peak);
            Water.transform.position = p;
        }
    }
}
