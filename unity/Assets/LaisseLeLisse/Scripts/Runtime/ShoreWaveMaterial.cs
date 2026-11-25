using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The shore-wave decal's material properties, as HDRP's own WaterDeformer migration computes them
    /// (Legacy/WaterDeformer.cs): lengths and speeds are fractions of the region's longest side, the
    /// speed is given in km/h. One place for the builder (material asset) and the dresser (property block).
    /// </summary>
    public static class ShoreWaveMaterial
    {
        public const float ShoreWaveType = 3f;
        public const float KmhToMs = 1f / 3.6f;
        public static readonly Vector2 WaveBlend = new Vector2(0.3f, 0.6f);
        public static readonly Vector2 BreakingRange = new Vector2(0.55f, 0.75f);
        public static readonly Vector2 DeepFoamRange = new Vector2(0.4f, 0.7f);

        public static float WaveLength01(float waveLengthMetres, Vector2 regionSize) => waveLengthMetres / Mathf.Max(regionSize.x, regionSize.y);
        public static float WaveSpeed01(float speedKmh, Vector2 regionSize) => speedKmh * KmhToMs / Mathf.Max(regionSize.x, regionSize.y);

        public static void Configure(Material m, BeachPreset p, Vector2 regionSize)
        {
            m.SetFloat("_TYPE", ShoreWaveType);
            m.SetFloat("_AffectFoam", 1f);
            m.SetFloat("_Wave_Length", WaveLength01(p.SwellWaveLength, regionSize));
            m.SetFloat("_Wave_Speed", WaveSpeed01(p.SwellSpeed, regionSize));
            m.SetFloat("_Skipped_Waves", p.SwellRepetition);
            m.SetFloat("_Wave_Offset", 0f);
            m.SetVector("_Wave_Blend", WaveBlend);
            m.SetVector("_Breaking_Range", BreakingRange);
            m.SetVector("_Deep_Foam_Range", DeepFoamRange);
        }

        public static void Fill(MaterialPropertyBlock b, BeachPreset p, Vector2 regionSize)
        {
            b.SetFloat("_Wave_Length", WaveLength01(p.SwellWaveLength, regionSize));
            b.SetFloat("_Wave_Speed", WaveSpeed01(p.SwellSpeed, regionSize));
            b.SetFloat("_Skipped_Waves", p.SwellRepetition);
        }
    }
}
