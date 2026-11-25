using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class LifeDrawTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        [SetUp]
        public void SetUp() => FoundView.ResetLandingBudget();

        [Test]
        public void For_IsDeterministic()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 50; seed++)
                {
                    var a = LifeDraw.For(beach, seed); var b = LifeDraw.For(beach, seed);
                    Assert.That((a.FlockSize, a.HopperSeed, a.SailSeed, a.FlockSeed, a.SailUnderWay), Is.EqualTo((b.FlockSize, b.HopperSeed, b.SailSeed, b.FlockSeed, b.SailUnderWay)));
                    Assert.That(a.Beach, Is.EqualTo(beach)); Assert.That(a.LaunchSeed, Is.EqualTo(seed));
                }
        }

        [Test]
        public void For_DiffersByBeach()
        {
            int differs = 0;
            for (int seed = 1; seed <= 50; seed++)
                if (LifeDraw.For(Beach.GreveDuSoir, seed).HopperSeed != LifeDraw.For(Beach.CriqueAuMole, seed).HopperSeed) differs++;
            Assert.That(differs, Is.GreaterThanOrEqualTo(49));
        }

        [Test]
        public void Flock_RateIsTheTables()
        {
            foreach (var beach in Beaches)
            {
                int flocks = 0;
                for (int seed = 1; seed <= 2000; seed++)
                {
                    var p = LifeDraw.For(beach, seed);
                    if (p.FlockSize > 0) { flocks++; Assert.That(p.FlockSize, Is.InRange(LifeTables.FlockSize(beach).x, LifeTables.FlockSize(beach).y)); }
                }
                float rate = flocks / 2000f;
                switch (beach)
                {
                    case Beach.GreveDuSoir: Assert.That(rate, Is.EqualTo(0.5f).Within(0.04f)); break;
                    case Beach.GrandePlage: Assert.That(rate, Is.EqualTo(1f)); break;
                    default: Assert.That(rate, Is.EqualTo(0f)); break;
                }
            }
        }

        [Test]
        public void Tables_AreTheBriefs()
        {
            Assert.That(LifeTables.HopChance(Beach.GreveDuSoir), Is.EqualTo(0.25f));
            Assert.That(LifeTables.HopChance(Beach.CriqueAuMole), Is.EqualTo(0.55f));
            Assert.That(LifeTables.HopChance(Beach.GrandePlage), Is.EqualTo(0.4f));
            Assert.That(LifeTables.HopChance(Beach.MerDeLait), Is.EqualTo(0.65f));
            Assert.That(LifeTables.HopCount(Beach.CriqueAuMole), Is.EqualTo(new Vector2Int(5, 10)));
            Assert.That(LifeTables.HopCount(Beach.GreveDuSoir), Is.EqualTo(new Vector2Int(3, 6)));
            Assert.That(LifeTables.FlockChance(Beach.GrandePlage), Is.EqualTo(1f));
            Assert.That(LifeTables.HasSail(Beach.MerDeLait), Is.False);
            Assert.That(LifeTables.HasSail(Beach.GreveDuSoir), Is.True);
        }

        [Test]
        public void Sail_NeverAtNight()
        {
            for (int seed = 1; seed <= 500; seed++) Assert.That(LifeDraw.For(Beach.MerDeLait, seed).SailUnderWay, Is.False);
        }

        [Test]
        public void HermitIndex_RateIsOneInFive()
        {
            foreach (var beach in Beaches)
            {
                int n = 0;
                var coiled = new[] { true };
                for (int seed = 1; seed <= 4000; seed++) if (LifeDraw.HermitIndex(beach, seed, coiled) == 0) n++;
                Assert.That(n / 4000f, Is.EqualTo(LifeTables.HermitChance).Within(0.02f), beach.ToString());
            }
        }

        [Test]
        public void HermitIndex_OnlyCoiledEntries()
        {
            var list = new[] { false, true, false };
            for (int seed = 1; seed <= 2000; seed++)
            {
                int i = LifeDraw.HermitIndex(Beach.CriqueAuMole, seed, list);
                Assert.That(i, Is.EqualTo(-1).Or.EqualTo(1));
            }
        }

        [Test]
        public void HermitIndex_ADifferentListDoesNotMoveTheDraws()
        {
            int both = 0;
            for (int seed = 1; seed <= 2000; seed++)
            {
                int a = LifeDraw.HermitIndex(Beach.GreveDuSoir, seed, new[] { true, true });
                int b = LifeDraw.HermitIndex(Beach.GreveDuSoir, seed, new[] { true, false });
                if (a == 0) { Assert.That(b, Is.EqualTo(0)); both++; }
            }
            Assert.That(both, Is.GreaterThan(0));
        }

        static string Hash(BeachLayout layout)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var v in layout.Pebbles)
            {
                var p = v.transform.position;
                sb.Append(v.Key.Version).Append(',').Append(v.Key.Seed).Append(',').Append(p.x.ToString("R")).Append(',').Append(p.y.ToString("R")).Append(',').Append(p.z.ToString("R")).Append(',').Append(v.transform.eulerAngles.y.ToString("R")).Append(';');
            }
            using var sha = System.Security.Cryptography.SHA256.Create();
            return string.Concat(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).Select(b => b.ToString("x2")));
        }

        static (GameObject go, BeachLayout layout, Material template) NewLayout()
        {
            var go = new GameObject("Layout");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var layout = go.AddComponent<BeachLayout>();
            layout.Materials = go.AddComponent<FoundMaterials>(); layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template;
            layout.TextureSize = 64; layout.Count = 24;
            layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
            return (go, layout, template);
        }

        [Test]
        public void TheTide_IsWhatItWas()
        {
            const int seed = 123;
            var (go, layout, template) = NewLayout();
            var (go2, again, template2) = NewLayout();
            try
            {
                layout.Build(seed);
                string before = Hash(layout);
                Object.DestroyImmediate(go); go = null; Object.DestroyImmediate(template); template = null;   // two live layouts would share one physics scene
                var plan = LifeDraw.For(layout.Beach, seed);
                int hermit = LifeDraw.HermitIndex(layout.Beach, seed, new[] { true, true, false, true });
                Assert.That(plan.LaunchSeed, Is.EqualTo(seed)); Assert.That(hermit, Is.GreaterThanOrEqualTo(-1));
                again.Build(seed);
                Assert.That(Hash(again), Is.EqualTo(before));
            }
            finally { if (go != null) Object.DestroyImmediate(go); if (template != null) Object.DestroyImmediate(template); Object.DestroyImmediate(go2); Object.DestroyImmediate(template2); }
        }
    }
}
