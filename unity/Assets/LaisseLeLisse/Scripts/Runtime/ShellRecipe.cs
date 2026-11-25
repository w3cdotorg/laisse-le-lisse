using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// HDRP LayeredLit, three layers: 0 the surface as found, 1 what is under the chalk, 2 the wet surface.
    /// The mask: R = how much of layer 1 shows (wear), G = how much of layer 2 (wet where it is not worn).
    /// </summary>
    public sealed class ShellRecipe : MaterialRecipe
    {
        public static readonly ShellRecipe Instance = new ShellRecipe();

        public const float WetTint = 0.9f;           // at 0.75 a lick was nearly black on a limpet (by eye, 2026-11-10)
        public const float WornEdgeAtRest = 1.10f;   // relief above this shows the inner layer: nothing at polish 0
        public const float WornEdgePolished = 0.26f; // at polish 1 everything higher than this is worn through: all but the grooves (0.45 wore 14 % of a limpet: nothing was seen, 2026-11-11)
        public const float WornSoftness = 0.07f;
        public const float PolishCurve = 0.4f;       // the first strokes show most: a rib crest in two seconds of work (at 0.7, nothing before ten)

        // Smoothness remaps of the inner and the wet layers (by eye, 2026-11-10).
        public const float InnerSmoothMin = 0.80f, InnerSmoothMax = 0.93f;
        public const float WetSmoothMin = 0.75f, WetSmoothMax = 0.92f;
        public const float InnerNormalScale = 0.3f, WetNormalScale = 0.5f;

        // What Apply reaches at full polish (by eye, 2026-11-10): the outside's relief flattens, its smoothness floor rises, it darkens a little.
        public const float PolishedNormalScale = 0.35f, PolishedSmoothnessFloor = 0.45f, PolishedTint = 0.9f;

        /// <summary>How much of the inner layer shows at a texel of this relief (0..1) when the shell is this polished (0..1).</summary>
        public static float Wear(float relief01, float smoothness) => WearAtEdge(relief01, EdgeAt(smoothness));

        static float EdgeAt(float smoothness) => Mathf.Lerp(WornEdgeAtRest, WornEdgePolished, Mathf.Pow(Mathf.Clamp01(smoothness), PolishCurve));

        static float WearAtEdge(float relief01, float edge) => Smoothstep(edge - WornSoftness, edge + WornSoftness, relief01);

        /// <summary>
        /// The R byte of the layer mask for each relief byte (0..255) at this smoothness: <c>round(255 * Wear(relief / 255f, smoothness))</c>,
        /// with the edge and its <c>Pow</c> computed once instead of once per texel.
        /// </summary>
        internal static void ReliefTable(float smoothness, byte[] table)
        {
            float edge = EdgeAt(smoothness);
            for (int r = 0; r < 256; r++) table[r] = (byte)Mathf.RoundToInt(255f * WearAtEdge(r / 255f, edge));
        }

        static float Smoothstep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public override TextureFormat LayerMaskFormat => TextureFormat.RG16;
        public override int LayerMaskBytes => 2;
        public override bool MaskFollowsPolish => true;

        public override Material Template(FoundMaterials materials) => materials.Shell;

        public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture layerMask)
        {
            material.SetTexture("_BaseColorMap0", textures.Albedo);
            material.SetTexture("_BaseColorMap1", textures.Inner != null ? textures.Inner : textures.Albedo);   // no inner map: all chalk
            material.SetTexture("_BaseColorMap2", textures.WetAlbedo);
            for (int i = 0; i < 3; i++)
            {
                material.SetTexture("_NormalMap" + i, textures.Normal);
                material.SetTexture("_MaskMap" + i, textures.Mask);
            }
            material.SetTexture("_LayerMaskMap", layerMask);
            material.SetFloat("_SmoothnessRemapMin1", InnerSmoothMin);
            material.SetFloat("_SmoothnessRemapMax1", InnerSmoothMax);
            material.SetFloat("_SmoothnessRemapMin2", WetSmoothMin);
            material.SetFloat("_SmoothnessRemapMax2", WetSmoothMax);
            material.SetColor("_BaseColor2", new Color(WetTint, WetTint, WetTint, 1f));
            material.SetFloat("_NormalScale1", InnerNormalScale);
            material.SetFloat("_NormalScale2", WetNormalScale);
        }

        public override void Apply(Material material, float s)
        {
            material.SetFloat("_NormalScale0", Mathf.Lerp(1f, PolishedNormalScale, s));
            material.SetFloat("_SmoothnessRemapMin0", Mathf.Lerp(0f, PolishedSmoothnessFloor, s));
            material.SetFloat("_SmoothnessRemapMax0", 1f);
            float tint = Mathf.Lerp(1f, PolishedTint, s);
            material.SetColor("_BaseColor0", new Color(tint, tint, tint, 1f));
        }

        // Reused by every call: the recipe is a singleton and WriteLayerMask runs on the main thread only (a view's Update), so one buffer is safe.
        readonly byte[] reliefTable = new byte[256];

        public override void WriteLayerMask(byte[] dst, byte[] wet, int maskSize, FoundTextureData baked, float smoothness)
        {
            byte[] relief = baked != null ? baked.Relief : null;
            int size = baked != null ? baked.Size : 0;
            var table = reliefTable;
            ReliefTable(smoothness, table);
            for (int y = 0; y < maskSize; y++)
            {
                int sy = relief != null ? Mathf.Min(size - 1, (int)((y + 0.5f) * size / maskSize)) : 0;
                for (int x = 0; x < maskSize; x++)
                {
                    int i = y * maskSize + x;
                    int red = table[0];   // no relief: the lowest texel
                    if (relief != null)
                    {
                        int sx = Mathf.Min(size - 1, (int)((x + 0.5f) * size / maskSize));
                        red = table[relief[sy * size + sx]];
                    }
                    dst[2 * i] = (byte)red;
                    dst[2 * i + 1] = (byte)Mathf.RoundToInt(wet[i] * (255 - red) / 255f);
                }
            }
        }
    }
}
