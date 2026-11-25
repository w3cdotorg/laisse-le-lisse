using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What the texture bake and the material need to know about a drift species. Colours are sRGB hex, like ShellPalette.
    /// Frozen with generator 300 (by eye, 2026-11-12): a changed field or default changes kept things; a new look is a new generator version.
    /// </summary>
    public sealed class DriftPalette
    {
        public DriftSpecies Species;
        public string[] TopHex;        // sRGB hex, one drawn per thing
        public string AccentHex;       // grain, barbs, mottle, ribs
        public string UnderHex;        // the underside
        public float DrySmoothMin, DrySmoothMax, WetSmoothMin, WetSmoothMax;
        public float WetValue, WetSaturation;
        public float PolishedFloor, PolishedNormal, PolishedTint;   // what rubbing does, at smoothness 1
        public float Relief;           // 0..1: how deep the pattern's relief is
    }

    /// <summary>Generator 300's five palettes, by eye, 2026-11-12. Frozen with generator 300 (a changed value recolours kept things: a new look is a new generator version).</summary>
    public static class DriftPalettes
    {
        static readonly DriftPalette[] Table =
        {
            new DriftPalette { Species = DriftSpecies.Driftwood, TopHex = new[] { "A39A8C", "8E8676", "B3A892" }, AccentHex = "6E6558", UnderHex = "A39A8C",
                DrySmoothMin = 0.10f, DrySmoothMax = 0.22f, WetSmoothMin = 0.55f, WetSmoothMax = 0.75f, WetValue = 0.6f, WetSaturation = 1.3f,
                PolishedFloor = 0.45f, PolishedNormal = 0.35f, PolishedTint = 0.82f, Relief = 0.8f },
            new DriftPalette { Species = DriftSpecies.Cuttlebone, TopHex = new[] { "EFE9DC", "E6DECE" }, AccentHex = "C9B48E", UnderHex = "E2D8C4",
                DrySmoothMin = 0.12f, DrySmoothMax = 0.25f, WetSmoothMin = 0.6f, WetSmoothMax = 0.8f, WetValue = 0.88f, WetSaturation = 1.15f,
                PolishedFloor = 0.5f, PolishedNormal = 0.3f, PolishedTint = 0.92f, Relief = 0.5f },
            new DriftPalette { Species = DriftSpecies.Feather, TopHex = new[] { "E9E6E0", "9A9CA2", "C8C2B6" }, AccentHex = "4A4A50", UnderHex = "F2EEE4",
                DrySmoothMin = 0.25f, DrySmoothMax = 0.4f, WetSmoothMin = 0.6f, WetSmoothMax = 0.8f, WetValue = 0.7f, WetSaturation = 1.2f,
                PolishedFloor = 0.55f, PolishedNormal = 0.25f, PolishedTint = 0.95f, Relief = 0.9f },
            new DriftPalette { Species = DriftSpecies.CrabMoult, TopHex = new[] { "9A5E3A", "8A6A3E", "A8643C" }, AccentHex = "5E6A3E", UnderHex = "D9C4A0",
                DrySmoothMin = 0.3f, DrySmoothMax = 0.5f, WetSmoothMin = 0.7f, WetSmoothMax = 0.9f, WetValue = 0.7f, WetSaturation = 1.35f,
                PolishedFloor = 0.7f, PolishedNormal = 0.4f, PolishedTint = 0.85f, Relief = 0.7f },
            new DriftPalette { Species = DriftSpecies.MermaidsPurse, TopHex = new[] { "4A2E20", "3E2A1E" }, AccentHex = "8A5A2E", UnderHex = "4A2E20",
                DrySmoothMin = 0.3f, DrySmoothMax = 0.45f, WetSmoothMin = 0.7f, WetSmoothMax = 0.9f, WetValue = 0.75f, WetSaturation = 1.3f,
                PolishedFloor = 0.65f, PolishedNormal = 0.5f, PolishedTint = 0.85f, Relief = 0.6f },
        };

        public static IReadOnlyList<DriftPalette> All => Table;

        public static DriftPalette Get(DriftSpecies s) => Table[(int)s];
    }

    /// <summary>A drift thing's look as pure data: the palette plus what the generator drew for this one (linear colours). FROZEN with generator 300 (2026-11-12): a new look is a new generator version.</summary>
    public sealed class DriftLook : FoundLook
    {
        public DriftPalette Palette;
        public Color Top, Accent, Under;   // linear
        public float Phase;                // drawn by the generator

        public override MaterialRecipe Recipe => DriftRecipe.For(Palette.Species);
        public override FoundTextureData Bake(int seed, int size) => DriftTextures.Bake(this, seed, size);
    }
}
