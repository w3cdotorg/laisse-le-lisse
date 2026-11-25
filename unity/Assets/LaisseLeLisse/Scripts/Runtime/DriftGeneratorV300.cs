using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Drift generator, version 300: a piece of driftwood, a cuttlebone, a feather, a crab moult, a mermaid's purse.
    /// One <c>System.Random(MixSeed(seed))</c>, drawn in this order:
    /// (1) the species, one NextDouble through <see cref="DriftMixes"/> (taken even when the species is forced);
    /// (2) the shape's parameters in the order of the species' case below, left to right, Length first (a range is one Lerp, a fixed value draws nothing);
    /// (3) the look: the top colour's index (<c>rng.Next(TopHex.Length)</c>), Phase = Lerp(0, 2 PI).
    /// Holds no state, creates no Unity object: pure, any thread. The draw order, the ranges, the palettes and the mixes are part of the contract; FROZEN with generator 300 (by eye, 2026-11-12).
    /// </summary>
    public sealed class DriftGeneratorV300 : IFoundGenerator
    {
        public int Version => 300;
        public FoundKind Kind => FoundKind.Drift;

        public void Prepare() { }

        public FoundModel Build(FoundKey key) => Build(key, null);

        /// <summary>Workbench only: the species forced, every other draw the key's own (the species draw is taken and ignored).</summary>
        public FoundModel BuildSpecies(FoundKey key, DriftSpecies species) => Build(key, species);

        /// <summary>The first draw: what the key is.</summary>
        public static DriftSpecies SpeciesFor(FoundKey key) =>
            DriftMixes.Pick(key.Beach, new System.Random(PebbleKernel.MixSeed(key.Seed)).NextDouble());

        /// <summary>The second draw, for the key's own species: the length its shape is built with.</summary>
        public static float LengthFor(FoundKey key)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(key.Seed));
            var species = DriftMixes.Pick(key.Beach, rng.NextDouble());
            var (lo, hi) = LengthRange(species);
            return L(lo, hi, rng);
        }

        /// <summary>The one place a species' Length range is written: Build and LengthFor both draw from it.</summary>
        static (float lo, float hi) LengthRange(DriftSpecies species)
        {
            switch (species)
            {
                case DriftSpecies.Driftwood: return (0.045f, 0.072f);
                case DriftSpecies.Cuttlebone: return (0.055f, 0.072f);
                case DriftSpecies.Feather: return (0.055f, 0.072f);
                case DriftSpecies.CrabMoult: return (0.040f, 0.060f);
                case DriftSpecies.MermaidsPurse: return (0.045f, 0.058f);
                default: throw new ArgumentOutOfRangeException(nameof(species), species, "generator 300 does not know this species");
            }
        }

        static float L(float lo, float hi, System.Random rng) => PebbleKernel.Lerp(lo, hi, rng);
        static float L((float lo, float hi) range, System.Random rng) => PebbleKernel.Lerp(range.lo, range.hi, rng);

        static FoundModel Build(FoundKey key, DriftSpecies? forced)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(key.Seed));
            var species = DriftMixes.Pick(key.Beach, rng.NextDouble());
            if (forced.HasValue) species = forced.Value;

            var p = new LensParams();
            switch (species)
            {
                case DriftSpecies.Driftwood:
                    p.Length = L(LengthRange(species), rng);
                    p.WidthRatio = L(0.25f, 0.40f, rng);
                    p.TopRatio = L(0.12f, 0.18f, rng);
                    p.BottomRatio = L(0.10f, 0.15f, rng);
                    p.Bow = L(-0.05f, 0.05f, rng);
                    p.Edge = 0.002f; p.Dome = 2f; p.Squareness = 3f;
                    break;
                case DriftSpecies.Cuttlebone:
                    p.Length = L(LengthRange(species), rng);
                    p.WidthRatio = L(0.34f, 0.40f, rng);
                    p.TopRatio = L(0.09f, 0.12f, rng);
                    p.BottomRatio = L(0.04f, 0.06f, rng);
                    p.Edge = 0.0015f; p.Dome = 2f; p.Taper = 0.15f;
                    break;
                case DriftSpecies.Feather:
                    p.Length = L(LengthRange(species), rng);
                    p.WidthRatio = L(0.24f, 0.32f, rng);
                    p.Bow = L(-0.04f, 0.04f, rng);
                    p.TopRatio = 0.012f; p.BottomRatio = 0.008f; p.Edge = 0.0006f; p.Dome = 2f; p.Taper = 0.5f; p.Ridge = 0.02f;
                    break;
                case DriftSpecies.CrabMoult:
                    p.Length = L(LengthRange(species), rng);
                    p.WidthRatio = L(0.75f, 0.85f, rng);
                    p.TopRatio = L(0.20f, 0.26f, rng);
                    p.BottomRatio = 0.06f; p.Edge = 0.0015f; p.Dome = 2.2f;
                    break;
                case DriftSpecies.MermaidsPurse:
                    p.Length = L(LengthRange(species), rng);
                    p.WidthRatio = L(0.42f, 0.50f, rng);
                    p.TopRatio = L(0.06f, 0.08f, rng);
                    p.BottomRatio = 0.05f; p.Edge = 0.001f; p.Dome = 2f; p.Squareness = 4f; p.Horns = 0.35f;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(species), species, "generator 300 does not know this species");
            }

            var palette = DriftPalettes.Get(species);
            var look = new DriftLook
            {
                Palette = palette,
                Top = PebbleKernel.FromHex(palette.TopHex[rng.Next(palette.TopHex.Length)]),
                Accent = PebbleKernel.FromHex(palette.AccentHex),
                Under = PebbleKernel.FromHex(palette.UnderHex),
                Phase = L(0f, 2f * Mathf.PI, rng),
            };
            // A piece of wood and a purse are the same colour on both faces: the one drawn (by eye, 2026-11-12: the palette's fixed underside made a grey chip with a beige belly).
            if (species == DriftSpecies.Driftwood || species == DriftSpecies.MermaidsPurse) look.Under = look.Top;
            return new FoundModel { Shape = DriftLens.Build(p), Look = look };
        }
    }

    /// <summary>The species a beach leaves under generator 300, by weight. Frozen with generator 300 (a changed value recolours kept things: a new look is a new generator version).</summary>
    public static class DriftMixes
    {
        // Driftwood, Cuttlebone, Feather, CrabMoult, MermaidsPurse.
        static readonly (DriftSpecies species, float weight)[] GreveDuSoir =
        {
            (DriftSpecies.Driftwood, 0.30f), (DriftSpecies.Cuttlebone, 0.20f), (DriftSpecies.Feather, 0.25f), (DriftSpecies.CrabMoult, 0.15f), (DriftSpecies.MermaidsPurse, 0.10f),
        };
        static readonly (DriftSpecies species, float weight)[] CriqueAuMole =
        {
            (DriftSpecies.Driftwood, 0.20f), (DriftSpecies.Cuttlebone, 0.10f), (DriftSpecies.Feather, 0.15f), (DriftSpecies.CrabMoult, 0.40f), (DriftSpecies.MermaidsPurse, 0.15f),
        };
        static readonly (DriftSpecies species, float weight)[] GrandePlage =
        {
            (DriftSpecies.Driftwood, 0.20f), (DriftSpecies.Cuttlebone, 0.35f), (DriftSpecies.Feather, 0.35f), (DriftSpecies.CrabMoult, 0.10f), (DriftSpecies.MermaidsPurse, 0f),
        };
        static readonly (DriftSpecies species, float weight)[] MerDeLait =   // la grande plage's values, an array of its own
        {
            (DriftSpecies.Driftwood, 0.20f), (DriftSpecies.Cuttlebone, 0.35f), (DriftSpecies.Feather, 0.35f), (DriftSpecies.CrabMoult, 0.10f), (DriftSpecies.MermaidsPurse, 0f),
        };

        public static IReadOnlyList<(DriftSpecies species, float weight)> For(Beach beach)
        {
            switch (beach)
            {
                case Beach.GreveDuSoir: return GreveDuSoir;
                case Beach.CriqueAuMole: return CriqueAuMole;
                case Beach.GrandePlage: return GrandePlage;
                case Beach.MerDeLait: return MerDeLait;
                default: throw new ArgumentOutOfRangeException(nameof(beach), beach, "no drift mix");
            }
        }

        /// <summary>One draw in [0, 1) walks the cumulative weights; the last species with a positive weight absorbs rounding, so a species of weight 0 is never picked.</summary>
        public static DriftSpecies Pick(Beach beach, double unitRandom)
        {
            var mix = For(beach);
            int last = mix.Count - 1;
            while (last > 0 && mix[last].weight <= 0f) last--;
            double acc = 0;
            for (int i = 0; i < last; i++)
            {
                acc += mix[i].weight;
                if (unitRandom < acc) return mix[i].species;
            }
            return mix[last].species;
        }
    }
}
