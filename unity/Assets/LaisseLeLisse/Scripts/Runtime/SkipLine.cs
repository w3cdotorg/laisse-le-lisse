using System.Globalization;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The one number the app says (plan 18b): how many times a stone skipped, and the most it ever did. Pure.</summary>
    public static class SkipLine
    {
        public const float Seconds = 2f, FadeIn = 0.2f, FadeOut = 0.4f;

        /// <summary>0 for t &lt; 0 and t &gt;= Seconds; rises linearly over FadeIn; 1 until Seconds - FadeOut; falls linearly to 0 at Seconds. NaN gives 0.</summary>
        public static float AlphaAt(float t)
        {
            if (float.IsNaN(t) || t < 0f || t >= Seconds) return 0f;
            if (t < FadeIn) return t / FadeIn;
            if (t > Seconds - FadeOut) return (Seconds - t) / FadeOut;
            return 1f;
        }

        /// <summary>max(skips, best), both clamped to 0..SkimLaw.MaxSkips first.</summary>
        public static int Best(int skips, int best) =>
            Mathf.Max(Mathf.Clamp(skips, 0, SkimLaw.MaxSkips), Mathf.Clamp(best, 0, SkimLaw.MaxSkips));

        /// <summary>This throw, then the best ever (after a stone sinks).</summary>
        public static string AfterThrow(int skips, int best, string lang) =>
            string.Format(CultureInfo.InvariantCulture, Strings.Get("skips.thrown", lang), skips, best);
    }
}
