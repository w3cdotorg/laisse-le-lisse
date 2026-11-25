using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Pebble generator, version 3: V2's scanned shapes plus a stone family drawn from the beach's
    /// mix (quartz, veined quartzite, granites, sandstone, schist, dolerite, flint), each with its
    /// recipe for colours, pattern and dry/wet surface. Schist prefers the flattest scans. The
    /// family is drawn after the four shape draws, so a non-flat pebble has exactly V2's shape.
    /// FROZEN once a pebble has been kept with it; the recipes and the mixes are part of the contract.
    /// </summary>
    public sealed class PebbleGeneratorV3 : IFoundGenerator
    {
        public int Version => 3;
        public FoundKind Kind => FoundKind.Pebble;

        const float FlatCut = 0.97f;   // shapes under 97 % of the median thickness ratio count as flat

        readonly PebbleShapeLibrary library;
        bool fallbackReported;
        readonly object flatLock = new object();
        List<int> flatShapes;
        PebbleShapeLibrary flatFor;
        PebbleShapeLibrary prepared;
        volatile bool isPrepared;

        public PebbleGeneratorV3() : this(null) { }
        public PebbleGeneratorV3(PebbleShapeLibrary library) { this.library = library; }

        /// <summary>Main thread, idempotent: loads the shape library from Resources.</summary>
        public void Prepare()
        {
            if (isPrepared) return;
            prepared = library != null ? library : PebbleShapeLibrary.Load();
            isPrepared = true;
        }

        public FoundModel Build(FoundKey key) => Build(key, null);

        /// <summary>Workbench only: the same pebble with the family forced (same draws, same shape unless the family prefers flat).</summary>
        public FoundModel BuildForFamily(FoundKey key, PebbleFamily family) => Build(key, family);

        FoundModel Build(FoundKey key, PebbleFamily? forced)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(key.Seed));
            if (!isPrepared) Prepare();   // an unprepared Build is a main-thread call (Resources.Load)
            var lib = prepared;
            int count = (object)lib != null ? lib.Shapes.Count : 0;   // reference test: Unity's == may reach native code, and this runs on a worker
            int shapeIndex = count > 0 ? rng.Next(count) : 0;
            bool mirror = rng.NextDouble() < 0.5;
            float longest = PebbleKernel.Lerp(PebbleKernel.MinLongestCm, PebbleKernel.MaxLongestCm, rng);
            Vector3 o = PebbleKernel.Offset(rng);

            var family = BeachMixes.Pick(key.Beach, rng.NextDouble());
            if (forced.HasValue) family = forced.Value;
            var recipe = FamilyRecipes.Get(family);
            if (recipe.PreferFlat && count > 0)
            {
                var flat = FlatShapes(lib);
                if (flat.Count > 0) shapeIndex = flat[shapeIndex % flat.Count];
            }

            var shape = PebbleKernel.BuildShape(lib, shapeIndex, mirror, longest, o, key, ref fallbackReported);

            var look = new PebbleLook
            {
                Family = family,
                Pattern = recipe.Pattern,
                Base = PebbleKernel.FromHex(recipe.BaseHex[rng.Next(recipe.BaseHex.Length)]),
                Accent = PebbleKernel.FromHex(recipe.AccentHex[0]),
                Accent2 = PebbleKernel.FromHex(recipe.AccentHex.Length > 1 ? recipe.AccentHex[1] : recipe.AccentHex[0]),
                VeinAmount = 0f,
                Grain = PebbleKernel.Lerp(recipe.GrainMin, recipe.GrainMax, rng),
                Speckle = PebbleKernel.Lerp(0f, 0.5f, rng),
                PatternScale = recipe.PatternScale,
                PatternStrength = recipe.PatternStrength,
                DrySmoothMin = recipe.DrySmoothMin, DrySmoothMax = recipe.DrySmoothMax,
                WetSmoothMin = recipe.WetSmoothMin, WetSmoothMax = recipe.WetSmoothMax,
                WetValue = recipe.WetValue, WetSaturation = recipe.WetSaturation,
            };
            look.Vein = look.Accent;
            return new FoundModel { Shape = shape, Look = look };
        }

        /// <summary>Median of the library's thickness ratios (lower middle for an even count).</summary>
        public static float MedianThicknessRatio(PebbleShapeLibrary lib)
        {
            var ratios = new List<float>();
            foreach (var s in lib.Shapes) ratios.Add(PebbleKernel.ThicknessRatio(s.Radii));
            if (ratios.Count == 0) return 1f;
            ratios.Sort();
            return ratios[(ratios.Count - 1) / 2];
        }

        List<int> FlatShapes(PebbleShapeLibrary lib)
        {
            lock (flatLock)
            {
                if (flatShapes != null && ReferenceEquals(flatFor, lib)) return flatShapes;
                float cut = MedianThicknessRatio(lib) * FlatCut;
                var flat = new List<int>();
                for (int i = 0; i < lib.Shapes.Count; i++)
                    if (PebbleKernel.ThicknessRatio(lib.Shapes[i].Radii) < cut) flat.Add(i);
                flatShapes = flat;
                flatFor = lib;
                return flat;
            }
        }
    }
}
