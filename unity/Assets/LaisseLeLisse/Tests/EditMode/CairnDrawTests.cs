using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class CairnDrawTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        [Test]
        public void Stands_AtTheChanceOfTheDraw()
        {
            foreach (var beach in Beaches)
            {
                int n = 0;
                for (int seed = 1; seed <= 4000; seed++) if (CairnDraw.Stands(beach, seed)) n++;
                Assert.That(n / 4000f, Is.InRange(CairnDraw.Chance - 0.03f, CairnDraw.Chance + 0.03f), beach.ToString());
            }
        }

        [Test]
        public void For_IsTheSameForTheSameTide()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                var a = CairnDraw.For(Beach.GreveDuSoir, seed, force: true).Value;
                var b = CairnDraw.For(Beach.GreveDuSoir, seed, force: true).Value;
                Assert.That(a.Count, Is.EqualTo(b.Count));
                Assert.That(a.CandidateSeeds, Is.EqualTo(b.CandidateSeeds));
                Assert.That(a.Spots, Is.EqualTo(b.Spots));
                Assert.That(a.Yaws, Is.EqualTo(b.Yaws));
                Assert.That(a.Offsets, Is.EqualTo(b.Offsets));
                Assert.That(a.Same(b), Is.True);
            }
        }

        [Test]
        public void For_DiffersBetweenBeaches()
        {
            int differing = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var a = CairnDraw.For(Beach.GreveDuSoir, seed, force: true).Value;
                var b = CairnDraw.For(Beach.CriqueAuMole, seed, force: true).Value;
                if (!a.CandidateSeeds.SequenceEqual(b.CandidateSeeds)) differing++;
                Assert.That(a.Same(b), Is.False);
            }
            Assert.That(differing, Is.EqualTo(200));
        }

        [Test]
        public void For_NullWhenItDoesNotStand_UnlessForced()
        {
            int seen = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                bool stands = CairnDraw.Stands(Beach.GrandePlage, seed);
                Assert.That(CairnDraw.For(Beach.GrandePlage, seed).HasValue, Is.EqualTo(stands));
                var forced = CairnDraw.For(Beach.GrandePlage, seed, force: true);
                Assert.That(forced.HasValue, Is.True);
                if (stands) { seen++; Assert.That(CairnDraw.For(Beach.GrandePlage, seed).Value.Same(forced.Value), Is.True, "forcing a tide that stands changes nothing"); }
            }
            Assert.That(seen, Is.GreaterThan(0));
        }

        [Test]
        public void Plan_HasWhatItSays()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var p = CairnDraw.For(Beach.CriqueAuMole, seed, force: true).Value;
                Assert.That(p.Beach, Is.EqualTo(Beach.CriqueAuMole));
                Assert.That(p.LaunchSeed, Is.EqualTo(seed));
                Assert.That(p.Count, Is.InRange(CairnDraw.MinStones, CairnDraw.MaxStones));
                Assert.That(p.CandidateSeeds.Length, Is.EqualTo(CairnDraw.Candidates));
                Assert.That(p.CandidateSeeds.Distinct().Count(), Is.EqualTo(CairnDraw.Candidates));
                Assert.That(p.Spots.Length, Is.EqualTo(CairnDraw.SpotDraws));
                foreach (var s in p.Spots) { Assert.That(s.x, Is.InRange(0f, 1f)); Assert.That(s.y, Is.InRange(0f, 1f)); }
                Assert.That(p.Yaws.Length, Is.EqualTo(CairnDraw.MaxStones));
                foreach (var y in p.Yaws) Assert.That(y, Is.InRange(0f, 360f));
                Assert.That(p.Offsets.Length, Is.EqualTo(CairnDraw.MaxStones));
                foreach (var o in p.Offsets) Assert.That(o.magnitude, Is.LessThanOrEqualTo(1f + 1e-5f));
            }
        }

        [Test]
        public void Count_IsMostlyThreeOrFour()
        {
            int standing = 0, fives = 0;
            for (int seed = 1; seed <= 4000; seed++)
            {
                var p = CairnDraw.For(Beach.GreveDuSoir, seed);
                if (!p.HasValue) continue;
                standing++;
                if (p.Value.Count == 5) fives++;
            }
            Assert.That(fives / (float)standing, Is.InRange(0.15f, 0.25f));
        }

        [Test]
        public void Choose_OnlyFlatStones_WidestFirst()
        {
            var sizes = new[]
            {
                new Vector3(0.06f, 0.02f, 0.05f),   // 0: flat, area 0.0030
                new Vector3(0.05f, 0.04f, 0.05f),   // 1: round, refused
                new Vector3(0.08f, 0.03f, 0.06f),   // 2: flat, area 0.0048
                new Vector3(0.07f, 0.02f, 0.07f),   // 3: flat, area 0.0049
                new Vector3(0.09f, 0.06f, 0.03f),   // 4: thin on its side, refused
                new Vector3(0.05f, 0.02f, 0.04f),   // 5: flat, area 0.0020
            };
            Assert.That(CairnDraw.Choose(sizes, 5), Is.EqualTo(new[] { 3, 2, 0, 5 }));
            Assert.That(CairnDraw.Choose(sizes, 3), Is.EqualTo(new[] { 3, 2, 0 }), "never more than count");
        }

        [Test]
        public void Choose_TooFewFlatStones_IsNoCairn()
        {
            var sizes = new[] { new Vector3(0.06f, 0.02f, 0.05f), new Vector3(0.05f, 0.05f, 0.05f), new Vector3(0.08f, 0.03f, 0.06f) };
            Assert.That(CairnDraw.Choose(sizes, 5), Is.Empty);
            Assert.That(CairnDraw.Choose(new Vector3[0], 5), Is.Empty);
        }
    }
}
