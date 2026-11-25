using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Shell generator, version 101: the three species of generator 100 (limpet, periwinkle, cockle) and a dog whelk, a mussel,
    /// a scallop, a razor shell, an ormer and a cowrie. One <c>System.Random(MixSeed(seed))</c>, drawn in this order:
    /// (1) the species, one NextDouble through <see cref="ShellMixes101"/> (taken even when the species is forced);
    /// (2) the shape's parameters in the order of the species' case below, left to right (a fixed value draws nothing;
    /// BowlUp is <c>rng.NextDouble() &lt; chance</c>, one draw at the position written; Thickness is never drawn: it is a ratio of Length);
    /// (3) for a cap, RimPhase = Lerp(0, 2 PI), always drawn, even with no rim ribs;
    /// (4) the look: the outer colour index, BandPhase = Lerp(0, 2 PI), RibJitter = Lerp(0.5, 2).
    /// Holds no state, creates no Unity object: pure, any thread. Does not call into generator 100 and shares none of its tables.
    /// The draw order, the ranges, the palettes and the mixes are part of the contract; FROZEN with generator 101 (by eye, 2026-11-11).
    /// </summary>
    public sealed class ShellGeneratorV101 : IShellGenerator
    {
        public int Version => 101;
        public FoundKind Kind => FoundKind.Shell;

        public void Prepare() { }

        public FoundModel Build(FoundKey key) => Build(key, null);

        /// <summary>Workbench only: the species forced, every draw the key's own (the species draw is taken and ignored).</summary>
        public FoundModel BuildSpecies(FoundKey key, ShellSpecies species) => Build(key, species);

        static readonly ShellSpecies[] Known =
        {
            ShellSpecies.Limpet, ShellSpecies.Periwinkle, ShellSpecies.Cockle, ShellSpecies.DogWhelk, ShellSpecies.Mussel,
            ShellSpecies.Scallop, ShellSpecies.Razor, ShellSpecies.Ormer, ShellSpecies.Cowrie,
        };

        public IReadOnlyList<ShellSpecies> Species => Known;

        public ShellSpecies SpeciesOf(FoundKey key) =>
            ShellMixes101.Pick(key.Beach, new System.Random(PebbleKernel.MixSeed(key.Seed)).NextDouble());

        static float L(float lo, float hi, System.Random rng) => PebbleKernel.Lerp(lo, hi, rng);

        static FoundModel Build(FoundKey key, ShellSpecies? forced)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(key.Seed));
            var species = ShellMixes101.Pick(key.Beach, rng.NextDouble());
            if (forced.HasValue) species = forced.Value;
            var palette = ShellPalettes101.Get(species);

            FoundShape shape;
            if (species == ShellSpecies.Periwinkle || species == ShellSpecies.DogWhelk)
            {
                var p = new CoilParams();
                if (species == ShellSpecies.Periwinkle)
                {
                    p.Height = L(0.022f, 0.032f, rng);
                    p.Turns = L(4.8f, 5.4f, rng);
                    p.Expansion = L(1.85f, 1.95f, rng);
                    p.Translation = L(3.0f, 3.3f, rng);
                    p.ApertureRatio = 1.1f;
                    p.Squash = 1.4f;
                }
                else
                {
                    p.Height = L(0.028f, 0.040f, rng);
                    p.Turns = L(5.2f, 5.8f, rng);
                    p.Expansion = L(1.68f, 1.76f, rng);
                    p.Translation = L(4.3f, 4.8f, rng);   // a taller spire than the periwinkle's: height over width 1.7 against 1.3 (silhouettes compared, 2026-11-11)
                    p.ApertureRatio = 1.0f;
                    p.Squash = 1.5f;
                }
                shape = ShellCoil.Build(p, key.Seed);
            }
            else if (species == ShellSpecies.Cowrie)
            {
                var p = new PodParams
                {
                    Length = L(0.020f, 0.026f, rng),   // two and a half times life: at 1.6 to 2.2 cm it vanished behind the thumb (by eye, 2026-11-11)
                    WidthRatio = L(0.72f, 0.78f, rng),
                    HeightRatio = L(0.60f, 0.68f, rng),
                    Flat = 0.45f, Slit = 0.25f, SlitWidth = 0.22f,
                };
                shape = ShellPod.Build(p, key.Seed);
            }
            else
            {
                var p = new CapParams();
                switch (species)
                {
                    case ShellSpecies.Limpet:
                        p.Length = L(0.034f, 0.055f, rng);
                        p.WidthRatio = L(0.78f, 0.86f, rng);
                        p.HeightRatio = L(0.30f, 0.45f, rng);
                        p.Apex = new Vector2(L(-0.3f, -0.1f, rng), 0f);
                        p.Dome = L(1.15f, 1.4f, rng);
                        p.RimRibs = rng.Next(9, 13 + 1);
                        p.RimRibDepth = L(0.03f, 0.05f, rng);
                        p.BowlUp = rng.NextDouble() < 0.25;
                        p.Thickness = 0.035f * p.Length;
                        break;
                    case ShellSpecies.Cockle:
                        p.Length = L(0.030f, 0.045f, rng);
                        p.WidthRatio = L(0.92f, 0.98f, rng);
                        p.HeightRatio = L(0.32f, 0.40f, rng);
                        p.Apex = new Vector2(0f, L(-0.75f, -0.6f, rng));
                        p.Dome = L(1.8f, 2.2f, rng);
                        p.RimRibs = 24;
                        p.RimRibDepth = L(0.03f, 0.04f, rng);
                        p.BowlUp = rng.NextDouble() < 0.5;
                        p.Thickness = 0.035f * p.Length;
                        break;
                    case ShellSpecies.Mussel:
                        p.Length = L(0.040f, 0.060f, rng);
                        p.WidthRatio = L(0.48f, 0.55f, rng);
                        p.HeightRatio = L(0.20f, 0.26f, rng);
                        p.Apex = new Vector2(L(-0.8f, -0.7f, rng), 0f);
                        p.Dome = L(1.8f, 2.2f, rng);
                        p.Taper = L(0.5f, 0.6f, rng);
                        p.RimRibs = 0;
                        p.BowlUp = rng.NextDouble() < 0.5;
                        p.Thickness = 0.03f * p.Length;
                        break;
                    case ShellSpecies.Scallop:
                        p.Length = L(0.036f, 0.052f, rng);
                        p.WidthRatio = L(0.98f, 1.06f, rng);
                        p.HeightRatio = L(0.12f, 0.18f, rng);
                        p.Apex = new Vector2(0f, L(-0.85f, -0.75f, rng));
                        p.Dome = L(1.6f, 2.0f, rng);
                        p.RimRibs = 22;   // the palette's Ribs
                        p.RimRibDepth = L(0.02f, 0.03f, rng);   // at 0.04 to 0.06 the rim was a row of spikes (by eye, 2026-11-11)
                        p.Ears = L(0.30f, 0.38f, rng);
                        p.BowlUp = rng.NextDouble() < 0.4;
                        p.Thickness = 0.03f * p.Length;
                        break;
                    case ShellSpecies.Razor:
                        p.Length = L(0.060f, 0.072f, rng);
                        p.WidthRatio = L(0.15f, 0.18f, rng);
                        p.HeightRatio = L(0.05f, 0.07f, rng);
                        p.Apex = Vector2.zero;
                        p.Dome = L(2.5f, 3.0f, rng);
                        p.Squareness = 5f;
                        p.RimRibs = 0;
                        p.BowlUp = rng.NextDouble() < 0.5;
                        p.Thickness = 0.02f * p.Length;
                        break;
                    case ShellSpecies.Ormer:
                        p.Length = L(0.050f, 0.068f, rng);
                        p.WidthRatio = L(0.68f, 0.75f, rng);
                        p.HeightRatio = L(0.18f, 0.24f, rng);
                        p.Apex = new Vector2(L(-0.65f, -0.55f, rng), L(-0.35f, -0.25f, rng));
                        p.Dome = L(1.5f, 1.8f, rng);
                        p.RimRibs = 0;
                        p.BowlUp = rng.NextDouble() < 0.35;
                        p.Thickness = 0.03f * p.Length;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(species), species, "generator 101 does not know this species");
                }
                p.RimPhase = L(0f, 2f * Mathf.PI, rng);
                shape = ShellCap.Build(p, key.Seed);
            }

            var look = new ShellLook
            {
                Palette = palette,
                Outer = PebbleKernel.FromHex(palette.OuterHex[rng.Next(palette.OuterHex.Length)]),
                Band = PebbleKernel.FromHex(palette.BandHex),
                Inner = PebbleKernel.FromHex(palette.InnerHex[0]),
                Inner2 = PebbleKernel.FromHex(palette.InnerHex[1]),
                BandPhase = L(0f, 2f * Mathf.PI, rng),
                RibJitter = L(0.5f, 2f, rng),
            };
            if (palette.Mottle > 0f) look.Mottle = PebbleKernel.FromHex(palette.MottleHex);
            return new FoundModel { Shape = shape, Look = look };
        }
    }

    /// <summary>Generator 101's palettes: the three old species copied value for value from generator 100's, six new ones. By eye, 2026-11-11; frozen with generator 101 (a changed value recolours kept shells: a new look is a new generator version).</summary>
    public static class ShellPalettes101
    {
        static readonly ShellPalette[] Table =
        {
            new ShellPalette { Species = ShellSpecies.Limpet, Form = ShellForm.Cap,
                OuterHex = new[] { "B9AE98", "A89C86", "C7BDA8" }, BandHex = "5E5347", InnerHex = new[] { "D9D4C6", "8A5A32" },
                Ribs = 34, RibStrength = 0.8f, Rings = 14, RingStrength = 0.5f, BandsAround = true, Nacre = 0.12f,
                ChalkSmoothMin = 0.10f, ChalkSmoothMax = 0.28f, InnerSmooth = 0.6f, WetValue = 0.75f, WetSaturation = 1.3f },
            new ShellPalette { Species = ShellSpecies.Periwinkle, Form = ShellForm.Coil,
                OuterHex = new[] { "7A7264", "8A7C66", "6A665F" }, BandHex = "3E3A34", InnerHex = new[] { "D9CFBE", "6A4A32" },
                Ribs = 12, RibStrength = 0.45f, Rings = 60, RingStrength = 0.35f, BandsAround = true, Nacre = 0f,
                ChalkSmoothMin = 0.15f, ChalkSmoothMax = 0.35f, InnerSmooth = 0.6f, WetValue = 0.7f, WetSaturation = 1.3f },
            new ShellPalette { Species = ShellSpecies.Cockle, Form = ShellForm.Cap,
                OuterHex = new[] { "E6DCC6", "D8C7A6", "EDE6D6" }, BandHex = "B08A5A", InnerHex = new[] { "F2EEE4", "CDB48E" },
                Ribs = 24, RibStrength = 1f, Rings = 9, RingStrength = 0.6f, BandsAround = false, Nacre = 0f,
                ChalkSmoothMin = 0.08f, ChalkSmoothMax = 0.22f, InnerSmooth = 0.55f, WetValue = 0.85f, WetSaturation = 1.25f },
            new ShellPalette { Species = ShellSpecies.DogWhelk, Form = ShellForm.Coil,
                OuterHex = new[] { "E4DCC8", "D6C08A", "A39C8E", "B58E62" }, BandHex = "6A533C", InnerHex = new[] { "EFE8D8", "C99A5E" },
                Ribs = 10, RibStrength = 0.7f, Rings = 40, RingStrength = 0.3f, BandsAround = true, Nacre = 0f,
                ChalkSmoothMin = 0.12f, ChalkSmoothMax = 0.30f, InnerSmooth = 0.6f, WetValue = 0.8f, WetSaturation = 1.25f },
            new ShellPalette { Species = ShellSpecies.Mussel, Form = ShellForm.Cap,
                OuterHex = new[] { "3A4254", "46465A", "343C48" }, BandHex = "5A5E7A", InnerHex = new[] { "C9D2DE", "4E5378" },
                Ribs = 0, RibStrength = 0f, Rings = 26, RingStrength = 0.45f, BandsAround = false, Nacre = 0.12f, InnerEdgeAtRim = true,
                ChalkSmoothMin = 0.30f, ChalkSmoothMax = 0.50f, InnerSmooth = 0.65f, WetValue = 0.85f, WetSaturation = 1.2f },
            new ShellPalette { Species = ShellSpecies.Scallop, Form = ShellForm.Cap,
                OuterHex = new[] { "C8683A", "B5566A", "7A4A7A", "C9A24A", "8A5A3A" }, BandHex = "5E3A2A", InnerHex = new[] { "F4EEE6", "D9B8A8" },
                Ribs = 22, RibStrength = 1f, Rings = 12, RingStrength = 0.15f, BandsAround = false, Nacre = 0f, Mottle = 0.5f, MottleHex = "F2E8DA", BandStrength = 0.25f,
                ChalkSmoothMin = 0.10f, ChalkSmoothMax = 0.25f, InnerSmooth = 0.55f, WetValue = 0.85f, WetSaturation = 1.3f },
            new ShellPalette { Species = ShellSpecies.Razor, Form = ShellForm.Cap,
                OuterHex = new[] { "8A7A52", "7A6A4A", "9A8A62" }, BandHex = "E6DCC8", InnerHex = new[] { "EEE8E0", "C8B8C8" },
                Ribs = 0, RibStrength = 0f, Rings = 30, RingStrength = 0.3f, BandsAround = false, Nacre = 0f,
                ChalkSmoothMin = 0.40f, ChalkSmoothMax = 0.60f, InnerSmooth = 0.6f, WetValue = 0.85f, WetSaturation = 1.2f },
            new ShellPalette { Species = ShellSpecies.Ormer, Form = ShellForm.Cap,
                OuterHex = new[] { "8A4A3A", "6A5A3E", "7A3E36" }, BandHex = "3E4A3A", InnerHex = new[] { "DCE6E0", "7A9A9A" },
                Ribs = 40, RibStrength = 0.5f, Rings = 18, RingStrength = 0.6f, BandsAround = false, Nacre = 0.45f,
                Mottle = 0.5f, MottleHex = "B8A888", Holes = 6, HoleAngle = 2.2f,
                ChalkSmoothMin = 0.08f, ChalkSmoothMax = 0.20f, InnerSmooth = 0.7f, WetValue = 0.75f, WetSaturation = 1.35f },
            new ShellPalette { Species = ShellSpecies.Cowrie, Form = ShellForm.Pod,
                OuterHex = new[] { "D9A8A0", "CFA090", "E0B8B0" }, BandHex = "5A3A3A", InnerHex = new[] { "F4ECE6", "E8D8D0" },
                Ribs = 0, RibStrength = 0f, Rings = 22, RingStrength = 1f, BandsAround = false, Nacre = 0f,
                RingRelief = 0.5f, BandStrength = 0f, Spots = 3, Slit = true,
                ChalkSmoothMin = 0.45f, ChalkSmoothMax = 0.65f, InnerSmooth = 0.7f, WetValue = 0.9f, WetSaturation = 1.15f },
        };

        public static IReadOnlyList<ShellPalette> All => Table;

        public static ShellPalette Get(ShellSpecies species)
        {
            foreach (var p in Table) if (p.Species == species) return p;
            throw new ArgumentOutOfRangeException(nameof(species), species, "no palette");
        }
    }

    /// <summary>The species a beach leaves under generator 101, by weight. Frozen with generator 101 (a changed value recolours kept shells: a new look is a new generator version).</summary>
    public static class ShellMixes101
    {
        static readonly (ShellSpecies species, float weight)[] GreveDuSoir =
        {
            (ShellSpecies.Limpet, 0.20f), (ShellSpecies.Periwinkle, 0.15f), (ShellSpecies.Cockle, 0.20f), (ShellSpecies.DogWhelk, 0.10f),
            (ShellSpecies.Mussel, 0.12f), (ShellSpecies.Scallop, 0.10f), (ShellSpecies.Razor, 0.06f), (ShellSpecies.Ormer, 0.04f), (ShellSpecies.Cowrie, 0.03f),
        };
        static readonly (ShellSpecies species, float weight)[] CriqueAuMole =
        {
            (ShellSpecies.Limpet, 0.28f), (ShellSpecies.Periwinkle, 0.22f), (ShellSpecies.Cockle, 0.04f), (ShellSpecies.DogWhelk, 0.16f),
            (ShellSpecies.Mussel, 0.18f), (ShellSpecies.Scallop, 0.03f), (ShellSpecies.Razor, 0.01f), (ShellSpecies.Ormer, 0.05f), (ShellSpecies.Cowrie, 0.03f),
        };
        static readonly (ShellSpecies species, float weight)[] GrandePlage =
        {
            (ShellSpecies.Limpet, 0.06f), (ShellSpecies.Periwinkle, 0.05f), (ShellSpecies.Cockle, 0.38f), (ShellSpecies.DogWhelk, 0.04f),
            (ShellSpecies.Mussel, 0.08f), (ShellSpecies.Scallop, 0.14f), (ShellSpecies.Razor, 0.20f), (ShellSpecies.Ormer, 0.02f), (ShellSpecies.Cowrie, 0.03f),
        };
        static readonly (ShellSpecies species, float weight)[] MerDeLait =   // la grande plage's values, an array of its own
        {
            (ShellSpecies.Limpet, 0.06f), (ShellSpecies.Periwinkle, 0.05f), (ShellSpecies.Cockle, 0.38f), (ShellSpecies.DogWhelk, 0.04f),
            (ShellSpecies.Mussel, 0.08f), (ShellSpecies.Scallop, 0.14f), (ShellSpecies.Razor, 0.20f), (ShellSpecies.Ormer, 0.02f), (ShellSpecies.Cowrie, 0.03f),
        };

        public static IReadOnlyList<(ShellSpecies species, float weight)> For(Beach beach)
        {
            switch (beach)
            {
                case Beach.GreveDuSoir: return GreveDuSoir;
                case Beach.CriqueAuMole: return CriqueAuMole;
                case Beach.GrandePlage: return GrandePlage;
                case Beach.MerDeLait: return MerDeLait;
                default: throw new ArgumentOutOfRangeException(nameof(beach), beach, "no shell mix");
            }
        }

        /// <summary>One draw in [0, 1) walks the cumulative weights; the last species absorbs rounding.</summary>
        public static ShellSpecies Pick(Beach beach, double unitRandom)
        {
            var mix = For(beach);
            double acc = 0;
            for (int i = 0; i < mix.Count - 1; i++)
            {
                acc += mix[i].weight;
                if (unitRandom < acc) return mix[i].species;
            }
            return mix[mix.Count - 1].species;
        }
    }
}
