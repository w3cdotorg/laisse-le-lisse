using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    /// <summary>
    /// Characterisation of generator 300 (frozen by eye, 2026-11-12): for five keys (every drift species once), one SHA-256 over the
    /// shape's plain arrays, every field of the look and of its palette, and the 64 px texture bake. If a hash moves, the drift things
    /// players have kept would change: fix the code, never the hash. A new look is a new generator version.
    /// </summary>
    public class DriftGoldenTests
    {
        const int BakeSize = 64;

        // Chosen by scanning seeds 1, 2, 3... (2026-11-12): the first seed giving each species on the beach the plan names.
        static readonly (int seed, Beach beach, DriftSpecies species, int top, string hash)[] Golden =
        {
            (4, Beach.GreveDuSoir, DriftSpecies.Driftwood, 0, "7d5fa9baa94ad1e0cee8c6309399111a61000f4ae421494145906f9f34858c75"),
            (1, Beach.GreveDuSoir, DriftSpecies.Feather, 0, "116d9cc4c0f0941d27383d22407a8941d2650d1171be48f7800fec935b502dae"),
            (1, Beach.CriqueAuMole, DriftSpecies.CrabMoult, 0, "7322a3756f0d45da6c513be7595a9725537c10985987552eb65a0511bd94865a"),
            (6, Beach.CriqueAuMole, DriftSpecies.MermaidsPurse, 0, "1b67a5bd9e8829c0a060361f1456b662e017d4b0df1c2e3d47c8852b1f4a1ec3"),
            (3, Beach.GrandePlage, DriftSpecies.Cuttlebone, 0, "9a4618c41af9e2ef17cfaa5cf274b297e344e0257bdd3ee6f06705d0e3903506"),
            // The five above all draw the first top colour: these draw another, so the colour draw and the rule "a piece of wood and a
            // purse take the drawn top on both faces" are pinned too (found by scanning, confirmed on the first run).
            (8, Beach.GreveDuSoir, DriftSpecies.Driftwood, 1, "f95173f844b6208afa2fd2f5fa07f32947f3e4f7ca1c45681db01305e7f080cc"),
            (40, Beach.CriqueAuMole, DriftSpecies.MermaidsPurse, 1, "001637f2ee9b1f91b38f0a67209494319e278779072c22db074edb20383db9b7"),
            (7, Beach.GreveDuSoir, DriftSpecies.Cuttlebone, 1, "1032105b02726e7b1a8fa02b55946a0db9b3eabf35b658a3f23a008cc65088e8"),
            (7, Beach.CriqueAuMole, DriftSpecies.Feather, 2, "3c438e50101a862cc8aa0efcd20d91966fd383cae0c39ecf9698d94f6e282203"),
            (14, Beach.CriqueAuMole, DriftSpecies.CrabMoult, 2, "12d25ff9e89a38af5d5bbe3df6c8c8da1d6d6c6458b4e52ef01b649d0b246b39"),
        };

        /// <summary>
        /// The shape (the shell helper's own AppendShape), the look (Top, Accent, Under, Phase) and its palette, then the bake's arrays.
        /// A drift bake has no Inner: it is asserted null and a single 0 byte stands for it, so a later generator that gave a drift
        /// thing one would move the hash instead of its being skipped. Its Relief is real (the task brief expected null): hashed in full.
        /// </summary>
        static string HashOf(FoundModel model, FoundTextureData texture)
        {
            var shape = model.Shape;
            Assert.That(shape.SmoothDeltaVertices, Is.Null);
            Assert.That(shape.SmoothDeltaNormals, Is.Null);
            Assert.That(texture.Inner, Is.Null, "a drift thing has no Inner: the hash marks it null");
            Assert.That(texture.Relief, Is.Not.Null, "a drift bake has a Relief (its Inner is the null one)");
            var look = (DriftLook)model.Look;

            var bytes = new List<byte>();
            ShellGoldenHash.AppendShape(bytes, shape);
            ShellGoldenHash.Append(bytes, look.Top); ShellGoldenHash.Append(bytes, look.Accent); ShellGoldenHash.Append(bytes, look.Under);
            ShellGoldenHash.Append(bytes, look.Phase);
            AppendPalette(bytes, look.Palette);
            ShellGoldenHash.Append(bytes, texture.Size);
            ShellGoldenHash.Append(bytes, texture.Albedo);
            ShellGoldenHash.Append(bytes, texture.WetAlbedo);
            ShellGoldenHash.Append(bytes, texture.Normal);
            ShellGoldenHash.Append(bytes, texture.Mask);
            bytes.Add(0); // Inner: null
            bytes.AddRange(texture.Relief);
            return ShellGoldenHash.Sha256Hex(bytes);
        }

        static void AppendPalette(List<byte> bytes, DriftPalette p)
        {
            ShellGoldenHash.Append(bytes, (int)p.Species);
            ShellGoldenHash.Append(bytes, p.TopHex ?? new string[0]);
            ShellGoldenHash.Append(bytes, p.AccentHex ?? "");
            ShellGoldenHash.Append(bytes, p.UnderHex ?? "");
            ShellGoldenHash.Append(bytes, p.DrySmoothMin); ShellGoldenHash.Append(bytes, p.DrySmoothMax);
            ShellGoldenHash.Append(bytes, p.WetSmoothMin); ShellGoldenHash.Append(bytes, p.WetSmoothMax);
            ShellGoldenHash.Append(bytes, p.WetValue); ShellGoldenHash.Append(bytes, p.WetSaturation);
            ShellGoldenHash.Append(bytes, p.PolishedFloor); ShellGoldenHash.Append(bytes, p.PolishedNormal); ShellGoldenHash.Append(bytes, p.PolishedTint);
            ShellGoldenHash.Append(bytes, p.Relief);
        }

        /// <summary>The index of the look's Top among the palette's TopHex (compared as colours), and the rule for the underside.</summary>
        static void AssertTop(FoundModel model, int top, FoundKey key)
        {
            var look = (DriftLook)model.Look;
            int index = -1;
            for (int i = 0; i < look.Palette.TopHex.Length; i++)
                if (look.Top == PebbleKernel.FromHex(look.Palette.TopHex[i])) { index = i; break; }
            Assert.That(index, Is.EqualTo(top), $"{key}: the top colour draw moved");
            var species = look.Palette.Species;
            if (species == DriftSpecies.Driftwood || species == DriftSpecies.MermaidsPurse)
            {
                Assert.That(look.Under, Is.EqualTo(look.Top), $"{key}: a piece of wood and a purse are one colour on both faces");
                if (top != 0) Assert.That(look.Under, Is.Not.EqualTo(PebbleKernel.FromHex(look.Palette.UnderHex)), $"{key}: the underside is the drawn top, not the palette's");
            }
        }

        [Test]
        public void V300_IsByteStable()
        {
            var gen = new DriftGeneratorV300();
            var actual = new List<string>();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, species, top, expected) in Golden)
            {
                var key = new FoundKey(seed, 300, beach);
                Assert.That(DriftGeneratorV300.SpeciesFor(key), Is.EqualTo(species), $"{key}: the species draw moved");
                var model = gen.Build(key);
                AssertTop(model, top, key);
                string hash = HashOf(model, model.Look.Bake(seed, BakeSize));
                actual.Add($"({seed}, {beach}, {species}) {hash}");
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}, {species}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        [Test]
        public void V300_IsByteStable_BuiltOnAWorkerThread()
        {
            var gen = new DriftGeneratorV300();
            gen.Prepare();
            int mainThread = Thread.CurrentThread.ManagedThreadId;
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, species, top, expected) in Golden)
            {
                var key = new FoundKey(seed, 300, beach);
                var (model, texture, thread) = Task.Run(() =>
                {
                    var m = gen.Build(key);
                    return (m, m.Look.Bake(seed, BakeSize), Thread.CurrentThread.ManagedThreadId);
                }).Result;
                Assert.That(thread, Is.Not.EqualTo(mainThread), "the build must run on a worker");
                Assert.That(DriftGeneratorV300.SpeciesFor(key), Is.EqualTo(species), $"{key}: the species draw moved");
                AssertTop(model, top, key);
                string hash = HashOf(model, texture);
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}, {species}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        [Test]
        public void V300_IsByteStable_BuiltSeveralAtOnce()
        {
            // Production bakes several tides' things at once: the five keys built and baked together must give the serial hashes.
            var gen = new DriftGeneratorV300();
            gen.Prepare();
            var hashes = new string[Golden.Length];
            Parallel.For(0, Golden.Length, new ParallelOptions { MaxDegreeOfParallelism = Golden.Length }, i =>
            {
                var (seed, beach, _, _, _) = Golden[i];
                var model = gen.Build(new FoundKey(seed, 300, beach));
                hashes[i] = HashOf(model, model.Look.Bake(seed, BakeSize));
            });
            var mismatches = new StringBuilder();
            for (int i = 0; i < Golden.Length; i++)
                if (hashes[i] != Golden[i].hash) mismatches.AppendLine($"({Golden[i].seed}, {Golden[i].beach}, {Golden[i].species}): expected '{Golden[i].hash}', got '{hashes[i]}'");
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        // The feather's barbs and the cuttlebone's ridges are finer than a 64 px texel: pinned at the size the beach bakes.
        // Keys (1, GreveDuSoir) the feather and (3, GrandePlage) the cuttlebone.
        const int BeachBakeSize = 256;
        static readonly (int seed, Beach beach, string hash)[] Small =
        {
            (1, Beach.GreveDuSoir, "0f7b47b12f2697e93ce08086e218989063994860d49962d4b03cc4f42e4bcb77"),
            (3, Beach.GrandePlage, "1b9a8221a2762193c158c13ac312f2675e4ff069502cb74e783cc7905e3120f1"),
        };

        [Test]
        public void V300_TheSmallFeatures_ArePinnedAtBeachResolution()
        {
            var gen = new DriftGeneratorV300();
            var actual = new List<string>();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, expected) in Small)
            {
                var model = gen.Build(new FoundKey(seed, 300, beach));
                string hash = HashOf(model, model.Look.Bake(seed, BeachBakeSize));
                actual.Add($"({seed}, {beach}) {hash}");
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        // The tables generator 300 reads: the three mixes and every field of the five palettes. The five things above would not
        // notice a species appended to a mix or a palette value that none of them draws.
        const string TablesHash = "ce3099e12207eb65d9cba8a8c0384bbc746d76234fd2799455464cf243b6a2bb";

        [Test]
        public void V300_ItsTablesAreFrozen()
        {
            string actual = TablesHashNow();
            Assert.That(actual, Is.EqualTo(TablesHash),
                "a species appended to a mix, or a palette value changed, changes drift things players have kept: a new look or a new species is a new generator version. Actual hash: " + actual);
        }

        // La mer de lait's tables alone (plan 20): its own arrays, pinned apart so the three above stay the proof the old ones did not move.
        const string NightTableHash = "fcbeb1d16ecf2a7ce54db6626c7ac5cdd39a72ca17518a349ba45ff94de34705";

        [Test]
        public void V300_ItsNightTableIsFrozen()
        {
            string actual = TablesHashOf(new[] { Beach.MerDeLait });
            Assert.That(actual, Is.EqualTo(NightTableHash), "the night's table moved. Actual hash: " + actual);
        }

        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage };   // the three that existed when the hash was pinned

        static string TablesHashNow() => TablesHashOf(Beaches);

        static string TablesHashOf(Beach[] beaches)
        {
            var bytes = new List<byte>();
            foreach (var beach in beaches)
            {
                var mix = DriftMixes.For(beach);
                ShellGoldenHash.Append(bytes, mix.Count);
                foreach (var (species, weight) in mix) { ShellGoldenHash.Append(bytes, (int)species); ShellGoldenHash.Append(bytes, weight); }
            }
            foreach (var p in DriftPalettes.All) AppendPalette(bytes, p);
            return ShellGoldenHash.Sha256Hex(bytes);
        }

        [Test]
        public void TheRecipesNumbers_AreWhatAKeptDriftThingWasRubbedUnder()
        {
            const string why = "a change here changes every kept drift thing's look: allowed only on purpose, as a new generator version";
            Assert.That(DriftRecipe.WetTint, Is.EqualTo(0.7f), why);
            Assert.That(DriftRecipe.WetGlossFloor, Is.EqualTo(0.6f), why);
            Assert.That(DriftRecipe.DryNormalScale, Is.EqualTo(1f), why);
            Assert.That(DriftRecipe.WetNormalScaleAtRest, Is.EqualTo(0.6f), why);
            Assert.That(DriftRecipe.WetNormalScalePolished, Is.EqualTo(0.15f), why);
            Assert.That(DriftRecipe.DrySmoothnessMax, Is.EqualTo(1f), why);
        }

        /// <summary>The same numbers, as the material holds them after the recipe has bound and fully polished it (a crab moult: its wet gloss is above the floor).</summary>
        [Test]
        public void TheRecipesNumbers_AreWhatTheMaterialHolds()
        {
            const string why = "a change here changes every kept drift thing's look: allowed only on purpose, as a new generator version";
            var template = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>("Assets/LaisseLeLisse/Materials/PebbleLayered.mat");
            Assert.That(template, Is.Not.Null);
            var material = new UnityEngine.Material(template);
            var set = new FoundTextureSet { Albedo = new UnityEngine.Texture2D(2, 2), WetAlbedo = new UnityEngine.Texture2D(2, 2), Normal = new UnityEngine.Texture2D(2, 2), Mask = new UnityEngine.Texture2D(2, 2) };
            var layerMask = new UnityEngine.Texture2D(2, 2);
            try
            {
                var palette = DriftPalettes.Get(DriftSpecies.CrabMoult);
                var look = new DriftLook { Palette = palette };
                look.Recipe.Bind(material, look, set, layerMask);
                look.Recipe.Apply(material, 1f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.EqualTo(palette.WetSmoothMin).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMax1"), Is.EqualTo(palette.WetSmoothMax).Within(1e-5f), why);
                Assert.That(material.GetColor("_BaseColor1").r, Is.EqualTo(0.7f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_NormalScale1"), Is.EqualTo(0.15f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(palette.PolishedNormal).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(palette.PolishedFloor).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMax0"), Is.EqualTo(1f).Within(1e-5f), why);
                Assert.That(material.GetColor("_BaseColor0").r, Is.EqualTo(palette.PolishedTint).Within(1e-5f), why);
                // A floor lower than the gloss floor is lifted to it: Driftwood's wet minimum is 0.55.
                var wood = DriftPalettes.Get(DriftSpecies.Driftwood);
                var woodLook = new DriftLook { Palette = wood };
                woodLook.Recipe.Bind(material, woodLook, set, layerMask);
                Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.EqualTo(0.6f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMax1"), Is.EqualTo(wood.WetSmoothMax).Within(1e-5f), why);
                look.Recipe.Apply(material, 0f);
                Assert.That(material.GetFloat("_NormalScale1"), Is.EqualTo(0.6f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(1f).Within(1e-5f), why);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material); UnityEngine.Object.DestroyImmediate(layerMask);
                UnityEngine.Object.DestroyImmediate(set.Albedo); UnityEngine.Object.DestroyImmediate(set.WetAlbedo);
                UnityEngine.Object.DestroyImmediate(set.Normal); UnityEngine.Object.DestroyImmediate(set.Mask);
            }
        }
    }
}
