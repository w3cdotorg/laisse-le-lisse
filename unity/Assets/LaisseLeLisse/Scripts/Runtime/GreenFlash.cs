using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The green flash: a rare last second of the sun. Pure.</summary>
    public static class GreenFlash
    {
        public const int OneIn = 40;
        public const float Seconds = 2.5f;
        public static readonly Color Tint = new Color(0.1f, 1f, 0.3f);

        /// <summary>True once in <see cref="OneIn"/> evenings: an integer hash of the seed, so the same seed gives the same answer.</summary>
        public static bool Tonight(int eveningSeed)
        {
            unchecked
            {
                var h = (uint)eveningSeed;
                h ^= h >> 16; h *= 0x85ebca6bu;
                h ^= h >> 13; h *= 0xc2b2ae35u;
                h ^= h >> 16;
                return h % (uint)OneIn == 0u;
            }
        }

        /// <summary>0 outside the last <see cref="Seconds"/> before the last light; inside, a smooth bump that is full between 0.5 s and 1.5 s.</summary>
        public static float Intensity(float minutes)
        {
            var s = (SunPath.LastLightMinutes - minutes) * 60f;   // seconds before the last light
            if (s <= 0f || s >= Seconds) return 0f;
            return Mathf.SmoothStep(0f, 1f, s / 0.5f) * (1f - Mathf.SmoothStep(0f, 1f, (s - 1.5f) / (Seconds - 1.5f)));
        }
    }
}
