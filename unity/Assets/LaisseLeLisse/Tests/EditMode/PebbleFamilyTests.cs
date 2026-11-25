using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class PebbleFamilyTests
    {
        static readonly Beach[] Beaches = (Beach[])Enum.GetValues(typeof(Beach));

        [Test]
        public void Mixes_SumToOne()
        {
            foreach (var b in Beaches)
                Assert.That(BeachMixes.For(b).Sum(e => e.weight), Is.EqualTo(1f).Within(1e-4f), b.ToString());
        }

        [Test]
        public void Mixes_FamiliesHaveRecipes()
        {
            foreach (var b in Beaches)
                foreach (var e in BeachMixes.For(b))
                    Assert.That(FamilyRecipes.Get(e.family).Family, Is.EqualTo(e.family));
        }

        [Test]
        public void Pick_IsMonotonicAndCoversAllFamilies()
        {
            foreach (var b in Beaches)
            {
                var expected = new HashSet<PebbleFamily>(BeachMixes.For(b).Select(e => e.family));
                var seen = new HashSet<PebbleFamily>();
                int changes = 0;
                PebbleFamily previous = BeachMixes.Pick(b, 0.0);
                for (int i = 0; i < 1000; i++)
                {
                    var f = BeachMixes.Pick(b, i / 1000.0);
                    seen.Add(f);
                    if (f != previous) { changes++; previous = f; }
                }
                Assert.That(seen, Is.EquivalentTo(expected), b.ToString());
                Assert.That(changes, Is.EqualTo(expected.Count - 1), b + " families must be contiguous in u");
                Assert.That(BeachMixes.Pick(b, 0.9999999), Is.EqualTo(BeachMixes.For(b).Last().family));
            }
        }

        [Test]
        public void Mixes_AreFrozen()
        {
            // Literal freeze: moving weight between families changes which family a kept pebble is.
            Assert.That(BeachMixes.For(Beach.GreveDuSoir), Is.EqualTo(new[] {
                (PebbleFamily.Quartz, 0.40f), (PebbleFamily.Quartzite, 0.25f), (PebbleFamily.Gres, 0.15f),
                (PebbleFamily.GraniteGris, 0.10f), (PebbleFamily.Schiste, 0.05f), (PebbleFamily.Dolerite, 0.05f) }));
            Assert.That(BeachMixes.For(Beach.CriqueAuMole), Is.EqualTo(new[] {
                (PebbleFamily.Schiste, 0.45f), (PebbleFamily.Dolerite, 0.20f), (PebbleFamily.Quartzite, 0.20f), (PebbleFamily.Quartz, 0.15f) }));
            Assert.That(BeachMixes.For(Beach.GrandePlage), Is.EqualTo(new[] {
                (PebbleFamily.GraniteRose, 0.15f), (PebbleFamily.GraniteGris, 0.15f), (PebbleFamily.Quartz, 0.25f),
                (PebbleFamily.Gres, 0.20f), (PebbleFamily.Silex, 0.15f), (PebbleFamily.Dolerite, 0.10f) }));
        }

        [Test]
        public void Recipes_HaveColoursAndRanges()
        {
            Assert.That(FamilyRecipes.All.Count, Is.EqualTo(Enum.GetValues(typeof(PebbleFamily)).Length));
            foreach (var r in FamilyRecipes.All)
            {
                Assert.That(r.BaseHex, Is.Not.Empty, r.Family.ToString());
                foreach (var h in r.BaseHex.Concat(r.AccentHex)) Assert.That(h, Does.Match("^[0-9A-Fa-f]{6}$"), r.Family + " " + h);
                Assert.That(r.DrySmoothMin, Is.InRange(0f, r.DrySmoothMax));
                Assert.That(r.DrySmoothMax, Is.LessThanOrEqualTo(1f));
                Assert.That(r.WetSmoothMin, Is.InRange(0f, r.WetSmoothMax));
                Assert.That(r.WetSmoothMax, Is.LessThanOrEqualTo(1f));
                Assert.That(r.WetValue, Is.InRange(0.3f, 1f));
                Assert.That(r.WetSaturation, Is.InRange(1f, 2f));
                Assert.That(r.GrainMin, Is.InRange(0f, r.GrainMax));
            }
        }
    }
}
