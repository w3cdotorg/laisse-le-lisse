using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Surface description handed to the texture bake. Colours are linear.</summary>
    public sealed class PebbleLook : FoundLook
    {
        public Color Base;
        public Color Vein;
        public float VeinAmount;   // 0..0.4
        public float Grain;        // 0.3..1
        public float Speckle;      // 0..0.5

        // Family look (generator V3).
        public PebbleFamily Family;
        public PebblePattern Pattern;
        public Color Accent;          // feldspar, vein white, gold flecks, flint dark blotch (linear)
        public Color Accent2;         // granite grey quartz, flint chalk cortex (linear)
        public float PatternScale;
        public float PatternStrength;
        public float DrySmoothMin, DrySmoothMax;
        public float WetSmoothMin, WetSmoothMax;
        public float WetValue = 0.55f;
        public float WetSaturation = 1.35f;

        public override MaterialRecipe Recipe => StoneRecipe.Instance;
        public override FoundTextureData Bake(int seed, int size) => PebbleTextures.Bake(this, seed, size);
    }
}
