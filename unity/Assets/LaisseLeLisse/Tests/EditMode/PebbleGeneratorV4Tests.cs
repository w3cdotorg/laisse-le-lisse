using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PebbleGeneratorV4Tests
    {
        static PebbleShapeLibrary Lib => PebbleShapeLibrary.Load();
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        // The six keys of PebbleGoldenTests.
        static readonly (int seed, Beach beach)[] GoldenKeys =
        {
            (1386173605, Beach.GreveDuSoir), (128407984, Beach.GrandePlage), (861863542, Beach.GreveDuSoir),
            (42, Beach.CriqueAuMole), (7, Beach.GreveDuSoir), (101, Beach.CriqueAuMole),
        };

        static IEnumerable<FoundKey> KeysToCompare()
        {
            foreach (var (seed, beach) in GoldenKeys) yield return new FoundKey(seed, 4, beach);
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 40; seed++) yield return new FoundKey(seed, 4, beach);
        }

        static void AssertSameShape(FoundShape a, FoundShape b, string why)
        {
            Assert.That(a.Vertices, Is.EqualTo(b.Vertices), why + " vertices");
            Assert.That(a.Normals, Is.EqualTo(b.Normals), why + " normals");
            Assert.That(a.Uv, Is.EqualTo(b.Uv), why + " uv");
            Assert.That(a.Triangles, Is.EqualTo(b.Triangles), why + " triangles");
            Assert.That(a.SmoothDeltaVertices, Is.EqualTo(b.SmoothDeltaVertices), why + " smooth deltas");
            Assert.That(a.SmoothDeltaNormals, Is.EqualTo(b.SmoothDeltaNormals), why + " smooth normals");
            Assert.That(a.Size, Is.EqualTo(b.Size), why + " size");
            Assert.That(a.RestOffset, Is.EqualTo(b.RestOffset), why + " rest offset");
            Assert.That(a.ShowsItsTop, Is.EqualTo(b.ShowsItsTop), why + " shows its top");
        }

        static void AssertSameStone(PebbleLook a, PebbleLook b, string why)
        {
            Assert.That(a.Family, Is.EqualTo(b.Family), why);
            Assert.That(a.Pattern, Is.EqualTo(b.Pattern), why);
            Assert.That(new[] { a.Base, a.Vein, a.Accent, a.Accent2 }, Is.EqualTo(new[] { b.Base, b.Vein, b.Accent, b.Accent2 }), why);
            Assert.That(new[] { a.VeinAmount, a.Grain, a.Speckle, a.PatternScale, a.PatternStrength, a.DrySmoothMin, a.DrySmoothMax, a.WetSmoothMin, a.WetSmoothMax, a.WetValue, a.WetSaturation },
                Is.EqualTo(new[] { b.VeinAmount, b.Grain, b.Speckle, b.PatternScale, b.PatternStrength, b.DrySmoothMin, b.DrySmoothMax, b.WetSmoothMin, b.WetSmoothMax, b.WetValue, b.WetSaturation }), why);
        }

        [Test]
        public void V4_WithoutAReveal_IsV3ByteForByte()
        {
            var v3 = new PebbleGeneratorV3(Lib); var v4 = new PebbleGeneratorV4(Lib);
            int plain = 0;
            foreach (var key4 in KeysToCompare())
            {
                var m4 = v4.Build(key4);
                if (m4.Look is RevealLook) continue;
                plain++;
                var key3 = new FoundKey(key4.Seed, 3, key4.Beach);
                var m3 = v3.Build(key3);
                string why = key4.ToString();
                Assert.That(v4.RevealOf(key4), Is.EqualTo(PebbleReveal.None), why);
                AssertSameShape(m3.Shape, m4.Shape, why);
                Assert.That(m4.Look, Is.TypeOf<PebbleLook>(), why);
                Assert.That(m4.Look.Recipe, Is.SameAs(StoneRecipe.Instance), why);
                AssertSameStone((PebbleLook)m3.Look, (PebbleLook)m4.Look, why);
                var b3 = m3.Look.Bake(key3.Seed, 64); var b4 = m4.Look.Bake(key4.Seed, 64);
                Assert.That(b4.Albedo, Is.EqualTo(b3.Albedo), why + " albedo");
                Assert.That(b4.WetAlbedo, Is.EqualTo(b3.WetAlbedo), why + " wet albedo");
                Assert.That(b4.Normal, Is.EqualTo(b3.Normal), why + " normal");
                Assert.That(b4.Mask, Is.EqualTo(b3.Mask), why + " mask");
                Assert.That(b4.Inner, Is.Null, why); Assert.That(b4.Relief, Is.Null, why);
            }
            Assert.That(plain, Is.GreaterThan(120), "most stones hide nothing");
        }

        static FoundKey FirstWith(PebbleGeneratorV4 v4, Beach beach, PebbleReveal kind)
        {
            for (int seed = 1; seed < 20000; seed++)
            {
                var key = new FoundKey(seed, 4, beach);
                if (v4.RevealOf(key) == kind) return key;
            }
            Assert.Fail("no " + kind + " found in 20000 seeds on " + beach);
            return default;
        }

        [Test]
        public void V4_WithAReveal_KeepsV3sShape()
        {
            var v3 = new PebbleGeneratorV3(Lib); var v4 = new PebbleGeneratorV4(Lib);
            var key = FirstWith(v4, Beach.CriqueAuMole, PebbleReveal.QuartzRing);
            var m4 = v4.Build(key);
            var m3 = v3.Build(new FoundKey(key.Seed, 3, key.Beach));
            AssertSameShape(m3.Shape, m4.Shape, key.ToString());
            Assert.That(m4.Look, Is.TypeOf<RevealLook>());
            var look = (RevealLook)m4.Look;
            Assert.That(look.Kind, Is.EqualTo(PebbleReveal.QuartzRing));
            AssertSameStone((PebbleLook)m3.Look, look.Stone, key.ToString());
            Assert.That(look.Recipe, Is.SameAs(RevealRecipe.Instance));
            Assert.That(look.MeanRadius, Is.InRange(0.01f, 0.05f));
        }

        [Test]
        public void Rates_AFewInAHundred()
        {
            var v4 = new PebbleGeneratorV4(Lib);
            foreach (var beach in Beaches)
            {
                int hidden = 0;
                for (int seed = 1; seed <= 3000; seed++)
                {
                    var key = new FoundKey(seed, 4, beach);
                    var model = v4.Build(key);
                    if (!(model.Look is RevealLook look)) { continue; }
                    hidden++;
                    string why = key + " " + look.Kind + " on " + look.Stone.Family;
                    Assert.That(look.Stone.Family, Is.Not.EqualTo(PebbleFamily.Quartz), why);
                    if (look.Kind == PebbleReveal.Garnets) Assert.That(look.Stone.Family, Is.EqualTo(PebbleFamily.Schiste), why);
                    if (look.Kind == PebbleReveal.Hole) Assert.That(model.Shape.Size.y, Is.LessThanOrEqualTo(RevealDraw.HoleMaxThickness), why);
                }
                double share = hidden / 3000.0;
                Assert.That(share, Is.InRange(0.03, 0.09), beach + " hides something in " + hidden + " of 3000");
            }
        }

        [Test]
        public void AHole_OnlyWhereItsMouthsAreNarrow()
        {
            var v4 = new PebbleGeneratorV4(Lib);
            var v3 = new PebbleGeneratorV3(Lib);
            int pierced = 0;
            foreach (var beach in new[] { Beach.GrandePlage, Beach.CriqueAuMole })
                for (int seed = 1; seed <= 3000; seed++)
                {
                    var key = new FoundKey(seed, 4, beach);
                    var model = v4.Build(key);
                    if (!(model.Look is RevealLook look) || look.Kind != PebbleReveal.Hole) continue;
                    pierced++;
                    string why = key.ToString();
                    Assert.That(look.TopDeg, Is.LessThanOrEqualTo(RevealDraw.HoleMaxMouthDegrees), why);
                    Assert.That(look.BottomDeg, Is.LessThanOrEqualTo(RevealDraw.HoleMaxMouthDegrees), why);
                    Assert.That(look.HoleRadius, Is.InRange(0.0032f, 0.0050f), why);
                    Assert.That(model.Shape.Size.y, Is.LessThanOrEqualTo(RevealDraw.HoleMaxThickness), why);
                    var plain = v3.Build(new FoundKey(seed, 3, beach)).Shape;
                    Assert.That(model.Shape.Vertices.Length, Is.GreaterThan(plain.Vertices.Length), why + ": pierced");
                    Assert.That(model.Shape.Size, Is.EqualTo(plain.Size), why);
                }
            Assert.That(pierced, Is.GreaterThanOrEqualTo(3), "some stones are worn through (rare: most hole picks are too thick, 5 in 6000 stones at the first values)");
        }

        [Test]
        public void AForcedHole_IsPierced_WhateverItsMouths()
        {
            var v4 = new PebbleGeneratorV4(Lib);
            for (int seed = 1; seed <= 30; seed++)
            {
                var model = v4.BuildWithReveal(new FoundKey(seed, 4, Beach.GrandePlage), PebbleReveal.Hole, PebbleFamily.Quartzite);
                var look = (RevealLook)model.Look;
                Assert.That(look.Kind, Is.EqualTo(PebbleReveal.Hole), "seed " + seed);
                var plain = new PebbleGeneratorV3(Lib).BuildForFamily(new FoundKey(seed, 3, Beach.GrandePlage), PebbleFamily.Quartzite).Shape;
                Assert.That(model.Shape.Vertices.Length, Is.EqualTo(plain.Vertices.Length + 3 * (PebblePierce.Segments + 1)), "seed " + seed);
                Assert.That(look.TopDeg, Is.GreaterThan(0f)); Assert.That(look.BottomDeg, Is.GreaterThan(0f));
            }
        }

        [Test]
        public void AHole_DoesNotChangeTheDrawsOfOtherStones()
        {
            // A stone whose pick is not a hole draws exactly what it drew before the hole existed: its ring's first numbers.
            var v4 = new PebbleGeneratorV4(Lib);
            var key = FirstWith(v4, Beach.GreveDuSoir, PebbleReveal.QuartzRing);
            var look = (RevealLook)v4.Build(key).Look;
            var rng = RevealDraw.Stream(key.Seed);
            rng.NextDouble(); rng.NextDouble();
            float yaw = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng);
            float y = PebbleKernel.Lerp(-0.35f, 0.35f, rng);
            Assert.That(look.Axis, Is.EqualTo(new Vector3(Mathf.Cos(yaw), y, Mathf.Sin(yaw)).normalized));
        }

        [Test]
        public void Build_IsDeterministic_AndRunsOnAWorker()
        {
            var v4 = new PebbleGeneratorV4(Lib);
            v4.Prepare();
            var key = FirstWith(v4, Beach.GreveDuSoir, PebbleReveal.QuartzRing);
            var a = v4.Build(key);
            var b = Task.Run(() => v4.Build(key)).Result;
            AssertSameShape(a.Shape, b.Shape, "worker");
            var la = (RevealLook)a.Look; var lb = (RevealLook)b.Look;
            Assert.That(lb.Axis, Is.EqualTo(la.Axis)); Assert.That(lb.Offset, Is.EqualTo(la.Offset));
            Assert.That(lb.HalfWidth, Is.EqualTo(la.HalfWidth)); Assert.That(lb.Wobble, Is.EqualTo(la.Wobble));
            var da = la.Bake(key.Seed, 32); var db = Task.Run(() => lb.Bake(key.Seed, 32)).Result;
            Assert.That(db.Inner, Is.EqualTo(da.Inner)); Assert.That(db.Relief, Is.EqualTo(da.Relief));
        }

        [Test]
        public void BuildWithReveal_ForcesTheKindAndTheFamily()
        {
            var v4 = new PebbleGeneratorV4(Lib);
            var key = new FoundKey(7, 4, Beach.GreveDuSoir);
            var forced = v4.BuildWithReveal(key, PebbleReveal.QuartzRing, PebbleFamily.Dolerite);
            Assert.That(forced.Look, Is.TypeOf<RevealLook>());
            var look = (RevealLook)forced.Look;
            Assert.That(look.Kind, Is.EqualTo(PebbleReveal.QuartzRing));
            Assert.That(look.Stone.Family, Is.EqualTo(PebbleFamily.Dolerite));
            Assert.That(look.HalfWidth, Is.GreaterThan(0f));
            Assert.That(look.Axis.magnitude, Is.EqualTo(1f).Within(1e-5f));

            var none = v4.BuildWithReveal(key, PebbleReveal.None, PebbleFamily.Dolerite);
            Assert.That(none.Look, Is.TypeOf<PebbleLook>());
            Assert.That(((PebbleLook)none.Look).Family, Is.EqualTo(PebbleFamily.Dolerite));

            var garnets = v4.BuildWithReveal(key, PebbleReveal.Garnets, PebbleFamily.Schiste);
            Assert.That(((RevealLook)garnets.Look).Kind, Is.EqualTo(PebbleReveal.Garnets));
            Assert.That(((RevealLook)garnets.Look).Stone.Family, Is.EqualTo(PebbleFamily.Schiste));

            // Without a family: the key's own stone.
            var own = v4.BuildWithReveal(key, PebbleReveal.QuartzRing);
            Assert.That(((RevealLook)own.Look).Stone.Family, Is.EqualTo(((PebbleLook)new PebbleGeneratorV3(Lib).Build(key).Look).Family));
        }

        [Test]
        public void Registry_KnowsV3AndV4()
        {
            Assert.That(FoundGenerators.CurrentPebble, Is.EqualTo(4));
            Assert.That(FoundGenerators.Get(4), Is.InstanceOf<PebbleGeneratorV4>());
            Assert.That(FoundGenerators.Get(4).Kind, Is.EqualTo(FoundKind.Pebble));
            Assert.That(FoundGenerators.Get(3), Is.InstanceOf<PebbleGeneratorV3>(), "kept stones rebuild with version 3");
        }
    }
}
