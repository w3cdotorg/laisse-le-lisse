using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A shooting star (plan 25), pure, in directions from the eye: a short great-circle arc, quick in and slow out.</summary>
    public readonly struct StarStreak
    {
        public const float MaxFromGazeDeg = 35f, MinStartElevationDeg = 25f, MinEndElevationDeg = 10f, MinLengthDeg = 10f, MaxLengthDeg = 22f;   // by eye, 2026-11-23: at 6 to 14 degrees with a short trail it was a dash of twenty pixels
        public const float MinSeconds = 0.45f, MaxSeconds = 0.9f, PeakAt01 = 0.15f;
        public readonly Vector3 From, To;
        public readonly float Seconds;

        StarStreak(Vector3 from, Vector3 to, float seconds) { From = from; To = to; Seconds = seconds; }

        static float Elevation(Vector3 d) => Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>Starts within 35 degrees of the gaze and above 25 degrees of elevation, MinLengthDeg to MaxLengthDeg long, never ending under 10 degrees, MinSeconds to MaxSeconds. Bounded draws, with a fallback that always satisfies the bounds for a gaze that is up.</summary>
        public static StarStreak Draw(System.Random rng, Vector3 gaze)
        {
            gaze = gaze.sqrMagnitude > 1e-9f ? gaze.normalized : Vector3.up;
            Vector3 from = default; bool found = false;
            for (int i = 0; i < 64 && !found; i++)
            {
                // Uniform in the cap of 35 degrees about the gaze.
                float cosMax = Mathf.Cos(MaxFromGazeDeg * Mathf.Deg2Rad);
                float c = Mathf.Lerp(1f, cosMax, (float)rng.NextDouble()), phi = (float)rng.NextDouble() * Mathf.PI * 2f, s = Mathf.Sqrt(Mathf.Max(0f, 1f - c * c));
                Basis(gaze, out var e1, out var e2);
                var d = (gaze * c + (e1 * Mathf.Cos(phi) + e2 * Mathf.Sin(phi)) * s).normalized;
                if (Elevation(d) >= MinStartElevationDeg) { from = d; found = true; }
            }
            if (!found)
            {
                // The gaze's own azimuth at the lowest allowed elevation (within the cap whenever the gaze is above 0).
                var flat = new Vector3(gaze.x, 0f, gaze.z);
                flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
                float el = MinStartElevationDeg * Mathf.Deg2Rad;
                from = new Vector3(flat.x * Mathf.Cos(el), Mathf.Sin(el), flat.z * Mathf.Cos(el));
            }
            float length = Mathf.Lerp(MinLengthDeg, MaxLengthDeg, (float)rng.NextDouble()) * Mathf.Deg2Rad;
            float seconds = Mathf.Lerp(MinSeconds, MaxSeconds, (float)rng.NextDouble());
            // Toward the zenith first (the fallback: it never goes down), a random way round otherwise.
            Basis(from, out var t1, out var t2);
            var up = Vector3.ProjectOnPlane(Vector3.up, from);
            up = up.sqrMagnitude > 1e-8f ? up.normalized : t1;
            var side = Vector3.Cross(from, up);
            Vector3 to = Along(from, up, length);
            for (int i = 0; i < 16; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var cand = Along(from, up * Mathf.Cos(a) + side * Mathf.Sin(a), length);
                if (Elevation(cand) >= MinEndElevationDeg) { to = cand; break; }
            }
            return new StarStreak(from, to, seconds);
        }

        static Vector3 Along(Vector3 from, Vector3 tangent, float length) => (from * Mathf.Cos(length) + tangent * Mathf.Sin(length)).normalized;

        static void Basis(Vector3 n, out Vector3 e1, out Vector3 e2)
        {
            e1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            e2 = Vector3.Cross(n, e1);
        }

        /// <summary>The head's direction at <paramref name="t01"/> (0 at the start, 1 at the end of the streak).</summary>
        public Vector3 Head(float t01) => Vector3.Slerp(From, To, Mathf.Clamp01(t01));

        /// <summary>0 at 0 and at 1, 1 at 0.15: a quick rise, a slow squared fall.</summary>
        public float Brightness(float t01)
        {
            if (t01 <= 0f || t01 >= 1f) return 0f;
            if (t01 < PeakAt01) { float u = t01 / PeakAt01; return u * u * (3f - 2f * u); }
            float v = (t01 - PeakAt01) / (1f - PeakAt01);
            return (1f - v) * (1f - v);
        }
    }
}
