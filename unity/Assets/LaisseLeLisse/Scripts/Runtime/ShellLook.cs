using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A shell's look as pure data: the palette plus what the generator drew for this one (linear colours).</summary>
    public sealed class ShellLook : FoundLook
    {
        public ShellPalette Palette;
        public Color Outer, Band, Inner, Inner2;   // linear, drawn by the generator
        public Color Mottle;                       // linear; unused when the palette's Mottle is 0
        public float BandPhase, RibJitter;         // drawn by the generator

        public override MaterialRecipe Recipe => ShellRecipe.Instance;
        public override FoundTextureData Bake(int seed, int size) => ShellTextures.Bake(this, seed, size);
    }
}
