using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>
    /// Characterisation of generator 200, sea glass (frozen by eye, 2026-11-18, plan 21): for eight keys (each colour twice, a flat shard and
    /// a bent one), one SHA-256 over the shape's plain arrays, every field of the look and the 64 px bake. Every hash is computed twice, on the
    /// main thread and on a worker, and the two must be equal. The colours' mix, their tints and <see cref="GlassRecipe"/>'s numbers are
    /// pinned as literals (GlassRecipeTests pins relations on purpose: this is where the taste values are held still).
    /// If a hash moves, the glass players have kept would change: fix the code, never the hash. A new look is a new generator version.
    /// </summary>
    public class GlassGoldenTests
    {
        const int BakeSize = 64;

        // The first seed from 1 of each colour that gives a flat shard (a curve radius of 0: the shape is as thick as the wall is) and the first that gives a bent one
        // (scan of 2026-11-19). The beach does not change a shard: la grande plage, as in the plan.
        static readonly (int seed, GlassColour colour, bool bent, string hash)[] Golden =
        {
            (1, GlassColour.SeaFoam, false, "42e5c1960441f8e2059d3e8af994eda5dff69f11a982daecd13041e561c65a3a"),
            (2, GlassColour.SeaFoam, true, "09233d55017b53974662dc74c8ab830de8150b05fa603a1fad234a4d303e593d"),
            (3, GlassColour.BottleGreen, false, "21d184c50e33b59fbe24fe2a3672189fcf084094d35ed0f57722faea27b25c26"),
            (4, GlassColour.BottleGreen, true, "0fc96ebaaea54c5b51ca8f9f4ad8a1a3c9ead775fb3e7ee89f3959526237b5c4"),
            (11, GlassColour.Amber, false, "9522527e52b0e755f6b5bcc689861e9c7f53cb0d553b67b157c56177874af977"),
            (9, GlassColour.Amber, true, "87dab32be14240216d209f8c01fa0caa1748562766e635633f1431af243cd53f"),
            (58, GlassColour.Cobalt, false, "1483ed539cb55d6cdca4332d351d35619c30648a2a07f72243617782e6605128"),
            (6, GlassColour.Cobalt, true, "69ae6754fa51dfefc372063c5f56ba9a8c51a2375bbdd25b68471f560fe6b584"),
        };

        [Test]
        public void V200_IsByteStable_OnTheMainThreadAndOnAWorker()
        {
            var gen = new GlassGeneratorV200();
            var mismatches = new StringBuilder();
            var actual = new List<string>();
            foreach (var (seed, colour, bent, expected) in Golden)
            {
                var key = new FoundKey(seed, 200, Beach.GrandePlage);
                var model = gen.Build(key);
                var look = (GlassLook)model.Look;
                Assert.That(look.Colour, Is.EqualTo(colour), $"{key}: another colour");
                Assert.That(model.Shape.Size.y > look.Thickness * 1.0001f, Is.EqualTo(bent), $"{key}: the table says {(bent ? "bent" : "flat")}, the shard is {(bent ? "flat" : "bent")}");
                string onMain = HashOf(model, look.Bake(seed, BakeSize));
                var (workerModel, workerTexture) = Task.Run(() => { var m = gen.Build(key); return (m, m.Look.Bake(seed, BakeSize)); }).Result;
                string onWorker = HashOf(workerModel, workerTexture);
                actual.Add($"({seed}) {colour} {(bent ? "bent" : "flat")} {onMain}");
                if (onWorker != onMain) mismatches.AppendLine($"({seed}) {colour}: main thread '{onMain}', worker '{onWorker}'");
                if (onMain != expected) mismatches.AppendLine($"({seed}) {colour}: expected '{expected}', got '{onMain}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        [Test]
        public void V200_EveryColourIsOnTheTable_AndTheBeachChangesNothing()
        {
            var gen = new GlassGeneratorV200();
            var seen = new HashSet<GlassColour>();
            foreach (var g in Golden) seen.Add(g.colour);
            Assert.That(seen.Count, Is.EqualTo(4));
            foreach (var g in Golden)
            {
                var a = gen.Build(new FoundKey(g.seed, 200, Beach.GrandePlage));
                var b = gen.Build(new FoundKey(g.seed, 200, Beach.MerDeLait));
                Assert.That(HashOf(a, a.Look.Bake(g.seed, BakeSize)), Is.EqualTo(HashOf(b, b.Look.Bake(g.seed, BakeSize))), $"seed {g.seed}");
            }
        }

        [Test]
        public void V200_TheMix_TheTints_AndTheRecipe_ArePinned()
        {
            Assert.That(GlassColours.Weights, Is.EqualTo(new[] { 0.45f, 0.27f, 0.25f, 0.03f }), "BottleGreen, SeaFoam, Amber, Cobalt");
            Assert.That((int)GlassColour.BottleGreen, Is.EqualTo(0)); Assert.That((int)GlassColour.SeaFoam, Is.EqualTo(1));
            Assert.That((int)GlassColour.Amber, Is.EqualTo(2)); Assert.That((int)GlassColour.Cobalt, Is.EqualTo(3));
            Assert.That(GlassColours.Pick(0.0), Is.EqualTo(GlassColour.BottleGreen)); Assert.That(GlassColours.Pick(0.40), Is.EqualTo(GlassColour.BottleGreen));
            Assert.That(GlassColours.Pick(0.50), Is.EqualTo(GlassColour.SeaFoam)); Assert.That(GlassColours.Pick(0.70), Is.EqualTo(GlassColour.SeaFoam));
            Assert.That(GlassColours.Pick(0.80), Is.EqualTo(GlassColour.Amber)); Assert.That(GlassColours.Pick(0.93), Is.EqualTo(GlassColour.Amber));
            Assert.That(GlassColours.Pick(0.99), Is.EqualTo(GlassColour.Cobalt)); Assert.That(GlassColours.Pick(0.999999), Is.EqualTo(GlassColour.Cobalt));

            Assert.That(GlassColours.Tint(GlassColour.BottleGreen), Is.EqualTo(PebbleKernel.FromHex("2F7D4F")));
            Assert.That(GlassColours.Tint(GlassColour.SeaFoam), Is.EqualTo(PebbleKernel.FromHex("86C7B8")));
            Assert.That(GlassColours.Tint(GlassColour.Amber), Is.EqualTo(PebbleKernel.FromHex("B8781E")));
            Assert.That(GlassColours.Tint(GlassColour.Cobalt), Is.EqualTo(PebbleKernel.FromHex("1F3FA8")));

            Assert.That(GlassRecipe.WetSmoothMin, Is.EqualTo(0.85f)); Assert.That(GlassRecipe.WetSmoothMax, Is.EqualTo(0.95f));
            Assert.That(GlassRecipe.PolishedFloor, Is.EqualTo(0.40f));
            Assert.That(GlassRecipe.DryNormalScale, Is.EqualTo(1f)); Assert.That(GlassRecipe.PolishedNormal, Is.EqualTo(0.5f)); Assert.That(GlassRecipe.WetNormalScale, Is.EqualTo(0.2f));
            Assert.That(GlassRecipe.FrostedThickness, Is.EqualTo(0.25f)); Assert.That(GlassRecipe.WetThickness, Is.EqualTo(0f));
            Assert.That(GlassRecipe.FrostedTransmission, Is.EqualTo(0.7f)); Assert.That(GlassRecipe.WetTransmission, Is.EqualTo(1f));

            Assert.That(GlassGeneratorV200.MaxThicknessOfWidth, Is.EqualTo(0.3f));
            Assert.That(GlassShard.Segments, Is.EqualTo(64)); Assert.That(GlassShard.SheetRings, Is.EqualTo(6)); Assert.That(GlassShard.RimRows, Is.EqualTo(7)); Assert.That(GlassShard.Rows, Is.EqualTo(19));
            Assert.That(GlassTextures.RimLatitude, Is.EqualTo(15f * Mathf.Deg2Rad));
        }

        // ---- the hash ----

        /// <summary>The shape's plain arrays, every field of the look, then the bake's arrays (a glass bake has no Inner and no Relief: asserted, and a marker byte stands for each).</summary>
        static string HashOf(FoundModel model, FoundTextureData texture)
        {
            var shape = model.Shape;
            Assert.That(shape.SmoothDeltaVertices, Is.Null);
            Assert.That(shape.SmoothDeltaNormals, Is.Null);
            Assert.That(texture.Inner, Is.Null, "a glass bake has no Inner: the hash marks it null");
            Assert.That(texture.Relief, Is.Null, "nor a Relief");
            var look = (GlassLook)model.Look;
            var bytes = new List<byte>();
            ShellGoldenHash.AppendShape(bytes, shape);
            ShellGoldenHash.Append(bytes, (int)look.Colour);
            ShellGoldenHash.Append(bytes, look.Tint);
            ShellGoldenHash.Append(bytes, look.Frost);
            ShellGoldenHash.Append(bytes, look.Thickness);
            ShellGoldenHash.Append(bytes, texture.Size);
            ShellGoldenHash.Append(bytes, texture.Albedo);
            ShellGoldenHash.Append(bytes, texture.WetAlbedo);
            ShellGoldenHash.Append(bytes, texture.Normal);
            ShellGoldenHash.Append(bytes, texture.Mask);
            bytes.Add(0); bytes.Add(0);   // Inner, Relief: null
            return ShellGoldenHash.Sha256Hex(bytes);
        }
    }
}
