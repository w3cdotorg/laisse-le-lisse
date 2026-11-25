using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    public enum GlassColour { BottleGreen, SeaFoam, Amber, Cobalt }

    /// <summary>The four colours of sea glass, their mix and their tint. First values (plan 21, 2026-11-18), to be moved by eye.</summary>
    public static class GlassColours
    {
        /// <summary>BottleGreen, SeaFoam, Amber, Cobalt: cobalt once in a great while. Sums to 1.</summary>
        public static IReadOnlyList<float> Weights => weights;
        static readonly float[] weights = { 0.45f, 0.27f, 0.25f, 0.03f };

        // sRGB. By eye, 2026-11-18: sea foam a shade greener than 9CCFC4 (it read as sand once frosted), amber more honey than B5651D (frosted, it read pink).
        static readonly string[] Hex = { "2F7D4F", "86C7B8", "B8781E", "1F3FA8" };

        /// <summary>One draw in [0, 1) walks the cumulative weights; the last colour absorbs rounding.</summary>
        public static GlassColour Pick(double u01)
        {
            double acc = 0;
            for (int i = 0; i < weights.Length - 1; i++)
            {
                acc += weights[i];
                if (u01 < acc) return (GlassColour)i;
            }
            return (GlassColour)(weights.Length - 1);
        }

        /// <summary>The glass's own colour, linear.</summary>
        public static Color Tint(GlassColour colour) => PebbleKernel.FromHex(Hex[(int)colour]);
    }

    /// <summary>A shard's look as pure data: what the generator drew for this one. FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.</summary>
    public sealed class GlassLook : FoundLook
    {
        public GlassColour Colour;
        public Color Tint;         // linear
        public float Frost;        // 0.7..1: how white the tumbled skin is
        public float Thickness;    // metres

        public override MaterialRecipe Recipe => GlassRecipe.Instance;
        public override FoundTextureData Bake(int seed, int size) => GlassTextures.Bake(this, seed, size);
    }
}
