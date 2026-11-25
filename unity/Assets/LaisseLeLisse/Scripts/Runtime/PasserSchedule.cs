using System;

namespace LaisseLeLisse
{
    public enum PasserKind { Gull, Star }

    /// <summary>
    /// When something crosses the sky of one who lies down (plan 25). Pure: a clock and a seeded draw. The first one comes after a first gap
    /// of lying; the gaps after it are drawn from an exponential law and clamped. Not lying, the wait starts over (a first gap again).
    /// </summary>
    public sealed class PasserSchedule
    {
        public const float GullFirstMin = 14f, GullFirstMax = 40f, GullMean = 75f, GullMin = 35f, GullMax = 200f;
        public const float StarFirstMin = 10f, StarFirstMax = 30f, StarMean = 50f, StarMin = 15f, StarMax = 150f;

        readonly Random rng;
        float wait;         // seconds of lying still to wait
        bool armed;         // a wait has been drawn for this stretch of lying
        PasserKind armedFor; // and for which kind: when the stars come out, a gull's wait (up to 200 s) is not a star's
        bool forced;

        public PasserSchedule(int seed) { rng = new Random(seed); }

        /// <summary>True on the frame one is due. Not lying: the wait starts over.</summary>
        public bool Tick(float dt, bool lying, PasserKind kind)
        {
            if (!lying) { armed = false; return false; }
            if (forced) { forced = false; wait = DrawGap(rng, kind); armed = true; armedFor = kind; return true; }
            if (!armed || armedFor != kind) { wait = DrawFirst(rng, kind); armed = true; armedFor = kind; }
            if (dt > 0f) wait -= dt;   // a frame that is no time (a pause, a NaN) is no wait
            if (wait > 0f) return false;
            wait = DrawGap(rng, kind);
            return true;
        }

        /// <summary>The next <see cref="Tick"/> while lying says true (the smoke, the readout).</summary>
        public void Force() { forced = true; }

        public static float DrawFirst(Random rng, PasserKind kind)
        {
            float u = (float)rng.NextDouble();
            return kind == PasserKind.Gull ? GullFirstMin + u * (GullFirstMax - GullFirstMin) : StarFirstMin + u * (StarFirstMax - StarFirstMin);
        }

        /// <summary>An exponential gap (mean 75 s for gulls, 50 s for stars) clamped to 35..200 and 15..150.</summary>
        public static float DrawGap(Random rng, PasserKind kind)
        {
            double u = rng.NextDouble();
            float e = (float)-Math.Log(1.0 - u);   // u in [0,1): finite
            return kind == PasserKind.Gull ? Math.Clamp(GullMean * e, GullMin, GullMax) : Math.Clamp(StarMean * e, StarMin, StarMax);
        }
    }
}
