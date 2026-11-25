using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What a found thing looks like, as pure data: it bakes its own textures (any thread) and names the material
    /// recipe that puts them on screen (main thread). The view knows neither.
    /// </summary>
    public abstract class FoundLook
    {
        public abstract MaterialRecipe Recipe { get; }
        /// <summary>Pure, any thread, creates no UnityEngine.Object.</summary>
        public abstract FoundTextureData Bake(int seed, int size);
    }

    /// <summary>
    /// Main thread. Owns every material property name of its look: which template to copy, how the baked textures
    /// and the look's numbers go onto a material, what changes every frame as the thing is polished.
    /// </summary>
    public abstract class MaterialRecipe
    {
        public abstract Material Template(FoundMaterials materials);
        /// <summary>Once per material, and again after new textures. Runs before HDRP's validation.</summary>
        public abstract void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask);
        /// <summary>Every frame.</summary>
        public abstract void Apply(Material material, float smoothness);

        // The layer mask: how the wet weights (and, for some recipes, the polish) become the texture the material reads.
        // The defaults are a stone's: one byte per texel, the wet weights as they are.
        public virtual TextureFormat LayerMaskFormat => TextureFormat.R8;
        /// <summary>Bytes per texel of the layer mask.</summary>
        public virtual int LayerMaskBytes => 1;
        /// <summary>True: the view rewrites the mask when the smoothness moves.</summary>
        public virtual bool MaskFollowsPolish => false;
        /// <summary>Fills dst (maskSize x maskSize x LayerMaskBytes) from the wet weights (maskSize x maskSize, 0..255). baked holds Size and Relief only.</summary>
        public virtual void WriteLayerMask(byte[] dst, byte[] wet, int maskSize, FoundTextureData baked, float smoothness) => System.Buffer.BlockCopy(wet, 0, dst, 0, wet.Length);
    }
}
