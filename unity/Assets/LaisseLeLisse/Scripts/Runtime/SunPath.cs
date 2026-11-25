using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The sun of a sunset as the turn of the sky about the celestial pole. Minute 0 has the disc centre on
    /// the horizon, straight ahead (+z); +x is to the right, +y up.
    /// </summary>
    public static class SunPath
    {
        public const float LatitudeDeg = 47.7f, SunsetAzimuthDeg = 250f, DegreesPerMinute = 0.25f, DiscRadiusDeg = 0.265f;

        /// <summary>Unit vector to the celestial pole; north is 110 degrees clockwise from the sunset azimuth.</summary>
        public static Vector3 Pole { get; } = ComputePole();

        static Vector3 ComputePole()
        {
            var phi = LatitudeDeg * Mathf.Deg2Rad; var north = (360f - SunsetAzimuthDeg) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(phi) * Mathf.Sin(north), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Cos(north));
        }

        /// <summary>How far the sky has turned since minute 0, about <see cref="Pole"/>.</summary>
        public static Quaternion Turn(float minutes) => Quaternion.AngleAxis(DegreesPerMinute * minutes, Pole);

        /// <summary>Unit vector toward the sun.</summary>
        public static Vector3 SunDirection(float minutes) => Turn(minutes) * Vector3.forward;

        public static float ElevationDeg(float minutes) => Mathf.Asin(Mathf.Clamp(SunDirection(minutes).y, -1f, 1f)) * Mathf.Rad2Deg;

        /// <summary>Degrees to the right of the sunset azimuth (+z); right is positive.</summary>
        public static float AzimuthOffsetDeg(float minutes)
        {
            var d = SunDirection(minutes);
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>The directional light's rotation: it looks away from the sun.</summary>
        public static Quaternion LightRotation(float minutes) => Quaternion.LookRotation(-SunDirection(minutes));

        /// <summary>The minute the upper limb leaves the horizon (disc centre at -DiscRadiusDeg).</summary>
        public static float LastLightMinutes { get; } = FindLastLight();

        static float FindLastLight()
        {
            float lo = 0f, hi = 10f;
            for (var i = 0; i < 60; i++)
            {
                var mid = 0.5f * (lo + hi);
                if (ElevationDeg(mid) > -DiscRadiusDeg) lo = mid; else hi = mid;
            }
            return 0.5f * (lo + hi);
        }
    }
}
