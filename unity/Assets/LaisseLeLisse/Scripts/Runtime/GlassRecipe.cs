using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The stone's two layers (frosted, clear when wet) with a glass shard's own numbers, on a translucent template of its own
    /// (a diffusion profile on both layers): light comes through, and more where the glass is wet (thinner, more transmitting).
    /// First values (2026-11-18), to be moved by eye. Polishing gives glass a satin skin: the frost is etched, a thumb does not clear it.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public sealed class GlassRecipe : MaterialRecipe
    {
        public static readonly GlassRecipe Instance = new GlassRecipe();

        public const float WetSmoothMin = 0.85f, WetSmoothMax = 0.95f;   // clear glass, wet
        public const float PolishedFloor = 0.40f;                        // the satin skin at smoothness 1
        public const float DryNormalScale = 1f, PolishedNormal = 0.5f;
        public const float WetNormalScale = 0.2f;                        // water fills the frost's pits
        public const float FrostedThickness = 0.25f, WetThickness = 0f;              // remapped by the profile's 0 to 6 mm: frost scatters, wet is clear (by eye, 2026-11-18: against the sun a wet shard at 0.05 was no brighter than a dry one)
        public const float FrostedTransmission = 0.7f, WetTransmission = 1f;

        GlassRecipe() { }

        public override Material Template(FoundMaterials materials) => materials.Glass;

        public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask)
        {
            material.SetTexture("_BaseColorMap0", textures.Albedo);
            material.SetTexture("_BaseColorMap1", textures.WetAlbedo);
            material.SetTexture("_NormalMap0", textures.Normal);
            material.SetTexture("_NormalMap1", textures.Normal);
            material.SetTexture("_MaskMap0", textures.Mask);
            material.SetTexture("_MaskMap1", textures.Mask);
            material.SetTexture("_LayerMaskMap", wetMask);
            material.SetFloat("_SmoothnessRemapMin1", WetSmoothMin);
            material.SetFloat("_SmoothnessRemapMax1", WetSmoothMax);
            material.SetColor("_BaseColor1", Color.white);   // no extra tint: the wet albedo is the clear glass
            material.SetFloat("_Thickness0", FrostedThickness);
            material.SetFloat("_Thickness1", WetThickness);
            material.SetFloat("_TransmissionMask0", FrostedTransmission);
            material.SetFloat("_TransmissionMask1", WetTransmission);
        }

        public override void Apply(Material material, float s)
        {
            material.SetFloat("_NormalScale0", Mathf.Lerp(DryNormalScale, PolishedNormal, s));
            // The masks hold the absolute dry smoothness; polishing lifts the floor.
            material.SetFloat("_SmoothnessRemapMin0", Mathf.Lerp(0f, PolishedFloor, s));
            material.SetFloat("_SmoothnessRemapMax0", 1f);
            material.SetColor("_BaseColor0", Color.white);
            material.SetFloat("_NormalScale1", WetNormalScale);
        }
    }
}
