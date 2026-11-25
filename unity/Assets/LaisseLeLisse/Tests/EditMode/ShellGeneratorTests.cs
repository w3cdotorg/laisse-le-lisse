using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShellGeneratorTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
        static readonly ShellGeneratorV100 Gen = new ShellGeneratorV100();

        static bool Same(FoundShape a, FoundShape b) =>
            a.Vertices.SequenceEqual(b.Vertices) && a.Normals.SequenceEqual(b.Normals) && a.Uv.SequenceEqual(b.Uv)
            && a.Triangles.SequenceEqual(b.Triangles) && a.Size == b.Size && a.RestOffset == b.RestOffset;

        static float Longest(FoundShape s) => Mathf.Max(s.Size.x, Mathf.Max(s.Size.y, s.Size.z));

        [Test]
        public void V100_ASpeciesItDoesNotKnow_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new ShellGeneratorV100().BuildSpecies(new FoundKey(1, 100, Beach.GreveDuSoir), ShellSpecies.Mussel));
        }

        [Test]
        public void V100_ListsItsThreeSpecies()
        {
            Assert.That(new ShellGeneratorV100().Species, Is.EqualTo(new[] { ShellSpecies.Limpet, ShellSpecies.Periwinkle, ShellSpecies.Cockle }));
        }

        [Test]
        public void Palettes_RibsAreEvenWhereBandsFollowThem()
        {
            foreach (var p in ShellPalettes.All)
                if (p.BandsAround) Assert.That(p.Ribs % 2, Is.EqualTo(0), p.Species.ToString());
        }

        [Test]
        public void Build_IsDeterministic()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 20; seed++)
                {
                    var key = new FoundKey(seed, 100, beach);
                    var a = Gen.Build(key); var b = Gen.Build(key);
                    Assert.That(Same(a.Shape, b.Shape), Is.True, key.ToString());
                    var la = (ShellLook)a.Look; var lb = (ShellLook)b.Look;
                    Assert.That(la.Outer, Is.EqualTo(lb.Outer)); Assert.That(la.BandPhase, Is.EqualTo(lb.BandPhase)); Assert.That(la.RibJitter, Is.EqualTo(lb.RibJitter));
                }
        }

        [Test]
        public void Build_OnAWorker_EqualsTheMainThread()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var key = new FoundKey(seed * 31, 100, Beaches[seed % Beaches.Length]);
                var main = Gen.Build(key);
                var worker = Task.Run(() => Gen.Build(key)).GetAwaiter().GetResult();
                Assert.That(Same(main.Shape, worker.Shape), Is.True, key.ToString());
                Assert.That(((ShellLook)main.Look).Outer, Is.EqualTo(((ShellLook)worker.Look).Outer));
            }
        }

        [Test]
        public void EverySpecies_ComesOutOfTwoHundredSeeds_OnEveryBeach()
        {
            foreach (var beach in Beaches)
            {
                var seen = new HashSet<ShellSpecies>();
                for (int seed = 1; seed <= 200; seed++) seen.Add(ShellGeneratorV100.SpeciesFor(new FoundKey(seed, 100, beach)));
                Assert.That(seen.Count, Is.EqualTo(3), beach.ToString());
            }
        }

        [Test]
        public void Mixes_FollowTheirWeights()
        {
            Assert.That(ShellMixes.Pick(Beach.GreveDuSoir, 0.0), Is.EqualTo(ShellSpecies.Limpet));
            Assert.That(ShellMixes.Pick(Beach.GreveDuSoir, 0.34), Is.EqualTo(ShellSpecies.Limpet));
            Assert.That(ShellMixes.Pick(Beach.GreveDuSoir, 0.36), Is.EqualTo(ShellSpecies.Periwinkle));
            Assert.That(ShellMixes.Pick(Beach.GreveDuSoir, 0.66), Is.EqualTo(ShellSpecies.Cockle));
            Assert.That(ShellMixes.Pick(Beach.CriqueAuMole, 0.49), Is.EqualTo(ShellSpecies.Limpet));
            Assert.That(ShellMixes.Pick(Beach.CriqueAuMole, 0.51), Is.EqualTo(ShellSpecies.Periwinkle));
            Assert.That(ShellMixes.Pick(Beach.CriqueAuMole, 0.91), Is.EqualTo(ShellSpecies.Cockle));
            Assert.That(ShellMixes.Pick(Beach.GrandePlage, 0.14), Is.EqualTo(ShellSpecies.Limpet));
            Assert.That(ShellMixes.Pick(Beach.GrandePlage, 0.16), Is.EqualTo(ShellSpecies.Periwinkle));
            Assert.That(ShellMixes.Pick(Beach.GrandePlage, 0.31), Is.EqualTo(ShellSpecies.Cockle));
            Assert.That(ShellMixes.Pick(Beach.GrandePlage, 0.999999), Is.EqualTo(ShellSpecies.Cockle), "the last absorbs rounding");
        }

        [Test]
        public void ShellMixes_WeightsSumToOne_OnEveryBeach()
        {
            foreach (var beach in Beaches)
            {
                float sum = 0f;
                var seen = new HashSet<ShellSpecies>();
                foreach (var (species, weight) in ShellMixes.For(beach))
                {
                    Assert.That(weight, Is.GreaterThan(0f), $"{beach} {species}");
                    Assert.That(seen.Add(species), Is.True, $"{beach}: {species} listed twice");
                    sum += weight;
                }
                Assert.That(sum, Is.EqualTo(1f).Within(1e-5f), beach.ToString());
                Assert.That(seen.Count, Is.EqualTo(3), beach.ToString());
            }
        }

        [Test]
        public void ShellMixes_Pick_IsSafeAtTheEnds()
        {
            foreach (var beach in Beaches)
            {
                var mix = ShellMixes.For(beach);
                Assert.That(ShellMixes.Pick(beach, 0.0), Is.EqualTo(mix[0].species), beach + " at 0");
                Assert.That(ShellMixes.Pick(beach, 0.999999), Is.EqualTo(mix[mix.Count - 1].species), beach + " at 0.999999");
                Assert.That(ShellMixes.Pick(beach, 1.0), Is.EqualTo(mix[mix.Count - 1].species), beach + " at 1.0 (never drawn, but the last species absorbs it)");
            }
        }

        [Test]
        public void Sizes_StayInTheirRanges()
        {
            // By eye, 2026-11-10: a cap's longest extent is its Length, stretched by at most the rim scallop; a coil's is at least its Height
            // and, with the whorls spreading wider than the spire is tall, at most about twice it.
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 200; seed++)
                {
                    var key = new FoundKey(seed, 100, beach);
                    var species = ShellGeneratorV100.SpeciesFor(key);
                    float longest = Longest(Gen.Build(key).Shape);
                    switch (species)
                    {
                        case ShellSpecies.Limpet: Assert.That(longest, Is.InRange(0.034f * 0.94f, 0.055f * 1.05f), key.ToString()); break;
                        case ShellSpecies.Cockle: Assert.That(longest, Is.InRange(0.030f * 0.94f, 0.045f * 1.04f), key.ToString()); break;
                        default: Assert.That(longest, Is.InRange(0.022f * 0.98f, 0.032f * 1.02f), key.ToString()); break;
                    }
                }
        }

        [Test]
        public void SpeciesOf_AgreesWithBuild()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 60; seed++)
                {
                    var key = new FoundKey(seed, 100, beach);
                    var look = (ShellLook)Gen.Build(key).Look;
                    Assert.That(look.Palette.Species, Is.EqualTo(ShellGeneratorV100.SpeciesFor(key)), key.ToString());
                }
        }

        [Test]
        public void BuildSpecies_KeepsTheKeysDraws()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 30; seed++)
                {
                    var key = new FoundKey(seed, 100, beach);
                    var built = Gen.Build(key);
                    var forced = Gen.BuildSpecies(key, ShellGeneratorV100.SpeciesFor(key));
                    Assert.That(Same(built.Shape, forced.Shape), Is.True, key.ToString());
                    Assert.That(((ShellLook)built.Look).Outer, Is.EqualTo(((ShellLook)forced.Look).Outer));
                    foreach (var pair in new[] { ((ShellLook)built.Look, (ShellLook)forced.Look) })
                    {
                        Assert.That(pair.Item1.Band, Is.EqualTo(pair.Item2.Band), key.ToString());
                        Assert.That(pair.Item1.Inner, Is.EqualTo(pair.Item2.Inner), key.ToString());
                        Assert.That(pair.Item1.Inner2, Is.EqualTo(pair.Item2.Inner2), key.ToString());
                        Assert.That(pair.Item1.BandPhase, Is.EqualTo(pair.Item2.BandPhase), key.ToString());
                        Assert.That(pair.Item1.RibJitter, Is.EqualTo(pair.Item2.RibJitter), key.ToString());
                    }
                }
        }

        [Test]
        public void BuildSpecies_ForcesTheSpecies()
        {
            var key = new FoundKey(5, 100, Beach.GreveDuSoir);
            foreach (var s in Gen.Species)
                Assert.That(((ShellLook)Gen.BuildSpecies(key, s).Look).Palette.Species, Is.EqualTo(s));
        }

        [Test]
        public void TheLookIsAShellLook_AndItsRecipeTheShellRecipe()
        {
            var look = Gen.Build(new FoundKey(3, 100, Beach.CriqueAuMole)).Look;
            Assert.That(look, Is.InstanceOf<ShellLook>());
            Assert.That(look.Recipe, Is.SameAs(ShellRecipe.Instance));
        }

        [Test]
        public void TheLook_DrawsInItsRanges()
        {
            for (int seed = 1; seed <= 100; seed++)
            {
                var look = (ShellLook)Gen.Build(new FoundKey(seed, 100, Beach.GrandePlage)).Look;
                Assert.That(look.BandPhase, Is.InRange(0f, 2f * Mathf.PI));
                Assert.That(look.RibJitter, Is.InRange(0.5f, 2f));
            }
        }

        [Test]
        public void Registered_AsAShellAtOneHundred()
        {
            Assert.That(FoundGenerators.TryGet(100, out var g), Is.True);
            Assert.That(g, Is.InstanceOf<ShellGeneratorV100>());
            Assert.That(g.Kind, Is.EqualTo(FoundKind.Shell));
            Assert.That(FoundGenerators.CurrentShell, Is.Not.EqualTo(100), "generator 100 stays registered but frozen: a tide spawns the current one");
        }
    }
}
