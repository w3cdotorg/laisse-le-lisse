using System;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FoundBakeryTests
    {
        [TearDown] public void TearDown() => FoundBakery.ForceSynchronous = null;

        static void Finish(Task t)
        {
            try { t.Wait(20000); } catch (AggregateException) { }
            Assert.That(t.IsCompleted, Is.True, "the task finished within the timeout");
        }

        static void AssertEqual<T>(T[] a, T[] b, string what)
        {
            Assert.That(a, Is.Not.Null, what); Assert.That(b, Is.Not.Null, what);
            Assert.That(a.Length, Is.EqualTo(b.Length), what + " length");
            for (int i = 0; i < a.Length; i++)
                if (!a[i].Equals(b[i])) Assert.Fail(what + " differs at " + i);
        }

        [Test]
        public void Bake_OnAWorker_EqualsTheMainThread()
        {
            var key = new FoundKey(42, 3, Beach.CriqueAuMole);
            FoundBakery.ForceSynchronous = true;
            var main = FoundBakery.Bake(key, 64);
            FoundBakery.ForceSynchronous = false;
            var task = FoundBakery.Start(key, 64);
            Finish(task);
            Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            var worker = task.Result;
            Assert.That(worker.Key, Is.EqualTo(key));
            Assert.That(worker.TextureSize, Is.EqualTo(64));
            AssertEqual(worker.Model.Shape.Vertices, main.Model.Shape.Vertices, "vertices");
            AssertEqual(worker.Model.Shape.Normals, main.Model.Shape.Normals, "normals");
            AssertEqual(worker.Model.Shape.Uv, main.Model.Shape.Uv, "uv");
            AssertEqual(worker.Model.Shape.Triangles, main.Model.Shape.Triangles, "triangles");
            AssertEqual(worker.Model.Shape.SmoothDeltaVertices, main.Model.Shape.SmoothDeltaVertices, "delta vertices");
            AssertEqual(worker.Model.Shape.SmoothDeltaNormals, main.Model.Shape.SmoothDeltaNormals, "delta normals");
            Assert.That(worker.Textures.Size, Is.EqualTo(main.Textures.Size));
            AssertEqual(worker.Textures.Albedo, main.Textures.Albedo, "albedo");
            AssertEqual(worker.Textures.WetAlbedo, main.Textures.WetAlbedo, "wet albedo");
            AssertEqual(worker.Textures.Normal, main.Textures.Normal, "normal");
            AssertEqual(worker.Textures.Mask, main.Textures.Mask, "mask");
        }

        [Test]
        public void Start_AnUnknownVersion_FaultsTheTask()
        {
            FoundBakery.ForceSynchronous = false;
            Task<FoundBake> task = null;
            Assert.DoesNotThrow(() => task = FoundBakery.Start(new FoundKey(1, 99, Beach.GreveDuSoir), 64));
            Finish(task);
            Assert.That(task.IsFaulted, Is.True);
        }

        [Test]
        public void Start_WhenSynchronous_IsAlreadyComplete()
        {
            FoundBakery.ForceSynchronous = true;
            var task = FoundBakery.Start(new FoundKey(7, 3, Beach.GreveDuSoir), 64);
            Assert.That(task.IsCompleted, Is.True);
            Assert.That(task.Result.Model.Shape.Vertices.Length, Is.GreaterThan(0));
            var bad = FoundBakery.Start(new FoundKey(7, 99, Beach.GreveDuSoir), 64);
            Assert.That(bad.IsFaulted, Is.True, "a synchronous failure is a faulted task too, not a throw");
            _ = bad.Exception;   // observed here: an unobserved one would fire UnobservedTaskException in a later test
        }

        [Test]
        public void StartTextures_OnAWorker_EqualsTheMainThread()
        {
            var look = FoundGenerators.Get(3).Build(new FoundKey(5, 3, Beach.GreveDuSoir)).Look;
            FoundBakery.ForceSynchronous = false;
            var task = FoundBakery.StartTextures(look, 5, 32);
            Finish(task);
            AssertEqual(task.Result.Albedo, look.Bake(5, 32).Albedo, "albedo");
        }

        [Test]
        public void Synchronous_FollowsForceThenPlayMode()
        {
            FoundBakery.ForceSynchronous = null;
            Assert.That(FoundBakery.Synchronous, Is.EqualTo(!Application.isPlaying));
            FoundBakery.ForceSynchronous = false;
            Assert.That(FoundBakery.Synchronous, Is.False);
            FoundBakery.ForceSynchronous = true;
            Assert.That(FoundBakery.Synchronous, Is.True);
        }

        sealed class SlowGenerator : IFoundGenerator
        {
            public int Version => 43; public FoundKind Kind => FoundKind.Pebble;
            public int Running, Peak;
            public void Prepare() => FoundGenerators.Get(3).Prepare();   // Build borrows generator 3
            public FoundModel Build(FoundKey key)
            {
                int now = System.Threading.Interlocked.Increment(ref Running);
                int peak; while (now > (peak = System.Threading.Volatile.Read(ref Peak)) && System.Threading.Interlocked.CompareExchange(ref Peak, now, peak) != peak) { }
                System.Threading.Thread.Sleep(30);
                try { return FoundGenerators.Get(3).Build(new FoundKey(key.Seed, 3, key.Beach)); }
                finally { System.Threading.Interlocked.Decrement(ref Running); }
            }
        }

        [Test]
        public void Start_NeverRunsMoreThanMaxWorkersAtOnce()
        {
            var gen = new SlowGenerator();
            FoundGenerators.Register(gen);
            FoundBakery.ForceSynchronous = false;
            try
            {
                var tasks = new System.Collections.Generic.List<System.Threading.Tasks.Task<FoundBake>>();
                for (int i = 0; i < 12; i++) tasks.Add(FoundBakery.Start(new FoundKey(100 + i, 43, Beach.GreveDuSoir), 32));
                Assert.That(System.Threading.Tasks.Task.WaitAll(tasks.ToArray(), 60000), Is.True, "all twelve finish");
                Assert.That(tasks.TrueForAll(t => t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion), Is.True);
                Assert.That(gen.Peak, Is.LessThanOrEqualTo(FoundBakery.MaxWorkers));
                Assert.That(gen.Peak, Is.GreaterThanOrEqualTo(1));
            }
            finally { FoundBakery.ForceSynchronous = null; FoundGenerators.Unregister(43); }
        }

        [Test]
        public void MaxWorkers_LeavesTwoCoresToTheMainAndRenderThreads()
        {
            Assert.That(FoundBakery.MaxWorkers, Is.InRange(1, 6));
        }

        [Test]
        public void ResetStatics_ClearsTheForcedMode()
        {
            FoundBakery.ForceSynchronous = false;
            FoundBakery.ResetStatics();
            Assert.That(FoundBakery.ForceSynchronous, Is.Null, "a play session never inherits an aborted test's mode");
        }
    }
}
