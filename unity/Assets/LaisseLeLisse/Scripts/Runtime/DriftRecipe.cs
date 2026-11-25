using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The stone's two layers (dry, wet) with a drift thing's own numbers: what rubbing does comes from the palette.
    /// Does not use StoneRecipe: a stone's recipe is retuned on its own.
    /// FROZEN with generator 300 (2026-11-12): a changed number here changes every kept drift thing's rubbed and licked look;
    /// a new look is a new generator version.
    /// </summary>
    public sealed class DriftRecipe : MaterialRecipe
    {
        public const float WetTint = 0.7f;           // darkening of the wet layer, so a lick reads on a pale feather
        public const float WetGlossFloor = 0.6f;     // wet smoothness never below this
        public const float DryNormalScale = 1f;      // the dry normal's strength before any rubbing (_NormalScale0 at 0)
        public const float WetNormalScaleAtRest = 0.6f;   // the wet layer's normal strength, unrubbed
        public const float WetNormalScalePolished = 0.15f; // ... and fully rubbed
        public const float DrySmoothnessMax = 1f;    // the masks hold the absolute smoothness: the dry remap's top is fixed

        static readonly DriftRecipe[] Instances = Make();

        static DriftRecipe[] Make()
        {
            var all = new DriftRecipe[DriftPalettes.All.Count];
            for (int i = 0; i < all.Length; i++) all[i] = new DriftRecipe(DriftPalettes.All[i]);
            return all;
        }

        readonly DriftPalette palette;

        DriftRecipe(DriftPalette palette) { this.palette = palette; }

        /// <summary>One immutable instance per species.</summary>
        public static DriftRecipe For(DriftSpecies species) => Instances[(int)species];

        public override Material Template(FoundMaterials materials) => materials.Stone;

        public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask)
        {
            var p = ((DriftLook)look).Palette;
            material.SetTexture("_BaseColorMap0", textures.Albedo);
            material.SetTexture("_BaseColorMap1", textures.WetAlbedo);
            material.SetTexture("_NormalMap0", textures.Normal);
            material.SetTexture("_NormalMap1", textures.Normal);
            material.SetTexture("_MaskMap0", textures.Mask);
            material.SetTexture("_MaskMap1", textures.Mask);
            material.SetTexture("_LayerMaskMap", wetMask);
            float wetMin = Mathf.Max(WetGlossFloor, p.WetSmoothMin);
            float wetMax = Mathf.Max(wetMin, p.WetSmoothMax);
            material.SetFloat("_SmoothnessRemapMin1", wetMin);
            material.SetFloat("_SmoothnessRemapMax1", wetMax);
            material.SetColor("_BaseColor1", new Color(WetTint, WetTint, WetTint, 1f));
        }

        public override void Apply(Material material, float s)
        {
            material.SetFloat("_NormalScale0", Mathf.Lerp(DryNormalScale, palette.PolishedNormal, s));
            // The masks hold the absolute dry smoothness; polishing lifts the floor.
            material.SetFloat("_SmoothnessRemapMin0", Mathf.Lerp(0f, palette.PolishedFloor, s));
            material.SetFloat("_SmoothnessRemapMax0", DrySmoothnessMax);
            float tint = Mathf.Lerp(1f, palette.PolishedTint, s);
            material.SetColor("_BaseColor0", new Color(tint, tint, tint, 1f));
            material.SetFloat("_NormalScale1", Mathf.Lerp(WetNormalScaleAtRest, WetNormalScalePolished, s));
        }
    }
}
