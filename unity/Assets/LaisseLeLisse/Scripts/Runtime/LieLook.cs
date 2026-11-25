using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The mouse's share of the gaze while lying (plan 25): offsets from the rest gaze, in degrees, that follow a clamped target with an
    /// exponential approach, so a flick is a lean and not a jump. Pure: no Unity object, no allocation.
    /// </summary>
    public sealed class LieLook
    {
        public const float DegreesPerPixel = 0.045f, SmoothSeconds = 0.18f;

        float targetPitch, targetSide, pitch, side;

        /// <summary>The smoothed pitch offset from the rest gaze, degrees (up = further back).</summary>
        public float Pitch => pitch;

        /// <summary>The smoothed side offset, degrees (right = positive).</summary>
        public float Side => side;

        /// <summary>y up = further back, x right = side +. The TARGET is clamped: restPitch + pitch stays in MinPitch..MaxPitch, |side| in MaxSide.</summary>
        public void Turn(Vector2 deltaPx, float restPitch)
        {
            if (float.IsNaN(deltaPx.x) || float.IsNaN(deltaPx.y) || float.IsInfinity(deltaPx.x) || float.IsInfinity(deltaPx.y) || float.IsNaN(restPitch)) return;   // a broken device's frame poisons nothing
            targetPitch = Mathf.Clamp(targetPitch + deltaPx.y * DegreesPerPixel, LiePose.MinPitch - restPitch, LiePose.MaxPitch - restPitch);
            targetSide = Mathf.Clamp(targetSide + deltaPx.x * DegreesPerPixel, -LiePose.MaxSide, LiePose.MaxSide);
        }

        /// <summary>Exponential approach of the target, time constant <see cref="SmoothSeconds"/>.</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f)) return;
            float k = 1f - Mathf.Exp(-dt / SmoothSeconds);
            pitch += (targetPitch - pitch) * k;
            side += (targetSide - side) * k;
        }

        /// <summary>The target back to 0, 0 (sitting up); <see cref="Tick"/> brings the offsets home.</summary>
        public void Home() { targetPitch = 0f; targetSide = 0f; }

        /// <summary>Everything 0 at once.</summary>
        public void Reset() { targetPitch = targetSide = pitch = side = 0f; }
    }
}
