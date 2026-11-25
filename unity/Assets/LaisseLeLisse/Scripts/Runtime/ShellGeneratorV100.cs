using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Shell generator, version 100: a limpet, a periwinkle or a cockle from a seed. One <c>System.Random(MixSeed(seed))</c>,
    /// drawn in this order: the species (one NextDouble through <see cref="ShellMixes"/>), the shape's parameters in the order of
    /// the species' table below (a fixed value draws nothing), then the look's: the outer colour index, BandPhase, RibJitter.
    /// Holds no state, creates no Unity object: pure, any thread. The draw order, the ranges and the mixes are part of the
    /// contract; FROZEN with generator 100 (by eye, 2026-11-10).
    /// </summary>
    public sealed class ShellGeneratorV100 : IShellGenerator
    {
        public int Version => 100;
        public FoundKind Kind => FoundKind.Shell;

        public void Prepare() { }

        public FoundModel Build(FoundKey key) => Build(key, null);

        /// <summary>Workbench only: the species forced, every draw the key's own (the species draw is taken and ignored).</summary>
        public FoundModel BuildSpecies(FoundKey key, ShellSpecies species) => Build(key, species);

        static readonly ShellSpecies[] Known = { ShellSpecies.Limpet, ShellSpecies.Periwinkle, ShellSpecies.Cockle };

        public IReadOnlyList<ShellSpecies> Species => Known;

        public ShellSpecies SpeciesOf(FoundKey key) => SpeciesFor(key);

        /// <summary>Which species this key gives (the first draw).</summary>
        public static ShellSpecies SpeciesFor(FoundKey key) =>
            ShellMixes.Pick(key.Beach, new System.Random(PebbleKernel.MixSeed(key.Seed)).NextDouble());

        static FoundModel Build(FoundKey key, ShellSpecies? forced)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(key.Seed));
            var species = ShellMixes.Pick(key.Beach, rng.NextDouble());
            if (forced.HasValue) species = forced.Value;
            var palette = ShellPalettes.Get(species);

            FoundShape shape;
            switch (species)
            {
                case ShellSpecies.Limpet:
                {
                    var p = new CapParams();
                    p.Length = PebbleKernel.Lerp(0.034f, 0.055f, rng);   // a big limpet: at true size (3 to 5 cm) it was a speck on the sand (by eye, 2026-11-10)
                    p.WidthRatio = PebbleKernel.Lerp(0.78f, 0.86f, rng);
                    p.HeightRatio = PebbleKernel.Lerp(0.30f, 0.45f, rng);
                    p.Apex = new Vector2(PebbleKernel.Lerp(-0.3f, -0.1f, rng), 0f);
                    p.Dome = PebbleKernel.Lerp(1.15f, 1.4f, rng);
                    p.RimRibs = rng.Next(9, 13 + 1);
                    p.RimRibDepth = PebbleKernel.Lerp(0.03f, 0.05f, rng);
                    p.Thickness = 0.0016f;
                    p.BowlUp = rng.NextDouble() < 0.25;
                    shape = ShellCap.Build(p, key.Seed);
                    break;
                }
                case ShellSpecies.Cockle:
                {
                    var p = new CapParams();
                    p.Length = PebbleKernel.Lerp(0.030f, 0.045f, rng);   // by eye, 2026-11-10
                    p.WidthRatio = PebbleKernel.Lerp(0.92f, 0.98f, rng);
                    p.HeightRatio = PebbleKernel.Lerp(0.32f, 0.40f, rng);
                    p.Apex = new Vector2(0f, PebbleKernel.Lerp(-0.75f, -0.6f, rng));
                    p.Dome = PebbleKernel.Lerp(1.8f, 2.2f, rng);
                    p.RimRibs = 24;
                    p.RimRibDepth = PebbleKernel.Lerp(0.03f, 0.04f, rng);
                    p.Thickness = 0.0014f;
                    p.BowlUp = rng.NextDouble() < 0.5;
                    shape = ShellCap.Build(p, key.Seed);
                    break;
                }
                case ShellSpecies.Periwinkle:
                {
                    var p = new CoilParams();
                    p.Height = PebbleKernel.Lerp(0.022f, 0.032f, rng);   // by eye, 2026-11-10
                    p.Turns = PebbleKernel.Lerp(4.8f, 5.4f, rng);
                    p.Expansion = PebbleKernel.Lerp(1.85f, 1.95f, rng);
                    p.Translation = PebbleKernel.Lerp(3.0f, 3.3f, rng);
                    p.ApertureRatio = 1.1f;   // the tube reaches past the axis: no umbilicus, whorls that overlap
                    p.Squash = 1.4f;          // a tall whorl section: a short pointed spire over a big body whorl, shallow sutures. With 1.75 / 3.5 / 0.95 / 1.0 it was a turret of round beads (silhouettes compared, 2026-11-10)
                    shape = ShellCoil.Build(p, key.Seed);
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(species), species, "generator 100 does not know this species");
            }

            var look = new ShellLook
            {
                Palette = palette,
                Outer = PebbleKernel.FromHex(palette.OuterHex[rng.Next(palette.OuterHex.Length)]),
                Band = PebbleKernel.FromHex(palette.BandHex),
                Inner = PebbleKernel.FromHex(palette.InnerHex[0]),
                Inner2 = PebbleKernel.FromHex(palette.InnerHex[1]),
                BandPhase = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng),
                RibJitter = PebbleKernel.Lerp(0.5f, 2f, rng),
            };
            return new FoundModel { Shape = shape, Look = look };
        }
    }

    /// <summary>The species a beach leaves, by weight (part of generator 100's contract).</summary>
    public static class ShellMixes
    {
        static readonly (ShellSpecies species, float weight)[] GreveDuSoir =
            { (ShellSpecies.Limpet, 0.35f), (ShellSpecies.Periwinkle, 0.30f), (ShellSpecies.Cockle, 0.35f) };
        static readonly (ShellSpecies species, float weight)[] CriqueAuMole =
            { (ShellSpecies.Limpet, 0.50f), (ShellSpecies.Periwinkle, 0.40f), (ShellSpecies.Cockle, 0.10f) };
        static readonly (ShellSpecies species, float weight)[] GrandePlage =
            { (ShellSpecies.Limpet, 0.15f), (ShellSpecies.Periwinkle, 0.15f), (ShellSpecies.Cockle, 0.70f) };
        static readonly (ShellSpecies species, float weight)[] MerDeLait =   // la grande plage's values, an array of its own
            { (ShellSpecies.Limpet, 0.15f), (ShellSpecies.Periwinkle, 0.15f), (ShellSpecies.Cockle, 0.70f) };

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
