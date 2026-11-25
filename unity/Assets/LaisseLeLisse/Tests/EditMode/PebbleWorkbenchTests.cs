using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PebbleWorkbenchTests
    {
        [Test]
        public void ShowReveals_LaysFourRowsOfThree()
        {
            var go = new GameObject("Workbench");
            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                camGo.AddComponent<Camera>();
                var bench = go.AddComponent<PebbleWorkbench>();
                bench.Materials = go.AddComponent<FoundMaterials>();
                bench.Materials.Stone = template; bench.Materials.Reveal = template; bench.Materials.Glass = template;
                bench.View = new GameObject("Held").AddComponent<FoundView>();
                bench.View.transform.SetParent(go.transform, false);
                bench.View.Materials = bench.Materials;

                bench.ShowReveals();

                var views = bench.Lineup;
                Assert.That(views.Count, Is.EqualTo(12));
                var kinds = new[] { PebbleReveal.QuartzRing, PebbleReveal.Garnets, PebbleReveal.Fossil, PebbleReveal.Hole };
                var smooth = new[] { 0f, 0.6f, 1f };
                for (int i = 0; i < views.Count; i++)
                {
                    Assert.That(views[i].Ready, Is.True, "view " + i);
                    var look = views[i].Look as RevealLook;
                    Assert.That(look, Is.Not.Null, "view " + i + " hides something");
                    Assert.That(look.Kind, Is.EqualTo(kinds[i / 3]), "view " + i);
                    Assert.That(views[i].State.Smoothness, Is.EqualTo(smooth[i % 3]).Within(1e-5f), "view " + i);
                }
                Assert.That(((RevealLook)views[0].Look).Stone.Family, Is.EqualTo(PebbleFamily.Dolerite));
                Assert.That(((RevealLook)views[3].Look).Stone.Family, Is.EqualTo(PebbleFamily.Schiste));
                Assert.That(((RevealLook)views[6].Look).Stone.Family, Is.EqualTo(PebbleFamily.Gres));
                Assert.That(((RevealLook)views[9].Look).Stone.Family, Is.EqualTo(PebbleFamily.Silex));

                bench.ShowReveal(PebbleReveal.Fossil, 5, 0.3f);
                Assert.That(bench.Lineup.Count, Is.EqualTo(0), "one stone, no line-up");
                Assert.That(bench.View.Ready, Is.True);
                Assert.That(((RevealLook)bench.View.Look).Kind, Is.EqualTo(PebbleReveal.Fossil));
            }
            finally
            {
                Object.DestroyImmediate(go); Object.DestroyImmediate(camGo); Object.DestroyImmediate(template);
            }
        }

        [Test]
        public void ShowGlass_LaysFourRowsOfThree()
        {
            var go = new GameObject("Workbench");
            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                camGo.AddComponent<Camera>();
                var bench = go.AddComponent<PebbleWorkbench>();
                bench.Materials = go.AddComponent<FoundMaterials>();
                bench.Materials.Stone = template; bench.Materials.Reveal = template; bench.Materials.Glass = template;
                bench.View = new GameObject("Held").AddComponent<FoundView>();
                bench.View.transform.SetParent(go.transform, false);
                bench.View.Materials = bench.Materials;

                bench.ShowGlass();

                var views = bench.Lineup;
                Assert.That(views.Count, Is.EqualTo(12));
                var colours = new[] { GlassColour.BottleGreen, GlassColour.SeaFoam, GlassColour.Amber, GlassColour.Cobalt };
                for (int i = 0; i < views.Count; i++)
                {
                    Assert.That(views[i].Ready, Is.True, "view " + i);
                    var look = views[i].Look as GlassLook;
                    Assert.That(look, Is.Not.Null, "view " + i + " is glass");
                    Assert.That(look.Colour, Is.EqualTo(colours[i / 3]), "view " + i);
                    Assert.That(views[i].Key.Version, Is.EqualTo(FoundGenerators.CurrentGlass));
                    Assert.That(views[i].Key.Seed, Is.EqualTo(i % 3 + 1), "the same three seeds in every row");
                }
                Assert.That(views[0].transform.position.y, Is.GreaterThan(views[9].transform.position.y), "the first colour is the top row");
                Assert.That(bench.View.gameObject.activeSelf, Is.False, "the held view steps aside");

                bench.ShowGlassShard(GlassColour.Amber, 5);
                Assert.That(bench.Lineup.Count, Is.EqualTo(0), "one shard, no line-up");
                Assert.That(bench.View.gameObject.activeSelf, Is.True);
                Assert.That(bench.View.Ready, Is.True);
                Assert.That(((GlassLook)bench.View.Look).Colour, Is.EqualTo(GlassColour.Amber));
                Assert.That(bench.View.Key.Seed, Is.EqualTo(5));
            }
            finally
            {
                Object.DestroyImmediate(go); Object.DestroyImmediate(camGo); Object.DestroyImmediate(template);
            }
        }
    }
}
