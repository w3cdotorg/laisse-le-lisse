using System;
using System.Collections.Generic;

namespace LaisseLeLisse
{
    /// <summary>The stone families found on Breton beaches, as the app renders them.</summary>
    public enum PebbleFamily { Quartz, Quartzite, GraniteGris, GraniteRose, Gres, Schiste, Dolerite, Silex }

    /// <summary>How the surface is painted: see PebbleTextures.Bake.</summary>
    public enum PebblePattern { Plain, Speckle, Veins, Foliation, Waxy }

    /// <summary>
    /// Everything the texture bake and the material need to know about a family. Colours are sRGB
    /// hex, taken from reference photographs and the Géode guide. Part of generator V3's frozen contract.
    /// </summary>
    public sealed class FamilyRecipe
    {
        public PebbleFamily Family;
        public PebblePattern Pattern;
        public string[] BaseHex;
        public string[] AccentHex;
        public float PatternScale;
        public float PatternStrength;
        public float GrainMin, GrainMax;
        public float DrySmoothMin, DrySmoothMax;
        public float WetSmoothMin, WetSmoothMax;
        public float WetValue;        // value multiplier when wet, 0.3..1
        public float WetSaturation;   // saturation multiplier when wet, 1..2
        public bool PreferFlat;
    }

    public static class FamilyRecipes
    {
        static readonly FamilyRecipe[] Table =
        {
            new FamilyRecipe { Family = PebbleFamily.Quartz, Pattern = PebblePattern.Plain, BaseHex = new[] { "E8E4DC", "F2EEE6", "E2DCD0" }, AccentHex = new[] { "FFFFFF" },
                PatternScale = 2f, PatternStrength = 0.3f, GrainMin = 0.15f, GrainMax = 0.4f, DrySmoothMin = 0.35f, DrySmoothMax = 0.55f, WetSmoothMin = 0.85f, WetSmoothMax = 0.95f, WetValue = 0.75f, WetSaturation = 1.15f },
            new FamilyRecipe { Family = PebbleFamily.Quartzite, Pattern = PebblePattern.Veins, BaseHex = new[] { "9A9A96", "7E8084", "8C8E8A" }, AccentHex = new[] { "F4F2EC" },
                PatternScale = 1.4f, PatternStrength = 0.6f, GrainMin = 0.2f, GrainMax = 0.5f, DrySmoothMin = 0.3f, DrySmoothMax = 0.5f, WetSmoothMin = 0.85f, WetSmoothMax = 0.95f, WetValue = 0.55f, WetSaturation = 1.3f },   // one or two veins, not a net
            new FamilyRecipe { Family = PebbleFamily.GraniteGris, Pattern = PebblePattern.Speckle, BaseHex = new[] { "B8B4AC", "A8A49C" }, AccentHex = new[] { "E6E2DA", "9C9EA0", "2A2A2C" },
                PatternScale = 45f, PatternStrength = 1f, GrainMin = 0.5f, GrainMax = 0.9f, DrySmoothMin = 0.2f, DrySmoothMax = 0.4f, WetSmoothMin = 0.75f, WetSmoothMax = 0.9f, WetValue = 0.6f, WetSaturation = 1.25f },
            new FamilyRecipe { Family = PebbleFamily.GraniteRose, Pattern = PebblePattern.Speckle, BaseHex = new[] { "D9A48E", "CF9A86" }, AccentHex = new[] { "E8C4B4", "8E8A86", "2A2A2C" },
                PatternScale = 40f, PatternStrength = 1f, GrainMin = 0.5f, GrainMax = 0.9f, DrySmoothMin = 0.2f, DrySmoothMax = 0.4f, WetSmoothMin = 0.75f, WetSmoothMax = 0.9f, WetValue = 0.6f, WetSaturation = 1.4f },
            new FamilyRecipe { Family = PebbleFamily.Gres, Pattern = PebblePattern.Plain, BaseHex = new[] { "C9A878", "B89262", "D8C3A0" }, AccentHex = new[] { "8E7046" },
                PatternScale = 3f, PatternStrength = 0.5f, GrainMin = 0.7f, GrainMax = 1f, DrySmoothMin = 0.1f, DrySmoothMax = 0.25f, WetSmoothMin = 0.35f, WetSmoothMax = 0.5f, WetValue = 0.55f, WetSaturation = 1.3f },
            new FamilyRecipe { Family = PebbleFamily.Schiste, Pattern = PebblePattern.Foliation, BaseHex = new[] { "5C6268", "4A5057", "555B62" }, AccentHex = new[] { "D2AE56" },   // mid slate: readable at sunset (2026-11-05)
                PatternScale = 60f, PatternStrength = 1f, GrainMin = 0.2f, GrainMax = 0.45f, DrySmoothMin = 0.4f, DrySmoothMax = 0.65f, WetSmoothMin = 0.85f, WetSmoothMax = 0.97f, WetValue = 0.5f, WetSaturation = 1.2f, PreferFlat = true },
            new FamilyRecipe { Family = PebbleFamily.Dolerite, Pattern = PebblePattern.Plain, BaseHex = new[] { "363E3A", "2E3A32", "3C4440" }, AccentHex = new[] { "1E2220" },   // a shade greener and lighter than the schist
                PatternScale = 2f, PatternStrength = 0.4f, GrainMin = 0.3f, GrainMax = 0.6f, DrySmoothMin = 0.25f, DrySmoothMax = 0.45f, WetSmoothMin = 0.9f, WetSmoothMax = 0.98f, WetValue = 0.55f, WetSaturation = 1.3f },
            new FamilyRecipe { Family = PebbleFamily.Silex, Pattern = PebblePattern.Waxy, BaseHex = new[] { "6E6256", "8C7A62", "B59B6A" }, AccentHex = new[] { "4A4038", "EDE8DC" },
                PatternScale = 1.5f, PatternStrength = 1f, GrainMin = 0.1f, GrainMax = 0.3f, DrySmoothMin = 0.6f, DrySmoothMax = 0.8f, WetSmoothMin = 0.9f, WetSmoothMax = 0.98f, WetValue = 0.6f, WetSaturation = 1.3f },
        };

