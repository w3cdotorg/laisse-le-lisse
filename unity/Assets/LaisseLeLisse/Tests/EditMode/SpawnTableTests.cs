using System.Linq;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class SpawnTableTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        [Test]
        public void EveryBeach_WeightsSumToOne()
        {
            foreach (var b in Beaches)
            {
                float sum = 0f;
                foreach (var (_, w) in SpawnTable.For(b)) sum += w;
                Assert.That(sum, Is.EqualTo(1f).Within(1e-5f), b.ToString());
            }
        }

        [Test]
        public void EveryVersion_HasAGenerator()
        {
            foreach (var b in Beaches)
                foreach (var (v, _) in SpawnTable.For(b))
                    Assert.That(FoundGenerators.TryGet(v, out _), Is.True, b + " v" + v);
        }

        [Test]
        public void Pick_WalksTheWeights()
        {
            var table = new[] { (version: 3, weight: 0.7f), (version: 9, weight: 0.3f) };
            Assert.That(SpawnTable.Pick(table, 0.0), Is.EqualTo(3));
            Assert.That(SpawnTable.Pick(table, 0.69), Is.EqualTo(3));
            Assert.That(SpawnTable.Pick(table, 0.71), Is.EqualTo(9));
            Assert.That(SpawnTable.Pick(table, 0.999), Is.EqualTo(9));
        }

        [Test]
        public void Pick_OnABeach_GivesAPebbleBelowTheShellShare_AShellAbove_AndGlassAtTheTop()
        {
            foreach (var b in Beaches)
            {
                Assert.That(SpawnTable.Pick(b, 0.5), Is.EqualTo(FoundGenerators.CurrentPebble), b.ToString());
                Assert.That(SpawnTable.Pick(b, 0.9), Is.EqualTo(FoundGenerators.CurrentShell), b.ToString());
                Assert.That(SpawnTable.Pick(b, 0.999), Is.EqualTo(FoundGenerators.CurrentGlass), b.ToString());
            }
        }

        // The tables of 86a1b10 (pebble, shell), before the glass was carved from the shells' share.
        static float OldPebbleWeight(Beach b) => b == Beach.CriqueAuMole ? 0.70f : 0.80f;

        [Test]
        public void BelowTheGlass_EveryPickIsWhatItWas()
        {
            foreach (var b in Beaches)
                for (int i = 0; i <= 95; i++)
                {
                    double u = i / 100.0;
                    int was = u < OldPebbleWeight(b) ? FoundGenerators.CurrentPebble : FoundGenerators.CurrentShell;
                    Assert.That(SpawnTable.Pick(b, u), Is.EqualTo(was), b + " u=" + u);
                }
        }

        static float WeightOf(Beach b, int version) => SpawnTable.For(b).Single(e => e.version == version).weight;

        [Test]
        public void EveryBeach_LeavesALittleGlass()
        {
            // pebble, shell, glass: the glass is carved from the shells' share, last
            var want = new System.Collections.Generic.Dictionary<Beach, float[]>
            {
                { Beach.GreveDuSoir, new[] { 0.80f, 0.17f, 0.03f } },
                { Beach.CriqueAuMole, new[] { 0.70f, 0.26f, 0.04f } },
                { Beach.GrandePlage, new[] { 0.80f, 0.17f, 0.03f } },
                { Beach.MerDeLait, new[] { 0.80f, 0.17f, 0.03f } },
            };
            foreach (var b in Beaches)
            {
                var table = SpawnTable.For(b);
                Assert.That(table.Select(e => e.version).ToArray(), Is.EqualTo(new[] { FoundGenerators.CurrentPebble, FoundGenerators.CurrentShell, FoundGenerators.CurrentGlass }), b.ToString());
                Assert.That(table.Select(e => e.weight).ToArray(), Is.EqualTo(want[b]).Within(1e-6f), b.ToString());
                Assert.That(table.Sum(e => e.weight), Is.EqualTo(1f).Within(1e-5f), b.ToString());
            }
        }

        [Test]
        public void EveryBeach_LeavesShells()
        {
            foreach (var b in Beaches)
            {
                float shells = 0f;
                foreach (var (v, w) in SpawnTable.For(b)) if (FoundGenerators.Get(v).Kind == FoundKind.Shell) shells += w;
                Assert.That(shells, Is.GreaterThan(0f), b.ToString());
            }
            Assert.That(SpawnTable.For(Beach.CriqueAuMole).Single(e => e.version == FoundGenerators.CurrentShell).weight, Is.EqualTo(0.26f).Within(1e-6f));
            Assert.That(SpawnTable.For(Beach.GreveDuSoir).Single(e => e.version == FoundGenerators.CurrentShell).weight, Is.EqualTo(0.17f).Within(1e-6f));
            Assert.That(SpawnTable.For(Beach.GrandePlage).Single(e => e.version == FoundGenerators.CurrentShell).weight, Is.EqualTo(0.17f).Within(1e-6f));
            Assert.That(SpawnTable.For(Beach.MerDeLait).Single(e => e.version == FoundGenerators.CurrentShell).weight, Is.EqualTo(0.17f).Within(1e-6f));
        }
    }
}
