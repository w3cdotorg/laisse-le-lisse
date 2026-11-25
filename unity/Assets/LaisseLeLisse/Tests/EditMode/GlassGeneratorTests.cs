using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class GlassGeneratorTests
    {
        static readonly GlassGeneratorV200 Gen = new GlassGeneratorV200();
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        static bool Same(FoundShape a, FoundShape b) =>
            a.Vertices.SequenceEqual(b.Vertices) && a.Normals.SequenceEqual(b.Normals) && a.Uv.SequenceEqual(b.Uv)
            && a.Triangles.SequenceEqual(b.Triangles) && a.Size == b.Size && a.RestOffset == b.RestOffset;

        [Test]
        public void Registry_KnowsGlass()
        {
            Assert.That(FoundGenerators.Get(200).Kind, Is.EqualTo(FoundKind.Glass));
            Assert.That(FoundGenerators.Get(200), Is.InstanceOf<GlassGeneratorV200>());
            Assert.That(FoundGenerators.CurrentGlass, Is.EqualTo(200));
            Assert.That(Gen.Version / 100, Is.EqualTo((int)FoundKind.Glass));
        }

        [Test]
        public void Build_IsDeterministic_AndRunsOnAWorker()
        {
            var key = new FoundKey(4321, 200, Beach.GreveDuSoir);
            var a = Gen.Build(key); var b = Gen.Build(key);
            Assert.That(Same(a.Shape, b.Shape), Is.True);
            var onWorker = Task.Run(() => Gen.Build(key)).GetAwaiter().GetResult();
            Assert.That(Same(a.Shape, onWorker.Shape), Is.True, "the same arrays on a worker thread");
            var la = (GlassLook)a.Look; var lw = (GlassLook)onWorker.Look;
            Assert.That(lw.Colour, Is.EqualTo(la.Colour)); Assert.That(lw.Frost, Is.EqualTo(la.Frost)); Assert.That(lw.Thickness, Is.EqualTo(la.Thickness));
            var t1 = la.Bake(key.Seed, 32); var t2 = Task.Run(() => lw.Bake(key.Seed, 32)).GetAwaiter().GetResult();
            Assert.That(t1.Albedo.SequenceEqual(t2.Albedo), Is.True, "the bake too");
            Assert.That(Gen.Build(new FoundKey(4322, 200, Beach.GreveDuSoir)).Shape.Vertices, Is.Not.EqualTo(a.Shape.Vertices), "another seed, another shard");
        }

        [Test]
        public void Sizes_StayInTheirRanges()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var m = Gen.Build(new FoundKey(seed, 200, Beach.GreveDuSoir));
                var look = (GlassLook)m.Look; var s = m.Shape;
                string why = "seed " + seed;
                Assert.That(look.Thickness, Is.InRange(0.003f, 0.007f), why);
                Assert.That(look.Frost, Is.InRange(0.7f, 1f), why);
                Assert.That(s.Size.x, Is.InRange(0.018f * 0.99f, 0.045f * 1.01f), why + " long side " + s.Size);
                Assert.That(s.Size.z, Is.InRange(0.018f * 0.55f * 0.9f, 0.045f * 0.95f * 1.01f), why + " width " + s.Size);
                float maxSag = 0.030f * (1f - Mathf.Cos(0.5f * 0.045f * 0.95f / 0.030f));
                Assert.That(s.Size.y, Is.InRange(look.Thickness - 1e-6f, look.Thickness + maxSag + 1e-5f), why + " thickness " + s.Size);
                Assert.That(s.ShowsItsTop, Is.True, why);
                Assert.That(look.Tint, Is.EqualTo(GlassColours.Tint(look.Colour)), why);
                Assert.That(look.Colour, Is.EqualTo(GlassColours.Pick(new System.Random(PebbleKernel.MixSeed(seed)).NextDouble())), why + ": the first draw is the colour");
            }
        }

        [Test]
        public void TheMix_SumsToOne_AndCobaltIsRare()
        {
            Assert.That(GlassColours.Weights.Sum(), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(GlassColours.Weights.Count, Is.EqualTo(4));
            Assert.That(GlassColours.Pick(0.0), Is.EqualTo(GlassColour.BottleGreen));
            Assert.That(GlassColours.Pick(0.449), Is.EqualTo(GlassColour.BottleGreen));
            Assert.That(GlassColours.Pick(0.451), Is.EqualTo(GlassColour.SeaFoam));
            Assert.That(GlassColours.Pick(0.721), Is.EqualTo(GlassColour.Amber));
            Assert.That(GlassColours.Pick(0.969), Is.EqualTo(GlassColour.Amber));
            Assert.That(GlassColours.Pick(0.971), Is.EqualTo(GlassColour.Cobalt));
            Assert.That(GlassColours.Pick(1.0), Is.EqualTo(GlassColour.Cobalt), "the last colour absorbs the top of the range");
            int cobalt = 0, green = 0;
            for (int seed = 1; seed <= 3000; seed++)
            {
                var c = GlassColours.Pick(new System.Random(PebbleKernel.MixSeed(seed)).NextDouble());
                if (c == GlassColour.Cobalt) cobalt++;
                if (c == GlassColour.BottleGreen) green++;
            }
            Assert.That(cobalt, Is.InRange(30, 180), "cobalt between 1 and 6 %: " + cobalt);
            Assert.That(green, Is.GreaterThan(cobalt * 5), "bottle green is the common one");
        }

        [Test]
        public void TheBeach_DoesNotChangeAShard()
        {
            var first = Gen.Build(new FoundKey(777, 200, Beaches[0]));
            foreach (var beach in Beaches.Skip(1))
            {
                var other = Gen.Build(new FoundKey(777, 200, beach));
                Assert.That(Same(first.Shape, other.Shape), Is.True, beach.ToString());
                var a = (GlassLook)first.Look; var b = (GlassLook)other.Look;
                Assert.That(b.Colour, Is.EqualTo(a.Colour)); Assert.That(b.Frost, Is.EqualTo(a.Frost));
            }
        }

        [Test]
        public void BuildColour_ForcesTheColour_AndNothingElse()
        {
            var key = new FoundKey(55, 200, Beach.GreveDuSoir);
            var own = Gen.Build(key);
            foreach (GlassColour c in System.Enum.GetValues(typeof(GlassColour)))
            {
                var forced = Gen.BuildColour(key, c);
                Assert.That(((GlassLook)forced.Look).Colour, Is.EqualTo(c));
                Assert.That(Same(own.Shape, forced.Shape), Is.True, "the shape is the key's own");
                Assert.That(((GlassLook)forced.Look).Frost, Is.EqualTo(((GlassLook)own.Look).Frost));
            }
        }

        [Test]
        public void TheLook_UsesTheGlassRecipe()
        {
            var look = Gen.Build(new FoundKey(1, 200, Beach.GreveDuSoir)).Look;
            Assert.That(look.Recipe, Is.SameAs(GlassRecipe.Instance));
            Assert.That(look.Recipe.MaskFollowsPolish, Is.False);
            Assert.That(look.Recipe.LayerMaskFormat, Is.EqualTo(TextureFormat.R8));
        }

        [Test]
        public void TheWall_IsAtMostAThirdOfTheWidth_SoAShardIsThin()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var m = Gen.Build(new FoundKey(seed, 200, Beach.GreveDuSoir));
                var look = (GlassLook)m.Look; var s = m.Shape;
                float minSide = Mathf.Min(s.Size.x, s.Size.z);
                Assert.That(look.Thickness, Is.LessThanOrEqualTo(0.3f * minSide * 1.05f), "seed " + seed + ": the wall " + look.Thickness + " in " + s.Size);
                Assert.That(look.Thickness, Is.InRange(0.003f * 0.99f, 0.007f * 1.01f).Or.LessThan(0.003f), "seed " + seed + ": never above the brief's 7 mm");
                if (s.Size.y - look.Thickness < 1e-5f) Assert.That(s.Size.y, Is.LessThan(0.4f * minSide), "seed " + seed + ": a flat shard is thin " + s.Size);
            }
        }
    }
}