        public static IReadOnlyList<FamilyRecipe> All => Table;

        public static FamilyRecipe Get(PebbleFamily family)
        {
            foreach (var r in Table) if (r.Family == family) return r;
            throw new ArgumentOutOfRangeException(nameof(family), family, "no recipe");
        }
    }

    /// <summary>Which families each beach yields, and how often. Weights sum to 1 per beach.</summary>
    public static class BeachMixes
    {
        static readonly (PebbleFamily family, float weight)[] GreveDuSoir =
        {
            (PebbleFamily.Quartz, 0.40f), (PebbleFamily.Quartzite, 0.25f), (PebbleFamily.Gres, 0.15f),
            (PebbleFamily.GraniteGris, 0.10f), (PebbleFamily.Schiste, 0.05f), (PebbleFamily.Dolerite, 0.05f),
        };
        static readonly (PebbleFamily family, float weight)[] CriqueAuMole =
        {
            (PebbleFamily.Schiste, 0.45f), (PebbleFamily.Dolerite, 0.20f), (PebbleFamily.Quartzite, 0.20f), (PebbleFamily.Quartz, 0.15f),
        };
        static readonly (PebbleFamily family, float weight)[] GrandePlage =
        {
            (PebbleFamily.GraniteRose, 0.15f), (PebbleFamily.GraniteGris, 0.15f), (PebbleFamily.Quartz, 0.25f),
            (PebbleFamily.Gres, 0.20f), (PebbleFamily.Silex, 0.15f), (PebbleFamily.Dolerite, 0.10f),
        };

        static readonly (PebbleFamily family, float weight)[] MerDeLait =
        {
            (PebbleFamily.Quartz, 0.45f), (PebbleFamily.Quartzite, 0.25f), (PebbleFamily.GraniteGris, 0.15f),
            (PebbleFamily.Gres, 0.10f), (PebbleFamily.Schiste, 0.05f),
        };

        public static IReadOnlyList<(PebbleFamily family, float weight)> For(Beach beach)
        {
            switch (beach)
            {
                case Beach.GreveDuSoir: return GreveDuSoir;
                case Beach.CriqueAuMole: return CriqueAuMole;
                case Beach.GrandePlage: return GrandePlage;
                case Beach.MerDeLait: return MerDeLait;
                default: throw new ArgumentOutOfRangeException(nameof(beach), beach, "no mix");
            }
        }

        /// <summary>One draw in [0, 1) walks the cumulative weights; the last family absorbs rounding.</summary>
        public static PebbleFamily Pick(Beach beach, double unitRandom)
        {
            var mix = For(beach);
            double acc = 0;
            for (int i = 0; i < mix.Count; i++)
            {
                acc += mix[i].weight;
                if (unitRandom < acc) return mix[i].family;
            }
            return mix[mix.Count - 1].family;
        }
    }
}
