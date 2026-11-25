using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    /// <summary>
    /// Characterisation of generator 101 (frozen by eye, 2026-11-11): for fifteen keys (every species once, and the six cap species
    /// a second time lying the other way up), one SHA-256 over the shape's plain arrays, the look's fields (Mottle included) and the
    /// 64 px texture bake. If a hash moves, the shells players have kept would change: fix the code, never the hash. A new look is
    /// a new generator version.
    /// </summary>
    public class ShellGolden101Tests
    {
        const int BakeSize = 64;

        enum Lie { DomeUp, BowlUp, NotACap }

        // Chosen by scanning seeds 1, 2, 3... (2026-11-11): the first seed giving each species on the beach the plan names; for the six
        // cap species, a second key: the next seed there giving the same species lying the other way up. Orientation (BowlUp) is drawn
        // inside the generator and is not on the shape: each tuple carries it as Lie, and the stability test asserts it from where the
        // dome sits (mean vertex y above 0: dome up, below: bowl up). Periwinkle, dog whelk and cowrie are no caps: NotACap.
        static readonly (int seed, Beach beach, ShellSpecies species, Lie lie, string hash)[] Golden =
        {
            (4, Beach.GreveDuSoir, ShellSpecies.Limpet, Lie.DomeUp, "64928e7d82a88406a09ecf33908e167f56fab1097babf76c8ffcc7072e6c0e48"),
            (31, Beach.GreveDuSoir, ShellSpecies.Limpet, Lie.BowlUp, "059f990dca40f71a66900682ee720f58e18d04487c60e8141d1e62aa96d7beba"),
            (3, Beach.GreveDuSoir, ShellSpecies.Cockle, Lie.BowlUp, "3966b9af869eefdebdf408555bbdea19b09b98cafa9a37c9d26dd590667950fc"),
            (17, Beach.GreveDuSoir, ShellSpecies.Cockle, Lie.DomeUp, "9146f643ba2591d82c46a41a053f4fb1edf214e06b53b9ee9fec40c852f19e0b"),
            (2, Beach.GreveDuSoir, ShellSpecies.Mussel, Lie.DomeUp, "e411e153f8b5b6624748a8a9a187ef04b765291a107ab1295d8739703c692ef9"),
            (9, Beach.GreveDuSoir, ShellSpecies.Mussel, Lie.BowlUp, "ebcf811ec6eb63cc141c2161b936f3866e4db1824949c916efb73a38da97b1d7"),
            (21, Beach.GreveDuSoir, ShellSpecies.Scallop, Lie.BowlUp, "5049ad4d98f725d8969d5103fc0dd53260c5dc2d25473470e4c4bc194f7b7bcc"),
            (23, Beach.GreveDuSoir, ShellSpecies.Scallop, Lie.DomeUp, "52a4f5020b58a57c133ac24a31d14d052bb8c4d33d5ae6eb30bf2218bdc6f6bb"),
            (3, Beach.CriqueAuMole, ShellSpecies.Periwinkle, Lie.NotACap, "d68ffc2f8f370224f648270db97f6492b54371f1dbf2005b84035a6a32738fec"),
            (1, Beach.CriqueAuMole, ShellSpecies.DogWhelk, Lie.NotACap, "976c88af864ea991adf0f4a788a59bed97b6196414b0bf03b04faea95dee9672"),
            (11, Beach.CriqueAuMole, ShellSpecies.Ormer, Lie.DomeUp, "d3a0c4ba0b957d5e3e991759fdad2342710bdbefe224ca671d2ba560ac7ecdcb"),
            (179, Beach.CriqueAuMole, ShellSpecies.Ormer, Lie.BowlUp, "d7431301bdbeaabd78509f1760a59f30e185070eefc309f2e74d2bd37629d3fc"),
            (9, Beach.GrandePlage, ShellSpecies.Razor, Lie.DomeUp, "b90e9ccc5837d5bdf42288a575384186dbbd8af8540d9751ea9db965d6b1fac7"),
            (13, Beach.GrandePlage, ShellSpecies.Razor, Lie.BowlUp, "96dc9d2db4c5ae318fc1d526efd7db80177a3ce5f3080e13eb03f53c03707643"),
            (6, Beach.GrandePlage, ShellSpecies.Cowrie, Lie.NotACap, "c528740666ee24a03fa3e64c63d4df34fe7635c8d6f17eec229962f813ca30d9"),
        };

        [Test]
        public void V101_IsByteStable()
        {
            IShellGenerator gen = new ShellGeneratorV101();
            var actual = new List<string>();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, species, lie, expected) in Golden)
            {
                var key = new FoundKey(seed, 101, beach);
                Assert.That(gen.SpeciesOf(key), Is.EqualTo(species), $"{key}: the species draw moved");
                var model = gen.Build(key);
                if (lie != Lie.NotACap)
                    Assert.That(ShellGoldenHash.DomeUp(model.Shape), Is.EqualTo(lie == Lie.DomeUp), $"{key}: the way up moved");
                var texture = model.Look.Bake(seed, BakeSize);
                string hash = ShellGoldenHash.HashOf(model, texture, includeMottle: true);
                actual.Add($"({seed}, {beach}, {species}) {hash}");
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}, {species}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        [Test]
        public void V101_IsByteStable_BuiltOnAWorkerThread()
        {
            IShellGenerator gen = new ShellGeneratorV101();
            gen.Prepare();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, species, lie, expected) in Golden)
            {
                var key = new FoundKey(seed, 101, beach);
                Assert.That(gen.SpeciesOf(key), Is.EqualTo(species), $"{key}: the species draw moved");
                var model = Task.Run(() => gen.Build(key)).Result;
                var texture = Task.Run(() => model.Look.Bake(seed, BakeSize)).Result;
                string hash = ShellGoldenHash.HashOf(model, texture, includeMottle: true);
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}, {species}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        [Test]
        public void V101_IsByteStable_BuiltSeveralAtOnce()
        {
            // Production bakes several tides' things at once: the fifteen keys built and baked together must give the serial hashes.
            IShellGenerator gen = new ShellGeneratorV101();
            gen.Prepare();
            var hashes = new string[Golden.Length];
            Parallel.For(0, Golden.Length, new ParallelOptions { MaxDegreeOfParallelism = Golden.Length }, i =>
            {
                var (seed, beach, _, _, _) = Golden[i];
                var model = gen.Build(new FoundKey(seed, 101, beach));
                var texture = model.Look.Bake(seed, BakeSize);
                hashes[i] = ShellGoldenHash.HashOf(model, texture, includeMottle: true);
            });
            var mismatches = new StringBuilder();
            for (int i = 0; i < Golden.Length; i++)
                if (hashes[i] != Golden[i].hash) mismatches.AppendLine($"({Golden[i].seed}, {Golden[i].beach}, {Golden[i].species}): expected '{Golden[i].hash}', got '{hashes[i]}'");
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        // The small features (the cowrie's slit, the ormer's holes) at the size the beach bakes. At 64 px a texel is wider than the
        // slit's dark core (the texels nearest its midline lie 0.049 rad off, where the core is nearly zero), so the 64 px hashes
        // above hardly sample it. Keys (6, GrandePlage) and the two ormers (11 and 179, CriqueAuMole).
        const int BeachBakeSize = 256;
        static readonly (int seed, Beach beach, string hash)[] Small =
        {
            (6, Beach.GrandePlage, "82abc663d591f97b8b317371b7c918d50eff1a4c0d772c3da2fe76f78e2eb1ed"),
            (11, Beach.CriqueAuMole, "77ce55e63345a3f379ff36e320c4b0c7428f9f18ad7a43d3ff5d1497462eaa16"),
            (179, Beach.CriqueAuMole, "9054c3ac13c45ec3db8822a441ded1992b017f0c9297d07df3d7b2b746a5124a"),
        };

        [Test]
        public void V101_TheSmallFeatures_ArePinnedAtBeachResolution()
        {
            IShellGenerator gen = new ShellGeneratorV101();
            var actual = new List<string>();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, expected) in Small)
            {
                var model = gen.Build(new FoundKey(seed, 101, beach));
                string hash = ShellGoldenHash.HashOf(model, model.Look.Bake(seed, BeachBakeSize), includeMottle: true);
                actual.Add($"({seed}, {beach}) {hash}");
                if (hash != expected) mismatches.AppendLine($"({seed}, {beach}): expected '{expected}', got '{hash}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        // Which way up each cap species lies: a threshold on a draw (BowlUp) in the generator, seen by no other hash. 400 seeds per cap
        // species in enum order, one letter each (u: dome up, d: bowl up).
        const string WayUpHash = "fa6124a63739fa85fe4befb58b7e7e91f1a65b9b0384c7e71533a8b3ddbf5586";

        [Test]
        public void V101_TheWayUpEachCapLies_IsFrozen()
        {
            var species = new[] { ShellSpecies.Limpet, ShellSpecies.Cockle, ShellSpecies.Mussel, ShellSpecies.Scallop, ShellSpecies.Razor, ShellSpecies.Ormer };
            string ways = ShellGoldenHash.WayUp(new ShellGeneratorV101(), 101, species);
            for (int i = 0; i < species.Length; i++)
            {
                string part = ways.Substring(i * 400, 400);
                Assert.That(part.Contains('u') && part.Contains('d'), Is.True, $"{species[i]}: both ways up must occur");
            }
            string actual = ShellGoldenHash.Sha256OfText(ways);
            Assert.That(actual, Is.EqualTo(WayUpHash),
                "a chance of lying bowl up moved: it changes shells players have kept. Actual hash: " + actual);
        }

        // The tables generator 101 reads: the three mixes and every field of the nine palettes. The fifteen shells above would not
        // notice a species appended to a mix at the tail or a palette entry (an outer colour) that none of them draws.
        const string TablesHash = "53833b4bffaa1d31a6da6e6cee7901576b8f9b99c309bdb81fcc6b6da0823e4f";

        [Test]
        public void V101_ItsTablesAreFrozen()
        {
            string actual = TablesHashNow();
            Assert.That(actual, Is.EqualTo(TablesHash),
                "a species appended to a mix, or a palette value changed, changes shells players have kept: a new look or a new species is a new generator version. Actual hash: " + actual);
        }

        // La mer de lait's tables alone (plan 20): its own arrays, pinned apart so the three above stay the proof the old ones did not move.
        const string NightTableHash = "d682e49caa557f160e7f52970826016f38c9aa08e96d9c15027b0e6ad681ca12";

        [Test]
        public void V101_ItsNightTableIsFrozen()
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
                var mix = ShellMixes101.For(beach);
                ShellGoldenHash.Append(bytes, mix.Count);
                foreach (var (species, weight) in mix) { ShellGoldenHash.Append(bytes, (int)species); ShellGoldenHash.Append(bytes, weight); }
            }
            foreach (var p in ShellPalettes101.All) ShellGoldenHash.AppendPalette(bytes, p, withGenerator101Fields: true);
            return ShellGoldenHash.Sha256Hex(bytes);
        }
    }
}
