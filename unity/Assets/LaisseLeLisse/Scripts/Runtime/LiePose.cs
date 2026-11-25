using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Where the eye is and where it looks while lying on the sand (plan 25). The sky was built to be seen at the horizon, so lying is a move of the
    /// whole eye: it swings back on an arc about the hips (<see cref="PivotHeight"/> above the sand, <see cref="PivotForward"/> in front of the
    /// sitting eye) down to <see cref="HeadHeight"/> above the sand, while the gaze goes from the sitting pitch to a rest gaze that turns away from
    /// the sun. Pure statics: no Unity object, no allocation. Angles are degrees; pitch is up from +z (over 90 it is past the zenith, toward -z).
    /// </summary>
    public static class LiePose
    {
        public const float HeadHeight = 0.22f, PivotHeight = 0.12f, PivotForward = 0.10f;
        public const float RestPitch = 78f, MaxRestPitch = 112f, SunClearDeg = 55f;
        public const float MinPitch = 58f, MaxPitch = 118f, MaxSide = 42f;
        public const float SkyFromDeg = 8f, SkyToDeg = 45f;

        /// <summary>Smootherstep, clamped to 0..1.</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        /// <summary>The arc about the hips; e is the eased 0..1; e == 0 returns restEye itself.</summary>
        public static Vector3 Eye(Vector3 restEye, float groundY, float e)
        {
            if (!(e > 0f)) return restEye;
            e = Mathf.Min(e, 1f);
            var pivot = new Vector3(restEye.x, groundY + PivotHeight, restEye.z + PivotForward);
            float dy = restEye.y - pivot.y;
            float r = Mathf.Sqrt(PivotForward * PivotForward + dy * dy);
            float a0 = Mathf.Atan2(PivotForward, dy);
            float a1 = Mathf.Acos(Mathf.Clamp((HeadHeight - PivotHeight) / r, -1f, 1f));
            float a = Mathf.Lerp(a0, a1, e);
            return new Vector3(pivot.x, pivot.y + r * Mathf.Cos(a), pivot.z - r * Mathf.Sin(a));
        }

        /// <summary>Unit gaze; pitch up from +z (over 90: past the zenith, toward -z); side &gt; 0 leans toward +x (about the body's axis, z).</summary>
        public static Vector3 Direction(float pitchDeg, float sideDeg)
        {
            float p = pitchDeg * Mathf.Deg2Rad, s = sideDeg * Mathf.Deg2Rad;
            float sp = Mathf.Sin(p);
            return new Vector3(sp * Mathf.Sin(s), sp * Mathf.Cos(s), Mathf.Cos(p));
        }

        /// <summary>
        /// The yaw of rest, the side lean times e about the body's axis, the pitch lerped from the rest's own (looking down) to pitchDeg.
        /// e == 0 returns rest itself; e == 1 looks along <see cref="Direction"/> with the screen's top toward the land.
        /// </summary>
        public static Quaternion Rotation(Quaternion rest, float pitchDeg, float sideDeg, float e)
        {
            if (!(e > 0f)) return rest;
            e = Mathf.Min(e, 1f);
            Vector3 f0 = rest * Vector3.forward;
            float yaw = Mathf.Atan2(f0.x, f0.z) * Mathf.Rad2Deg;
            float restElevation = Mathf.Asin(Mathf.Clamp(f0.y, -1f, 1f)) * Mathf.Rad2Deg;
            float p = Mathf.Lerp(restElevation, pitchDeg, e);
            float side = sideDeg * e;
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = yawRot * Direction(p, side);
            float pr = p * Mathf.Deg2Rad, sr = side * Mathf.Deg2Rad;
            var up = yawRot * new Vector3(Mathf.Cos(pr) * Mathf.Sin(sr), Mathf.Cos(pr) * Mathf.Cos(sr), -Mathf.Sin(pr));
            return Quaternion.LookRotation(forward, up);
        }

        /// <summary>78, or further back (a degree at a time) until the sun is <see cref="SunClearDeg"/> away from the gaze, at most <see cref="MaxRestPitch"/>.</summary>
        public static float RestPitchFor(Vector3 towardSun)
        {
            if (!(towardSun.sqrMagnitude >= 1e-8f) || float.IsInfinity(towardSun.sqrMagnitude)) return RestPitch;   // no sun, or not a direction (NaN, infinite)
            float pitch = RestPitch;
            for (int i = 0; i < 64 && pitch < MaxRestPitch; i++)
            {
                if (Vector3.Angle(Direction(pitch, 0f), towardSun) >= SunClearDeg) break;
                pitch = Mathf.Min(pitch + 1f, MaxRestPitch);
            }
            return pitch;
        }

        /// <summary>How far the gaze is on the sky: 0 at <see cref="SkyFromDeg"/> and under, 1 at <see cref="SkyToDeg"/> and over, smoothstep between.</summary>
        public static float Sky01(float gazeElevationDeg)
        {
            float t = Mathf.Clamp01((gazeElevationDeg - SkyFromDeg) / (SkyToDeg - SkyFromDeg));
            return t * t * (3f - 2f * t);
        }
    }
}
