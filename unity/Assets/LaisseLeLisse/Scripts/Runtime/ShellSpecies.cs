using System;
using System.Collections.Generic;

namespace LaisseLeLisse
{
    /// <summary>The shells a tide leaves. Values and order are part of generator 100's frozen contract.</summary>
    public enum ShellSpecies { Limpet = 0, Periwinkle = 1, Cockle = 2, DogWhelk = 3, Mussel = 4, Scallop = 5, Razor = 6, Ormer = 7, Cowrie = 8 }

    /// <summary>How the texture sphere is read: a cap's inside is its lower half, a coil's inside is its mouth (latitude above 80 degrees).</summary>
    public enum ShellForm { Cap, Coil, Pod }

    /// <summary>
    /// What the texture bake and the material need to know about a species. Colours are sRGB hex, like FamilyRecipe.
    /// Part of generator 100's frozen contract.
    /// </summary>
    public sealed class ShellPalette
    {
        public ShellSpecies Species; public ShellForm Form;
        public string[] OuterHex;      // the chalky outside, one drawn per shell
        public string BandHex;         // the darker bands or rays
        public string[] InnerHex;      // what is under the chalk and inside: [0] the main colour, [1] the scar or the mouth's edge
        public int Ribs;               // ribs around (cap: radial ribs; coil: spiral cords); even, so the bands close
        public float RibStrength;      // 0..1
        public int Rings;              // growth lines along
        public float RingStrength;     // 0..1
        public bool BandsAround;       // true: bands follow the ribs (a limpet's rays); false: they follow the growth lines
        public float Nacre;            // 0..1: how much thin-film colour the inner layer carries
        public float ChalkSmoothMin, ChalkSmoothMax, InnerSmooth;
        public float WetValue, WetSaturation;
        // Optional features of the texture bake; every default bakes what generator 100 always baked.
        public float BandStrength = 0.6f;   // how far the bands pull the outside towards the band colour
        public float RingRelief = 0.22f;    // how high the growth lines stand in the relief
        public bool InnerEdgeAtRim;         // cap: the inner colour's second tone is at the rim (a mussel's margin), not at the scar
        public float Mottle;                // 0..1: how far noise pulls the outside towards ShellLook.Mottle (0 = off)
        public string MottleHex;            // the mottling's colour, drawn into ShellLook.Mottle
        public int Holes;                   // cap: an ormer's row of painted holes, from the rim inwards (0 = none)
        public float HoleAngle;             // the longitude of that row
        public int Spots;                   // pod: dark spots along the back (0 = none)
        public bool Slit;                   // pod: the mouth underneath
    }

    public static class ShellPalettes
    {
        // By eye, 2026-11-10; frozen with generator 100 (a changed value recolours kept shells: a new look is a new generator version).
        static readonly ShellPalette[] Table =
        {
            new ShellPalette { Species = ShellSpecies.Limpet, Form = ShellForm.Cap,
                OuterHex = new[] { "B9AE98", "A89C86", "C7BDA8" }, BandHex = "5E5347", InnerHex = new[] { "D9D4C6", "8A5A32" },
                Ribs = 34, RibStrength = 0.8f, Rings = 14, RingStrength = 0.5f, BandsAround = true, Nacre = 0.12f,
                ChalkSmoothMin = 0.10f, ChalkSmoothMax = 0.28f, InnerSmooth = 0.6f, WetValue = 0.75f, WetSaturation = 1.3f },
            new ShellPalette { Species = ShellSpecies.Periwinkle, Form = ShellForm.Coil,
                OuterHex = new[] { "7A7264", "8A7C66", "6A665F" }, BandHex = "3E3A34", InnerHex = new[] { "D9CFBE", "6A4A32" },   // lighter than a real periwinkle: at sunset the true greys were a black hole (by eye, 2026-11-10)
                Ribs = 12, RibStrength = 0.45f, Rings = 60, RingStrength = 0.35f, BandsAround = true, Nacre = 0f,
                ChalkSmoothMin = 0.15f, ChalkSmoothMax = 0.35f, InnerSmooth = 0.6f, WetValue = 0.7f, WetSaturation = 1.3f },
            new ShellPalette { Species = ShellSpecies.Cockle, Form = ShellForm.Cap,
                OuterHex = new[] { "E6DCC6", "D8C7A6", "EDE6D6" }, BandHex = "B08A5A", InnerHex = new[] { "F2EEE4", "CDB48E" },
                Ribs = 24, RibStrength = 1f, Rings = 9, RingStrength = 0.6f, BandsAround = false, Nacre = 0f,
                ChalkSmoothMin = 0.08f, ChalkSmoothMax = 0.22f, InnerSmooth = 0.55f, WetValue = 0.85f, WetSaturation = 1.25f },   // wet porcelain hardly darkens: at 0.65 a lick was a black blot in a white bowl (by eye, 2026-11-10)
        };

        public static IReadOnlyList<ShellPalette> All => Table;

        public static ShellPalette Get(ShellSpecies species)
        {
            foreach (var p in Table) if (p.Species == species) return p;
            throw new ArgumentOutOfRangeException(nameof(species), species, "no palette");
        }
    }
}
