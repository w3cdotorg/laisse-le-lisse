using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// HDRP LayeredLit, three layers, like the shell's: 0 the stone as found, 1 what polishing reveals, 2 the wet stone.
    /// The layer mask: R = how much of layer 1 shows (the reveal, where the bake's relief says something is hidden),
    /// G = how much of layer 2 (wet where the reveal does not show). The stone's own numbers (layers 0 and 2) are
    /// <see cref="StoneRecipe"/>'s, so a hidden stone looks like any other until it is rubbed.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public sealed class RevealRecipe : MaterialRecipe
    {
        public static readonly RevealRecipe Instance = new RevealRecipe();

        // First values (plan 21, 2026-11-18), to be moved by eye: a feature of strength 1 shows from RevealStart,
        // one of strength 0 from RevealEnd, each fading in over 2 * RevealSoftness.
        public const float RevealStart = 0.30f, RevealEnd = 0.80f, RevealSoftness = 0.08f;
        // What the revealed layer shows: smooth like a cut stone, nearly flat.
        public const float InnerSmoothMin = 0.70f, InnerSmoothMax = 0.92f, InnerNormalScale = 0.25f;

        /// <summary>How much of the revealed layer shows at a texel of this strength (0..1) when the stone is this polished (0..1).</summary>
        public static float Shown(float strength01, float smoothness)
        {
            float edge = Mathf.Lerp(RevealEnd, RevealStart, Mathf.Clamp01(strength01));
            return ShownAtEdge(edge, smoothness);
        }

        static float ShownAtEdge(float edge, float smoothness) => Smoothstep(edge - RevealSoftness, edge + RevealSoftness, smoothness);

        /// <summary>
        /// The R byte of the layer mask for each relief byte at this smoothness: 0 for 0 (nothing hidden), else
        /// <c>round(255 * Shown((r - 1) / 254f, smoothness))</c>.
        /// </summary>
        internal static void ReliefTable(float smoothness, byte[] table)
        {
            table[0] = 0;
            for (int r = 1; r < 256; r++) table[r] = (byte)Mathf.RoundToInt(255f * Shown((r - 1) / 254f, smoothness));
        }

        static float Smoothstep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public const float HoleStart = 0.45f, HoleEnd = 0.90f;   // first values (plan 21, 2026-11-18), to be moved by eye
        /// <summary>
        /// The alpha cutoff of a stone polished this much (0..1): 0 up to <see cref="HoleStart"/> (nothing is clipped), 0.995 from
        /// <see cref="HoleEnd"/>, a smoothstep between. A texel is clipped while its alpha is under it, so a hole, whose alpha
        /// grows from 0 at its middle to 255 at its edge, opens from the middle as the stone is polished; a stone without a
        /// hole has every alpha at 255 and is never clipped (the cutoff never reaches 1).
        /// </summary>
        public static float HoleCutoff(float smoothness) => 0.995f * Smoothstep(HoleStart, HoleEnd, smoothness);

        public override TextureFormat LayerMaskFormat => TextureFormat.RG16;
        public override int LayerMaskBytes => 2;
        public override bool MaskFollowsPolish => true;

        public override Material Template(FoundMaterials materials) => materials.Reveal;

        public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture layerMask)
        {
            var stone = ((RevealLook)look).Stone;
            material.SetTexture("_BaseColorMap0", textures.Albedo);
            material.SetTexture("_BaseColorMap1", textures.Inner != null ? textures.Inner : textures.Albedo);   // no inner map: nothing hidden
            material.SetTexture("_BaseColorMap2", textures.WetAlbedo);
            for (int i = 0; i < 3; i++)
            {
                material.SetTexture("_NormalMap" + i, textures.Normal);
                material.SetTexture("_MaskMap" + i, textures.Mask);
            }
            material.SetTexture("_LayerMaskMap", layerMask);
            // The wet stone is the stone recipe's layer 1.
            float wetMin = Mathf.Max(StoneRecipe.WetGlossFloor, stone.WetSmoothMin);
            float wetMax = Mathf.Max(wetMin, stone.WetSmoothMax);
            material.SetFloat("_SmoothnessRemapMin2", wetMin);
            material.SetFloat("_SmoothnessRemapMax2", wetMax);
            material.SetColor("_BaseColor2", new Color(StoneRecipe.WetTint, StoneRecipe.WetTint, StoneRecipe.WetTint, 1f));
            // What is revealed.
            material.SetFloat("_SmoothnessRemapMin1", InnerSmoothMin);
            material.SetFloat("_SmoothnessRemapMax1", InnerSmoothMax);
            material.SetFloat("_NormalScale1", InnerNormalScale);
            material.SetFloat("_AlphaCutoff", 0f);   // Apply sets it from the polish: only a hole has alpha under 255
        }

        public override void Apply(Material material, float s)
        {
            material.SetFloat("_NormalScale0", Mathf.Lerp(1.0f, StoneRecipe.PolishedNormal, s));
            material.SetFloat("_SmoothnessRemapMin0", Mathf.Lerp(0f, StoneRecipe.PolishedFloor, s));
            material.SetFloat("_SmoothnessRemapMax0", 1f);
            float tint = Mathf.Lerp(1f, StoneRecipe.PolishedTint, s);
            material.SetColor("_BaseColor0", new Color(tint, tint, tint, 1f));
            material.SetFloat("_NormalScale2", Mathf.Lerp(0.6f, 0.15f, s));   // the stone's wet layer
            material.SetFloat("_AlphaCutoff", HoleCutoff(s));   // a hole opens from its middle
        }

        // Scratch for the relief table, one per thread: the recipe is a singleton and a golden test calls WriteLayerMask on a worker while the main thread may too.
        [System.ThreadStatic] static byte[] reliefTable;

        public override void WriteLayerMask(byte[] dst, byte[] wet, int maskSize, FoundTextureData baked, float smoothness)
        {
            byte[] relief = baked != null ? baked.Relief : null;
            int size = baked != null ? baked.Size : 0;
            var table = reliefTable ?? (reliefTable = new byte[256]);
            ReliefTable(smoothness, table);
            for (int y = 0; y < maskSize; y++)
            {
                int sy = relief != null ? Mathf.Min(size - 1, (int)((y + 0.5f) * size / maskSize)) : 0;
                for (int x = 0; x < maskSize; x++)
                {
                    int i = y * maskSize + x;
                    int red = table[0];   // no relief: nothing hidden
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
