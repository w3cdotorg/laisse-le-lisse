using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The grain under the thumb (plan 24): while a thing is polished, the travel of the stroke accumulates and a tap falls each time it
    /// passes a spacing. A rough thing catches often and firmly; as it smooths, the taps come farther apart and lighter (the trackpad has
    /// no strength, only three patterns); a polished thing is silent. Of the first version (2026-11-23): taps closer as it
    /// smoothed, so the more one polished the more grain there was. Pure and allocation free.
    /// </summary>
    public sealed class PolishGrain
    {
        public const float RoughPx = 24f, SmoothPx = 110f, MinGapSeconds = 0.045f, SilentFrom = 0.9f, GenericFrom = 0.35f, AlignmentFrom = 0.7f;

        /// <summary>The smoothness of what is polished, set by the session beside <see cref="Step"/> (the pad's rumble reads it); 0 when nothing is.</summary>
        public static float Smoothness;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Smoothness = 0f; }

        float travel;
        float sinceTap = 1f;

        /// <summary>One frame. True: a tap now. Travel while not polishing (or on a polished thing) is forgotten, not carried.</summary>
        public bool Step(float strokeDxPx, bool polishing, float smoothness01, float dt)
        {
            sinceTap += dt;
            if (!polishing || smoothness01 >= SilentFrom) { travel = 0f; return false; }
            float spacing = Mathf.Lerp(RoughPx, SmoothPx, Mathf.Clamp01(smoothness01));
            travel = Mathf.Min(travel + Mathf.Abs(strokeDxPx), spacing * 2f);
            if (travel < spacing || sinceTap < MinGapSeconds) return false;
            travel = Mathf.Min(travel - spacing, spacing);
            sinceTap = 0f;
            return true;
        }

        public void Reset() { travel = 0f; }

        /// <summary>The tap for a smoothness: the firmest while rough, the lightest when nearly smooth.</summary>
        public static HapticPattern PatternFor(float smoothness01) =>
            smoothness01 < GenericFrom ? HapticPattern.LevelChange : smoothness01 < AlignmentFrom ? HapticPattern.Generic : HapticPattern.Alignment;
    }
}
