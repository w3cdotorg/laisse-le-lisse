using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The night's clock at la mer de lait: minutes after one arrives, real time. Pure; the shape of <see cref="EveningClock"/>.
    /// <see cref="Tick"/> says when the sky should be written again (every <see cref="StepSeconds"/>, and after a restart or a nudge).
    /// </summary>
    public sealed class NightClock
    {
        /// <summary>Three hours: as long as the Milky Way still stands on the sea in the sitting frame (by eye, 2026-11-24); then the sky stays as it is.</summary>
        public const float EndMinutes = 180f;
        public const float StepSeconds = 2f, MaxTickSeconds = 0.1f;

        /// <summary>Diagnostic only; 1 is real time.</summary>
        public float Scale = 1f;

        public float Minutes { get; private set; }

        bool pending = true;     // the next tick must say true
        int lastStep;

        public void Restart(float at = 0f)
        {
            Minutes = Mathf.Clamp(at, 0f, EndMinutes);
            pending = true;
        }

        /// <summary>Moves the clock by some minutes; the next tick says true.</summary>
        public void Nudge(float minutes)
        {
            Minutes = Mathf.Clamp(Minutes + minutes, 0f, EndMinutes);
            pending = true;
        }

        /// <summary>Advances by dt (clamped to 0..MaxTickSeconds, times Scale); true when the sky needs a write.</summary>
        public bool Tick(float dtSeconds)
        {
            var dt = float.IsNaN(dtSeconds) ? 0f : Mathf.Clamp(dtSeconds, 0f, MaxTickSeconds);
            Minutes = Mathf.Clamp(Minutes + dt * Scale / 60f, 0f, EndMinutes);
            var step = Mathf.FloorToInt(Minutes * 60f / StepSeconds);
            if (pending) { pending = false; lastStep = step; return true; }
            if (step == lastStep) return false;
            lastStep = step;
            return true;
        }
    }
}
