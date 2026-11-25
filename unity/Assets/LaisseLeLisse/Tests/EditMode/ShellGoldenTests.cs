using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>
    /// Characterisation of generator 100: for six keys (two of each species, on two beaches), one SHA-256 over the shape's plain
    /// arrays, the look's fields and the 64 px texture bake. If a hash moves, the shells players have kept would change: fix the
    /// code, never the hash. A new look is a new generator version.
    /// </summary>
    public class ShellGoldenTests
    {
        const int BakeSize = 64;

        // Chosen by scanning seeds 1, 2, 3... (2026-11-10): the first seed giving the species on each beach, with two exceptions. The first limpets
        // (grève 4, crique 3) both lie flat (BowlUp false): the crique key goes on to seed 7, the next limpet there, which lies
        // bowl up. The first periwinkle is seed 1 on both beaches, and a seed draws the same shell on any beach, so two keys would pin the same bytes: the crique takes seed 2, the next periwinkle there. The cockles (grève 2: false, grande plage 1: true) already cover both. BowlUp is drawn inside the generator and
        // is not on the shape: it is noted here from the draw, and checked by where the dome sits (mean vertex y above 0 or below).
        static readonly (int seed, Beach beach, ShellSpecies species, string hash)[] Golden =
        {
            (4, Beach.GreveDuSoir, ShellSpecies.Limpet, "1fe4789e90fc8f4b2dc44e6e9987cb09f63819e79fc71b759afb6cd8840cf98c"),         // BowlUp false
            (7, Beach.CriqueAuMole, ShellSpecies.Limpet, "9cf9506b77e54874bf7f051bd08bf5f64e523fdcff4903844a5c4ad8e12fb989"),        // BowlUp true
            (1, Beach.GreveDuSoir, ShellSpecies.Periwinkle, "7a36130f473d2fb5ed0f044fd9c693fc93ce25ec810b52242e7999e25581a006"),
            (2, Beach.CriqueAuMole, ShellSpecies.Periwinkle, "5beadbec359facf1c059c4b5699b178f7c236453a50407c9101807bdab6836d4"),
            (2, Beach.GreveDuSoir, ShellSpecies.Cockle, "7910bab47510c75573c6fb8c08c7e43b11f0c0bfc0191d5a3c8f9fdd57a925b8"),         // BowlUp false
            (1, Beach.GrandePlage, ShellSpecies.Cockle, "a2e5452c7a57e4ea769359906f2941e5ed2ace44c24e35751068abd14b125af3"),         // BowlUp true
        };

        [Test]
        public void V100_IsByteStable()
        {
            var gen = new ShellGeneratorV100();
            var actual = new List<string>();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, species, expected) in Golden)
            {
                var key = new FoundKey(seed, 100, beach);
                Assert.That(ShellGeneratorV100.SpeciesFor(key), Is.EqualTo(species), $"{key}: the species draw moved");
                var model = gen.Build(key);
                var texture = model.Look.Bake(seed, BakeSize);
                string hash = ShellGoldenHash.HashOf(model, texture, includeMottle: false);
                actual.Add($"({seed}, {beach}) {hash}");
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        [Test]
        public void V100_IsByteStable_BuiltOnAWorkerThread()
        {
            var gen = new ShellGeneratorV100();
            gen.Prepare();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, species, expected) in Golden)
            {
                var key = new FoundKey(seed, 100, beach);
                Assert.That(ShellGeneratorV100.SpeciesFor(key), Is.EqualTo(species), $"{key}: the species draw moved");
                var model = Task.Run(() => gen.Build(key)).Result;
                var texture = Task.Run(() => model.Look.Bake(seed, BakeSize)).Result;
                string hash = ShellGoldenHash.HashOf(model, texture, includeMottle: false);
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        // The tables generator 100 reads: which species a draw gives on each beach, and every field of each species' palette.
        // The six golden shells above would not notice a species appended to a mix at the tail (their draws stay below it) or a
        // palette entry that none of them draws. SHA-256 over a canonical dump, "" until the first run prints it.
        const string TablesHash = "e8ecf90234ced7047ca16a9a7a56fdae1d900452f141935f81d67a2fe47e21e8";

        [Test]
        public void V100_ItsTablesAreFrozen()
        {
            string actual = TablesHashNow();
            Assert.That(actual, Is.EqualTo(TablesHash),
                "a species appended to a mix, or a palette value changed, changes shells players have kept: a new look or a new species is a new generator version. Actual hash: " + actual);
        }

        // La mer de lait's tables alone (plan 20): its own arrays, pinned apart so the three above stay the proof the old ones did not move.
        const string NightTableHash = "fb91f27bd28b05b8920c89cda5f9be02484e50488b9d66574d9ac88267de0d07";

        [Test]
        public void V100_ItsNightTableIsFrozen()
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
                var mix = ShellMixes.For(beach);
                ShellGoldenHash.Append(bytes, mix.Count);
                foreach (var (species, weight) in mix) { ShellGoldenHash.Append(bytes, (int)species); ShellGoldenHash.Append(bytes, weight); }
            }
            foreach (var p in ShellPalettes.All) ShellGoldenHash.AppendPalette(bytes, p, withGenerator101Fields: false);
            return ShellGoldenHash.Sha256Hex(bytes);
        }

        // Which way up each cap species lies is a threshold on a draw in the generator (BowlUp), which no golden key sees unless its own
        // draw falls in the moved interval. 400 seeds per cap species, one letter each (u: dome up, d: bowl up).
        const string WayUpHash = "d36df14440da64dd28c56f45b54561a201f9a25115b97d3b892cc169229490e9";

        [Test]
        public void V100_TheWayUpEachCapLies_IsFrozen()
        {
            var species = new[] { ShellSpecies.Limpet, ShellSpecies.Cockle };
            string ways = ShellGoldenHash.WayUp(new ShellGeneratorV100(), 100, species);
            for (int i = 0; i < species.Length; i++)
            {
                string part = ways.Substring(i * 400, 400);
                Assert.That(part.Contains('u') && part.Contains('d'), Is.True, $"{species[i]}: both ways up must occur");
            }
            string actual = ShellGoldenHash.Sha256OfText(ways);
            Assert.That(actual, Is.EqualTo(WayUpHash),
                "a chance of lying bowl up moved: it changes shells players have kept. Actual hash: " + actual);
        }

        /// <summary>The numbers the hashes cannot name: they shape how a kept, polished shell looks, not what it is made of.</summary>
        [Test]
        public void TheRecipesNumbers_AreWhatAKeptShellWasPolishedUnder()
        {
            const string why = "a change here changes every kept shell's look: allowed only on purpose, as a new generator version";
            Assert.That(ShellRecipe.WetTint, Is.EqualTo(0.9f), why);
            Assert.That(ShellRecipe.WornEdgeAtRest, Is.EqualTo(1.10f), why);
            Assert.That(ShellRecipe.WornEdgePolished, Is.EqualTo(0.26f), why);
            Assert.That(ShellRecipe.WornSoftness, Is.EqualTo(0.07f), why);
            Assert.That(ShellRecipe.PolishCurve, Is.EqualTo(0.4f), why);
            Assert.That(ShellRecipe.InnerSmoothMin, Is.EqualTo(0.80f), why);
            Assert.That(ShellRecipe.InnerSmoothMax, Is.EqualTo(0.93f), why);
            Assert.That(ShellRecipe.WetSmoothMin, Is.EqualTo(0.75f), why);
            Assert.That(ShellRecipe.WetSmoothMax, Is.EqualTo(0.92f), why);
            Assert.That(ShellRecipe.InnerNormalScale, Is.EqualTo(0.3f), why);
            Assert.That(ShellRecipe.WetNormalScale, Is.EqualTo(0.5f), why);
            Assert.That(ShellRecipe.PolishedNormalScale, Is.EqualTo(0.35f), why);
            Assert.That(ShellRecipe.PolishedSmoothnessFloor, Is.EqualTo(0.45f), why);
            Assert.That(ShellRecipe.PolishedTint, Is.EqualTo(0.9f), why);
        }

        /// <summary>The same numbers, as the material holds them after the recipe has bound and fully polished it.</summary>
        [Test]
        public void TheRecipesNumbers_AreWhatTheMaterialHolds()
        {
            const string why = "a change here changes every kept shell's look: allowed only on purpose, as a new generator version";
            var template = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/LaisseLeLisse/Generated/ShellLayered.mat");
            Assert.That(template, Is.Not.Null);
            var material = new Material(template);
            var set = new FoundTextureSet { Albedo = new Texture2D(2, 2), WetAlbedo = new Texture2D(2, 2), Normal = new Texture2D(2, 2), Mask = new Texture2D(2, 2) };
            var layerMask = new Texture2D(2, 2);
            try
            {
                ShellRecipe.Instance.Bind(material, new PebbleLook(), set, layerMask);
                ShellRecipe.Instance.Apply(material, 1f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin1"), Is.EqualTo(0.80f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMax1"), Is.EqualTo(0.93f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMin2"), Is.EqualTo(0.75f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMax2"), Is.EqualTo(0.92f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_NormalScale1"), Is.EqualTo(0.3f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_NormalScale2"), Is.EqualTo(0.5f).Within(1e-5f), why);
                Assert.That(material.GetColor("_BaseColor2").r, Is.EqualTo(0.9f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(0.35f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(0.45f).Within(1e-5f), why);
                Assert.That(material.GetFloat("_SmoothnessRemapMax0"), Is.EqualTo(1f).Within(1e-5f), why);
                Assert.That(material.GetColor("_BaseColor0").r, Is.EqualTo(0.9f).Within(1e-5f), why);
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
