using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>HDRP LayeredLit: layer 0 dry, layer 1 wet, blended by the wet mask.</summary>
    public sealed class StoneRecipe : MaterialRecipe
    {
        public static readonly StoneRecipe Instance = new StoneRecipe();

        public const float WetTint = 0.7f;        // extra darkening of the wet layer on top of the recipe's WetValue: a lick must read on a cream pebble at sunset (2026-11-05)
        public const float WetGlossFloor = 0.6f;  // wet smoothness never below this, even for flint cortex: wet stone shines
        // What polishing does to the dry layer, at smoothness 1 (by eye, 2026-11-10: with a floor of 0.3, a normal scale of
        // 0.2 and no tint, one could not see that polishing did anything). The floor stays at or under WetGlossFloor,
        // so a lick never looks duller than the polished stone around it; the tint stays above WetTint, so it still reads darker.
        public const float PolishedFloor = 0.6f;    // the dry smoothness floor: the stone shines whatever its family
        public const float PolishedNormal = 0.1f;   // the grain is rubbed nearly flat
        public const float PolishedTint = 0.78f;    // the dust is gone: the colour deepens

        public override Material Template(FoundMaterials materials) => materials.Stone;

        public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask)
        {
            var stone = (PebbleLook)look;
            material.SetTexture("_BaseColorMap0", textures.Albedo);
            material.SetTexture("_BaseColorMap1", textures.WetAlbedo);
            material.SetTexture("_NormalMap0", textures.Normal);
            material.SetTexture("_NormalMap1", textures.Normal);
            material.SetTexture("_MaskMap0", textures.Mask);
            material.SetTexture("_MaskMap1", textures.Mask);
            material.SetTexture("_LayerMaskMap", wetMask);
            float wetMin = Mathf.Max(WetGlossFloor, stone.WetSmoothMin);
            float wetMax = Mathf.Max(wetMin, stone.WetSmoothMax);
            material.SetFloat("_SmoothnessRemapMin1", wetMin);
            material.SetFloat("_SmoothnessRemapMax1", wetMax);
            material.SetColor("_BaseColor1", new Color(WetTint, WetTint, WetTint, 1f));
        }

        public override void Apply(Material material, float s)
        {
            material.SetFloat("_NormalScale0", Mathf.Lerp(1.0f, PolishedNormal, s));
            // The masks hold the absolute dry smoothness; polishing lifts the floor.
            material.SetFloat("_SmoothnessRemapMin0", Mathf.Lerp(0f, PolishedFloor, s));
            material.SetFloat("_SmoothnessRemapMax0", 1f);
            float tint = Mathf.Lerp(1f, PolishedTint, s);
            material.SetColor("_BaseColor0", new Color(tint, tint, tint, 1f));
            material.SetFloat("_NormalScale1", Mathf.Lerp(0.6f, 0.15f, s));
        }
    }
}
