using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace LaisseLeLisse.Tests
{
    public class FoundViewTests
    {
        // Plan 14, task 4: threaded landing. EditMode never runs Update: the tests wait on the task, then call TryLand.
        static readonly FoundKey KeyA = new FoundKey(3, FoundGenerators.CurrentPebble, Beach.GreveDuSoir);
        static readonly FoundKey KeyB = new FoundKey(8, FoundGenerators.CurrentPebble, Beach.CriqueAuMole);
        GameObject asyncRoot;
        Material asyncTemplate, glassTemplate;
        int albedosAtStart;

        static int CountAlbedos() => Resources.FindObjectsOfTypeAll<Texture2D>().Length;

        [SetUp]
        public void SetUp()
        {
            FoundView.ResetLandingBudget();
            albedosAtStart = CountAlbedos();
        }

        [TearDown]
        public void TearDown()
        {
            FoundBakery.ForceSynchronous = null;
            if (asyncRoot != null) UnityEngine.Object.DestroyImmediate(asyncRoot);
            if (asyncTemplate != null) UnityEngine.Object.DestroyImmediate(asyncTemplate);
            if (glassTemplate != null) UnityEngine.Object.DestroyImmediate(glassTemplate);
            asyncRoot = null; asyncTemplate = null; glassTemplate = null;
        }

        FoundView NewView(string name = "View", Transform parent = null)
        {
            if (asyncRoot == null) asyncRoot = new GameObject("Root");
            if (asyncTemplate == null) asyncTemplate = new Material(Shader.Find("HDRP/LayeredLit"));
            if (glassTemplate == null) glassTemplate = new Material(Shader.Find("HDRP/LayeredLit"));
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : asyncRoot.transform, false);
            var view = go.AddComponent<FoundView>();
            view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = asyncTemplate; view.Materials.Reveal = asyncTemplate; view.Materials.Glass = glassTemplate;
            view.TextureSize = 64;
            return view;
        }

        static void Finish(Task t)
        {
            try { t.Wait(20000); } catch (System.AggregateException) { }
            Assert.That(t.IsCompleted, Is.True, "the task finished within the timeout");
        }

        static Mesh MeshOf(FoundView v) { var r = v.GetComponent<SkinnedMeshRenderer>(); return r == null ? null : r.sharedMesh; }

        [Test]
        public void ShowAsync_BeforeItLands_ShowsNothing()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            var task = FoundBakery.Start(KeyA, 64);
            view.ShowAsync(KeyA, 0.3f, task);
            Assert.That(view.Ready, Is.False);
            Assert.That(view.Key, Is.EqualTo(KeyA), "the key is set at once");
            Assert.That(view.State.Smoothness, Is.EqualTo(0.3f).Within(1e-5f));
            Assert.That(MeshOf(view), Is.Null);
            Assert.That(view.GetComponent<MeshCollider>() == null || view.GetComponent<MeshCollider>().sharedMesh == null, Is.True);
            Assert.That(view.Material == null, Is.True);
            Assert.That(view.Size, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void ShowAsync_ShowsNothingUntilItLands_ThenTheSameAsShow()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView("Async");
            var task = FoundBakery.Start(KeyA, 64);
            view.ShowAsync(KeyA, 0.3f, task);
            Finish(task);
            Assert.That(view.Ready, Is.False, "finished is not landed: the view lands it on TryLand");
            Assert.That(view.TryLand(true), Is.True);
            Assert.That(view.Ready, Is.True);

            FoundBakery.ForceSynchronous = true;
            var reference = NewView("Sync");
            reference.Show(KeyA, 0.3f);

            Assert.That(MeshOf(view).vertexCount, Is.EqualTo(MeshOf(reference).vertexCount));
            Assert.That(MeshOf(view).blendShapeCount, Is.EqualTo(MeshOf(reference).blendShapeCount));
            Assert.That(view.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(MeshOf(view)));
            Assert.That(view.Size, Is.EqualTo(reference.Size));
            Assert.That(view.Size.y, Is.GreaterThan(0f));
            foreach (var name in reference.Material.GetTexturePropertyNames())
            {
                var a = view.Material.GetTexture(name) as Texture2D; var b = reference.Material.GetTexture(name) as Texture2D;
                Assert.That(a == null, Is.EqualTo(b == null), name);
                if (b == null) continue;
                Assert.That(a.width, Is.EqualTo(b.width), name);
                Assert.That(a.mipmapCount, Is.EqualTo(b.mipmapCount), name);
                Assert.That(a.format, Is.EqualTo(b.format), name);
            }
            Assert.That(view.Material.GetFloat("_SmoothnessRemapMax1"), Is.EqualTo(reference.Material.GetFloat("_SmoothnessRemapMax1")).Within(1e-5f));
            Assert.That(view.GetComponent<SkinnedMeshRenderer>().GetBlendShapeWeight(0), Is.EqualTo(30f).Within(1e-3f));
        }

        [Test]
        public void ShowAsync_RaisesLandedOnce()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            int landed = 0; FoundView who = null;
            view.Landed += v => { landed++; who = v; };
            var task = FoundBakery.Start(KeyA, 64);
            view.ShowAsync(KeyA, 0f, task);
            Finish(task);
            Assert.That(view.TryLand(true), Is.True);
            Assert.That(view.TryLand(true), Is.False);
            Assert.That(landed, Is.EqualTo(1));
            Assert.That(who, Is.SameAs(view));
            view.Sharpen(128);
            Finish(view.PendingTask);
            Assert.That(view.TryLand(true), Is.True);
            Assert.That(landed, Is.EqualTo(1), "a Sharpen does not raise Landed");
        }

        [Test]
        public void ShowAsync_ThenShowAgain_DropsTheFirst()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            var first = FoundBakery.Start(KeyA, 64);
            var second = FoundBakery.Start(KeyB, 64);
            view.ShowAsync(KeyA, 0f, first);
            view.ShowAsync(KeyB, 0f, second);
            Finish(first); Finish(second);
            Assert.That(first.Result.Model.Shape.Size, Is.Not.EqualTo(second.Result.Model.Shape.Size), "the two bakes can be told apart");
            Assert.That(view.Key, Is.EqualTo(KeyB));
            Assert.That(view.TryLand(true), Is.True);
            Assert.That(view.TryLand(true), Is.False, "the first result is not waiting to land");
            Assert.That(view.Key, Is.EqualTo(KeyB));
            Assert.That(view.Size, Is.EqualTo(second.Result.Model.Shape.Size), "what landed is the second bake");
            Assert.That(MeshOf(view).vertices[0], Is.EqualTo(second.Result.Model.Shape.Vertices[0]));
            Assert.That(view.Ready, Is.True);
        }

        [Test]
        public void ShowAsync_ThenShow_DropsTheLateResult()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            var late = FoundBakery.Start(KeyA, 64);
            view.ShowAsync(KeyA, 0f, late);
            FoundBakery.ForceSynchronous = true;
            view.Show(KeyB, 0f);
            Finish(late);
            Assert.That(view.TryLand(true), Is.False);
            Assert.That(view.Key, Is.EqualTo(KeyB));
            Assert.That(view.Ready, Is.True);
        }

        [Test]
        public void ShowAsync_ThenDestroy_DropsTheLateResult()
        {
            // EditMode does not call OnDestroy on a plain component: the stale reference must refuse to land by itself.
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            var late = FoundBakery.Start(KeyA, 64);
            view.ShowAsync(KeyA, 0f, late);
            UnityEngine.Object.DestroyImmediate(view.gameObject);
            Finish(late);
            Assert.That(view.TryLand(true), Is.False);
            Assert.That(CountAlbedos(), Is.EqualTo(albedosAtStart));
        }

        [Test]
        public void Sharpen_ThenDestroyTheView_DropsTheResult()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.Show(KeyA, 0f);
            FoundBakery.ForceSynchronous = false;
            view.Sharpen(128);
            var late = view.PendingTask;
            UnityEngine.Object.DestroyImmediate(view.gameObject);
            Finish(late);
            Assert.That(view.TryLand(true), Is.False);
        }

        [Test]
        public void ShowAsync_AFailedBake_SetsFailedAndLogsOnce()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            var bad = FoundBakery.Start(new FoundKey(1, 99, Beach.GreveDuSoir), 64);
            LogAssert.Expect(LogType.Error, new Regex("FoundView.*failed"));
            view.ShowAsync(new FoundKey(1, 99, Beach.GreveDuSoir), 0f, bad);
            Finish(bad);
            Assert.That(view.Failed, Is.False, "not before it lands");
            Assert.That(view.TryLand(true), Is.True, "a faulted task counts as finished");
            Assert.That(view.Failed, Is.True);
            Assert.That(view.Ready, Is.False);
            Assert.That(view.Material == null, Is.True);
            Assert.That(MeshOf(view), Is.Null);
            Assert.That(view.TryLand(true), Is.False, "and says so once");
        }

        [Test]
        public void ShowAsync_AFailedBake_IsFailedAtOnceWhenSynchronous()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            LogAssert.Expect(LogType.Error, new Regex("FoundView.*failed"));
            view.ShowAsync(new FoundKey(1, 99, Beach.GreveDuSoir), 0f);
            Assert.That(view.Failed, Is.True);
            Assert.That(view.Ready, Is.False);
        }

        [Test]
        public void ShowAsync_AfterAFailure_ShowsAgainAndClearsFailed()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            LogAssert.Expect(LogType.Error, new Regex("FoundView.*failed"));
            view.ShowAsync(new FoundKey(1, 99, Beach.GreveDuSoir), 0f);
            Assert.That(view.Failed, Is.True);
            view.ShowAsync(KeyA, 0f);
            Assert.That(view.Failed, Is.False);
            Assert.That(view.Ready, Is.True);
        }

        [Test]
        public void Sharpen_KeepsTheMeshAndTheWet_AndSwapsTheTextures()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.Show(KeyA, 0.4f);
            view.PaintWetDirection(Vector3.up, 0.5f);
            Assume.That(view.Wet.AnyWet(Time.time), Is.True);
            var mesh = MeshOf(view);
            var material = view.Material;
            var wetMask = material.GetTexture("_LayerMaskMap");
            var oldAlbedo = (Texture2D)material.GetTexture("_BaseColorMap0");
            Assert.That(oldAlbedo.width, Is.EqualTo(64));
            view.SetGlow(Color.white * 3f);

            FoundBakery.ForceSynchronous = false;
            view.Sharpen(128);
            Assert.That(view.TextureSize, Is.EqualTo(128));
            Assert.That(oldAlbedo == null, Is.False, "the old textures stay until the new ones land");
            Assert.That(((Texture2D)material.GetTexture("_BaseColorMap0")).width, Is.EqualTo(64));
            Finish(view.PendingTask);
            Assert.That(view.TryLand(true), Is.True);

            Assert.That(MeshOf(view), Is.SameAs(mesh));
            Assert.That(view.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(mesh));
            Assert.That(view.Material, Is.SameAs(material));
            Assert.That(view.GetComponent<SkinnedMeshRenderer>().sharedMaterial, Is.SameAs(material));
            Assert.That(view.Wet.AnyWet(Time.time), Is.True);
            Assert.That(material.GetTexture("_LayerMaskMap"), Is.SameAs(wetMask));
            Assert.That(view.State.Smoothness, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(material.GetColor("_EmissiveColor").r, Is.GreaterThan(1f), "glow kept");
            Assert.That(((Texture2D)material.GetTexture("_BaseColorMap0")).width, Is.EqualTo(128));
            Assert.That(((Texture2D)material.GetTexture("_BaseColorMap1")).width, Is.EqualTo(128));
            Assert.That(oldAlbedo == null, Is.True, "the old albedo is destroyed");
            Assert.That(view.Ready, Is.True);
            view.Clear();
            Assert.That(CountAlbedos(), Is.EqualTo(albedosAtStart + 0), "no texture is left once the view is cleared");
        }

        [Test]
        public void Sharpen_ToTheCurrentSize_DoesNothing()
        {
            FoundBakery.ForceSynchronous = false;
            var view = NewView();
            FoundBakery.ForceSynchronous = true;
            view.Show(KeyA, 0f);
            FoundBakery.ForceSynchronous = false;
            view.Sharpen(64);
            Assert.That(view.PendingTask, Is.Null);
        }

        [Test]
        public void Sharpen_ThenClear_DropsTheResult()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.Show(KeyA, 0f);
            FoundBakery.ForceSynchronous = false;
            view.Sharpen(128);
            var late = view.PendingTask;
            Assert.That(late, Is.Not.Null);
            view.Clear();
            Finish(late);
            Assert.DoesNotThrow(() => view.TryLand(true));
            Assert.That(view.TryLand(true), Is.False);
            Assert.That(view.Material == null, Is.True);
            Assert.That(view.Ready, Is.False);
            Assert.That(CountAlbedos(), Is.EqualTo(albedosAtStart), "no texture is left");
        }

        [Test]
        public void Sharpen_BeforeReady_OnlyChangesTheSize()
        {
            FoundBakery.ForceSynchronous = false;
            var empty = NewView("Empty");
            empty.Sharpen(32);
            Assert.That(empty.TextureSize, Is.EqualTo(32));
            Assert.That(empty.PendingTask, Is.Null);

            var view = NewView();
            view.ShowAsync(KeyA, 0f);   // starts a bake at 64
            var first = view.PendingTask;
            view.Sharpen(128);
            Assert.That(view.TextureSize, Is.EqualTo(128));
            Assert.That(view.Ready, Is.False);
            Assert.That(view.PendingTask, Is.Not.SameAs(first), "the pending first bake is replaced");
            Finish(first); Finish(view.PendingTask);
            Assert.That(view.TryLand(true), Is.True);
            Assert.That(view.TryLand(true), Is.False);
            Assert.That(view.Ready, Is.True);
            Assert.That(((Texture2D)view.Material.GetTexture("_BaseColorMap0")).width, Is.EqualTo(128));
        }

        [Test]
        public void RestOn_LiftsByItsHeight_NowOrWhenItLands()
        {
            var spot = new Vector3(1f, 2f, 3f);
            FoundBakery.ForceSynchronous = true;
            var now = NewView("Now");
            now.Show(KeyA, 0f);
            now.RestOn(spot);
            Assert.That(now.Size.y, Is.GreaterThan(0f));
            Assert.That(now.transform.position.x, Is.EqualTo(spot.x).Within(1e-5f));
            Assert.That(now.transform.position.z, Is.EqualTo(spot.z).Within(1e-5f));
            Assert.That(now.transform.position.y, Is.EqualTo(spot.y + now.RestHeight).Within(1e-5f));

            FoundBakery.ForceSynchronous = false;
            var later = NewView("Later");
            later.transform.position = new Vector3(9f, 9f, 9f);
            var task = FoundBakery.Start(KeyA, 64);
            later.ShowAsync(KeyA, 0f, task);
            later.RestOn(spot);
            Assert.That(later.transform.position, Is.EqualTo(spot), "at once on its spot, not yet lifted");
            Finish(task);
            Assert.That(later.TryLand(true), Is.True);
            Assert.That(later.transform.position.y, Is.EqualTo(spot.y + later.RestHeight).Within(1e-5f));
            Assert.That(later.transform.position.x, Is.EqualTo(spot.x).Within(1e-5f));
        }

        [Test]
        public void RestOn_InSelfSpaceBeforeLanding_StandsOnItsSlotAtOnce_ThenLifts()
        {
            FoundBakery.ForceSynchronous = false;
            var parent = new GameObject("Lining").transform;
            parent.position = new Vector3(5f, 5f, 5f);
            parent.rotation = Quaternion.Euler(0f, 0f, 90f);
            if (asyncRoot == null) asyncRoot = new GameObject("Root");
            parent.SetParent(asyncRoot.transform, true);
            var view = NewView("Slot", parent);
            var task = FoundBakery.Start(KeyA, 64);
            view.ShowAsync(KeyA, 0f, task);
            var spot = new Vector3(0.5f, 0f, 0.25f);
            view.RestOn(spot, Space.Self);
            Assert.That(view.transform.localPosition, Is.EqualTo(spot).Using(Vector3EqualityComparer.Instance), "on its slot at once");
            Assert.That(view.transform.position, Is.EqualTo(parent.TransformPoint(spot)).Using(Vector3EqualityComparer.Instance));
            Finish(task);
            Assert.That(view.TryLand(true), Is.True);
            float lift = view.RestHeight;
            Assert.That(view.transform.localPosition, Is.EqualTo(spot + Vector3.up * lift).Using(Vector3EqualityComparer.Instance));
            Assert.That(view.transform.position, Is.EqualTo(parent.TransformPoint(spot) + parent.up * lift).Using(Vector3EqualityComparer.Instance));
        }

        [Test]
        public void RestOn_InSelfSpace_LiftsAlongTheParentsY()
        {
            FoundBakery.ForceSynchronous = true;
            var parent = new GameObject("Lining").transform;
            parent.SetParent(asyncRoot != null ? asyncRoot.transform : null, false);
            if (asyncRoot == null) asyncRoot = parent.gameObject;
            parent.position = new Vector3(5f, 5f, 5f);
            parent.rotation = Quaternion.Euler(0f, 0f, 90f);
            var view = NewView("Slot", parent);
            view.Show(KeyA, 0f);
            var spot = new Vector3(0.5f, 0f, 0.25f);
            view.RestOn(spot, Space.Self);
            float lift = view.RestHeight;
            Assert.That(view.transform.localPosition, Is.EqualTo(spot + Vector3.up * lift).Using(Vector3EqualityComparer.Instance));
            var expectedWorld = parent.TransformPoint(spot) + parent.up * lift;
            Assert.That(view.transform.position, Is.EqualTo(expectedWorld).Using(Vector3EqualityComparer.Instance));
        }

        [Test]
        public void TryLand_RespectsTheBudget_UnlessIgnored()
        {
            FoundBakery.ForceSynchronous = false;
            var a = NewView("A"); var b = NewView("B");
            var ta = FoundBakery.Start(KeyA, 64); var tb = FoundBakery.Start(KeyB, 64);
            a.ShowAsync(KeyA, 0f, ta); b.ShowAsync(KeyB, 0f, tb);
            Finish(ta); Finish(tb);
            FoundView.ResetLandingBudget();
            Assert.That(a.TryLand(), Is.True);
            Assert.That(b.TryLand(), Is.False, "one landing per frame");
            Assert.That(b.Ready, Is.False);
            Assert.That(b.TryLand(true), Is.True, "ignoring the budget");
            Assert.That(b.Ready, Is.True);
        }

        [Test]
        public void ShowAsync_AdoptsTheTextureSizeOfTheBake()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.TextureSize = 64;
            view.ShowAsync(KeyA, 0f, FoundBakery.Start(KeyA, 32));
            Assert.That(view.Ready, Is.True);
            Assert.That(view.TextureSize, Is.EqualTo(32), "TextureSize says what is shown");
            view.Sharpen(32);
            Assert.That(view.PendingTask, Is.Null);
        }

        [Test]
        public void ShowAsync_WhenSynchronous_WaitsForAnUnfinishedTask()
        {
            FoundGenerators.PrepareAll();
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            var slow = Task.Run(() => { System.Threading.Thread.Sleep(300); return FoundBakery.Bake(KeyA, 64); });
            view.ShowAsync(KeyA, 0f, slow);
            Assert.That(view.Ready, Is.True, "the synchronous contract holds whatever task is passed");
        }

        [Test]
        public void ShowAsync_WhenABakeThrowsOnAWorker_FailsOnceAndTheViewIsReusable()
        {
            var bad = new TetraGenerator { V = 901, Throw = true };
            FoundGenerators.Register(bad);
            try
            {
                FoundBakery.ForceSynchronous = false;
                var view = NewView();
                var key = new FoundKey(1, 901, Beach.GreveDuSoir);
                var task = FoundBakery.Start(key, 64);   // Build throws inside Task.Run
                view.ShowAsync(key, 0f, task);
                Finish(task);
                Assert.That(task.IsFaulted, Is.True);
                LogAssert.Expect(LogType.Error, new Regex("FoundView.*failed.*test generator throws"));
                Assert.That(view.TryLand(true), Is.True);
                Assert.That(view.Failed, Is.True);
                Assert.That(view.Ready, Is.False);
                Assert.That(MeshOf(view), Is.Null);
                Assert.That(view.TryLand(true), Is.False);
                FoundBakery.ForceSynchronous = true;
                view.ShowAsync(KeyA, 0f);
                Assert.That(view.Failed, Is.False);
                Assert.That(view.Ready, Is.True);
            }
            finally { FoundGenerators.Unregister(901); }
        }

        [Test]
        public void TryLand_WhenTheMainThreadPartThrows_LeavesNothingHalfBuilt()
        {
            var generator = new TetraGenerator { V = 902, Look = new ThrowingRecipeLook() };
            FoundGenerators.Register(generator);
            try
            {
                FoundBakery.ForceSynchronous = true;
                var view = NewView();
                int landed = 0;
                view.Landed += _ => landed++;
                LogAssert.Expect(LogType.Error, new Regex("FoundView.*failed.*no template"));
                view.ShowAsync(new FoundKey(1, 902, Beach.GreveDuSoir), 0f);
                Assert.That(view.Failed, Is.True);
                Assert.That(view.Ready, Is.False);
                Assert.That(view.Material == null, Is.True);
                Assert.That(MeshOf(view), Is.Null);
                Assert.That(view.Wet, Is.Null);
                Assert.That(view.Size, Is.EqualTo(Vector3.zero));
                Assert.That(landed, Is.EqualTo(0));
                Assert.That(CountAlbedos(), Is.EqualTo(albedosAtStart), "the textures made before the throw are destroyed");
                Assert.That(view.TryLand(true), Is.False);
            }
            finally { FoundGenerators.Unregister(902); }
        }

        [Test]
        public void Sharpen_AFailedBake_KeepsTheOldTexturesLogsOnceAndCanBeRetried()
        {
            var lit = new Material(Shader.Find("HDRP/Lit"));
            var generator = new TetraGenerator { V = 903, Look = new PickyLook { FailAt = 8 } };
            FoundGenerators.Register(generator);
            TestRecipe.LitTemplate = lit;
            try
            {
                FoundBakery.ForceSynchronous = true;
                var view = NewView();
                view.TextureSize = 4;
                var key = new FoundKey(1, 903, Beach.GreveDuSoir);
                view.ShowAsync(key, 0f);
                Assert.That(view.Ready, Is.True);
                var old = (Texture2D)view.Material.GetTexture("_BaseColorMap");
                FoundBakery.ForceSynchronous = false;
                view.Sharpen(8);
                Assert.That(view.TextureSize, Is.EqualTo(8));
                Finish(view.PendingTask);
                LogAssert.Expect(LogType.Error, new Regex("FoundView.*sharper.*failed"));
                Assert.That(view.TryLand(true), Is.True);
                Assert.That(view.TryLand(true), Is.False, "logged once");
                Assert.That(view.TextureSize, Is.EqualTo(4), "back to what is shown, so a retry is possible");
                Assert.That(view.Failed, Is.False);
                Assert.That(view.Ready, Is.True);
                Assert.That(old == null, Is.False);
                Assert.That(view.Material.GetTexture("_BaseColorMap"), Is.SameAs(old));
                view.Sharpen(8);
                Assert.That(view.PendingTask, Is.Not.Null, "the retry starts a bake again");
                Finish(view.PendingTask);
                LogAssert.Expect(LogType.Error, new Regex("FoundView.*sharper.*failed"));
                view.TryLand(true);
            }
            finally { FoundGenerators.Unregister(903); TestRecipe.LitTemplate = null; UnityEngine.Object.DestroyImmediate(lit); }
        }

        [Test]
        public void ADroppedFaultedTask_IsObserved()
        {
            for (int i = 0; i < 3; i++) { System.GC.Collect(); System.GC.WaitForPendingFinalizers(); }   // earlier tests' leftovers fire before we listen
            int unobserved = 0; string lastMessage = null;
            System.EventHandler<UnobservedTaskExceptionEventArgs> handler = (s, e) => { unobserved++; lastMessage = e.Exception.GetBaseException().Message; };
            TaskScheduler.UnobservedTaskException += handler;
            try
            {
                FoundBakery.ForceSynchronous = true;
                var view = NewView();
                DropAFaultedBake(view);
                for (int i = 0; i < 3; i++) { System.GC.Collect(); System.GC.WaitForPendingFinalizers(); }
                Assert.That(unobserved, Is.EqualTo(0), lastMessage);
            }
            finally { TaskScheduler.UnobservedTaskException -= handler; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void DropAFaultedBake(FoundView view)
        {
            FoundBakery.ForceSynchronous = false;
            view.ShowAsync(new FoundKey(1, 99, Beach.GreveDuSoir), 0f, Task.FromException<FoundBake>(new System.InvalidOperationException("dropped")));
            view.ShowAsync(KeyA, 0f, Task.FromException<FoundBake>(new System.InvalidOperationException("dropped too")));
            view.Clear();
        }

        [Test]
        public void ShowAsync_WhenSynchronous_LandsBeforeItReturns_IgnoringTheBudget()
        {
            FoundBakery.ForceSynchronous = true;
            var a = NewView("A"); var b = NewView("B");
            a.ShowAsync(KeyA, 0f); b.ShowAsync(KeyB, 0f);
            Assert.That(a.Ready, Is.True);
            Assert.That(b.Ready, Is.True);
        }

        [Test]
        public void Wet_IsUnmistakableOnEveryFamily()
        {
            // 2026-11-05: on a cream pebble under the sunset the recipe's wet darkening vanished. The view adds its own
            // darkening tint and a gloss floor on the wet layer, whatever the frozen family recipe says.
            var go = new GameObject("View");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
                for (int seed = 1; seed <= 12; seed++)
                {
                    // Version 3: a stone that hides something (version 4) wets on its layer 2 (RevealRecipeTests.AHiddenStone_LooksLikeAnyOther).
                    view.Show(new FoundKey(seed, 3, Beach.GreveDuSoir), 0f);
                    var tint = view.Material.GetColor("_BaseColor1");
                    Assert.That(tint.r, Is.EqualTo(StoneRecipe.WetTint).Within(1e-3f), "wet tint, seed " + seed);
                    Assert.That(view.Material.GetFloat("_SmoothnessRemapMin1"), Is.GreaterThanOrEqualTo(StoneRecipe.WetGlossFloor), "gloss floor, seed " + seed);
                    Assert.That(view.Material.GetFloat("_SmoothnessRemapMax1"), Is.GreaterThanOrEqualTo(view.Material.GetFloat("_SmoothnessRemapMin1")));
                }
                Assert.That(StoneRecipe.WetTint, Is.LessThan(0.8f));
                Assert.That(StoneRecipe.WetGlossFloor, Is.GreaterThanOrEqualTo(0.6f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Glow_KeepsTheRenderedMaterialTheOneTheViewUpdates()
        {
            var go = new GameObject("View");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template;
                view.TextureSize = 64;
                view.Show(new FoundKey(3, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
                var renderer = go.GetComponent<Renderer>();
                Assert.That(renderer.sharedMaterial, Is.SameAs(view.Material));
                view.SetGlow(new Color(1f, 0.8f, 0.6f) * 250f);
                Assert.That(renderer.sharedMaterial, Is.SameAs(view.Material), "glow must not clone the material");
                Assert.That(view.Material.GetColor("_EmissiveColor").r, Is.GreaterThan(1f));
                view.SetGlow(Color.black);
                Assert.That(renderer.sharedMaterial, Is.SameAs(view.Material));
                Assert.That(view.Material.GetColor("_EmissiveColor"), Is.EqualTo(Color.black));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(template);
            }
        }

        // Plan 14, task 3: the view knows no stone. A thing that is not a stone brings its own look, recipe and template.
        sealed class TetraGenerator : IFoundGenerator
        {
            public int V = 900;
            public bool Throw;                 // Build throws (on a worker when threaded)
            public FoundLook Look = new TestLook();
            public float Rest;                 // the shape's RestOffset
            public int Version => V;
            public FoundKind Kind => (FoundKind)9;
            public void Prepare() { }
            public FoundModel Build(FoundKey key) { if (Throw) throw new System.InvalidOperationException("test generator throws"); return Make(); }
            FoundModel Make() => new FoundModel
            {
                Shape = new FoundShape
                {
                    Vertices = new[] { new Vector3(1, 1, 1), new Vector3(1, -1, -1), new Vector3(-1, 1, -1), new Vector3(-1, -1, 1) },
                    Normals = new[] { new Vector3(1, 1, 1).normalized, new Vector3(1, -1, -1).normalized, new Vector3(-1, 1, -1).normalized, new Vector3(-1, -1, 1).normalized },
                    Uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) },
                    Triangles = new[] { 0, 1, 2, 0, 3, 1, 0, 2, 3, 1, 3, 2 },
                    RestOffset = Rest,
                },
                Look = Look,
            };
        }

        sealed class TestLook : FoundLook
        {
            public override MaterialRecipe Recipe => TestRecipe.Instance;
            public override FoundTextureData Bake(int seed, int size)
            {
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(200, 100, 50, 255);
                return new FoundTextureData { Size = 4, Albedo = px, WetAlbedo = px, Normal = px, Mask = px };
            }
        }

        /// <summary>Bakes fine at any size but the one it is told to fail at.</summary>
        sealed class PickyLook : FoundLook
        {
            public int FailAt;
            public override MaterialRecipe Recipe => TestRecipe.Instance;
            public override FoundTextureData Bake(int seed, int size)
            {
                if (size == FailAt) throw new System.InvalidOperationException("no bake at " + size);
                var px = new Color32[size * size];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(10, 20, 30, 255);
                return new FoundTextureData { Size = size, Albedo = px, WetAlbedo = px, Normal = px, Mask = px };
            }
        }

        sealed class ThrowingRecipe : MaterialRecipe
        {
            public static readonly ThrowingRecipe Instance = new ThrowingRecipe();
            public override Material Template(FoundMaterials materials) => throw new System.InvalidOperationException("no template");
            public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask) { }
            public override void Apply(Material material, float smoothness) { }
        }

        sealed class ThrowingRecipeLook : FoundLook
        {
            public override MaterialRecipe Recipe => ThrowingRecipe.Instance;
            public override FoundTextureData Bake(int seed, int size) => new TestLook().Bake(seed, size);
        }

        sealed class TestRecipe : MaterialRecipe
        {
            public static readonly TestRecipe Instance = new TestRecipe();
            public static int Applied;
            public static Material LitTemplate;
            public override Material Template(FoundMaterials materials) => LitTemplate;
            public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask) => material.SetTexture("_BaseColorMap", textures.Albedo);
            public override void Apply(Material material, float smoothness) => Applied++;
        }

        [Test]
        public void Show_AThingThatIsNotAStone()
        {
            var go = new GameObject("View");
            var lit = new Material(Shader.Find("HDRP/Lit"));
            var generator = new TetraGenerator();
            FoundGenerators.Register(generator);
            TestRecipe.LitTemplate = lit; TestRecipe.Applied = 0;
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>();
                view.TextureSize = 4;
                view.Show(new FoundKey(1, 900, Beach.GreveDuSoir), 0.5f);
                var renderer = go.GetComponent<SkinnedMeshRenderer>();
                Assert.That(renderer.sharedMesh.vertexCount, Is.EqualTo(4));
                Assert.That(renderer.sharedMesh.blendShapeCount, Is.EqualTo(0));
                Assert.That(view.Material.shader.name, Is.EqualTo("HDRP/Lit"));
                Assert.That(view.Material.GetTexture("_BaseColorMap"), Is.Not.Null);
                Assert.That(TestRecipe.Applied, Is.GreaterThan(0));
            }
            finally
            {
                FoundGenerators.Unregister(900);
                TestRecipe.LitTemplate = null;
                Object.DestroyImmediate(go); Object.DestroyImmediate(lit);
            }
        }

        // Plan 15, task 1: three seams (rest, layer mask, texture set).
        sealed class MaskLook : FoundLook
        {
            public MaterialRecipe RecipeToUse = MaskRecipe.Instance;
            public bool WithInner;
            public override MaterialRecipe Recipe => RecipeToUse;
            public override FoundTextureData Bake(int seed, int size)
            {
                var px = new Color32[size * size];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(200, 100, 50, 255);
                var relief = new byte[size * size];
                relief[0] = 7;
                return new FoundTextureData { Size = size, Albedo = px, WetAlbedo = px, Normal = px, Mask = px, Inner = WithInner ? px : null, Relief = relief };
            }
        }

        /// <summary>Two bytes per texel, follows the polish; records what the view hands it.</summary>
        sealed class MaskRecipe : MaterialRecipe
        {
            public static readonly MaskRecipe Instance = new MaskRecipe();
            public static Material LitTemplate;
            public static readonly System.Collections.Generic.List<float> Smoothnesses = new System.Collections.Generic.List<float>();
            public static readonly System.Collections.Generic.List<FoundTextureData> Bakeds = new System.Collections.Generic.List<FoundTextureData>();
            public static readonly System.Collections.Generic.List<int> DstLengths = new System.Collections.Generic.List<int>();
            public override TextureFormat LayerMaskFormat => TextureFormat.RG16;
            public override int LayerMaskBytes => 2;
            public override bool MaskFollowsPolish => true;
            public override Material Template(FoundMaterials materials) => LitTemplate;
            public override void Bind(Material material, FoundLook look, FoundTextureSet textures, Texture wetMask) { }
            public override void Apply(Material material, float smoothness) { }
            public override void WriteLayerMask(byte[] dst, byte[] wet, int maskSize, FoundTextureData baked, float smoothness)
            {
                Smoothnesses.Add(smoothness); Bakeds.Add(baked); DstLengths.Add(dst.Length);
                for (int i = 0; i < wet.Length; i++) { dst[2 * i] = wet[i]; dst[2 * i + 1] = (byte)Mathf.RoundToInt(smoothness * 255f); }
            }
            public static void Reset() { Smoothnesses.Clear(); Bakeds.Clear(); DstLengths.Clear(); }
        }

        [Test]
        public void RestOn_LiftsByTheShapesRestOffset()
        {
            var go = new GameObject("View");
            var lit = new Material(Shader.Find("HDRP/Lit"));
            var generator = new TetraGenerator { Rest = 0.031f };
            FoundGenerators.Register(generator);
            TestRecipe.LitTemplate = lit;
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>();
                view.TextureSize = 4;
                Assert.That(view.RestHeight, Is.EqualTo(0f), "zero until Ready");
                view.Show(new FoundKey(1, 900, Beach.GreveDuSoir), 0f);
                Assert.That(view.RestHeight, Is.EqualTo(0.031f).Within(1e-7f));
                var spot = new Vector3(1f, 2f, 3f);
                view.RestOn(spot);
                Assert.That(go.transform.position.y, Is.EqualTo(spot.y + 0.031f).Within(1e-6f));
            }
            finally
            {
                FoundGenerators.Unregister(900);
                TestRecipe.LitTemplate = null;
                Object.DestroyImmediate(go); Object.DestroyImmediate(lit);
            }
        }

        [Test]
        public void AStone_KeepsItsR8WetMask()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.Show(KeyA, 0.2f);
            var tex = view.LayerMaskTexture;
            Assert.That(tex.format, Is.EqualTo(TextureFormat.R8));
            int writesAtLanding = view.LayerMaskWrites;
            Assert.That(writesAtLanding, Is.EqualTo(1), "one write at landing");
            view.PaintWetDirection(Vector3.up, 0.6f);
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(writesAtLanding + 1));
            var expected = new byte[view.WetMaskSize * view.WetMaskSize];
            view.Wet.WriteR8(Time.time, expected);
            var actual = tex.GetRawTextureData<byte>().ToArray();
            Assert.That(actual.Length, Is.EqualTo(expected.Length));
            Assert.That(actual, Is.EqualTo(expected), "the wet weights, byte for byte");
            Assert.That(System.Array.Exists(actual, b => b > 0), Is.True, "something is wet");

            var dry = NewView("Dry");
            dry.Show(KeyA, 0.2f);
            int dryWrites = dry.LayerMaskWrites;
            dry.State.Smoothness = 0.9f;
            dry.Tick();
            Assert.That(dry.LayerMaskWrites, Is.EqualTo(dryWrites), "a stone's mask does not follow the polish");
        }

        [Test]
        public void ARecipeWithTwoBytes_GetsItsFormatAndItsWrites()
        {
            var go = new GameObject("View");
            var lit = new Material(Shader.Find("HDRP/Lit"));
            FoundGenerators.Register(new TetraGenerator { Look = new MaskLook() });
            MaskRecipe.LitTemplate = lit; MaskRecipe.Reset();
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>();
                view.TextureSize = 4;
                view.Show(new FoundKey(1, 900, Beach.GreveDuSoir), 0.25f);
                Assert.That(view.LayerMaskTexture.format, Is.EqualTo(TextureFormat.RG16));
                Assert.That(MaskRecipe.Smoothnesses.Count, Is.EqualTo(1), "one write at landing");
                Assert.That(MaskRecipe.Smoothnesses[0], Is.EqualTo(0.25f).Within(1e-6f));
                Assert.That(MaskRecipe.DstLengths[0], Is.EqualTo(view.WetMaskSize * view.WetMaskSize * 2));
                Assert.That(view.LayerMaskWrites, Is.EqualTo(1));

                view.State.Smoothness = 0.5f;
                view.Tick();
                Assert.That(MaskRecipe.Smoothnesses.Count, Is.EqualTo(2));
                Assert.That(MaskRecipe.Smoothnesses[1], Is.EqualTo(0.5f).Within(1e-6f));
                Assert.That(view.LayerMaskWrites, Is.EqualTo(2));

                view.Tick();
                Assert.That(MaskRecipe.Smoothnesses.Count, Is.EqualTo(2), "nothing moved: no write");
                view.State.Smoothness = 0.5f + 0.5f / 255f;   // under 1/255: no write
                view.Tick();
                Assert.That(MaskRecipe.Smoothnesses.Count, Is.EqualTo(2));
                Assert.That(view.LayerMaskWrites, Is.EqualTo(2));
            }
            finally
            {
                FoundGenerators.Unregister(900);
                MaskRecipe.LitTemplate = null; MaskRecipe.Reset();
                Object.DestroyImmediate(go); Object.DestroyImmediate(lit);
            }
        }

        [Test]
        public void Sharpen_RewritesTheLayerMask()
        {
            var go = new GameObject("View");
            var lit = new Material(Shader.Find("HDRP/Lit"));
            FoundGenerators.Register(new TetraGenerator { Look = new MaskLook() });
            MaskRecipe.LitTemplate = lit; MaskRecipe.Reset();
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>();
                view.TextureSize = 4;
                view.Show(new FoundKey(1, 900, Beach.GreveDuSoir), 0.4f);
                Assert.That(MaskRecipe.Bakeds.Count, Is.EqualTo(1));
                Assert.That(MaskRecipe.Bakeds[0].Size, Is.EqualTo(4));
                view.Sharpen(8);   // synchronous in EditMode: landed
                Assert.That(MaskRecipe.Bakeds.Count, Is.EqualTo(2), "the mask is rewritten after the sharper textures land");
                Assert.That(MaskRecipe.Bakeds[1].Size, Is.EqualTo(8));
                Assert.That(MaskRecipe.Bakeds[1].Relief.Length, Is.EqualTo(64));
                Assert.That(MaskRecipe.Bakeds[1].Relief[0], Is.EqualTo(7));
                Assert.That(MaskRecipe.Smoothnesses[1], Is.EqualTo(0.4f).Within(1e-6f), "from the current polish");
            }
            finally
            {
                FoundGenerators.Unregister(900);
                MaskRecipe.LitTemplate = null; MaskRecipe.Reset();
                Object.DestroyImmediate(go); Object.DestroyImmediate(lit);
            }
        }

        [Test]
        public void InnerMap_IsMadeAndDestroyedWithTheSet()
        {
            var with = new FoundTextureData { Size = 2, Albedo = new Color32[4], WetAlbedo = new Color32[4], Normal = new Color32[4], Mask = new Color32[4], Inner = new Color32[4], Relief = new byte[4] };
            var set = FoundTextureSet.From(with);
            Assert.That(set.Inner != null, Is.True);
            var inner = set.Inner;
            set.Destroy();
            Assert.That(inner == null, Is.True, "destroyed with the others");
            Assert.That(set.Inner == null, Is.True);

            var without = new FoundTextureData { Size = 2, Albedo = new Color32[4], WetAlbedo = new Color32[4], Normal = new Color32[4], Mask = new Color32[4] };
            var plain = FoundTextureSet.From(without);
            Assert.That(plain.Inner == null, Is.True, "a stone has none");
            plain.Destroy();
        }

        [Test]
        public void ADriftKey_Lands_ShowsItsTop_AndIsMadeFromTheStoneTemplateThroughTheDriftRecipe()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView("Drift");
            // HDRP's validation enables _NORMALMAP0 on any LayeredLit with a normal map, so a keyword proves nothing. A value it cannot
            // produce does: the view's material must be a copy of the stone template.
            Assert.That(asyncTemplate.HasProperty("_Metallic0"), Is.True, "the marker property exists");
            asyncTemplate.SetFloat("_Metallic0", 0.37f);
            foreach (var species in new[] { DriftSpecies.Driftwood, DriftSpecies.Cuttlebone, DriftSpecies.Feather, DriftSpecies.CrabMoult, DriftSpecies.MermaidsPurse })
            {
                FoundKey key = default; bool found = false;
                for (int seed = 1; seed < 400 && !found; seed++)
                {
                    key = new FoundKey(seed, FoundGenerators.CurrentDrift, Beach.GreveDuSoir);
                    found = DriftGeneratorV300.SpeciesFor(key) == species;
                }
                Assert.That(found, Is.True, "a seed for " + species);
                view.Show(key, 0f);
                Assert.That(view.Ready, Is.True, species.ToString());
                Assert.That(view.ShowsItsTop, Is.True, species + " " + view.Size);
                var m = view.Material;
                Assert.That(m.shader, Is.SameAs(asyncTemplate.shader), species + ": the stone template's shader");
                Assert.That(m.GetFloat("_Metallic0"), Is.EqualTo(0.37f).Within(1e-6f), species + ": a copy of the stone template, not a fresh material");
                foreach (var map in new[] { "_BaseColorMap0", "_BaseColorMap1", "_NormalMap0", "_MaskMap0", "_LayerMaskMap" })
                    Assert.That(m.GetTexture(map) != null, Is.True, species + ": the drift recipe bound " + map);
                view.State.Smoothness = 1f;
                view.Tick();
                Assert.That(m.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(DriftPalettes.Get(species).PolishedFloor).Within(1e-5f), species + ": the drift recipe's polish at smoothness 1");
            }
        }

        [Test]
        public void AGlassKey_Lands_AndKeepsAnR8WetMask()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView("Glass");
            Assert.That(asyncTemplate.HasProperty("_Metallic0"), Is.True, "the marker property exists");
            asyncTemplate.SetFloat("_Metallic0", 0.37f);
            glassTemplate.SetFloat("_Metallic0", 0.61f);
            var key = new FoundKey(12, FoundGenerators.CurrentGlass, Beach.GrandePlage);
            view.Show(key, 0.2f);
            Assert.That(view.Ready, Is.True);
            Assert.That(view.Look, Is.InstanceOf<GlassLook>());
            Assert.That(view.ShowsItsTop, Is.True, "held like a shell, its face to the eye");
            Assert.That(view.Material.GetFloat("_Metallic0"), Is.EqualTo(0.61f).Within(1e-6f), "a copy of the glass template, not the stone's");
            foreach (var map in new[] { "_BaseColorMap0", "_BaseColorMap1", "_NormalMap0", "_MaskMap0", "_LayerMaskMap" })
                Assert.That(view.Material.GetTexture(map) != null, Is.True, "the glass recipe bound " + map);
            var tex = view.LayerMaskTexture;
            Assert.That(tex.format, Is.EqualTo(TextureFormat.R8));
            int writes = view.LayerMaskWrites;
            view.State.Smoothness = 0.9f;
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(writes), "the mask does not follow the polish");
            Assert.That(view.Material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(Mathf.Lerp(0f, GlassRecipe.PolishedFloor, 0.9f)).Within(1e-5f), "the satin skin");
            view.PaintWetDirection(Vector3.up, 0.6f);
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(writes + 1), "wetting writes it");
        }

        [Test]
        public void AGlassKey_LandsOnTheGlassTemplate()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView("Glass");
            asyncTemplate.SetFloat("_Metallic0", 0.37f);
            glassTemplate.SetFloat("_Metallic0", 0.61f);
            view.Show(new FoundKey(12, FoundGenerators.CurrentGlass, Beach.GrandePlage), 0.2f);
            Assert.That(view.Material.GetFloat("_Metallic0"), Is.EqualTo(0.61f).Within(1e-6f), "the glass template");
            Assert.That(view.Material.GetFloat("_Thickness1"), Is.EqualTo(GlassRecipe.WetThickness), "the glass recipe's numbers");
            view.Show(KeyA, 0.2f);
            Assert.That(view.Material.GetFloat("_Metallic0"), Is.EqualTo(0.37f).Within(1e-6f), "a stone stays on the stone's");
            view.Show(new FoundKey(12, FoundGenerators.CurrentDrift, Beach.GreveDuSoir), 0.2f);
            Assert.That(view.Material.GetFloat("_Metallic0"), Is.EqualTo(0.37f).Within(1e-6f), "a drift thing stays on the stone's");
        }

        [Test]
        public void ShowsItsTop_IsTheShapes_AndFalseUntilReady()
        {
            FoundBakery.ForceSynchronous = false;
            var shellKey = new FoundKey(3, 100, Beach.GreveDuSoir);
            var view = NewView("Shell");
            view.Materials.Shell = asyncTemplate;
            var task = FoundBakery.Start(shellKey, 64);
            view.ShowAsync(shellKey, 0.3f, task);
            Assert.That(view.ShowsItsTop, Is.False, "nothing is shown yet");
            Finish(task);
            Assert.That(view.TryLand(true), Is.True);
            Assert.That(view.Failed, Is.False, "the shell bake failed");
            Assert.That(view.Ready, Is.True);
            Assert.That(view.ShowsItsTop, Is.True, "a shell " + view.Size + " " + view.Key + " " + ShellGeneratorV100.SpeciesFor(view.Key));

            FoundBakery.ForceSynchronous = true;
            var pebble = NewView("Pebble");
            pebble.Show(KeyA, 0.3f);
            Assert.That(pebble.ShowsItsTop, Is.False, "a pebble");

            view.Clear();
            Assert.That(view.ShowsItsTop, Is.False, "cleared");
        }

        // Plan 20, task 6: sparks on a licked pebble. Time.frameCount does not advance in EditMode: the view's own
        // counter varies the scatter and the seed per call, so a sweep of calls gives different sparks.
        static void Sweep(FoundView view, int calls)
        {
            for (int i = 0; i < calls; i++)
            {
                float a = i * 0.21f, b = 0.4f + (i % 7) * 0.35f;
                view.PaintWetDirection(new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)), 0.3f);
            }
        }

        [Test]
        public void ALick_WithStrength_LeavesAFewSparks_AndWithoutLeavesNone()
        {
            FoundBakery.ForceSynchronous = true;
            var spark = new Material(Shader.Find("HDRP/Unlit"));
            FoundView with = null, without = null;
            try
            {
                with = NewView("With");
                with.Materials.Spark = spark;
                with.Show(KeyA, 0f);
                with.SparkStrength = 1f;
                Sweep(with, 60);
                Assert.That(with.Sparks, Is.Not.Null);
                Assert.That(with.Sparks.Alive, Is.InRange(3, LickSparks.Max));

                without = NewView("Without");
                without.Materials.Spark = spark;
                without.Show(KeyA, 0f);
                Sweep(without, 60);
                Assert.That(without.Sparks == null || without.Sparks.Alive == 0, Is.True);
            }
            finally
            {
                foreach (var v in new[] { with, without }) if (v != null && v.Sparks != null) { var mf = v.Sparks.GetComponentInChildren<MeshFilter>(); if (mf != null) Object.DestroyImmediate(mf.sharedMesh); }
                Object.DestroyImmediate(spark);
            }
        }

        [Test]
        public void ALick_WithStrengthButNoSparkMaterial_LeavesNothingAndDoesNotThrow()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.Show(KeyA, 0f);
            view.SparkStrength = 1f;
            Assert.DoesNotThrow(() => Sweep(view, 20));
            Assert.That(view.Sparks, Is.Null);
        }

        [Test]
        public void Clear_TakesTheSparksAway()
        {
            FoundBakery.ForceSynchronous = true;
            var spark = new Material(Shader.Find("HDRP/Unlit"));
            FoundView view = null;
            try
            {
                view = NewView();
                view.Materials.Spark = spark;
                view.Show(KeyA, 0f);
                view.SparkStrength = 1f;
                Sweep(view, 60);
                Assume.That(view.Sparks.Alive, Is.GreaterThan(0));
                view.Clear();
                Assert.That(view.Sparks.Alive, Is.EqualTo(0));
                Assert.That(view.SparkStrength, Is.EqualTo(0f));
            }
            finally
            {
                if (view != null && view.Sparks != null) { var mf = view.Sparks.GetComponentInChildren<MeshFilter>(); if (mf != null) Object.DestroyImmediate(mf.sharedMesh); }
                Object.DestroyImmediate(spark);
            }
        }

        [Test]
        public void Sparks_FollowTheThing()
        {
            FoundBakery.ForceSynchronous = true;
            var spark = new Material(Shader.Find("HDRP/Unlit"));
            FoundView view = null;
            try
            {
                view = NewView();
                view.Materials.Spark = spark;
                view.Show(KeyA, 0f);
                view.SparkStrength = 1f;
                Sweep(view, 60);
                var child = view.Sparks.transform.Find("Sparks");
                Assert.That(child, Is.Not.Null);
                Assert.That(child.parent, Is.SameAs(view.transform));
                var before = child.TransformPoint(Vector3.zero);
                view.transform.position += new Vector3(1f, 2f, 3f);
                Assert.That(child.TransformPoint(Vector3.zero) - before, Is.EqualTo(new Vector3(1f, 2f, 3f)).Using(new Vector3EqualityComparer(1e-4f)));
            }
            finally
            {
                if (view != null && view.Sparks != null) { var mf = view.Sparks.GetComponentInChildren<MeshFilter>(); if (mf != null) Object.DestroyImmediate(mf.sharedMesh); }
                Object.DestroyImmediate(spark);
            }
        }

        // ---- plan 21, task 1: a stone that hides a quartz ring ----

        static FoundKey KeyHiding(PebbleReveal kind, Beach beach = Beach.CriqueAuMole)
        {
            var v4 = (PebbleGeneratorV4)FoundGenerators.Get(4);
            v4.Prepare();
            for (int seed = 1; seed < 20000; seed++)
            {
                var key = new FoundKey(seed, 4, beach);
                if (v4.RevealOf(key) == kind) return key;
            }
            Assert.Fail("no stone hiding " + kind + " on " + beach);
            return default;
        }

        /// <summary>The texel of a bake where its relief is highest (the middle of the ring), as an index into a size x size array.</summary>
        static int MiddleOfTheRing(FoundKey key, int size)
        {
            var baked = ((PebbleGeneratorV4)FoundGenerators.Get(4)).Build(key).Look.Bake(key.Seed, size);
            int best = 0;
            for (int i = 1; i < baked.Relief.Length; i++) if (baked.Relief[i] > baked.Relief[best]) best = i;
            Assert.That(baked.Relief[best], Is.GreaterThan(200), "the middle of the ring");
            return best;
        }

        static byte RedOf(FoundView view, int texel) => view.LayerMaskTexture.GetRawTextureData<byte>()[2 * texel];

        [Test]
        public void ARingStone_LandsOnTheRevealTemplate()
        {
            FoundBakery.ForceSynchronous = true;
            var key = KeyHiding(PebbleReveal.QuartzRing);
            var view = NewView();
            view.Show(key, 0.2f);
            Assert.That(view.Ready, Is.True);
            Assert.That(view.LayerMaskTexture.format, Is.EqualTo(TextureFormat.RG16), "two channels: the reveal and the wet");
            Assert.That(view.Material.GetTexture("_BaseColorMap1"), Is.Not.Null.And.Not.SameAs(view.Material.GetTexture("_BaseColorMap0")), "the inner layer is its own map");
            Assert.That(view.Material.GetFloat("_NormalScale1"), Is.EqualTo(RevealRecipe.InnerNormalScale).Within(1e-5f));
        }

        [Test]
        public void ARingStone_RewritesItsMaskAsItIsPolished()
        {
            FoundBakery.ForceSynchronous = true;
            var view = NewView();
            view.Show(KeyHiding(PebbleReveal.QuartzRing), 0.2f);
            Assert.That(view.LayerMaskWrites, Is.EqualTo(1), "one write at landing");
            view.State.Smoothness = 0.5f;
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(2));
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(2), "nothing moved: no write");
            view.State.Smoothness = 0.5f + 0.5f / 255f;
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(2), "under 1/255: no write");
            view.State.Smoothness = 0.7f;
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(3));
        }

        [Test]
        public void AKeptRingStone_ReopensAsItWasKept()
        {
            FoundBakery.ForceSynchronous = true;
            var key = KeyHiding(PebbleReveal.QuartzRing);
            int texel = MiddleOfTheRing(key, 256);
            var polished = NewView("Polished"); polished.TextureSize = 256;
            polished.ShowAsync(key, 0.9f);
            Assert.That(polished.Ready, Is.True);
            Assert.That(RedOf(polished, texel), Is.GreaterThan(200), "kept at 0.9: the ring shows");
            var rough = NewView("Rough"); rough.TextureSize = 256;
            rough.ShowAsync(key, 0.1f);
            Assert.That(RedOf(rough, texel), Is.EqualTo(0), "kept at 0.1: nothing shows yet");
        }

        [Test]
        public void Sharpen_RewritesTheRevealMask()
        {
            FoundBakery.ForceSynchronous = true;
            var key = KeyHiding(PebbleReveal.QuartzRing);
            int texel = MiddleOfTheRing(key, 256);
            var view = NewView(); view.TextureSize = 256;
            view.ShowAsync(key, 0.6f);
            int writes = view.LayerMaskWrites;
            int red = RedOf(view, texel);
            Assert.That(red, Is.GreaterThan(200));
            view.Sharpen(512);
            Assert.That(view.LayerMaskWrites, Is.EqualTo(writes + 1), "the mask is rewritten once the sharper reveal map has landed");
            Assert.That(RedOf(view, texel), Is.EqualTo(red).Within(2), "and agrees with the polish");
        }

        [Test]
        public void APlainV4Stone_KeepsItsR8WetMask()
        {
            FoundBakery.ForceSynchronous = true;
            var v4 = (PebbleGeneratorV4)FoundGenerators.Get(4);
            v4.Prepare();
            FoundKey key = default;
            for (int seed = 1; seed < 100; seed++)
            {
                key = new FoundKey(seed, 4, Beach.GreveDuSoir);
                if (v4.RevealOf(key) == PebbleReveal.None) break;
            }
            var view = NewView();
            view.Show(key, 0.2f);
            var tex = view.LayerMaskTexture;
            Assert.That(tex.format, Is.EqualTo(TextureFormat.R8));
            int writesAtLanding = view.LayerMaskWrites;
            Assert.That(writesAtLanding, Is.EqualTo(1), "one write at landing");
            view.PaintWetDirection(Vector3.up, 0.6f);
            view.Tick();
            Assert.That(view.LayerMaskWrites, Is.EqualTo(writesAtLanding + 1));
            var dry = NewView("Dry");
            dry.Show(key, 0.2f);
            int dryWrites = dry.LayerMaskWrites;
            dry.State.Smoothness = 0.9f;
            dry.Tick();
            Assert.That(dry.LayerMaskWrites, Is.EqualTo(dryWrites), "a plain stone's mask does not follow the polish");
        }

        // ---- plan 21, task 3: a hole worn right through ----

        [Test]
        public void APiercedStone_Lands_WithItsBlendShape()
        {
            FoundBakery.ForceSynchronous = true;
            var key = KeyHiding(PebbleReveal.Hole);
            var plain = new PebbleGeneratorV3(PebbleShapeLibrary.Load()).Build(new FoundKey(key.Seed, 3, key.Beach)).Shape;
            var view = NewView();
            view.Show(key, 0.3f);
            Assert.That(view.Ready, Is.True);
            var mesh = MeshOf(view);
            Assert.That(mesh.vertexCount, Is.EqualTo(plain.Vertices.Length + 3 * (PebblePierce.Segments + 1)));
            Assert.That(mesh.blendShapeCount, Is.EqualTo(1));
            Assert.That(view.GetComponent<SkinnedMeshRenderer>().GetBlendShapeWeight(0), Is.EqualTo(30f).Within(1e-3f));
            Assert.That(view.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(mesh));
            Assert.That(view.Size, Is.EqualTo(plain.Size));
            Assert.That(view.Look, Is.TypeOf<RevealLook>());
            Assert.That(((RevealLook)view.Look).Kind, Is.EqualTo(PebbleReveal.Hole));
        }

        [Test]
        public void TheThumb_StillFindsTheSkin()
        {
            FoundBakery.ForceSynchronous = true;
            var key = KeyHiding(PebbleReveal.Hole);
            var plain = new PebbleGeneratorV3(PebbleShapeLibrary.Load()).Build(new FoundKey(key.Seed, 3, key.Beach)).Shape;
            var view = NewView();
            view.Show(key, 0f);
            foreach (bool top in new[] { true, false })
            {
                var p = view.SurfacePoint(top ? Vector3.up : Vector3.down);
                float radius = new Vector2(p.x, p.z).magnitude;
                float skin = PebblePierce.SurfaceHeight(plain, radius, top);
                Assert.That((top ? p.y : -p.y), Is.GreaterThan(0f), "the right side, top " + top);
                Assert.That(Mathf.Abs(p.y), Is.GreaterThanOrEqualTo(0.8f * skin), "a point of the skin, not of the tube: top " + top + " radius " + radius);
            }
        }

        [Test]
        public void AView_ShownAPlainStoneAfterAPiercedOne_KeepsNothingOfIt()
        {
            FoundBakery.ForceSynchronous = true;
            var v4 = (PebbleGeneratorV4)FoundGenerators.Get(4);
            v4.Prepare();
            FoundKey plainKey = default;
            for (int seed = 1; seed < 100; seed++)
            {
                plainKey = new FoundKey(seed, 4, Beach.GreveDuSoir);
                if (v4.RevealOf(plainKey) == PebbleReveal.None) break;
            }
            var plain = v4.Build(plainKey).Shape;
            var view = NewView();
            asyncTemplate.SetFloat("_AlphaCutoff", 0f);
            view.Show(KeyHiding(PebbleReveal.Hole), 1f);
            Assert.That(view.Material.GetFloat("_AlphaCutoff"), Is.GreaterThanOrEqualTo(0.99f), "a polished hole is open");
            Assert.That(asyncTemplate.GetFloat("_AlphaCutoff"), Is.EqualTo(0f), "the template is not the view's material");
            view.Show(plainKey, 0.2f);
            Assert.That(MeshOf(view).vertexCount, Is.EqualTo(plain.Vertices.Length));
            Assert.That(MeshOf(view).blendShapeCount, Is.EqualTo(1));
            Assert.That(view.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(MeshOf(view)));
            Assert.That(view.Look, Is.TypeOf<PebbleLook>());
            Assert.That(view.Material.GetFloat("_AlphaCutoff"), Is.EqualTo(0f));
        }
    }
}
