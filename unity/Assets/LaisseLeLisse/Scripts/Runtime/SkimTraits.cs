using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// How well a thing skips (plan 18). Pure. Quality is flatness and smoothness, read from the thing itself:
    /// schist is the champion because the generator already picks the flattest scans for it, so there is no family table.
    /// </summary>
    public readonly struct SkimTraits
    {
        public readonly float Quality;        // 0 a ball, 1 a polished flake
        public readonly bool Flutters;        // a feather, a crab moult: it does not fly

        public SkimTraits(float quality, bool flutters) { Quality = Mathf.Clamp01(quality); Flutters = flutters; }

        /// <summary>size: FoundView.Size (metres, x and z the faces, y the thickness). Pebble: 0.75 * flatness + 0.25 * smoothness01,
        /// flatness = InverseLerp(0.75, 0.35, size.y / max(size.x, size.z)). Shell: that times 0.6. Glass: that times 0.85. Drift: flutters for
        /// Feather and CrabMoult, else that times 0.4.</summary>
        public static SkimTraits For(FoundKind kind, Vector3 size, float smoothness01, DriftSpecies? drift = null)
        {
            float longest = Mathf.Max(size.x, size.z);
            float ratio = longest > 1e-6f ? size.y / longest : 1f;
            float flatness = Mathf.Clamp01(Mathf.InverseLerp(0.75f, 0.35f, ratio));
            float q = 0.75f * flatness + 0.25f * Mathf.Clamp01(smoothness01);
            switch (kind)
            {
                case FoundKind.Shell: return new SkimTraits(q * 0.6f, false);
                case FoundKind.Glass: return new SkimTraits(q * 0.85f, false);   // flat and smooth, but light (first value, plan 21: not heard yet, a guess)
                case FoundKind.Drift:
                    if (drift == DriftSpecies.Feather || drift == DriftSpecies.CrabMoult) return new SkimTraits(0f, true);
                    return new SkimTraits(q * 0.4f, false);
                default: return new SkimTraits(q, false);
            }
        }
    }
}
