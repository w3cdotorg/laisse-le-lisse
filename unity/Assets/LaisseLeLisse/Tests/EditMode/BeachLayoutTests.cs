using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LaisseLeLisse.Tests
{
    public class BeachLayoutTests
    {
        static float Sand(float x, float z) => SandRelief.Height(x, z);

        [SetUp]
        public void SetUp() => FoundView.ResetLandingBudget();

        [TearDown]
        public void TearDown() => FoundBakery.ForceSynchronous = null;

        static (GameObject go, BeachLayout layout, Material template) NewLayout(int count)
        {
            var go = new GameObject("Layout");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var layout = go.AddComponent<BeachLayout>();
            layout.Materials = go.AddComponent<FoundMaterials>(); layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template;
            layout.TextureSize = 64; layout.Count = count;
            return (go, layout, template);
        }

        static void WaitAll(System.Collections.Generic.IEnumerable<Task> tasks)
        {
            try { Task.WaitAll(tasks.ToArray(), 30000); } catch (System.AggregateException) { }
            foreach (var t in tasks) Assert.That(t.IsCompleted, Is.True, "a bake finished within the timeout");
        }

        static bool HasMesh(FoundView v) { var r = v.GetComponent<SkinnedMeshRenderer>(); return r != null && r.sharedMesh != null; }

        [Test]
        public void Spot_StaysWithinReach()
        {
            var rng = new System.Random(5);
            for (int i = 0; i < 1000; i++)
            {
                var p = BeachLayout.Spot(rng, 0.45f, 1.1f, 0.55f, Sand);
                Assert.That(p.z, Is.InRange(0.45f, 1.1f));
                Assert.That(Mathf.Abs(p.x), Is.LessThanOrEqualTo(0.55f));
                Assert.That(p.y, Is.EqualTo(Sand(p.x, p.z)).Within(1e-5f));
            }
        }

        [Test]
        public void Layout_IsReseededPerLaunch()
        {
            var a = BeachLayout.SeedsFor(1, 24);
            var b = BeachLayout.SeedsFor(2, 24);
            var a2 = BeachLayout.SeedsFor(1, 24);
            Assert.That(a, Is.EqualTo(a2));
            Assert.That(a, Is.Not.EqualTo(b));
            Assert.That(a.Distinct().Count(), Is.EqualTo(24));
        }

        [Test]
        public void Layout_BuildsCountPebbles()
        {
            var go = new GameObject("Layout");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var layout = go.AddComponent<BeachLayout>();
                layout.Materials = go.AddComponent<FoundMaterials>(); layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template;
                layout.Count = 6;
                layout.Beach = Beach.GreveDuSoir;
                layout.Build(123);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(6));
                foreach (var v in layout.Pebbles)
                {
                    Assert.That(v.GetComponent<MeshCollider>(), Is.Not.Null);
                    Assert.That(v.Key.Version, Is.EqualTo(FoundGenerators.CurrentPebble).Or.EqualTo(FoundGenerators.CurrentShell).Or.EqualTo(FoundGenerators.CurrentGlass), "the spawn table's kinds (plan 15: shells too; plan 21: a little glass)");
                    Assert.That(v.Key.Beach, Is.EqualTo(Beach.GreveDuSoir));
                    Assert.That(v.transform.position.z, Is.InRange(0.45f, 1.1f));
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(template);
            }
        }

        [Test]
        public void Spot_AvoidsAForbiddenRect()
        {
            var rng = new System.Random(5);
            var forbidden = new Rect(0.3f, 0.8f, 0.4f, 0.3f);   // x 0.3..0.7, z 0.8..1.1: where the satchel sits
            for (int i = 0; i < 200; i++)
            {
                var spot = BeachLayout.Spot(rng, 0.5f, 1.3f, 0.6f, (x, z) => 0f, p => forbidden.Contains(new Vector2(p.x, p.z)));
                Assert.That(forbidden.Contains(new Vector2(spot.x, spot.z)), Is.False, "spot " + i + " inside the satchel");
            }
        }

        [Test]
        public void FreeSpot_AvoidsPebblesAndTheBag()
        {
            var go = new GameObject("Layout");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var layout = go.AddComponent<BeachLayout>();
                layout.Materials = go.AddComponent<FoundMaterials>(); layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template; layout.TextureSize = 64; layout.Count = 10;
                layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 0.6f;
                var forbidden = new Rect(0.3f, 0.8f, 0.4f, 0.3f);   // where the satchel sits
                layout.Forbidden = p => forbidden.Contains(new Vector2(p.x, p.z));
                layout.Build(77);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(10));
                var rng = new System.Random(3);
                for (int i = 0; i < 200; i++)
                {
                    var s = layout.FreeSpot(rng);
                    Assert.That(forbidden.Contains(new Vector2(s.x, s.z)), Is.False, "draw " + i + " inside the bag");
                    Assert.That(s.z, Is.InRange(0.5f, 1.3f)); Assert.That(Mathf.Abs(s.x), Is.LessThanOrEqualTo(0.6f));
                    Assert.That(s.y, Is.EqualTo(Sand(s.x, s.z)).Within(1e-5f), "on the sand");
                    foreach (var v in layout.Pebbles)
                    {
                        var d = new Vector2(v.transform.position.x - s.x, v.transform.position.z - s.z).magnitude;
                        Assert.That(d, Is.GreaterThanOrEqualTo(0.06f), "draw " + i + " against " + v.name);
                    }
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Adopt_ListsTheView()
        {
            var go = new GameObject("Layout");
            var bag = new GameObject("Bag");
            try
            {
                var layout = go.AddComponent<BeachLayout>();
                var view = new GameObject("Kept_1").AddComponent<FoundView>();
                view.transform.SetParent(bag.transform, false);
                bag.transform.position = new Vector3(0.4f, 0.1f, 0.9f);
                var where = view.transform.position;
                layout.Adopt(view);
                Assert.That(layout.Pebbles, Does.Contain(view));
                Assert.That(view.transform.parent, Is.SameAs(go.transform));
                Assert.That(Vector3.Distance(view.transform.position, where), Is.LessThan(1e-5f), "it stays where it lies");
                layout.Clear();
                Assert.That(view == null, Is.True, "the next tide clears it");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(bag); }
        }

        // ---- plan 14, task 5: the tide bakes off the main thread ----

        static readonly int[] LaunchSeeds = { 123, 12345, 777, 2026, 99 };

        static RestFrame GameFrame(float aspect) => new RestFrame(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(18.97f, 0f, 0f), 50f, aspect);

        // The field the builder gives the layout (BeachSceneBuilder): the frame decides the near edge and the sides.
        static void WideField(BeachLayout layout, float aspect)
        {
            layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
            layout.Frame = GameFrame(aspect);
        }

        [Test]
        public void Build_KeepsTheSeedsOfTheLaunch()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                layout.Build(123);
                Assert.That(layout.Pebbles.Select(v => v.Key.Seed), Is.EqualTo(BeachLayout.SeedsFor(123, 24)));
                Assert.That(BeachLayout.SeedsFor(123, 3), Is.EqualTo(new[] { 2114319875, 1949518561, 1596751841 }), "pinned before plan 14 task 6");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Build_LaysEveryPebbleInTheFrame()
        {
            foreach (float aspect in new[] { 1.6f, 1.78f })
                foreach (int seed in LaunchSeeds)
                {
                    var (go, layout, template) = NewLayout(24);
                    try
                    {
                        WideField(layout, aspect);
                        layout.Build(seed);
                        Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
                        foreach (var v in layout.Pebbles)
                        {
                            var p = v.transform.position;
                            var centre = new Vector3(p.x, Sand(p.x, p.z) + 0.02f, p.z);
                            Assert.That(layout.Frame.Value.Contains(centre, layout.FrameMargin), Is.True, "aspect " + aspect + " seed " + seed + " at " + p);
                        }
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
        }

        [Test]
        public void Build_KeepsPebblesApart()
        {
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.6f);
                    layout.Build(seed);
                    var ps = layout.Pebbles.Select(v => v.transform.position).ToArray();
                    for (int i = 0; i < ps.Length; i++)
                        for (int j = i + 1; j < ps.Length; j++)
                            Assert.That(new Vector2(ps[i].x - ps[j].x, ps[i].z - ps[j].z).magnitude, Is.GreaterThanOrEqualTo(layout.Clearance - 1e-4f), "seed " + seed + " pair " + i + "," + j);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
        }

        [Test]
        public void Build_InANarrowFrame_StillLaysEveryPebble()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.0f);
                layout.Build(12345);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Build_IsDeterministicForALaunchSeed()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Build(777);
                var first = layout.Pebbles.Select(v => (v.Key.Seed, v.Key.Version, v.transform.position, v.transform.eulerAngles.y)).ToArray();
                layout.Build(777);
                var second = layout.Pebbles.Select(v => (v.Key.Seed, v.Key.Version, v.transform.position, v.transform.eulerAngles.y)).ToArray();
                Assert.That(second, Is.EqualTo(first));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Build_AvoidsTheForbiddenRectInTheFrame()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Forbidden = p => p.x > 0.4f && p.z < 1.1f;
                layout.Build(2026);
                foreach (var v in layout.Pebbles) Assert.That(layout.Forbidden(v.transform.position), Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Build_WhenNothingIsInFrame_StillNeverLaysInTheForbiddenArea()
        {
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 0.3f);   // a portrait window: the frame is a narrow strip, the allowed region lies outside it
                    layout.Forbidden = p => p.x <= 0.94f;
                    layout.Build(seed);
                    foreach (var v in layout.Pebbles)
                    {
                        Assert.That(layout.Frame.Value.Contains(v.transform.position + Vector3.up * 0.02f, layout.FrameMargin), Is.False, "the region is outside the frame, as the test needs");
                        Assert.That(v.transform.position.x, Is.GreaterThan(0.94f), "seed " + seed + ": the fallback never lies in the forbidden area");
                    }
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
        }

        [Test]
        public void Build_LaysNothingBehindTheBag()
        {
            var eye = new Vector3(0f, 0.9f, 0f);
            var bag = new Bounds(new Vector3(0.45f, 0.12f, 1.04f), new Vector3(0.34f, 0.24f, 0.29f));   // the builder's place, twice as tall: a long shadow, so the test can tell a layout that ignores it
            var footprint = bag;   // the base only: the shadow is what keeps the pebbles from the strip behind it (the game's footprint is wider still)
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.78f); layout.MinZ = 0.9f; layout.MaxZ = 1.5f; layout.HalfWidth = 0.7f;   // a field around the bag, so the ground behind it is drawn from
                    layout.Forbidden = p => footprint.Contains(new Vector3(p.x, footprint.center.y, p.z)) || BagShadow.Hides(bag, eye, p + Vector3.up * 0.02f);   // as BeachSession sets it
                    layout.Build(seed);
                    Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
                    foreach (var v in layout.Pebbles)
                    {
                        var p = v.transform.position;
                        Assert.That(BagShadow.Hides(bag, eye, new Vector3(p.x, Sand(p.x, p.z) + 0.02f, p.z)), Is.False, "seed " + seed + " at " + p);
                    }
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
        }

        [Test]
        public void Stage_ThenBuild_UsesTheSameKindsAsBuildAlone()
        {
            // Plan 15: the table has two entries now, so the comparison is against a second layout that only builds (with one entry it could not fail).
            var (go, layout, template) = NewLayout(24);
            var (go2, alone, template2) = NewLayout(24);
            try
            {
                layout.Stage(Beach.GreveDuSoir, 5);
                layout.Build(5);
                alone.Build(5);
                var staged = layout.Pebbles.Select(v => v.Key.Version).ToArray();
                Assert.That(staged, Is.EqualTo(alone.Pebbles.Select(v => v.Key.Version).ToArray()));
                Assert.That(staged, Does.Contain(FoundGenerators.CurrentPebble), "both kinds in 24 things");
                Assert.That(staged, Does.Contain(FoundGenerators.CurrentShell), "both kinds in 24 things");
                Assert.That(staged.Except(SpawnTable.For(Beach.GreveDuSoir).Select(e => e.version)), Is.Empty, "no version outside the table");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); Object.DestroyImmediate(go2); Object.DestroyImmediate(template2); }
        }

        [Test]
        public void ATide_HasPebblesAndShells()
        {
            int shells = 0, pebbles = 0;
            foreach (int seed in LaunchSeeds.Take(5))
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    layout.Build(seed);
                    Assert.That(layout.Ready, Is.True);
                    foreach (var v in layout.Pebbles)
                    {
                        Assert.That(v.Failed, Is.False, "seed " + seed + " " + v.Key);
                        Assert.That(HasMesh(v), Is.True, "every view lands: seed " + seed + " " + v.Key);
                        if (v.Key.Version == FoundGenerators.CurrentShell) shells++; else pebbles++;
                    }
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(shells, Is.GreaterThan(0), "a tide leaves shells");
            Assert.That(pebbles, Is.GreaterThan(shells), "and mostly pebbles");
        }

        [Test]
        public void Ready_IsTrueForAnEmptyLayout()
        {
            var (go, layout, template) = NewLayout(5);
            try { Assert.That(layout.Ready, Is.True); }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Stage_ThenBuild_ReusesTheStagedBakes()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(24);
            try
            {
                layout.Stage(Beach.GreveDuSoir, 123);
                Assert.That(go.transform.childCount, Is.EqualTo(0), "Stage creates nothing on the sand");
                Assert.That(layout.Pebbles.Count, Is.EqualTo(0));
                var staged = layout.StagedTasks;
                Assert.That(staged, Is.Not.Null); Assert.That(staged.Length, Is.EqualTo(24));
                WaitAll(staged);

                layout.Beach = Beach.GreveDuSoir;
                layout.Build(123);
                Assert.That(layout.StagedTasks, Is.Null, "the staged bakes went to the views");
                Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
                for (int i = 0; i < 24; i++) Assert.That(layout.Pebbles[i].PendingTask, Is.SameAs(staged[i]), "view " + i + " holds the staged bake");
                Assert.That(layout.Ready, Is.False, "nothing has landed yet");
                for (int i = 0; i < 4; i++) layout.Update();   // six a frame behind black
                Assert.That(layout.Ready, Is.True);
                Assert.That(layout.Pebbles.All(HasMesh), Is.True, "24 views with a mesh");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Build_WithoutStage_StartsItsOwn()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(6);
            try
            {
                layout.Beach = Beach.CriqueAuMole;
                layout.Build(5);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(6));
                Assert.That(layout.Ready, Is.False);
                WaitAll(layout.Pebbles.Select(v => v.PendingTask));
                layout.Update();
                Assert.That(layout.Ready, Is.True);
                Assert.That(layout.Pebbles.All(HasMesh), Is.True);
                Assert.That(layout.Pebbles.All(v => v.Key.Beach == Beach.CriqueAuMole), Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Build_WithAnotherSeedThanStaged_IgnoresTheStagedBakes()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(4);
            try
            {
                layout.Stage(Beach.GreveDuSoir, 1);
                var staged = layout.StagedTasks;
                layout.Beach = Beach.GreveDuSoir;
                layout.Build(2);
                Assert.That(layout.Pebbles.Select(v => v.Key.Seed), Is.EqualTo(BeachLayout.SeedsFor(2, 4)));
                foreach (var v in layout.Pebbles) Assert.That(staged.Any(t => ReferenceEquals(t, v.PendingTask)), Is.False);
                Assert.That(layout.StagedTasks, Is.Null, "the stale staging is dropped");
                WaitAll(staged); WaitAll(layout.Pebbles.Select(v => v.PendingTask));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Stage_Twice_KeepsOnlyTheLast()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(4);
            try
            {
                layout.Stage(Beach.GreveDuSoir, 1);
                var first = layout.StagedTasks;
                layout.Stage(Beach.CriqueAuMole, 2);
                var second = layout.StagedTasks;
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(go.transform.childCount, Is.EqualTo(0));
                WaitAll(first); WaitAll(second);   // the dropped tide finishes and is forgotten

                layout.Beach = Beach.CriqueAuMole;
                layout.Build(2);
                for (int i = 0; i < 4; i++) Assert.That(layout.Pebbles[i].PendingTask, Is.SameAs(second[i]));
                layout.Update();
                Assert.That(layout.Ready, Is.True);
                Assert.That(layout.Pebbles.All(v => v.Key.Beach == Beach.CriqueAuMole), Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Clear_DropsAStagedTide()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(3);
            try
            {
                layout.Stage(Beach.GreveDuSoir, 9);
                var staged = layout.StagedTasks;
                layout.Clear();
                Assert.That(layout.StagedTasks, Is.Null);
                WaitAll(staged);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Ready_CountsAFailedViewAsLanded()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(3);
            try
            {
                layout.PebbleVersion = 142;   // a kind this build does not know: every bake fails
                layout.Build(4);
                Assert.That(layout.Ready, Is.False, "not before the failures are read");
                WaitAll(layout.Pebbles.Select(v => v.PendingTask));
                for (int i = 0; i < 3; i++) LogAssert.Expect(LogType.Error, new Regex("FoundView: the bake of .* failed"));   // one per failed view
                layout.Update();
                Assert.That(layout.Pebbles.All(v => v.Failed), Is.True);
                Assert.That(layout.Ready, Is.True, "a failed pebble never holds the black screen");
                Assert.That(layout.Pebbles.Any(HasMesh), Is.False);
                layout.Update();   // and says nothing more
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Update_LandsAtMostSixViewsAtATime()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(24);
            try
            {
                layout.Beach = Beach.GreveDuSoir;
                layout.Build(11);
                WaitAll(layout.Pebbles.Select(v => v.PendingTask));
                Assert.That(BeachLayout.LandingsPerFrameBehindBlack, Is.EqualTo(6));
                layout.Update();
                Assert.That(layout.Pebbles.Count(HasMesh), Is.EqualTo(6), "6 at once, not 24");
                Assert.That(layout.Ready, Is.False);
                for (int i = 0; i < 3; i++) layout.Update();
                Assert.That(layout.Pebbles.Count(HasMesh), Is.EqualTo(24), "four updates");
                Assert.That(layout.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void OnDestroy_DropsAStagedTide()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(3);
            try
            {
                layout.PebbleVersion = 142;   // the bakes fault: dropping them must observe them
                layout.Stage(Beach.GreveDuSoir, 3);
                var staged = layout.StagedTasks;
                Assert.That(staged, Is.Not.Null);
                layout.OnDestroy();
                Assert.That(layout.StagedTasks, Is.Null);
                WaitAll(staged);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        // ---- plan 16, task 5: most shells lie in the wrack ----

        // The pinned tide hashes were recorded when the stones were version 3. A tide now lays version 4 stones, which are
        // the same stones (same seeds, same spots): the hashed string says 3 for them, so no pinned hash is edited.
        // A shard (version 200) takes exactly the place, the seed and the draws a shell (101) had when the hashes were recorded: it is hashed as 101, at the height that shell would have lain (RestOffset is the shape's).
        static int VersionAsRecorded(int version) => version == FoundGenerators.CurrentPebble ? 3 : version == FoundGenerators.CurrentGlass ? FoundGenerators.CurrentShell : version;

        static string TideHash(BeachLayout layout)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var v in layout.Pebbles)
            {
                Assert.That(v.Ready, Is.True, "RestHeight is zero until a view is Ready: the hash needs it");
                var p = v.transform.position;
                // A shard lies lower or higher than the shell it stands for (its own RestOffset): hash the height that shell had.
                if (v.Key.Version == FoundGenerators.CurrentGlass)
                    p.y += FoundGenerators.Get(FoundGenerators.CurrentShell).Build(new FoundKey(v.Key.Seed, FoundGenerators.CurrentShell, v.Key.Beach)).Shape.RestOffset - v.RestHeight;
                sb.Append(System.Math.Round(p.x, 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(System.Math.Round(p.y, 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(System.Math.Round(p.z, 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                  .Append(VersionAsRecorded(v.Key.Version)).Append(',').Append(v.Key.Seed).Append(',')
                  .Append(System.Math.Round(v.transform.eulerAngles.y, 3).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(';');
            }
            using var sha = System.Security.Cryptography.SHA256.Create();
            return string.Concat(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).Select(b => b.ToString("x2")));
        }

        static bool IsShell(FoundView v) => (FoundKind)(v.Key.Version / 100) == FoundKind.Shell;
        // What the strand rule takes: the light things the tide leaves in its wrack, shells and glass.
        static bool IsWrack(FoundView v) => IsShell(v) || (FoundKind)(v.Key.Version / 100) == FoundKind.Glass;

        // Recorded on the code before plan 16 task 5 (a layout with no strand), frame 1.6, 24 things.
        static readonly System.Collections.Generic.Dictionary<string, string> TidesBeforeTheStrand = new System.Collections.Generic.Dictionary<string, string>
        {
            { "GreveDuSoir:123", "7f87fce386be1490fc4b5aeba8f954179d7b1741d8b1725fcea2fc1a2d1aed4d" },
            { "GreveDuSoir:12345", "e33245508e4cfd73d56b4b80d7db7819ba78e7e1f9234dd132c07781773107d7" },
            { "GreveDuSoir:777", "9e775899970ccdca2cfe1de6c70881c9b75cb0135ef460eb01a54957ad2ad5ab" },
            { "GreveDuSoir:2026", "52fda1ad46343b35b5cd071214431c93a79760ed47622d763743979c7ffba749" },
            { "GreveDuSoir:99", "a2f703389ea6d6cf878eb046642b62bec2e3a27b82db88d5194e9a801d7f3605" },
            { "CriqueAuMole:123", "39711be669b6986e6f4d5250d2ea3e242c16f26f05636d019e2db68de2dfb3e5" },
            { "CriqueAuMole:12345", "fe8aa4b681c707acf5cb06a092967f8bbe50ecd6711586fc51921e0d67810671" },
            { "CriqueAuMole:777", "3b8a229f794bf6dbe7453d1c7b5050848eac417218751167238119047e2b6f6d" },
            { "CriqueAuMole:2026", "3221e41b0f3417b3c37b67aaf490bb4979df76ec60ad4556a65a07d80f486ad4" },
            { "CriqueAuMole:99", "cf0a7799d42aaca9182297a0138074c5c7540ae0d93a77e90c92332e20534b9c" },
            { "GrandePlage:123", "198c82ce40e8738ba9c398330421c4f8088ca07747d0ce4cb189a4305e281449" },
            { "GrandePlage:12345", "01c86f29a7e7796ef74a4f9d4483262ebf4e7fbab20f0cd20fd0106388e060c8" },
            { "GrandePlage:777", "d247003d96218a1f40355d2ec3dd5329c03f1255cf2fb240b4382f7310b6789a" },
            { "GrandePlage:2026", "e5caef230940f17f41f255dc30e6c7742e55cd86dcdf826527c9cd91a191a5d3" },
            { "GrandePlage:99", "962e433bf01792fec2d8f2ebd58beab694edc7a7110272473d31e172272c42f3" },
        };

        [Test]
        public void WithoutAStrand_TheTideIsWhatItWas()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (var beach in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage })
                foreach (int seed in LaunchSeeds)
                {
                    var (go, layout, template) = NewLayout(24);
                    try
                    {
                        WideField(layout, 1.6f); layout.Beach = beach;
                        Assert.That(layout.Strand, Is.Null);
                        layout.Build(seed);
                        string key = beach + ":" + seed, actual = TideHash(layout);
                        if (!TidesBeforeTheStrand.TryGetValue(key, out var expected) || expected != actual) bad.Add("{ \"" + key + "\", \"" + actual + "\" },");
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        [Test]
        public void WithAStrand_SeedsAndVersionsDoNotMove()
        {
            foreach (var beach in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage })
                foreach (int seed in LaunchSeeds)
                {
                    var (go, layout, template) = NewLayout(24);
                    try
                    {
                        WideField(layout, 1.6f); layout.Beach = beach;
                        layout.Build(seed);
                        var before = layout.Pebbles.Select(v => v.Key).ToArray();
                        layout.Strand = x => 1.45f;
                        layout.Build(seed);
                        Assert.That(layout.Pebbles.Select(v => v.Key), Is.EqualTo(before), beach + " " + seed);
                        foreach (var v in layout.Pebbles.Where(v => !IsWrack(v)))
                            Assert.That(v.transform.position.z, Is.LessThanOrEqualTo(layout.MaxZ), beach + " " + seed + ": a pebble lies in the field");
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
        }

        [Test]
        public void WithAStrand_MostShellsLieInIt()
        {
            int shells = 0, inStrand = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                    layout.Strand = x => 1.45f;
                    layout.Build(seed * 7919);
                    foreach (var v in layout.Pebbles.Where(IsShell))
                    {
                        shells++;
                        var p = v.transform.position;
                        if (p.z >= layout.Strand(p.x) - BeachLayout.StrandReach - 1e-4f && p.z <= layout.Strand(p.x) + 1e-4f) inStrand++;
                    }
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(shells, Is.GreaterThan(100), "the beach leaves shells");
            float share = (float)inStrand / shells;
            Assert.That(share, Is.InRange(0.55f, 0.85f), inStrand + " of " + shells + " shells in the band: " + share.ToString("P1"));
        }

        [Test]
        public void AShellSentToTheStrand_KeepsTheRules()
        {
            int shellsFirst = 0, bandFirst = 0, shellsSecond = 0;
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                    layout.Strand = x => 1.45f;
                    layout.Forbidden = p => p.x > 0.2f;
                    layout.Build(seed);
                    foreach (var v in layout.Pebbles.Where(IsShell))
                    {
                        var p = v.transform.position;
                        shellsFirst++;
                        if (p.z >= 1.45f - BeachLayout.StrandReach - 1e-4f && p.z <= 1.45f + 1e-4f) bandFirst++;
                        Assert.That(p.x, Is.LessThanOrEqualTo(0.2f), "seed " + seed);
                        Assert.That(layout.Frame.Value.Contains(p + Vector3.up * 0.02f, layout.FrameMargin), Is.True, "seed " + seed + " at " + p);
                    }
                    layout.Forbidden = p => Mathf.Abs(p.z - layout.Strand(p.x)) < 0.2f;
                    layout.Build(seed);
                    Assert.That(layout.Pebbles.Count, Is.EqualTo(layout.Count), "none is lost");
                    foreach (var v in layout.Pebbles) Assert.That(v.transform.position.z, Is.LessThanOrEqualTo(layout.MaxZ), "seed " + seed + ": the fallback is the ordinary field");
                    shellsSecond += layout.Pebbles.Count(IsShell);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(shellsFirst, Is.GreaterThan(0), "the first half has shells to judge");
            Assert.That(bandFirst, Is.GreaterThan(0), "some of them lie in the band: " + bandFirst + " of " + shellsFirst);
            Assert.That(shellsSecond, Is.GreaterThan(0), "the second half has shells to judge");
        }

        [Test]
        public void AShard_FollowsTheStrandLikeAShell()
        {
            int shards = 0, inStrand = 0;
            for (int seed = 1; seed <= 120; seed++)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                    layout.Strand = x => 1.45f;
                    layout.PebbleVersion = FoundGenerators.CurrentGlass;   // a tide forced to hold glass
                    layout.Build(seed * 7919);
                    foreach (var v in layout.Pebbles)
                    {
                        Assert.That(v.Key.Version, Is.EqualTo(FoundGenerators.CurrentGlass));
                        shards++;
                        var p = v.transform.position;
                        if (p.z >= layout.Strand(p.x) - BeachLayout.StrandReach - 1e-4f && p.z <= layout.Strand(p.x) + 1e-4f) inStrand++;
                    }
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            float share = (float)inStrand / shards;
            Assert.That(share, Is.InRange(0.55f, 0.85f), inStrand + " of " + shards + " shards in the band: " + share.ToString("P1"));
        }

        [Test]
        public void AShard_LiesOnTheSand_ItsHalfThicknessAboveIt()
        {
            // The pinned hashes give a shard the height of its shell twin, so this is where its own height is tested.
            // Tolerance 1e-4 m: the position is a float sum of the sand height and RestHeight (error near 1e-6), far below a sunk or floating shard.
            foreach (bool strand in new[] { false, true })
                foreach (int seed in LaunchSeeds)
                {
                    var (go, layout, template) = NewLayout(24);
                    try
                    {
                        WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                        if (strand) layout.Strand = x => 1.45f;
                        layout.PebbleVersion = FoundGenerators.CurrentGlass;
                        layout.Build(seed);
                        foreach (var v in layout.Pebbles)
                        {
                            string why = "strand " + strand + " seed " + seed + " " + v.Key;
                            Assert.That(v.Ready, Is.True, why);
                            var p = v.transform.position;
                            Assert.That(v.RestHeight, Is.GreaterThan(0f), why);
                            Assert.That(v.RestHeight, Is.EqualTo(0.5f * v.Size.y).Within(1e-5f), why);
                            Assert.That(p.y, Is.EqualTo(Sand(p.x, p.z) + v.RestHeight).Within(1e-4f), why);
                        }
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
        }

        [Test]
        public void AShard_HasTheSpotsOfAShell()
        {
            // The same tide forced to shells and forced to glass: same seeds, same spots, same yaws (the layout's draws are what they were).
            foreach (int seed in LaunchSeeds)
            {
                var spots = new System.Collections.Generic.List<string>();
                foreach (int version in new[] { FoundGenerators.CurrentShell, FoundGenerators.CurrentGlass })
                {
                    var (go, layout, template) = NewLayout(24);
                    try
                    {
                        WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                        layout.Strand = x => 1.45f;
                        layout.PebbleVersion = version;
                        layout.Build(seed);
                        spots.Add(string.Join(";", layout.Pebbles.Select(v => v.Key.Seed + "@" + v.transform.position.x.ToString("R") + "," + v.transform.position.z.ToString("R") + "," + v.transform.eulerAngles.y.ToString("R"))));
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
                Assert.That(spots[1], Is.EqualTo(spots[0]), "seed " + seed);
            }
        }

        [Test]
        public void ATide_OfLaCrique_HoldsGlassNowAndThen()
        {
            int shards = 0;
            const int tides = 400;
            for (int seed = 1; seed <= tides; seed++)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    // The versions are drawn before any bake: no need to bake 400 tides to count them.
                    shards += layout.VersionsFor(Beach.CriqueAuMole, seed).Count(v => v == FoundGenerators.CurrentGlass);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            float mean = (float)shards / tides;
            Assert.That(mean, Is.InRange(0.5f, 1.6f), "shards per tide of 24: " + mean);
        }

        [Test]
        public void Clearance_HoldsOnTheStrand()
        {
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                    layout.Strand = x => 1.45f;
                    layout.Build(seed);
                    var ps = layout.Pebbles.Select(v => v.transform.position).ToArray();
                    for (int i = 0; i < ps.Length; i++)
                        for (int j = i + 1; j < ps.Length; j++)
                            Assert.That(new Vector2(ps[i].x - ps[j].x, ps[i].z - ps[j].z).magnitude, Is.GreaterThanOrEqualTo(layout.Clearance - 1e-4f), "seed " + seed + " pair " + i + "," + j);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
        }

        // ---- plan 16b, task 5: the tide's drift things lie on the sand ----

        static DriftSpot SpotAt(int seed, float x, float z, float yaw) =>
            new DriftSpot(new FoundKey(seed, FoundGenerators.CurrentDrift, Beach.GreveDuSoir), DriftSpecies.Feather, new Vector3(x, Sand(x, z), z), yaw, 0.1f);

        static float Gap(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        [Test]
        public void WithDrift_TheSpotsAreLaidFirst()
        {
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.6f);
                    var spots = new[] { SpotAt(7001, -0.2f, 0.85f, 33f), SpotAt(7002, 0.3f, 1.0f, 211f) };
                    layout.Drift = spots;
                    layout.Build(seed);
                    Assert.That(layout.Pebbles.Count, Is.EqualTo(26), "the 24 and the two");
                    for (int i = 0; i < 2; i++)
                    {
                        var v = layout.Pebbles[i];
                        Assert.That(v.Key, Is.EqualTo(spots[i].Key), "laid first, with its key");
                        Assert.That(v.name, Is.EqualTo("Drift_" + spots[i].Key.Seed));
                        Assert.That(v.transform.position.x, Is.EqualTo(spots[i].Position.x).Within(1e-5f));
                        Assert.That(v.transform.position.z, Is.EqualTo(spots[i].Position.z).Within(1e-5f));
                        Assert.That(Quaternion.Angle(v.transform.rotation, Quaternion.Euler(0f, spots[i].Yaw, 0f)), Is.LessThan(0.01f), "the spot's yaw");
                    }
                    Assert.That(layout.Pebbles.Skip(2).Select(v => v.Key.Seed), Is.EqualTo(BeachLayout.SeedsFor(seed, 24)), "the 24 keep their seeds");
                    foreach (var d in layout.Pebbles.Take(2))
                        foreach (var o in layout.Pebbles.Skip(2))
                            Assert.That(Gap(d.transform.position, o.transform.position), Is.GreaterThanOrEqualTo(layout.Clearance - 1e-4f), "seed " + seed + " " + o.name);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
        }

        [Test]
        public void ADriftSpotForbiddenOrOutOfFrame_IsSkipped()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Drift = new[] { SpotAt(7001, 0.2f, 0.9f, 0f), SpotAt(7002, 5f, 0.9f, 0f) };   // the second is far off the frame's side
                layout.Forbidden = p => Gap(p, new Vector3(0.2f, 0f, 0.9f)) < 0.05f;
                layout.Build(123);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(24), "neither is laid");
                Assert.That(layout.Pebbles.Any(v => v.name.StartsWith("Drift_")), Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Ready_WaitsForDriftThings()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(0);
            try
            {
                WideField(layout, 1.6f);
                layout.Drift = new[] { SpotAt(7001, 0.1f, 0.9f, 0f) };
                layout.Build(5);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(1));
                Assert.That(layout.Ready, Is.False, "its bake has not landed");
                WaitAll(layout.Pebbles.Select(v => v.PendingTask));
                layout.Update();
                Assert.That(layout.Pebbles[0].Ready, Is.True);
                Assert.That(layout.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void OnARealStrand_EverySpotInFrameIsLaid_AndTheOthersKeepOffIt()
        {
            int laidSpots = 0, things = 0, tooClose = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var tide = WrackComposer.Compose(Beach.CriqueAuMole, seed, null);
                var path = tide.Path;
                var (go, layout, template) = NewLayout(24);
                try
                {
                    WideField(layout, 1.78f); layout.Beach = Beach.CriqueAuMole;
                    layout.Strand = x => path.Z(x) - path.HalfWidth;
                    layout.Drift = tide.Drift;
                    layout.Build(seed * 7919);
                    var drift = layout.Pebbles.Where(v => v.name.StartsWith("Drift_")).ToList();
                    foreach (var spot in tide.Drift)
                    {
                        bool inFrame = layout.Frame.Value.Contains(spot.Position + Vector3.up * 0.02f, layout.FrameMargin);
                        bool laid = drift.Any(v => v.Key.Equals(spot.Key));
                        Assert.That(laid, Is.EqualTo(inFrame), "seed " + seed + ": " + spot.Species + " at " + spot.Position + (inFrame ? " is in frame and must be laid" : " is out of frame and must not be"));
                        if (laid) laidSpots++;
                    }
                    foreach (var o in layout.Pebbles.Where(v => !v.name.StartsWith("Drift_")))
                    {
                        things++;
                        float nearest = float.PositiveInfinity;
                        foreach (var d in drift) nearest = Mathf.Min(nearest, Gap(o.transform.position, d.transform.position));
                        Assert.That(nearest, Is.GreaterThanOrEqualTo(0.06f), "seed " + seed + ": " + o.name + " overlaps a drift thing (half the clearance is the floor)");
                        if (nearest < layout.Clearance - 1e-4f) tooClose++;
                    }
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(laidSpots, Is.GreaterThan(10), "the seeds lay drift things on the strand");
            Assert.That((float)tooClose / things, Is.LessThan(0.05f), tooClose + " of " + things + " things lie closer than the clearance to a drift thing");
        }

        [Test]
        public void StageThenBuildWithDrift_TheTwentyFourTakeTheStagedBakes_TheDriftViewsTheirOwn()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f); layout.Beach = Beach.GreveDuSoir;
                layout.Stage(Beach.GreveDuSoir, 123);
                var staged = layout.StagedTasks.ToArray();
                Assert.That(staged.Length, Is.EqualTo(24));
                var spots = new[] { SpotAt(7001, -0.2f, 0.85f, 33f), SpotAt(7002, 0.3f, 1.0f, 211f) };
                layout.Drift = spots;
                layout.Build(123);
                Assert.That(layout.StagedTasks, Is.Null, "the views own the staged bakes now");
                Assert.That(layout.Pebbles.Count, Is.EqualTo(26));
                for (int i = 0; i < 2; i++)
                {
                    var own = layout.Pebbles[i].PendingTask;
                    Assert.That(own, Is.Not.Null, "a drift view bakes its own");
                    Assert.That(staged.Any(t => ReferenceEquals(t, own)), Is.False, "and it is none of the staged ones");
                    Assert.That(Quaternion.Angle(layout.Pebbles[i].transform.rotation, Quaternion.Euler(0f, spots[i].Yaw, 0f)), Is.LessThan(0.01f));
                }
                for (int i = 0; i < 24; i++)
                    Assert.That(ReferenceEquals(layout.Pebbles[2 + i].PendingTask, staged[i]), Is.True, "pebble " + i + " takes the staged task of the same index");
                WaitAll(layout.Pebbles.Select(v => v.PendingTask));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void InField_IsReachable_WithoutTheForbiddenRule()
        {
            var (go, layout, template) = NewLayout(0);
            try
            {
                layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
                layout.Frame = GameFrame(16f / 9f);
                Vector3 On(float x, float z) => new Vector3(x, Sand(x, z), z);
                layout.Forbidden = p => p.x > 0.4f && p.x < 0.6f && p.z > 0.9f && p.z < 1.1f;
                Assert.That(layout.InField(On(0.5f, 1.0f)), Is.True, "in the forbidden rectangle, still in the field");
                Assert.That(layout.Reachable(On(0.5f, 1.0f)), Is.False);
                Assert.That(layout.InField(On(0.2f, 1.0f)), Is.True);
                Assert.That(layout.InField(On(1.05f, 1.0f)), Is.False, "beyond HalfWidth");
                Assert.That(layout.Reachable(On(1.05f, 1.0f)), Is.False);
                Assert.That(layout.InField(On(0f, 1.5f)), Is.False, "farther than MaxZ + 0.15");
                layout.Forbidden = null;
                layout.Frame = new RestFrame(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(18.97f, 0f, 0f), 10f, 16f / 9f);
                Assert.That(layout.InField(On(0.9f, 1.0f)), Is.False, "out of the frame");
                Assert.That(layout.Reachable(On(0.9f, 1.0f)), Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Reachable_InTheFieldAndTheFrame_NotOnTheBag()
        {
            var (go, layout, template) = NewLayout(0);
            try
            {
                layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
                layout.Frame = GameFrame(16f / 9f);
                Vector3 On(float x, float z) => new Vector3(x, Sand(x, z), z);
                Assert.That(layout.Reachable(On(0f, 1.0f)), Is.True, "in the field and the frame");
                Assert.That(layout.Reachable(On(0.3f, 1.4f)), Is.True, "a little beyond MaxZ still counts (0.15)");
                Assert.That(layout.Reachable(On(1.05f, 1.0f)), Is.False, "beyond HalfWidth");
                Assert.That(layout.Reachable(On(-1.05f, 1.0f)), Is.False);
                Assert.That(layout.Reachable(On(0f, 0.4f)), Is.False, "nearer than MinZ");
                Assert.That(layout.Reachable(On(0f, 1.5f)), Is.False, "farther than MaxZ + 0.15");
                layout.Forbidden = p => p.x > 0.4f && p.x < 0.6f && p.z > 0.9f && p.z < 1.1f;
                Assert.That(layout.Reachable(On(0.5f, 1.0f)), Is.False, "on a forbidden point (the bag)");
                Assert.That(layout.Reachable(On(0.2f, 1.0f)), Is.True);
                layout.Forbidden = null;
                layout.Frame = new RestFrame(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(18.97f, 0f, 0f), 10f, 16f / 9f);   // a very narrow frame
                Assert.That(layout.Reachable(On(0.9f, 1.0f)), Is.False, "out of the frame");
                layout.Frame = null;
                Assert.That(layout.Reachable(On(0.9f, 1.0f)), Is.True, "no frame, no test");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        // ---- a cairn (plan 22 task 6) ----

        static readonly Beach[] FourBeaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        // A cairn needs a free spot among the plan's 32 and three flat stones among its 24 candidates (the pebble library's flattest shapes are about 0.52 high over wide):
        // some tides have none, and then no cairn stands.

        static string Row(FoundView v) => v.Key.Seed + "," + v.transform.position.x.ToString("R") + "," + v.transform.position.y.ToString("R") + "," + v.transform.position.z.ToString("R") + "," + v.transform.eulerAngles.y.ToString("R");

        [Test]
        public void WithACairn_TheTideIsWhatItWas()
        {
            int stood = 0;
            foreach (int seed in LaunchSeeds)
            {
                var (go, layout, template) = NewLayout(24);
                var (go2, with, template2) = NewLayout(24);
                try
                {
                    WideField(layout, 1.6f); layout.Build(seed);
                    var before = layout.Pebbles.Select(v => (v.Key, v.transform.position, v.transform.eulerAngles.y)).ToList();
                    Object.DestroyImmediate(go); go = null; Object.DestroyImmediate(template); template = null;   // two live layouts would share one physics scene
                    WideField(with, 1.6f); with.Cairn = CairnDraw.For(with.Beach, seed, force: true);
                    with.Build(seed);
                    stood += with.CairnStones.Count >= 3 ? 1 : 0;
                    Assert.That(with.Pebbles.Count, Is.EqualTo(24 + with.CairnStones.Count));
                    for (int i = 0; i < 24; i++)
                    {
                        var a = before[i]; var b = with.Pebbles[i];
                        Assert.That(b.Key, Is.EqualTo(a.Key));
                        Assert.That((b.transform.position - a.Item2).magnitude, Is.LessThan(1e-6f));
                        Assert.That(Mathf.DeltaAngle(b.transform.eulerAngles.y, a.Item3), Is.EqualTo(0f).Within(1e-4f));
                    }
                }
                finally { if (go != null) Object.DestroyImmediate(go); if (template != null) Object.DestroyImmediate(template); Object.DestroyImmediate(go2); Object.DestroyImmediate(template2); }
            }
            Assert.That(stood, Is.GreaterThanOrEqualTo(1), "a cairn stood on at least one of the five tides");
        }

        [Test]
        public void ACairn_Stands()
        {
            foreach (var beach in FourBeaches)
            {
                int stood = 0;
                for (int seed = 1; seed <= 200 && stood < 12; seed++)
                {
                    var (go, layout, template) = NewLayout(24);
                    try
                    {
                        WideField(layout, 1.6f); layout.Beach = beach;
                        layout.Cairn = CairnDraw.For(beach, seed, force: true);
                        layout.Build(seed);
                        var pile = layout.CairnStones;
                        string at = beach + ":" + seed;
                        if (pile.Count == 0) continue;   // no free spot, or fewer than three flat stones: no cairn on that tide
                        stood++;
                        Assert.That(pile.Count, Is.InRange(3, 5), at);
                        var stones = new System.Collections.Generic.List<StackBalance.Stone>();
                        for (int i = 0; i < pile.Count; i++)
                        {
                            var v = pile[i];
                            Assert.That(v.Ready, Is.True, at);
                            var c = v.GetComponent<MeshCollider>();
                            var centre = v.transform.TransformPoint(c.sharedMesh.bounds.center);
                            Assert.That(layout.Frame.Value.Contains(centre, layout.FrameMargin), Is.True, at + " in the frame, stone " + i);
                            if (i > 0)
                            {
                                var under = pile[i - 1]; var uc = under.GetComponent<MeshCollider>();
                                var underCentre = under.transform.TransformPoint(uc.sharedMesh.bounds.center);
                                Assert.That(centre.y, Is.GreaterThan(underCentre.y), at + " higher, stone " + i);
                                Assert.That(StackSeat.Seats(centre, underCentre, under.transform.rotation, under.Size), Is.True, at + " seated, stone " + i);
                                Assert.That(v.Size.x * v.Size.z, Is.LessThanOrEqualTo(under.Size.x * under.Size.z + 1e-9f), at + " narrower, stone " + i);
                            }
                            stones.Add(new StackBalance.Stone(i + 1, i, centre, v.Size, v.transform.rotation, StackSettings.Mass(v.Size), false));
                        }
                        Assert.That(StackBalance.Falls(stones), Is.Empty, at + " holds");
                        foreach (var o in layout.Pebbles)
                            if (!pile.Contains(o)) Assert.That(Gap(pile[0].transform.position, o.transform.position), Is.GreaterThanOrEqualTo(CairnDraw.Clearance - 1e-4f), at + " " + o.name);
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
                Assert.That(stood, Is.EqualTo(12), beach + ": twelve of the first two hundred tides have a cairn");
            }
        }

        [Test]
        public void ACairn_IsLaidLast_AndNamed()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Drift = new[] { SpotAt(7001, -0.2f, 0.85f, 33f) };
                layout.Cairn = CairnDraw.For(layout.Beach, 123, force: true);
                layout.Build(123);
                int n = layout.CairnStones.Count;
                Assert.That(n, Is.GreaterThanOrEqualTo(3));
                Assert.That(layout.Pebbles.Count, Is.EqualTo(25 + n));
                var tail = layout.Pebbles.Skip(25).ToList();
                Assert.That(tail, Is.EqualTo(layout.CairnStones.ToList()), "bottom first, after every other");
                foreach (var v in tail) Assert.That(v.name, Is.EqualTo("Cairn_" + v.Key.Seed));
                foreach (var v in layout.Pebbles.Take(25)) Assert.That(v.name.StartsWith("Cairn_"), Is.False);
                foreach (var v in tail) Assert.That(layout.Cairn.Value.CandidateSeeds, Does.Contain(v.Key.Seed));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void NoSpot_NoCairn()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Forbidden = p => true;
                layout.Cairn = CairnDraw.For(layout.Beach, 123, force: true);
                bool raised = false; layout.CairnRaised += s => raised = true;
                layout.Build(123);
                Assert.That(layout.CairnStones, Is.Empty);
                Assert.That(raised, Is.False);
                Assert.That(layout.Ready, Is.True, "known that it cannot be");
                Assert.That(layout.AddCairn(layout.Cairn.Value), Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Ready_WaitsForTheCairn()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Cairn = CairnDraw.For(layout.Beach, 123, force: true);
                int raised = 0; layout.CairnRaised += s => raised++;
                layout.Build(123);
                Assert.That(layout.Ready, Is.False);
                var deadline = System.DateTime.UtcNow.AddSeconds(60);
                while (!layout.Ready && System.DateTime.UtcNow < deadline)
                {
                    if (layout.Pebbles.Take(24).All(v => v.Ready) && layout.CairnStones.Count == 0) Assert.That(layout.Ready, Is.False, "the 24 have landed, the cairn is not up");
                    layout.Update();
                    System.Threading.Thread.Sleep(5);
                }
                Assert.That(layout.Ready, Is.True);
                Assert.That(layout.CairnStones.Count, Is.GreaterThanOrEqualTo(3));
                Assert.That(raised, Is.EqualTo(1), "once per tide");
                foreach (var v in layout.CairnStones) Assert.That(v.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void AddCairn_OnceOnly()
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Build(777);
                Assert.That(layout.CairnStones, Is.Empty, "no plan, no cairn");
                int before = layout.Pebbles.Count, raised = 0; layout.CairnRaised += st => raised++;
                for (int pileSeed = 5150; layout.CairnStones.Count == 0 && pileSeed < 5400; pileSeed++)
                    if (layout.AddCairn(CairnDraw.For(layout.Beach, pileSeed, force: true).Value)) layout.Update();   // true: a spot was free; a pile needs three flat stones too
                Assert.That(layout.CairnStones.Count, Is.GreaterThanOrEqualTo(3));
                Assert.That(layout.Pebbles.Count, Is.EqualTo(before + layout.CairnStones.Count));
                Assert.That(raised, Is.EqualTo(1));
                Assert.That(layout.AddCairn(CairnDraw.For(layout.Beach, 99, force: true).Value), Is.False, "one stands");
                Assert.That(layout.Pebbles.Count, Is.EqualTo(before + layout.CairnStones.Count));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        // The rate at which a cairn stands is the draw's (Stands_AtTheChanceOfTheDraw) times how often a forced one can: this pins the second factor on forty tides.
        // The bag is a rectangle, not the open scene's real rule: the satchel collider's footprint (centre 0.45, 1.04, half 0.22 x 0.21) expanded by 0.10 (BeachSession's footprint rule, without the shadow).
        [Test]
        public void AForcedCairn_NearlyAlwaysStands()
        {
            System.Func<Vector3, bool> bag = p => Mathf.Abs(p.x - 0.45f) < 0.32f && Mathf.Abs(p.z - 1.04f) < 0.31f;
            int stood = 0, tides = 0;
            foreach (var beach in FourBeaches)
                for (int seed = 1; seed <= 10; seed++)
                {
                    tides++;
                    var (go, layout, template) = NewLayout(24);   // destroyed before the next: one physics scene
                    try
                    {
                        WideField(layout, 1.6f); layout.Beach = beach; layout.TextureSize = 16; layout.Forbidden = bag;
                        layout.Cairn = CairnDraw.For(beach, seed, force: true);
                        layout.Build(seed);
                        Assert.That(layout.CairnGivenUpCount, Is.LessThanOrEqualTo(CairnDraw.MaxGivenUp), beach + ":" + seed);
                        if (layout.CairnStones.Count >= 3) stood++;
                    }
                    finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
                }
            Assert.That(stood, Is.GreaterThanOrEqualTo(38), stood + " of " + tides);
        }

        // ---- the failure of a pile, and the staged path (plan 22 task 6, fix round 1) ----

        static int SeedWithACairn(Beach beach)
        {
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f); layout.Beach = beach;
                for (int seed = 1; seed < 400; seed++)
                {
                    layout.Cairn = CairnDraw.For(beach, seed, force: true); layout.Build(seed);
                    if (layout.CairnStones.Count >= 3) return seed;
                }
                Assert.Fail("no tide with a cairn in 400");
                return 0;
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        static int CairnChildren(BeachLayout layout) { int n = 0; foreach (Transform t in layout.transform) if (t.name.StartsWith("Cairn_")) n++; return n; }

        [Test]
        public void APileThatCannotStand_IsNoCairn()
        {
            int seed = SeedWithACairn(Beach.GreveDuSoir);
            var (go, layout, template) = NewLayout(24);
            var (go2, plain, template2) = NewLayout(24);
            try
            {
                WideField(plain, 1.6f); plain.Build(seed);
                var plainRows = plain.Pebbles.Select(Row).ToList();
                Object.DestroyImmediate(go2); go2 = null; Object.DestroyImmediate(template2); template2 = null;
                WideField(layout, 1.6f);
                layout.Cairn = CairnDraw.For(layout.Beach, seed, force: true);
                layout.PilePlacementFails = true;
                int raised = 0; layout.CairnRaised += st => raised++;
                layout.Build(seed);
                Assert.That(layout.CairnStones, Is.Empty);
                Assert.That(raised, Is.EqualTo(0));
                Assert.That(layout.Ready, Is.True);
                Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
                Assert.That(CairnChildren(layout), Is.EqualTo(0), "the stones made for it are destroyed");
                Assert.That(layout.transform.childCount, Is.EqualTo(24));
                for (int i = 0; i < 24; i++) Assert.That(Row(layout.Pebbles[i]), Is.EqualTo(plainRows[i]), "the tide is what it would be without a cairn");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); if (go2 != null) Object.DestroyImmediate(go2); if (template2 != null) Object.DestroyImmediate(template2); }
        }

        [Test]
        public void StageThenBuild_RaisesTheCairnOnce_FromTheStagedTask()
        {
            int seed = SeedWithACairn(Beach.GreveDuSoir);
            var (go, layout, template) = NewLayout(24);
            var (go2, plain, template2) = NewLayout(24);
            try
            {
                WideField(plain, 1.6f); plain.Cairn = CairnDraw.For(plain.Beach, seed, force: true); plain.Build(seed);
                var plainKeys = plain.CairnStones.Select(v => v.Key).ToList();
                Object.DestroyImmediate(go2); go2 = null; Object.DestroyImmediate(template2); template2 = null;
                WideField(layout, 1.6f);
                layout.Cairn = CairnDraw.For(layout.Beach, seed, force: true);
                int raised = 0; layout.CairnRaised += st => raised++;
                layout.Stage(layout.Beach, seed);
                Assert.That(layout.CairnTasksStarted, Is.EqualTo(1));
                layout.Build(seed);
                Assert.That(layout.CairnTasksStarted, Is.EqualTo(1), "the staged task was adopted, not started again");
                Assert.That(layout.CairnStones.Count, Is.GreaterThanOrEqualTo(3));
                Assert.That(raised, Is.EqualTo(1));
                Assert.That(layout.CairnStones.Select(v => v.Key), Is.EqualTo(plainKeys), "the same cairn as unstaged");
                Assert.That(layout.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); if (go2 != null) Object.DestroyImmediate(go2); if (template2 != null) Object.DestroyImmediate(template2); }
        }

        [Test]
        public void ADroppedStage_LeavesNothing_AndIsNeverAdopted()
        {
            int seed = SeedWithACairn(Beach.GreveDuSoir);
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                var plan = CairnDraw.For(layout.Beach, seed, force: true);
                int raised = 0; layout.CairnRaised += st => raised++;

                // staged, then another Stage (no cairn): the tide built next has none
                layout.Cairn = plan; layout.Stage(layout.Beach, seed);
                layout.Cairn = null; layout.Stage(layout.Beach, seed);
                layout.Build(seed);
                Assert.That(layout.CairnStones, Is.Empty); Assert.That(CairnChildren(layout), Is.EqualTo(0)); Assert.That(raised, Is.EqualTo(0));

                // staged, then another Stage: the same plan built next is made afresh, the dropped task is not adopted
                int started = layout.CairnTasksStarted;
                layout.Cairn = plan; layout.Stage(layout.Beach, seed);
                layout.Cairn = null; layout.Stage(layout.Beach, seed);
                layout.Cairn = plan; layout.Build(seed);
                Assert.That(layout.CairnTasksStarted, Is.EqualTo(started + 2), "the dropped stage's task was not adopted");

                // staged, then Clear: same
                layout.Clear(); raised = 0;
                started = layout.CairnTasksStarted;
                layout.Cairn = plan; layout.Stage(layout.Beach, seed);
                layout.Clear();
                Assert.That(layout.StagedTasks, Is.Null);
                layout.Build(seed);
                Assert.That(layout.CairnTasksStarted, Is.EqualTo(started + 2));
                Assert.That(raised, Is.EqualTo(1), "only the cairn of the tide built");
                Assert.That(CairnChildren(layout), Is.EqualTo(layout.CairnStones.Count));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ClearWithACairnPending_RaisesNothing_AndLeaksNothing()
        {
            int seed = SeedWithACairn(Beach.GreveDuSoir);
            FoundBakery.ForceSynchronous = false;
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                layout.Cairn = CairnDraw.For(layout.Beach, seed, force: true);
                int raised = 0; layout.CairnRaised += st => raised++;
                layout.Build(seed);
                Assert.That(layout.Ready, Is.False, "the cairn is on its way");
                layout.Clear();
                for (int i = 0; i < 40; i++) { layout.Update(); System.Threading.Thread.Sleep(10); }
                Assert.That(raised, Is.EqualTo(0));
                Assert.That(layout.CairnStones, Is.Empty);
                Assert.That(layout.Pebbles, Is.Empty);
                Assert.That(layout.transform.childCount, Is.EqualTo(0));
                Assert.That(layout.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void AFaultedCairnTask_StillBuildsTheTide_AndLogsAWarning()
        {
            int seed = SeedWithACairn(Beach.GreveDuSoir);
            var (go, layout, template) = NewLayout(24);
            try
            {
                WideField(layout, 1.6f);
                var real = CairnDraw.For(layout.Beach, seed, force: true).Value;
                layout.Cairn = new CairnDraw.Plan(real.Beach, real.LaunchSeed, real.Count, null, real.Spots, real.Yaws, real.Offsets);   // no candidates: the task throws inside
                LogAssert.Expect(LogType.Warning, new Regex("no cairn this tide"));
                int raised = 0; layout.CairnRaised += st => raised++;
                Assert.DoesNotThrow(() => layout.Build(seed));
                Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
                Assert.That(layout.CairnStones, Is.Empty);
                Assert.That(raised, Is.EqualTo(0));
                Assert.That(layout.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        // ---- a cairn makes room (plan 22 task 6, follow-up 2) ----

        static Vector3 PlanSpot(Vector2 u, BeachLayout layout)
        {
            float x = (2f * u.x - 1f) * layout.HalfWidth, z = CairnDraw.MinZ + u.y * (CairnDraw.MaxZ - CairnDraw.MinZ);
            return new Vector3(x, Sand(x, z), z);
        }

        // A bare thing (no bake) on every spot of the plan: no spot of it is clear.
        static System.Collections.Generic.List<FoundView> Crowd(BeachLayout layout, CairnDraw.Plan plan)
        {
            var list = new System.Collections.Generic.List<FoundView>();
            foreach (var u in plan.Spots)
            {
                var v = new GameObject("Crowd").AddComponent<FoundView>();
                v.transform.position = PlanSpot(u, layout);
                layout.Adopt(v);
                list.Add(v);
            }
            return list;
        }

        [Test]
        public void ACairn_TakesAClearSpot_AndGivesUpNothing()
        {
            int stood = 0;
            for (int seed = 1; seed <= 40 && stood < 5; seed++)
            {
                var (go, layout, template) = NewLayout(4);
                try
                {
                    WideField(layout, 1.6f);
                    layout.Build(seed);
                    int before = layout.Pebbles.Count;
                    var gone = new System.Collections.Generic.List<FoundView>(); layout.GivenUp += v => gone.Add(v);
                    if (!layout.AddCairn(CairnDraw.For(layout.Beach, seed, force: true).Value)) continue;
                    layout.Update();
                    Assert.That(layout.CairnGivenUpCount, Is.EqualTo(0), "seed " + seed);
                    Assert.That(gone, Is.Empty);
                    Assert.That(layout.Pebbles.Count, Is.EqualTo(before + layout.CairnStones.Count));
                    if (layout.CairnStones.Count >= 3) stood++;
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(stood, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void ACairn_MakesRoom_WhenNoSpotIsClear()
        {
            int stood = 0;
            for (int seed = 1; seed <= 60 && stood < 4; seed++)
            {
                var (go, layout, template) = NewLayout(0);
                try
                {
                    WideField(layout, 1.6f);
                    var plan = CairnDraw.For(layout.Beach, seed, force: true).Value;
                    layout.Build(seed);
                    var crowd = Crowd(layout, plan);
                    var rows = crowd.ToDictionary(v => v, v => v.transform.position);
                    int before = layout.Pebbles.Count;
                    if (!layout.AddCairn(plan)) continue;   // no eligible spot with at most three things in it
                    layout.Update();
                    Assert.That(layout.CairnGivenUpCount, Is.InRange(1, CairnDraw.MaxGivenUp), "seed " + seed);
                    Assert.That(layout.Pebbles.Count, Is.EqualTo(before - layout.CairnGivenUpCount + layout.CairnStones.Count));
                    var gone = crowd.Where(v => v == null).Count();
                    Assert.That(gone, Is.EqualTo(layout.CairnGivenUpCount));
                    var survivors = layout.Pebbles.Where(v => !layout.CairnStones.Contains(v)).ToList();
                    var spot = layout.Pebbles.Last().transform.position;
                    if (layout.CairnStones.Count > 0)
                    {
                        spot = layout.CairnStones[0].transform.position;
                        foreach (var v in survivors) Assert.That(Gap(v.transform.position, spot), Is.GreaterThanOrEqualTo(CairnDraw.Clearance - 1e-4f), "what lay in its spot is gone");
                        stood++;
                    }
                    foreach (var v in survivors) Assert.That(v.transform.position, Is.EqualTo(rows[v]), "every other thing keeps its pose");
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(stood, Is.GreaterThanOrEqualTo(1), "a cairn stood on a crowded tide");
        }

        [Test]
        public void ACairn_NeverGivesUp_AThingThatIsNotRemovable()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var (go, layout, template) = NewLayout(0);
                try
                {
                    WideField(layout, 1.6f);
                    var plan = CairnDraw.For(layout.Beach, seed, force: true).Value;
                    layout.Build(seed);
                    var crowd = Crowd(layout, plan);
                    layout.Removable = v => false;
                    Assert.That(layout.AddCairn(plan), Is.False, "nothing may go and no spot is clear");
                    Assert.That(crowd.All(v => v != null), Is.True);
                    Assert.That(layout.Pebbles.Count, Is.EqualTo(crowd.Count));

                    // only the things of the first half of the plan's spots are protected: the others may go, the protected never do
                    var protectedOnes = new System.Collections.Generic.HashSet<FoundView>(crowd.Take(32));
                    layout.Removable = v => !protectedOnes.Contains(v);
                    layout.AddCairn(plan); layout.Update();
                    foreach (var v in protectedOnes) Assert.That(v != null, Is.True, "a protected thing survived, seed " + seed);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
        }

        [Test]
        public void ACairn_KeepsClearOfTheBag()
        {
            System.Func<Vector3, bool> bag = p => p.x > 0.2f && p.x < 0.7f && p.z > 0.8f && p.z < 1.3f;
            int stood = 0;
            for (int seed = 1; seed <= 80 && stood < 12; seed++)
            {
                var (go, layout, template) = NewLayout(6);
                try
                {
                    WideField(layout, 1.6f); layout.Forbidden = bag;
                    layout.Cairn = CairnDraw.For(layout.Beach, seed, force: true);
                    layout.Build(seed);
                    if (layout.CairnStones.Count == 0) continue;
                    stood++;
                    var at = layout.CairnStones[0].transform.position; float m = CairnDraw.BagMargin;
                    foreach (var d in new[] { Vector3.zero, new Vector3(m, 0, 0), new Vector3(-m, 0, 0), new Vector3(0, 0, m), new Vector3(0, 0, -m) })
                        Assert.That(bag(at + d), Is.False, "seed " + seed + " " + at + " + " + d);
                }
                finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
            }
            Assert.That(stood, Is.GreaterThanOrEqualTo(8));
        }
    }
}
