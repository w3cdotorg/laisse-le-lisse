using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PebbleGeneratorV3Tests
    {
        static PebbleShapeLibrary Lib => PebbleShapeLibrary.Load();
        static PebbleGeneratorV3 Gen() => new PebbleGeneratorV3(Lib);

        [Test]
        public void Registry_KeepsThree_AlthoughFourIsCurrent()
        {
            Assert.That(FoundGenerators.CurrentPebble, Is.EqualTo(4), "plan 21: new stones are version 4; version 3 stays for the kept ones");
            Assert.That(FoundGenerators.Get(3).Version, Is.EqualTo(3));
        }

        [Test]
        public void V3_IsDeterministic()
        {
            var key = new FoundKey(42, 3, Beach.CriqueAuMole);
            var a = Gen().Build(key); var b = Gen().Build(key);
            CollectionAssert.AreEqual(a.Shape.Vertices, b.Shape.Vertices);
            Assert.That(a.Stone().Family, Is.EqualTo(b.Stone().Family));
            Assert.That(a.Stone().Base, Is.EqualTo(b.Stone().Base));
        }

        [TestCase(0, Beach.GreveDuSoir)]
        [TestCase(-7, Beach.CriqueAuMole)]
        [TestCase(int.MaxValue, Beach.GrandePlage)]
        [TestCase(int.MinValue, Beach.GreveDuSoir)]
        [TestCase(123456789, Beach.CriqueAuMole)]
        [TestCase(-98765, Beach.GrandePlage)]
        public void V3_AnySeedIsFinite(int seed, Beach beach)
        {
            var model = Gen().Build(new FoundKey(seed, 3, beach));
            var m = model.Shape.ToMesh();
            Assert.That(m.vertexCount, Is.GreaterThanOrEqualTo(2562));
            Assert.That(m.tangents.Length, Is.EqualTo(m.vertexCount));
            foreach (var v in m.vertices) Assert.That(float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z));
            var size = m.bounds.size;
            Assert.That(Mathf.Max(size.x, size.y, size.z), Is.InRange(0.03f, 0.09f));
            Assert.That(m.blendShapeCount, Is.EqualTo(1));
            Assert.That(BeachMixes.For(beach).Any(e => e.family == model.Stone().Family), "family from the beach mix");
            Assert.That(model.Stone().PatternScale, Is.GreaterThan(0f));
            Object.DestroyImmediate(m);
        }

        [Test]
        public void TwoSeeds_GiveTwoShapes()
        {
            var a = Gen().Build(new FoundKey(1, 3, Beach.GreveDuSoir));
            var b = Gen().Build(new FoundKey(2, 3, Beach.GreveDuSoir));
            CollectionAssert.AreNotEqual(a.Shape.Vertices, b.Shape.Vertices);
        }

        [Test]
        public void TwoBeaches_GiveTheirOwnFamilies()
        {
            foreach (Beach beach in System.Enum.GetValues(typeof(Beach)))
            {
                var mix = BeachMixes.For(beach);
                for (int seed = 1; seed <= 200; seed++)
                {
                    var family = Gen().Build(new FoundKey(seed, 3, beach)).Stone().Family;
                    Assert.That(mix.Any(e => e.family == family), $"{beach} seed {seed}: {family} is not in its mix");
                }
            }
            bool schist = false;
            for (int seed = 1; seed <= 200 && !schist; seed++)
                schist = Gen().Build(new FoundKey(seed, 3, Beach.CriqueAuMole)).Stone().Family == PebbleFamily.Schiste;
            Assert.That(schist, "la crique au môle yields schist");
        }

        [Test]
        public void V3_SchistIsFlat()
        {
            float median = PebbleGeneratorV3.MedianThicknessRatio(Lib);
            int schist = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var model = Gen().Build(new FoundKey(seed, 3, Beach.CriqueAuMole));
                if (model.Stone().Family != PebbleFamily.Schiste) continue;
                schist++;
                var s = model.Shape.Size;
                float ratio = s.y / Mathf.Max(s.x, s.z);
                Assert.That(ratio, Is.LessThan(median + 1e-4f), "seed " + seed + " ratio " + ratio);
            }
            Assert.That(schist, Is.GreaterThan(50));
        }

        [Test]
        public void V3_FamiliesFollowTheMix()
        {
            int quartz = 0;
            for (int seed = 1; seed <= 1000; seed++)
                if (Gen().Build(new FoundKey(seed, 3, Beach.GreveDuSoir)).Stone().Family == PebbleFamily.Quartz) quartz++;
            Assert.That(quartz / 1000f, Is.EqualTo(0.40f).Within(0.06f));
        }

        // The freeze: hashes over the shape, the family look and a 64 px V3 bake, with the shipped library, recipes and mixes.
        [TestCase(1, Beach.GreveDuSoir, "5e02518b8638fd9f")]
        [TestCase(2, Beach.CriqueAuMole, "f3fc65b2061053e0")]
        [TestCase(3, Beach.GrandePlage, "af904dd349995910")]
        [TestCase(-7, Beach.GreveDuSoir, "aaa9827bf21c81b4")]
        [TestCase(123456789, Beach.CriqueAuMole, "08ee53fed1379b27")]
        [TestCase(int.MinValue, Beach.GrandePlage, "f3c3290b2f5d2a2b")]
        public void V3_GoldenHash(int seed, Beach beach, string expectedHex)
        {
            Assert.That(Lib.Shapes.Count, Is.EqualTo(20));
            Assert.That(GoldenHash(new FoundKey(seed, 3, beach)), Is.EqualTo(expectedHex));
        }

        // One golden per family (the six seeds above cannot draw every family): recipes are frozen here.
        [TestCase(PebbleFamily.Quartz, "3f77f1566bc1f5c4")]
        [TestCase(PebbleFamily.Quartzite, "521fceb2cde909ef")]
        [TestCase(PebbleFamily.GraniteGris, "ca77475504217b9f")]
        [TestCase(PebbleFamily.GraniteRose, "238031c6cb01b280")]
        [TestCase(PebbleFamily.Gres, "5e02518b8638fd9f")]
        [TestCase(PebbleFamily.Schiste, "b4ce819b9b8f4524")]
        [TestCase(PebbleFamily.Dolerite, "63bda37e466ddee8")]
        [TestCase(PebbleFamily.Silex, "6ce29625fd34b8d5")]
        public void V3_FamilyGoldenHash(PebbleFamily family, string expectedHex)
        {
            var key = new FoundKey(1, 3, Beach.GrandePlage);
            Assert.That(GoldenHash(Gen().BuildForFamily(key, family), key.Seed), Is.EqualTo(expectedHex));
        }

        [Test]
        public void V3_BuildForFamilyOverridesThePick()
        {
            var model = Gen().BuildForFamily(new FoundKey(9, 3, Beach.GreveDuSoir), PebbleFamily.Silex);
            Assert.That(model.Stone().Family, Is.EqualTo(PebbleFamily.Silex));
            Assert.That(model.Stone().Pattern, Is.EqualTo(PebblePattern.Waxy));
        }
 
        /// <summary>FNV-1a 64 over the float bits of the shape, the look and a 64 px bake.</summary>
        static string GoldenHash(FoundKey key) => GoldenHash(FoundGenerators.Get(key.Version).Build(key), key.Seed);

        static string GoldenHash(FoundModel model, int seed)
        {
            var m = model.Shape.ToMesh();
            ulong h = 14695981039346656037UL;
            void Add(uint x) { for (int i = 0; i < 4; i++) { h ^= (x >> (8 * i)) & 0xFF; h *= 1099511628211UL; } }
            void AddF(float f) => Add((uint)System.BitConverter.SingleToInt32Bits(f));
            void AddV(Vector3 v) { AddF(v.x); AddF(v.y); AddF(v.z); }
            Add((uint)m.vertexCount);
            foreach (var v in m.vertices) AddV(v);
            foreach (var v in m.normals) AddV(v);
            foreach (var t in m.triangles) Add((uint)t);
            foreach (var u in m.uv) { AddF(u.x); AddF(u.y); }
            var deltas = new Vector3[m.vertexCount];
            m.GetBlendShapeFrameVertices(0, 0, deltas, null, null);
            foreach (var v in deltas) AddV(v);
            var l = (PebbleLook)model.Look;
            foreach (var f in new[] { l.Base.r, l.Base.g, l.Base.b, l.Vein.r, l.Vein.g, l.Vein.b, l.VeinAmount, l.Grain, l.Speckle }) AddF(f);
            // V3 recipe values that reach the material or the pick, not only the bake.
            Add((uint)l.Family); Add((uint)l.Pattern);
            foreach (var f in new[] { l.Accent.r, l.Accent.g, l.Accent.b, l.Accent2.r, l.Accent2.g, l.Accent2.b, l.PatternScale, l.PatternStrength,
                l.DrySmoothMin, l.DrySmoothMax, l.WetSmoothMin, l.WetSmoothMax, l.WetValue, l.WetSaturation }) AddF(f);
            var bake = PebbleTextures.Bake(l, seed, 64);
            foreach (var arr in new[] { bake.Albedo, bake.WetAlbedo, bake.Normal, bake.Mask })
                foreach (var c in arr) Add((uint)(c.r | (c.g << 8) | (c.b << 16) | (c.a << 24)));
            UnityEngine.Object.DestroyImmediate(m);
            return h.ToString("x16");
        }
    }

    static class FoundModelStoneExtensions
    {
        /// <summary>These tests read stone fields off the look of a pebble model.</summary>
        public static PebbleLook Stone(this FoundModel model) => (PebbleLook)model.Look;
    }
}
