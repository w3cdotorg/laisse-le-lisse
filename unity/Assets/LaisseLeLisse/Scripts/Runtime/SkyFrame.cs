using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The frames of the night sky. Equatorial: x to the vernal equinox, y to the north celestial pole, z to right
    /// ascension 6 h. World: +x right, +y up, +z straight ahead; azimuth runs clockwise from north seen from above.
    /// </summary>
    public static class SkyFrame
    {
        /// <summary>The sun's right ascension on an October 28th: its declination is the one SunPath sets at azimuth 250 from 47.7 north.</summary>
        public const float GreveSunRaHours = 14.18f;
        /// <summary>La mer de lait: local sidereal time when one arrives, and the azimuth one looks at (by eye, 2026-11-24).</summary>
        public const float NightLstHours = 20.3f, NightViewAzimuthDeg = 227f;

        /// <summary>Unit vector of a right ascension (hours) and declination (degrees).</summary>
        public static Vector3 Equatorial(float raHours, float decDeg)
        {
            var ra = raHours * 15f * Mathf.Deg2Rad; var dec = decDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(dec) * Mathf.Cos(ra), Mathf.Sin(dec), Mathf.Cos(dec) * Mathf.Sin(ra));
        }

        /// <summary>World unit vector of an altitude and an azimuth (clockwise from north) when the beach looks at viewAzimuthDeg.</summary>
        public static Vector3 Horizontal(float altitudeDeg, float azimuthDeg, float viewAzimuthDeg)
        {
            var alt = altitudeDeg * Mathf.Deg2Rad; var d = (azimuthDeg - viewAzimuthDeg) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(alt) * Mathf.Sin(d), Mathf.Sin(alt), Mathf.Cos(alt) * Mathf.Cos(d));
        }

        /// <summary>The celestial pole: due north at an altitude equal to the latitude.</summary>
        public static Vector3 Pole(float latitudeDeg, float viewAzimuthDeg) => Horizontal(latitudeDeg, 0f, viewAzimuthDeg);

        /// <summary>Equatorial to world: the point of the equator at the sidereal time stands on the meridian, due south, at 90 - latitude.</summary>
        public static Quaternion ToWorld(float lstHours, float latitudeDeg, float viewAzimuthDeg)
            => Quaternion.LookRotation(Horizontal(90f - latitudeDeg, 180f, viewAzimuthDeg), Pole(latitudeDeg, viewAzimuthDeg))
               * Quaternion.Inverse(Quaternion.LookRotation(Equatorial(lstHours, 0f), Vector3.up));

        /// <summary>The sun's declination on la grève's evening, degrees (about -13.3).</summary>
        public static float GreveSunDecDeg { get; } = Mathf.Asin(SunPath.Pole.z) * Mathf.Rad2Deg;

        static readonly Quaternion GreveBase = Quaternion.LookRotation(Vector3.forward, SunPath.Pole)
            * Quaternion.Inverse(Quaternion.LookRotation(Equatorial(GreveSunRaHours, GreveSunDecDeg), Vector3.up));

        /// <summary>La grève's sky `minutes` from sunset: the sun is at +z at minute 0 and the sky turns about the pole.</summary>
        public static Quaternion Greve(float minutes) => SunPath.Turn(minutes) * GreveBase;

        static readonly Quaternion NightBase = ToWorld(NightLstHours, SunPath.LatitudeDeg, NightViewAzimuthDeg);
        static readonly Vector3 NightPole = Pole(SunPath.LatitudeDeg, NightViewAzimuthDeg);

        /// <summary>La mer de lait's sky, `minutes` after one arrives.</summary>
        public static Quaternion Night(float minutes) => Quaternion.AngleAxis(SunPath.DegreesPerMinute * minutes, NightPole) * NightBase;

        /// <summary>Equatorial direction of the evening star (a planet, not in the catalogue): 20 minutes after sunset, 5.5 degrees up, 14 left of the sun.</summary>
        public static Vector3 EveningStar { get; } = Quaternion.Inverse(Greve(20f)) * Horizontal(5.5f, SunPath.SunsetAzimuthDeg - 14f, SunPath.SunsetAzimuthDeg);

        /// <summary>
        /// Equatorial to the frame of the Milky Way's cube (Sky/MilkyWay.exr as Unity imports its plate carree: right ascension 0 h on +z,
        /// growing toward -x).
        /// </summary>
        public static Quaternion MapToCube { get; } = Quaternion.LookRotation(Vector3.left, Vector3.up);

        /// <summary>The physical sky's space rotation that lays the map under the stars of a sky (HDRP reads the cube at its inverse times the world direction).</summary>
        public static Quaternion CubeRotation(Quaternion sky) => sky * Quaternion.Inverse(MapToCube);
    }
}
