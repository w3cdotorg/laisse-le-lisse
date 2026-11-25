using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Deterministic texture bake for a glass shard, pure (any thread). The texel loop is the drift bake's: latitude
    /// from the row, longitude from the column, noise on the unit direction so the seam is continuous.
    /// The dry skin is frosted (the tint pulled toward white, finely pitted); wet, it is the clear glass.
    /// The pits are drawn in the shard's own plane, not on the sphere of its UVs (see <see cref="PitPoint"/>).
    /// Values by eye, 2026-11-18.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public static class GlassTextures
    {
        const int SeedPit = 41;      // the fine pitting of the frost
        const int SeedPitCoarse = 42;
        const int SeedSmooth = 43;   // dry smoothness

        const float FrostWhiteBase = 0.18f, FrostWhiteByFrost = 0.12f;
        // Pits per face radius. A shard's face is the upper part of its UV sphere laid flat (GlassShard: the latitude falls
        // evenly from the pole to RimLatitude as the radius grows), so the pits are drawn in that plane, where they are
        // round on the glass; a texel is three times wider round the rim than along a radius, and at 22 per face radius a
        // pit is a millimetre on a 40 mm shard and four texels wide at 512 where the texels are widest (by eye, 2026-11-18).
        const float PitFine = 22f, PitCoarse = 6f, NormalStrength = 0.0022f;
        /// <summary>Radians: a shard's faces end and its rim begins at this latitude of its UVs (<see cref="GlassShard"/>).</summary>
        internal const float RimLatitude = 15f * Mathf.Deg2Rad;
        const float RimHeight = 0.3f;   // the rim's height in face radii, for the noise only

        /// <summary>
        /// Where a texel lies on a shard of face radius 1, flattened: the top face a disc at height 0, the rim a band of
        /// the unit cylinder, the bottom face a disc under it. Continuous, and round the seam too.
        /// </summary>
        internal static Vector3 PitPoint(float lat, float around)
        {
            float span = 0.5f * Mathf.PI - RimLatitude;
            float rho, h;
            if (lat >= RimLatitude) { rho = (0.5f * Mathf.PI - lat) / span; h = 0f; }
            else if (lat <= -RimLatitude) { rho = (0.5f * Mathf.PI + lat) / span; h = -RimHeight; }
            else { rho = 1f; h = -RimHeight * (RimLatitude - lat) / (2f * RimLatitude); }
            return new Vector3(rho * Mathf.Cos(around), h, rho * Mathf.Sin(around));
        }

        public static FoundTextureData Bake(GlassLook look, int seed, int size)
        {
            int n = size * size;
            var height = new float[n];
            var albedo = new Color32[n];
            var wet = new Color32[n];
            var mask = new Color32[n];

            // By eye, 2026-11-18: at 0.35 + 0.3 * Frost every colour was the same pale sand under a low sun.
            float toWhite = Mathf.Clamp01(FrostWhiteBase + FrostWhiteByFrost * look.Frost);
            Color tint = look.Tint;
            Color.RGBToHSV(tint.gamma, out float th, out float ts, out float tv);
            var clear = Color.HSVToRGB(th, Mathf.Clamp01(ts * 1.15f), Mathf.Clamp01(tv * 0.9f));   // by eye, 2026-11-18: at 0.8 the lick read as a dark stain
            clear.a = 1f;
            var clearSrgb = (Color32)clear;

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float lat = (v - 0.5f) * Mathf.PI;
                float cosPhi = Mathf.Cos(lat), sinPhi = Mathf.Sin(lat);
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float around = (u - 0.5f) * 2f * Mathf.PI;
                    var d = new Vector3(cosPhi * Mathf.Cos(around), sinPhi, cosPhi * Mathf.Sin(around));
                    int i = y * size + x;

                    var p = PitPoint(lat, around);
                    float pit = 0.7f * Noise3.Fbm(p * PitFine, seed + SeedPit, 2) + 0.3f * Noise3.Fbm(p * PitCoarse, seed + SeedPitCoarse, 2);   // about -1..1
                    height[i] = pit;

                    Color c = Color.Lerp(tint, Color.white, toWhite) * (1f + 0.06f * pit);
                    c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                    albedo[i] = c.gamma;
                    wet[i] = clearSrgb;

                    float s01 = Mathf.Clamp01(Noise3.Fbm(d * 8f, seed + SeedSmooth, 2) * 0.5f + 0.5f + 0.25f * pit);
                    mask[i] = new Color(0f, 1f, 0f, Mathf.Lerp(0.18f, 0.30f, s01));
                }
            }

            return new FoundTextureData
            {
                Size = size, Albedo = albedo, WetAlbedo = wet, Mask = mask,
                Normal = PebbleTextures.NormalsFromHeight(height, size, size * NormalStrength),
                Inner = null, Relief = null,
            };
        }
    }
}
