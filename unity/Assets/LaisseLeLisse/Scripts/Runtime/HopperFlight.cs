using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// One sandhopper's flight (plan 23): a few tumbling hops away from where a thing was lifted, then it digs in. Pure data and
    /// maths, drawn once from a caller's <see cref="System.Random"/> (no stream of its own) and posed from a time. Distances are
    /// metres, times seconds from the take-off; <see cref="Pose"/> allocates nothing.
    /// </summary>
    public readonly struct HopperFlight
    {
        public const int MaxHops = 5;
        public const float BurrowSeconds = 0.35f, BurrowDepth = 0.012f;

        readonly int hops;
        readonly Vector3 origin;
        // Per hop: start time, duration, landing offset, apex; plus the heading (radians about up) the body faces in the hop.
        readonly float[] start, duration, apex, heading;
        readonly Vector2[] from, to;

        HopperFlight(float length, Vector3 origin, float[] start, float[] duration, float[] apex, float[] heading, Vector2[] from, Vector2[] to, int hops)
        {
            Length = length; this.origin = origin; this.start = start; this.duration = duration; this.apex = apex;
            this.heading = heading; this.from = from; this.to = to; this.hops = hops;
            EndSeconds = hops == 0 ? BurrowSeconds : start[hops - 1] + duration[hops - 1] + BurrowSeconds;
        }

        public float Length { get; }
        /// <summary>The last landing plus <see cref="BurrowSeconds"/>: <see cref="Pose"/> is false from here on.</summary>
        public float EndSeconds { get; }
        public int HopCount => hops;
        public float HopStart(int i) => start[i];
        public float HopDuration(int i) => duration[i];
        public float HopApex(int i) => apex[i];
        public Vector2 HopFrom(int i) => from[i];
        public Vector2 HopTo(int i) => to[i];

        public static HopperFlight Draw(System.Random rng, Vector3 origin, float length)
        {
            int n = rng.Next(2, MaxHops + 1);
            var start = new float[n]; var duration = new float[n]; var apex = new float[n]; var heading = new float[n];
            var from = new Vector2[n]; var to = new Vector2[n];
            float t = (float)rng.NextDouble() * 0.25f;
            var at = new Vector2(origin.x, origin.z);
            for (int i = 0; i < n; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = Mathf.Lerp(0.04f, 0.18f, (float)rng.NextDouble());
                apex[i] = Mathf.Lerp(0.02f, 0.08f, (float)rng.NextDouble());
                duration[i] = Mathf.Lerp(0.12f, 0.22f, (float)rng.NextDouble());
                var step = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * dist;
                heading[i] = angle;
                start[i] = t; from[i] = at; to[i] = at + step;
                at += step;
                t += duration[i] + Mathf.Lerp(0.05f, 0.4f, (float)rng.NextDouble());
            }
            return new HopperFlight(length, origin, start, duration, apex, heading, from, to, n);
        }

        /// <summary>
        /// Where the hopper is at <paramref name="t"/> seconds after the take-off, false once it has dug in. Before the first hop it
        /// lies at the origin; in a hop it goes straight in xz, over a parabola above the ground, and tumbles once about its side axis;
        /// between hops it turns to face the next; in the burrow it sinks <see cref="BurrowDepth"/>.
        /// </summary>
        public bool Pose(float t, Func<float, float, float> ground, out Vector3 position, out Quaternion rotation)
        {
            position = origin; rotation = Quaternion.identity;
            if (hops == 0 || t >= EndSeconds) return false;
            if (t < start[0])
            {
                SetGround(origin.x, origin.z, 0f, ground, out position);
                rotation = Face(heading[0]);
                return true;
            }
            for (int i = 0; i < hops; i++)
            {
                float landing = start[i] + duration[i];
                if (t < landing)
                {
                    float u = (t - start[i]) / duration[i];
                    var xz = Vector2.Lerp(from[i], to[i], u);
                    SetGround(xz.x, xz.y, apex[i] * 4f * u * (1f - u), ground, out position);
                    var face = Face(heading[i]);
                    // Forward is +z of the face; the side axis is its right, so a positive turn about it pitches the nose down.
                    rotation = Quaternion.AngleAxis(360f * u, face * Vector3.right) * face;
                    return true;
                }
                if (i == hops - 1)
                {
                    float u = Mathf.Clamp01((t - landing) / BurrowSeconds);
                    SetGround(to[i].x, to[i].y, -BurrowDepth * u, ground, out position);
                    rotation = Face(heading[i]);
                    return true;
                }
                if (t < start[i + 1])
                {
                    SetGround(to[i].x, to[i].y, 0f, ground, out position);
                    float u = (t - landing) / (start[i + 1] - landing);
                    rotation = Quaternion.Slerp(Face(heading[i]), Face(heading[i + 1]), Mathf.SmoothStep(0f, 1f, u));
                    return true;
                }
            }
            return false;
        }

        static void SetGround(float x, float z, float lift, Func<float, float, float> ground, out Vector3 p)
            => p = new Vector3(x, (ground != null ? ground(x, z) : 0f) + lift, z);

        static Quaternion Face(float heading) => Quaternion.AngleAxis(heading * Mathf.Rad2Deg, Vector3.up);
    }
}
