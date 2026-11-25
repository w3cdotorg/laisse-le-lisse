using System;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class FoundGeneratorsTests
    {
        sealed class Fake : IFoundGenerator
        {
            public Fake(int version, FoundKind kind) { Version = version; Kind = kind; }
            public int Version { get; }
            public FoundKind Kind { get; }
            public void Prepare() { }
            public FoundModel Build(FoundKey key) => throw new NotSupportedException();
        }

        [Test]
        public void Register_RefusesAVersionOutsideItsKind()
        {
            try
            {
                Assert.Throws<ArgumentException>(() => FoundGenerators.Register(new Fake(150, FoundKind.Pebble)));
                Assert.That(FoundGenerators.TryGet(150, out _), Is.False);
            }
            finally { FoundGenerators.Unregister(150); }
        }

        [Test]
        public void Register_RefusesATakenVersion()
        {
            Assert.Throws<ArgumentException>(() => FoundGenerators.Register(new Fake(3, FoundKind.Pebble)));
            Assert.That(FoundGenerators.Get(3), Is.InstanceOf<PebbleGeneratorV3>());
        }

        [Test]
        public void Register_ThenUnregister_RoundTrips()
        {
            FoundGenerators.Register(new Fake(42, FoundKind.Pebble));
            try { Assert.That(FoundGenerators.TryGet(42, out var g) && g.Version == 42, Is.True); }
            finally { Assert.That(FoundGenerators.Unregister(42), Is.True); }
            Assert.That(FoundGenerators.TryGet(42, out _), Is.False);
        }

        [Test]
        public void Register_AcceptsAGlassVersion_AndRefusesOneOutsideItsKind()
        {
            // 200 is taken by the real generator, so 250 stands for the range
            FoundGenerators.Register(new Fake(250, FoundKind.Glass));
            try { Assert.That(FoundGenerators.TryGet(250, out var g) && g.Kind == FoundKind.Glass, Is.True); }
            finally { Assert.That(FoundGenerators.Unregister(250), Is.True); }
            Assert.Throws<ArgumentException>(() => FoundGenerators.Register(new Fake(250, FoundKind.Drift)));
            Assert.Throws<ArgumentException>(() => FoundGenerators.Register(new Fake(200, FoundKind.Glass)), "taken by generator 200");
            Assert.That(FoundGenerators.TryGet(250, out _), Is.False);
            Assert.That((int)FoundKind.Glass, Is.EqualTo(2), "saved in every key's version / 100");
        }

        [Test]
        public void ARecordOfAnUnknownKind_IsKeptAndNotShown()
        {
            var record = new FoundRecord { seed = 5, generatorVersion = 142, beach = Beach.GreveDuSoir.ToString(), smoothness = 0.5f };
            Assert.That(record.TryGetKey(out _), Is.False);
            FoundGenerators.Register(new Fake(142, (FoundKind)1));
            try { Assert.That(record.TryGetKey(out var key) && key.Version == 142, Is.True); }
            finally { FoundGenerators.Unregister(142); }
            Assert.That(record.TryGetKey(out _), Is.False);
        }
    }
}
