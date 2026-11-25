using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class DriftGeneratorTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
        static readonly DriftGeneratorV300 Gen = new DriftGeneratorV300();
        static readonly DriftSpecies[] Five =
        {
            DriftSpecies.Driftwood, DriftSpecies.Cuttlebone, DriftSpecies.Feather, DriftSpecies.CrabMoult, DriftSpecies.MermaidsPurse,
        };

        static bool Same(FoundShape a, FoundShape b) =>
            a.Vertices.SequenceEqual(b.Vertices) && a.Normals.SequenceEqual(b.Normals) && a.Uv.SequenceEqual(b.Uv)
            && a.Triangles.SequenceEqual(b.Triangles) && a.Size == b.Size && a.RestOffset == b.RestOffset;

        static float Longest(FoundShape s) => Mathf.Max(s.Size.x, Mathf.Max(s.Size.y, s.Size.z));

        [Test]
        public void Mixes_SumToOne_AndListEverySpeciesOnce()
        {
            foreach (var beach in Beaches)
            {
                float sum = 0f;
                var seen = new HashSet<DriftSpecies>();
                foreach (var (species, weight) in DriftMixes.For(beach))
                {
                    Assert.That(weight, Is.GreaterThanOrEqualTo(0f), $"{beach} {species}");
                    Assert.That(seen.Add(species), Is.True, $"{beach}: {species} listed twice");
                    sum += weight;
                }
                Assert.That(sum, Is.EqualTo(1f).Within(1e-5f), beach.ToString());
                Assert.That(seen.Count, Is.EqualTo(5), beach.ToString());
            }
        }

        // The next representable double (this runtime has no Math.BitIncrement); a positive input only.
        static double Next(double v, int direction) => System.BitConverter.Int64BitsToDouble(System.BitConverter.DoubleToInt64Bits(v) + direction);

        [Test]
        public void ASpeciesOfWeightZero_IsNeverDrawn()
        {
            for (int seed = 1; seed <= 2000; seed++)
                Assert.That(Gen.Build(new FoundKey(seed, 300, Beach.GrandePlage)).Look is DriftLook l && l.Palette.Species == DriftSpecies.MermaidsPurse, Is.False, "seed " + seed);
            foreach (var beach in Beaches)
            {
                var zero = DriftMixes.For(beach).Where(e => e.weight <= 0f).Select(e => e.species).ToArray();
                foreach (var u in new[] { 0.0, 0.5, 0.9999999 })
                    Assert.That(zero.Contains(DriftMixes.Pick(beach, u)), Is.False, $"{beach} u={u}");
            }
            // every cumulative boundary of GrandePlage, one double below, on and above it, and 1.0 itself
            var mix = DriftMixes.For(Beach.GrandePlage);
            double acc = 0;
            var draws = new List<double> { 1.0 };
            foreach (var (_, weight) in mix)
            {
                acc += weight;
                draws.Add(acc); draws.Add(Next(acc, -1)); draws.Add(Next(acc, 1));
            }
            foreach (var u in draws)
            {
                var picked = DriftMixes.Pick(Beach.GrandePlage, u);
                Assert.That(mix.First(e => e.species == picked).weight, Is.GreaterThan(0f), $"u={u:R} gave {picked}");
            }
            Assert.That(DriftMixes.Pick(Beach.GrandePlage, 0.9999999), Is.EqualTo(DriftSpecies.CrabMoult), "the last species with a weight absorbs the top of the range");
        }

        [Test]
        public void SpeciesFor_AgreesWithBuild_AndFollowsTheMix()
        {
            var seen = new HashSet<DriftSpecies>();
            foreach (var beach in Beaches)
            {
                var counts = new Dictionary<DriftSpecies, int>();
                for (int seed = 1; seed <= 2000; seed++)
                {
                    var key = new FoundKey(seed, 300, beach);
                    var species = DriftGeneratorV300.SpeciesFor(key);
                    seen.Add(species);
                    counts[species] = counts.TryGetValue(species, out var c) ? c + 1 : 1;
                    Assert.That(((DriftLook)Gen.Build(key).Look).Palette.Species, Is.EqualTo(species), key.ToString());
                }
                foreach (var (species, weight) in DriftMixes.For(beach))
                {
                    float share = (counts.TryGetValue(species, out var n) ? n : 0) / 2000f;
                    Assert.That(share, Is.EqualTo(weight).Within(0.03f), $"{beach} {species}");
                }
            }
            Assert.That(seen.Count, Is.EqualTo(5), "every species turns up");
        }

        static void CheckOnAWorker(FoundKey key, System.Func<FoundModel> build)
        {
            int mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var a = build(); var b = build();
            int workerThread = mainThread;
            var (worker, tw) = Task.Run(() =>
            {
                workerThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                var m = build();
                return (m, m.Look.Bake(key.Seed, 32));   // production bakes on a worker too
            }).GetAwaiter().GetResult();
            Assert.That(workerThread, Is.Not.EqualTo(mainThread), key + ": the task ran on another thread");
            Assert.That(Same(a.Shape, b.Shape), Is.True, key.ToString());
            Assert.That(Same(a.Shape, worker.Shape), Is.True, key + " on a worker");
            var ta = a.Look.Bake(key.Seed, 32); var tb = b.Look.Bake(key.Seed, 32);
            Assert.That(ta.Albedo, Is.EqualTo(tb.Albedo), key.ToString());
            Assert.That(ta.Albedo, Is.EqualTo(tw.Albedo), key + " on a worker");
        }

        [Test]
        public void Build_IsDeterministic_AndTheSameOnAWorker()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 40; seed++)
                {
                    var key = new FoundKey(seed, 300, beach);
                    CheckOnAWorker(key, () => Gen.Build(key));
                }
        }

        [Test]
        public void EverySpecies_Builds_WithItsRecipe()
        {
            foreach (var species in Five)
                for (int seed = 1; seed <= 30; seed++)
                {
                    var key = new FoundKey(seed, 300, Beach.GreveDuSoir);
                    var tag = species + " " + seed;
                    var model = Gen.BuildSpecies(key, species);
                    var shape = model.Shape;
                    foreach (var v in shape.Vertices) Assert.That(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z), Is.False, tag + " vertex");
                    foreach (var n in shape.Normals) Assert.That(float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z), Is.False, tag + " normal");
                    Assert.That(Longest(shape), Is.InRange(0.035f, 0.072f), tag);
                    Assert.That(shape.ShowsItsTop, Is.True, tag);
                    Assert.That(model.Look, Is.InstanceOf<DriftLook>(), tag);
                    Assert.That(((DriftLook)model.Look).Palette.Species, Is.EqualTo(species), tag);
                    Assert.That(model.Look.Recipe, Is.EqualTo(DriftRecipe.For(species)), tag);
                }
        }

        [Test]
        public void LengthFor_AgreesWithBuild()
        {
            float lowest = float.MaxValue, highest = 0f;
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 200; seed++)
                {
                    var key = new FoundKey(seed, 300, beach);
                    var species = DriftGeneratorV300.SpeciesFor(key);
                    float length = DriftGeneratorV300.LengthFor(key), x = Gen.Build(key).Shape.Size.x;
                    if (species == DriftSpecies.MermaidsPurse)
                    {
                        float reach = x / length;   // the horns reach past the outline
                        lowest = Mathf.Min(lowest, reach); highest = Mathf.Max(highest, reach);
                        Assert.That(reach, Is.InRange(1.15f, 1.28f), key.ToString());
                    }
                    else
                        Assert.That(x, Is.EqualTo(length).Within(1e-4f * length), key.ToString());
                }
            Assert.That(highest, Is.GreaterThan(0f), "a purse turned up");
            TestContext.Out.WriteLine($"purse reach {lowest:F4} to {highest:F4}");
        }

        [Test]
        public void BuildSpecies_OfTheKeysOwnSpecies_EqualsBuild()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 200; seed++)
                {
                    var key = new FoundKey(seed, 300, beach);
                    var built = Gen.Build(key);
                    var forced = Gen.BuildSpecies(key, DriftGeneratorV300.SpeciesFor(key));
                    Assert.That(Same(built.Shape, forced.Shape), Is.True, key.ToString());
                    var a = (DriftLook)built.Look; var b = (DriftLook)forced.Look;
                    Assert.That(a.Top, Is.EqualTo(b.Top), key.ToString()); Assert.That(a.Accent, Is.EqualTo(b.Accent), key.ToString());
                    Assert.That(a.Under, Is.EqualTo(b.Under), key.ToString()); Assert.That(a.Phase, Is.EqualTo(b.Phase), key.ToString());
                }
        }

        [Test]
        public void ASpeciesItDoesNotKnow_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                Gen.BuildSpecies(new FoundKey(1, 300, Beach.GreveDuSoir), (DriftSpecies)99));
        }

        sealed class Fake : IFoundGenerator
        {
            public Fake(int version, FoundKind kind) { Version = version; Kind = kind; }
            public int Version { get; }
            public FoundKind Kind { get; }
            public void Prepare() { }
            public FoundModel Build(FoundKey key) => throw new System.NotSupportedException();
        }

        [Test]
        public void Register_AcceptsADriftVersion_AndRefusesOneOutsideItsKind()
        {
            // 300 is taken by the real generator (a second one would be refused as a duplicate), so 301 stands for the range
            FoundGenerators.Register(new Fake(301, FoundKind.Drift));
            try { Assert.That(FoundGenerators.TryGet(301, out _), Is.True); }
            finally { Assert.That(FoundGenerators.Unregister(301), Is.True); }
            Assert.Throws<System.ArgumentException>(() => FoundGenerators.Register(new Fake(250, FoundKind.Drift)));   // 2xx is sea glass's range
            Assert.That(FoundGenerators.TryGet(250, out _), Is.False);
            Assert.That(FoundGenerators.Get(300).Version / 100, Is.EqualTo((int)FoundKind.Drift));
        }

        [Test]
        public void Registered_AndCurrent()
        {
            Assert.That(FoundGenerators.Get(300), Is.InstanceOf<DriftGeneratorV300>());
            Assert.That(FoundGenerators.Get(300).Kind, Is.EqualTo(FoundKind.Drift));
            Assert.That(FoundGenerators.CurrentDrift, Is.EqualTo(300));
            foreach (var beach in Beaches)
                Assert.That(SpawnTable.For(beach).Select(e => e.version).Contains(300), Is.False, beach + ": drift does not come through the spawn table");
        }
    }
}
