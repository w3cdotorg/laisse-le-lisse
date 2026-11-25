using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What a pebble remembers about itself while held and in the satchel: its smoothness
    /// (never decreases, spec §3.4).
    /// Wetness is deliberately not here: it is never saved.
    /// </summary>
    public sealed class FoundState
    {
        public FoundKey Key;
        public float Smoothness;

        /// <summary>Seconds of steady work after which smoothness reaches 1 - 1/e; 30 s give 0.95.</summary>
        public const float PolishScaleSeconds = 10f;

        public void Polish(float seconds)
        {
            if (float.IsNaN(seconds) || seconds <= 0f) return;
            Smoothness = Mathf.Clamp01(1f - (1f - Smoothness) * Mathf.Exp(-seconds / PolishScaleSeconds));
        }
    }
}
