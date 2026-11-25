using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    public enum SkimEnd { Sank, OnSand, Fluttered }

    /// <summary>One parabola of a flight (a straight, slow drop for a fluttering thing).</summary>
    public readonly struct SkimHop
    {
        public readonly float StartTime, Duration;
        public readonly Vector3 From, Velocity;     // position and velocity at StartTime
        public SkimHop(float startTime, float duration, Vector3 from, Vector3 velocity) { StartTime = startTime; Duration = duration; From = from; Velocity = velocity; }
    }

    /// <summary>
    /// A whole flight, computed once at the throw (plan 18): an arc from the hand, then hops on the plane of the sea,
    /// each a parabola, until it sinks or comes down on the sand. The lists are built once; PositionAt and VelocityAt allocate nothing.
    /// </summary>
    public sealed class SkimPath
    {
        readonly List<SkimHop> hops;
        readonly List<Vector3> touches;
        readonly List<float> touchTimes, touchSpeeds;
        readonly bool ballistic;

        public IReadOnlyList<SkimHop> Hops => hops;
        public IReadOnlyList<Vector3> Touches => touches;      // where it touched the water, in order; the last is where it sank when End == Sank
        public IReadOnlyList<float> TouchTimes => touchTimes;
        public IReadOnlyList<float> TouchSpeeds => touchSpeeds;    // horizontal speed arriving at each touch
        public SkimEnd End { get; }
        public Vector3 EndPoint { get; }
        public float Duration { get; }

        /// <summary>The touches it bounced off (Touches.Count - 1 when it sank, never shown to anyone).</summary>
        public int Skips => End == SkimEnd.Sank ? Mathf.Max(0, touches.Count - 1) : touches.Count;

        internal SkimPath(List<SkimHop> hops, List<Vector3> touches, List<float> touchTimes, List<float> touchSpeeds, SkimEnd end, Vector3 endPoint, float duration, bool ballistic)
        {
            this.hops = hops; this.touches = touches; this.touchTimes = touchTimes; this.touchSpeeds = touchSpeeds;
            End = end; EndPoint = endPoint; Duration = duration; this.ballistic = ballistic;
        }

        int HopAt(float time)
        {
            int i = 0;
            while (i + 1 < hops.Count && time >= hops[i + 1].StartTime) i++;
            return i;
        }

        public Vector3 PositionAt(float time)
        {
            time = Mathf.Clamp(time, 0f, Duration);
            if (hops.Count == 0) return EndPoint;
            if (time >= Duration) return EndPoint;
            var h = hops[HopAt(time)];
            float t = time - h.StartTime;
            var p = h.From + h.Velocity * t;
            if (ballistic) p.y -= 0.5f * SkimLaw.Gravity * t * t;
            return p;
        }

        public Vector3 VelocityAt(float time)
        {
            time = Mathf.Clamp(time, 0f, Duration);
            if (hops.Count == 0) return Vector3.zero;
            var h = hops[HopAt(time)];
            float t = time - h.StartTime;
            var v = h.Velocity;
            if (ballistic) v.y -= SkimLaw.Gravity * t;
            return v;
        }
    }

    /// <summary>
    /// What skips and how far (plan 18). Pure and deterministic: no random. Launch from the hand toward +z (the sea),
    /// then each hop is a parabola under gravity; where a hop comes down on water with horizontal speed h it skips if
    /// h >= MinSkipSpeed(quality), else it sinks; where it comes down on sand it stops.
    /// </summary>
    public static class SkimLaw
    {
        public const float Gravity = 9.81f, MinLaunch = 11f, MaxLaunch = 17f, LaunchPitchDeg = 12f, LaunchYawDeg = 8f;
        public const float FlutterSeconds = 1.4f, FlutterReach = 1.6f;
        public const int MaxSkips = 12;                 // the twelfth skip is the last: the thirteenth touch sinks
        const float FlutterSide = 0.25f;                // metres to the side of the sweep, a little
        const float Step = 1f / 120f, MaxHopSeconds = 6f;

        /// <summary>A flick's velocity (pixels per second) as the law takes it: strength from the magnitude through
        /// <see cref="FlickLogic.Strength01"/>, side -1 for a negative x and +1 otherwise (x exactly 0 included).</summary>
        public static (float strength01, float side) FlickToThrow(Vector2 velocityPx, float minPx, float fullPx)
            => (FlickLogic.Strength01(velocityPx.magnitude, minPx, fullPx), velocityPx.x < 0f ? -1f : 1f);

        /// <summary>from: where the hand lets go (world). strength01: FlickLogic.Strength01. side: +1 a sweep to the right, -1 to the left.
        /// seaY: the surface's height now. sandHeight: SandRelief.Height. Deterministic: no random.</summary>
        public static SkimPath Throw(Vector3 from, float strength01, float side, SkimTraits traits, float seaY, System.Func<float, float, float> sandHeight)
        {
            if (traits.Flutters) return Flutter(from, strength01, side, sandHeight);
            return ThrowAtSpeed(from, Mathf.Lerp(MinLaunch, MaxLaunch, Mathf.Clamp01(strength01)), side, traits, seaY, sandHeight);
        }

        /// <summary>The same law with the launch speed given in m/s (Throw maps the strength onto MinLaunch..MaxLaunch).</summary>
        public static SkimPath ThrowAtSpeed(Vector3 from, float launchSpeed, float side, SkimTraits traits, float seaY, System.Func<float, float, float> sandHeight)
        {
            float yaw = LaunchYawDeg * (side < 0f ? -1f : 1f) * Mathf.Deg2Rad, pitch = LaunchPitchDeg * Mathf.Deg2Rad;
            var heading = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            float h = launchSpeed * Mathf.Cos(pitch);
            var hops = new List<SkimHop>(14);
            var touches = new List<Vector3>(14);
            var times = new List<float>(14);
            var speeds = new List<float>(14);

            var pos = from;
            var vel = heading * h + Vector3.up * (launchSpeed * Mathf.Sin(pitch));
            float time = 0f;
            int skips = 0;
            float minSkip = SkimLaw.MinSkipSpeed(traits.Quality), kept = KeptSpeed(traits.Quality), rise = HopRise(traits.Quality);

            while (true)
            {
                float dur = Contact(pos, vel, seaY, sandHeight, out bool onSand, out bool immediate);
                hops.Add(new SkimHop(time, dur, pos, vel));
                var land = At(pos, vel, dur);
                time += dur;
                if (immediate && !onSand)
                {
                    // let go under the plane over submerged sand: it is in the water already and sinks where it is, no bounce
                    touches.Add(pos); times.Add(time); speeds.Add(h);
                    return new SkimPath(hops, touches, times, speeds, SkimEnd.Sank, pos, time, true);
                }
                if (onSand)
                {
                    land.y = sandHeight(land.x, land.z);
                    return new SkimPath(hops, touches, times, speeds, SkimEnd.OnSand, land, time, true);
                }
                land.y = seaY;
                touches.Add(land); times.Add(time); speeds.Add(h);
                if (h < minSkip || skips >= MaxSkips)
                    return new SkimPath(hops, touches, times, speeds, SkimEnd.Sank, land, time, true);
                skips++;
                h *= kept;
                pos = land;
                vel = heading * h + Vector3.up * (rise * h);
            }
        }

        static Vector3 At(Vector3 p, Vector3 v, float t) => new Vector3(p.x + v.x * t, p.y + v.y * t - 0.5f * Gravity * t * t, p.z + v.z * t);

        /// <summary>When a parabola from p with velocity v first comes down on the ground (the higher of the sea's plane and the sand).</summary>
        static float Contact(Vector3 p, Vector3 v, float seaY, System.Func<float, float, float> sandHeight, out bool onSand, out bool immediate)
        {
            float F(float t) { var q = At(p, v, t); return q.y - Mathf.Max(seaY, sandHeight(q.x, q.z)); }
            onSand = false; immediate = false;
            if (F(0f) < 0f) { immediate = true; onSand = sandHeight(p.x, p.z) > seaY; return 0f; }   // let go below the ground: on the sand, or in the water, at once
            float lo = 0f, hi = -1f;
            for (float t = Step; t <= MaxHopSeconds; t += Step)
            {
                if (F(t) < 0f) { hi = t; break; }
                lo = t;
            }
            if (hi < 0f) hi = MaxHopSeconds;
            for (int i = 0; i < 40; i++) { float mid = 0.5f * (lo + hi); if (F(mid) < 0f) hi = mid; else lo = mid; }
            var q = At(p, v, hi);
            onSand = sandHeight(q.x, q.z) > seaY;
            return hi;
        }

        static SkimPath Flutter(Vector3 from, float strength01, float side, System.Func<float, float, float> sandHeight)
        {
            float x = from.x + FlutterSide * (side < 0f ? -1f : 1f);
            float z = from.z + FlutterReach * Mathf.Clamp01(strength01) + 0.6f;
            var end = new Vector3(x, sandHeight(x, z), z);
            var hops = new List<SkimHop>(1) { new SkimHop(0f, FlutterSeconds, from, (end - from) / FlutterSeconds) };
            return new SkimPath(hops, new List<Vector3>(0), new List<float>(0), new List<float>(0), SkimEnd.Fluttered, end, FlutterSeconds, false);
        }

        public static float MinSkipSpeed(float quality) => Mathf.Lerp(14f, 4f, quality);   // m/s: under it a thing sinks
        public static float KeptSpeed(float quality) => Mathf.Lerp(0.55f, 0.82f, quality);  // the horizontal speed kept by a skip
        public static float HopRise(float quality) => Mathf.Lerp(0.08f, 0.14f, quality);    // the upward speed after a skip, as a share of the horizontal
    }
}
