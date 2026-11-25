using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>What a worker hands back: the model and the baked texel arrays, pure data, no Unity object.</summary>
    public sealed class FoundBake
    {
        public FoundKey Key;
        public int TextureSize;
        public FoundModel Model;
        public FoundTextureData Textures;
    }

    /// <summary>
    /// Runs a generator and a texture bake on the thread pool (plan 14: a tide of 24 pebbles blocked the main thread
    /// for 3.3 s). Nothing here creates a UnityEngine.Object: a <see cref="FoundView"/> lands the result on the main
    /// thread. Outside play mode (tests, builders, the workbench in the Editor) everything runs synchronously.
    /// </summary>
    public static class FoundBakery
    {
        /// <summary>
        /// At most this many bakes run at once, models and textures alike; the others wait their turn in request order. A tide of
        /// 24 bakes on every core starved the main and render threads: the fade out took 1130 ms for 600 (Editor, 8 cores,
        /// 2026-11-10). Two cores stay free for them (value measured 2026-11-10, see the plan 14 task 5 report).
        /// </summary>
        public static readonly int MaxWorkers = Mathf.Clamp(Environment.ProcessorCount - 2, 1, 6);

        static readonly TaskScheduler Scheduler = new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, MaxWorkers).ConcurrentScheduler;

        static Task<T> Run<T>(Func<T> work) => Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, Scheduler);

        /// <summary>null: synchronous outside play mode, threaded in play mode.</summary>
        public static bool? ForceSynchronous;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics() => ForceSynchronous = null;

        public static bool Synchronous => ForceSynchronous ?? !Application.isPlaying;

        /// <summary>Pure once the generator is prepared: any thread.</summary>
        public static FoundBake Bake(FoundKey key, int textureSize)
        {
            var model = FoundGenerators.Get(key.Version).Build(key);
            return new FoundBake { Key = key, TextureSize = textureSize, Model = model, Textures = model.Look.Bake(key.Seed, textureSize) };
        }

        /// <summary>
        /// Main thread: prepares the generator (it loads Resources), then bakes on a worker, or at once when
        /// <see cref="Synchronous"/>. Never throws: any failure, an unknown version included, is a faulted task.
        /// </summary>
        public static Task<FoundBake> Start(FoundKey key, int textureSize)
        {
            try
            {
                FoundGenerators.Get(key.Version).Prepare();
                if (Synchronous) return Task.FromResult(Bake(key, textureSize));
                return Run(() => Bake(key, textureSize));
            }
            catch (Exception e)
            {
                return Task.FromException<FoundBake>(e);
            }
        }

        /// <summary>Only the textures of a look, for a sharper bake of a thing already shown. Never throws.</summary>
        public static Task<FoundTextureData> StartTextures(FoundLook look, int seed, int size)
        {
            try
            {
                if (Synchronous) return Task.FromResult(look.Bake(seed, size));
                return Run(() => look.Bake(seed, size));
            }
            catch (Exception e)
            {
                return Task.FromException<FoundTextureData>(e);
            }
        }
    }
}
