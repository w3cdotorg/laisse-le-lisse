using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A straight crossing through what the eye looks at (plan 25), drawn once when the gull starts and never changed after.</summary>
    public readonly struct GullPath
    {
        /// <summary>
        /// By eye, 2026-11-23: at 28 to 45 m a gull of 1.4 m was a speck of 30 pixels; at 18 to 30 m it is a bird (60 to 90 pixels of a 1080
        /// picture) and still takes four seconds to cross. MinGazeUp keeps a low gaze from sending it to the horizon.
        /// </summary>
        public const float Length = 140f, MinHeight = 18f, MaxHeight = 30f, MinSpeed = 8f, MaxSpeed = 10f, MaxOffset = 6f, MaxHeadingDeg = 30f, MinGazeUp = 0.5f;
        public readonly Vector3 From, To;
        public readonly float Speed;

        GullPath(Vector3 from, Vector3 to, float speed) { From = from; To = to; Speed = speed; }

        /// <summary>
        /// MinHeight..MaxHeight above the eye, passing within MaxOffset of the point where the gaze reaches that height (over the eye itself
        /// for a gaze straight up, or one that is no direction), heading within 30 degrees of the shore's line (the x axis) either way,
        /// Length long centred on the closest point, MinSpeed..MaxSpeed.
        /// </summary>
        public static GullPath Draw(System.Random rng, Vector3 eye, Vector3 gaze)
        {
            float heading = Mathf.Lerp(-MaxHeadingDeg, MaxHeadingDeg, (float)rng.NextDouble()) + (rng.NextDouble() < 0.5 ? 0f : 180f);
            float offset = Mathf.Lerp(-MaxOffset, MaxOffset, (float)rng.NextDouble());
            float height = Mathf.Lerp(MinHeight, MaxHeight, (float)rng.NextDouble());
            float speed = Mathf.Lerp(MinSpeed, MaxSpeed, (float)rng.NextDouble());
            float a = heading * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var side = new Vector3(-dir.z, 0f, dir.x);
            // where the gaze reaches the gull's height: straight above for a gaze that is no direction, never farther than a gaze 30 degrees up
            var over = Vector3.zero;
            float m = gaze.magnitude;
            if (m > 1e-4f && !float.IsInfinity(m))   // false for NaN
            {
                var g = gaze / m;
                float up = Mathf.Max(g.y, MinGazeUp);
                var flat = new Vector2(g.x, g.z);
                float reach = Mathf.Sqrt(Mathf.Max(0f, 1f - up * up));
                if (flat.sqrMagnitude > 1e-8f) { flat = flat.normalized * (reach / up) * height; over = new Vector3(flat.x, 0f, flat.y); }
            }
            var centre = eye + over + side * offset + Vector3.up * height;
            return new GullPath(centre - dir * (Length * 0.5f), centre + dir * (Length * 0.5f), speed);
        }

        public float Seconds => (To - From).magnitude / Speed;

        /// <summary>The position t seconds after the start (not clamped).</summary>
        public Vector3 At(float t) => From + (To - From).normalized * (Speed * t);
    }

    /// <summary>The gull's wings (plan 25), pure: a glide in an M, and now and then a burst of beats. The numbers are first guesses for the look pass.</summary>
    public static class GullFlight
    {
        public const float Span = 1.48f, FlapHz = 2.6f;   // the span is what the meshes make it: 2 x (shoulder 0.04 + arm 0.30 + hand 0.40)
        public const float GlideInnerDeg = 8f, GlideOuterDeg = -14f, BeatDeg = 28f, RampSeconds = 0.2f;
        const float MinPeriod = 4f, MaxPeriod = 7f;

        /// <summary>0 gliding; otherwise the share of the beat, with a short ramp either side of a burst of 3 to 5 beats; bursts start 4 to 7 s apart (from the seed).</summary>
        public static float Flap01(float t, int seed)
        {
            float s = 0f;   // the start of burst k
            for (int k = 0; k < 64; k++)
            {
                float period = Mathf.Lerp(MinPeriod, MaxPeriod, Unit(seed, k * 2));
                int beats = 3 + Mathf.Min(2, (int)(Unit(seed, k * 2 + 1) * 3f));
                s += k == 0 ? period * Unit(seed, 99) : period;   // the first burst at a random time within its period
                float e = s + beats / FlapHz;
                if (t < s - RampSeconds) return 0f;
                if (t <= e + RampSeconds)
                    return Mathf.Min(Mathf.SmoothStep(0f, 1f, (t - (s - RampSeconds)) / RampSeconds), Mathf.SmoothStep(0f, 1f, ((e + RampSeconds) - t) / RampSeconds));
            }
            return 0f;
        }

        /// <summary>The inner wing's roll about the body's axis (+ is the tip up) and the outer's about the inner's tip. Glide: +8 and -14; a beat swings the inner +-28 about its glide, the outer lagging a quarter beat.</summary>
        public static void Wings(float t, int seed, out float innerDeg, out float outerDeg)
        {
            float f = Flap01(t, seed);
            float phase = 2f * Mathf.PI * FlapHz * t;
            innerDeg = GlideInnerDeg + BeatDeg * f * Mathf.Sin(phase);
            outerDeg = GlideOuterDeg + BeatDeg * f * Mathf.Sin(phase - 0.5f * Mathf.PI);
        }

        static float Unit(int seed, int k) => LickSparks.Unit(LickSparks.Hash(seed * 7919 + k * 104729));
    }
}
