using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Tipping the bag out (plan 13), over one phase 0..1 of <see cref="Seconds"/>: the bag tilts toward its front, the
    /// pebbles leave it one after the other, newest first, each along an arc over the front lip to its own spot on the
    /// sand, then the bag rights itself and the flap closes. Pure; SatchelController plays it.
    /// </summary>
    public static class TipChoreography
    {
        public const float Seconds = 2.4f;   // by eye, 2026-11-10
        /// <summary>At most this many views pour out (the ones in view); the other records are released without one.</summary>
        public const int MaxPoured = 12;
        public const float TiltDegrees = 75f;   // by eye, 2026-11-10
        public const float TiltEnd = 0.25f, RightStart = 0.8f;      // tilted over the first quarter, upright again over the last fifth (by eye, 2026-11-10)
        public const float FirstLeaves = 0.25f, LastLeaves = 0.65f;   // by eye, 2026-11-10
        public const float FlightSeconds = 0.35f;   // by eye, 2026-11-10
        public const float ArcHeight = 0.07f;    // metres over the lip at the top of the arc: 4 cm skimmed the sand on the way to the heap (by eye, 2026-11-10)
        public const float FlapCloseStart = 0.85f;   // the flap comes down once the bag is nearly upright (by eye, 2026-11-10)

        /// <summary>0 → 1 over the first 25 %, held, back to 0 over the last 20 %.</summary>
        public static float Tilt01(float phase)
        {
            if (phase <= 0f) return 0f;
            if (phase < TiltEnd) return Mathf.SmoothStep(0f, 1f, phase / TiltEnd);
            if (phase < RightStart) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phase - RightStart) / (1f - RightStart)));
        }

        /// <summary>The bag's tilt in degrees: from the lean the long press left it at, to <see cref="TiltDegrees"/>, and back upright.</summary>
        public static float Degrees(float phase, float startDegrees)
            => phase < TiltEnd ? Mathf.Lerp(startDegrees, TiltDegrees, Tilt01(phase)) : TiltDegrees * Tilt01(phase);

        /// <summary>How open the flap is held: open while the bag pours, closing as it stands up again.</summary>
        public static float Flap(float phase)
            => phase < FlapCloseStart ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phase - FlapCloseStart) / (1f - FlapCloseStart)));

        /// <summary>Phase at which pebble <paramref name="index"/> (0 = the newest) leaves the bag, spread between 0.25 and 0.65.</summary>
        public static float Leaves(int index, int count)
            => count <= 1 ? FirstLeaves : FirstLeaves + (LastLeaves - FirstLeaves) * Mathf.Clamp01(index / (float)(count - 1));

        /// <summary>Phase at which pebble <paramref name="index"/> lies on its spot.</summary>
        public static float Lands(int index, int count) => Leaves(index, count) + FlightSeconds / Seconds;

        /// <summary>
        /// In the bag until it leaves, then an arc that passes <see cref="ArcHeight"/> over the lip halfway and comes down on
        /// its spot <see cref="FlightSeconds"/> later, then still.
        /// </summary>
        public static Vector3 Position(float phase, int index, int count, Vector3 inBag, Vector3 lip, Vector3 onSand)
        {
            float leaves = Leaves(index, count), lands = Lands(index, count);
            if (phase < leaves) return inBag;
            if (phase >= lands) return onSand;
            float u = (phase - leaves) / (lands - leaves);
            // A quadratic Bézier whose midpoint is the top of the arc: B(0.5) = (P0 + 2C + P2) / 4.
            var top = lip + Vector3.up * ArcHeight;
            var control = 2f * top - 0.5f * (inBag + onSand);
            float a = 1f - u;
            return a * a * inBag + 2f * a * u * control + u * u * onSand;
        }
    }
}
