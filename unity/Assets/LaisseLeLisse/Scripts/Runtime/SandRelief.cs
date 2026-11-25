using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The beach's height field: a plain 3 % slope within arm's reach, low noise beyond it so
    /// the still-water line meanders instead of being a straight intersection (plan 6).
    /// </summary>
    public static class SandRelief
    {
        public const float Slope = 0.03f;
        public const float WaterlineZ = 6f;

        public static float Height(float x, float z)
        {
            float slope = -(z - WaterlineZ) * Slope;
            float ramp = Ramp(z);
            if (ramp <= 0f) return slope;
            // Both bands are stretched along z (periods 4x longer than along x): the waterline meanders through
            // the x variation while the z gradient stays under the slope, so no dip can hold a pool (plan 6b test).
            float broad = 0.05f * Noise3.Fbm(new Vector3(x / 6f, 0f, z / 24f), 61, 3);
            float fine = 0.010f * Noise3.Fbm(new Vector3(x / 4f, 0.5f, z / 16f), 62, 2);
            return slope + ramp * (broad + fine);
        }

        /// <summary>0 within reach (z ≤ 1.5), 1 from z 4 on.</summary>
        public static float Ramp(float z) => Mathf.SmoothStep(0f, 1f, (z - 1.5f) / 2.5f);
    }
}
