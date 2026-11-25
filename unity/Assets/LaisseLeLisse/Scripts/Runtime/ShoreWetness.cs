using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A grid over the sand remembering when each texel was last under water; it dries linearly
    /// over <see cref="DrySeconds"/>. Pure, like <see cref="WetMask"/> for the pebbles.
    /// </summary>
    public sealed class ShoreWetness
    {
        public readonly int Size;
        public readonly float DrySeconds;
        /// <summary>The sand square the grid covers (planar, like <see cref="SandMesh"/>'s UV0).</summary>
        public readonly float SandSize, CentreZ;
        /// <summary>Metres of water margin over which a texel goes from dry to fully wet (the swash's thin edge).</summary>
        public const float FeatherMetres = 0.02f;
        readonly float[] wetAt;
        readonly float[] level;   // 0..1 wetness at the time of the mark; a feathered edge is partly wet
        readonly float[] sand;    // sand height per texel, tabulated once (the relief costs five noise evaluations)
        float latest = float.NegativeInfinity;

        public ShoreWetness(int size, float drySeconds = 50f, float sandSize = 30f, float centreZ = SandRelief.WaterlineZ)
        {
            Size = size; DrySeconds = drySeconds; SandSize = sandSize; CentreZ = centreZ;
            wetAt = new float[size * size];
            level = new float[size * size];
            sand = new float[size * size];
            for (int i = 0; i < wetAt.Length; i++) wetAt[i] = float.NegativeInfinity;
        }

        /// <summary>Tabulates the sand height at every texel centre; call once before <see cref="MarkUnderWater"/>.</summary>
        public void SetSandHeights(Func<float, float, float> sandHeightAt)
        {
            for (int y = 0; y < Size; y++)
            {
                float z = TexelZ(y);
                for (int x = 0; x < Size; x++) sand[y * Size + x] = sandHeightAt(TexelX(x), z);
            }
        }

        float TexelX(int x) => (((x + 0.5f) / Size) - 0.5f) * SandSize;
        float TexelZ(int y) => (((y + 0.5f) / Size) - 0.5f) * SandSize + CentreZ;

        /// <summary>Wets a texel to <paramref name="wetness"/> (0..1) now; a weaker pass never dries what is already wetter.</summary>
        public void Mark(int x, int y, float now, float wetness = 1f)
        {
            int i = y * Size + x;
            if (wetness <= 0f || wetness < WeightOf(i, now)) return;
            wetAt[i] = now; level[i] = wetness;
            if (now > latest) latest = now;
        }

        public float Weight(int x, int y, float now) => WeightOf(y * Size + x, now);

        float WeightOf(int i, float now)
        {
            float at = wetAt[i];
            if (float.IsNegativeInfinity(at)) return 0f;
            return level[i] * Mathf.Clamp01(1f - (now - at) / DrySeconds);
        }

        public bool AnyWet(float now) => now - latest < DrySeconds;

        public void WriteR8(float now, byte[] dst)
        {
            for (int i = 0; i < wetAt.Length; i++) dst[i] = (byte)Mathf.RoundToInt(WeightOf(i, now) * 255f);
        }

        /// <summary>UV0 of <see cref="SandMesh"/>: planar over the square of <paramref name="size"/> centred on (0, centreZ).</summary>
        public static Vector2 SandUv(Vector2 worldXZ, float size, float centreZ)
            => new Vector2(worldXZ.x / size + 0.5f, (worldXZ.y - centreZ) / size + 0.5f);

        /// <summary>
        /// Marks every texel of the band whose water surface tops the sand (within <paramref name="allowance"/>,
        /// metres of base swell the deformation buffer does not carry), feathered over <see cref="FeatherMetres"/>
        /// of margin so a flat sheet on the shallow slope leaves no texel stairs. The uprush is continuous from the
        /// sea (plan 8): per column, everything seaward of the landward-most wet texel is wet too, so a run-up bump
        /// cut off from the sea by a dry strip leaves no isolated patch. The water height is world metres at (x, z);
        /// the sand comes from the table of <see cref="SetSandHeights"/>.
        /// </summary>
        public void MarkUnderWater(Func<float, float, float> waterHeightAt, float bandMinZ, float bandMaxZ, float allowance, float now)
        {
            for (int x = 0; x < Size; x++)
            {
                float wx = TexelX(x);
                bool reached = false;
                for (int y = 0; y < Size; y++)
                {
                    float z = TexelZ(y);
                    if (z < bandMinZ || z > bandMaxZ) continue;
                    float margin = waterHeightAt(wx, z) + allowance - sand[y * Size + x];
                    if (margin > -FeatherMetres * 0.5f)
                    {
                        Mark(x, y, now, Mathf.Clamp01(margin / FeatherMetres + 0.5f));
                        if (margin > 0f) reached = true;
                    }
                    else if (reached) Mark(x, y, now, 1f);   // under the sheet between the front and the sea
                }
            }
        }

        public static Vector2Int TexelOf(Vector2 worldXZ, int size, float sandSize, float centreZ)
        {
            var uv = SandUv(worldXZ, sandSize, centreZ);
            return new Vector2Int(Mathf.Clamp((int)(uv.x * size), 0, size - 1), Mathf.Clamp((int)(uv.y * size), 0, size - 1));
        }

        public static Vector2 SandWorld(Vector2 uv, float size, float centreZ)
            => new Vector2((uv.x - 0.5f) * size, (uv.y - 0.5f) * size + centreZ);
    }
}
