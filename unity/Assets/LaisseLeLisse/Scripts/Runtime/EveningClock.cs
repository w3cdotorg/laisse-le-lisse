using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The evening's clock on the grève: minutes from sunset, real time. Pure. <see cref="Tick"/> says when the light
    /// should be written again (every <see cref="StepSeconds"/>, and after a restart or a nudge).
    /// </summary>
    public sealed class EveningClock
    {
        public const float StartMinutes = -10f, EndMinutes = 40f, StepSeconds = 2f, MaxTickSeconds = 0.1f;

        /// <summary>Diagnostic only; 1 is real time.</summary>
        public float Scale = 1f;

        public float Minutes { get; private set; } = StartMinutes;

        bool pending = true;     // the next tick must say true
        int lastStep;

        public void Restart(float at = StartMinutes)
        {
            Minutes = Mathf.Clamp(at, StartMinutes, EndMinutes);
            pending = true;
        }

        /// <summary>Moves the clock by some minutes (the readout's arrows); the next tick says true.</summary>
        public void Nudge(float minutes)
        {
            Minutes = Mathf.Clamp(Minutes + minutes, StartMinutes, EndMinutes);
            pending = true;
        }

        /// <summary>Advances by dt (clamped to 0..MaxTickSeconds, times Scale); true when the light needs a write.</summary>
        public bool Tick(float dtSeconds)
        {
            var dt = float.IsNaN(dtSeconds) ? 0f : Mathf.Clamp(dtSeconds, 0f, MaxTickSeconds);
            Minutes = Mathf.Clamp(Minutes + dt * Scale / 60f, StartMinutes, EndMinutes);
            var step = Mathf.FloorToInt(Minutes * 60f / StepSeconds);
            if (pending) { pending = false; lastStep = step; return true; }
            if (step == lastStep) return false;
            lastStep = step;
            return true;
        }
    }
}
