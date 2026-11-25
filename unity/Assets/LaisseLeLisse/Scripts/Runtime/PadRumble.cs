using UnityEngine;
using UnityEngine.InputSystem;

namespace LaisseLeLisse
{
    /// <summary>The pad's answer to the trackpad's taps (plan 24): one short pulse at a time on the (low, high) motors. Pure schedule.</summary>
    public sealed class PadRumble
    {
        float low, high, remaining;

        public static (float low, float high, float seconds) Of(HapticPattern p)
        {
            switch (p)
            {
                case HapticPattern.Alignment: return (0f, 0.10f * (1f - Mathf.Clamp01(PolishGrain.Smoothness)), 0.02f);   // the grain: one frame, rougher while the thing is rough
                case HapticPattern.LevelChange: return (0.28f, 0.10f, 0.08f);  // a landing
                default: return (0.12f, 0.12f, 0.06f);                         // a postcard
            }
        }

        /// <summary>A grain whatever its trackpad pattern (the trackpad's pattern lightens with smoothness; the pad's grain thins instead).</summary>
        public static (float low, float high, float seconds) OfGrain() => Of(HapticPattern.Alignment);

        public void Pulse(HapticPattern p) { var v = Of(p); low = v.low; high = v.high; remaining = v.seconds; }

        public void Pulse(HapticPattern p, bool grain) { var v = grain ? OfGrain() : Of(p); low = v.low; high = v.high; remaining = v.seconds; }

        public void Stop() { low = high = 0f; remaining = 0f; }

        /// <summary>The motors now; a pulse is on while at least half a frame of its time is left at the start of the step.</summary>
        public (float low, float high) Step(float dt)
        {
            if (remaining < dt * 0.5f) { remaining = 0f; return (0f, 0f); }   // a pulse is as many whole frames as fit its time, not one more
            remaining -= dt;
            return (low, high);
        }
    }

    /// <summary>The thin device side: motor speeds written only on change.</summary>
    public static class PadMotors
    {
        static float lastLow, lastHigh;

        public static void Apply(Gamepad g, (float low, float high) v)
        {
            if (g == null) { lastLow = lastHigh = 0f; return; }
            if (v.low == lastLow && v.high == lastHigh) return;
            lastLow = v.low; lastHigh = v.high;
            try { g.SetMotorSpeeds(v.low, v.high); } catch (System.Exception) { }
        }

        public static void Reset() { lastLow = lastHigh = 0f; }

        /// <summary>Motors to zero now (focus lost, quit, the pad gone).</summary>
        public static void Silence(Gamepad g)
        {
            lastLow = lastHigh = 0f;
            if (g == null) return;
            try { g.ResetHaptics(); g.SetMotorSpeeds(0f, 0f); } catch (System.Exception) { }
        }
    }
}
