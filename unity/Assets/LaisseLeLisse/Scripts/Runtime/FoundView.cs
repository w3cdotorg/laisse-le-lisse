using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// Puts a found thing on screen: its mesh (with the Smooth blend shape when it has one), the textures its look
    /// bakes on a copy of the template its look's recipe names, smoothness applied to the morph and the material
    /// every frame, wetness drying in real time. It knows no material property and no kind of thing.
    /// </summary>
    public sealed class FoundView : MonoBehaviour
    {
        public FoundMaterials Materials;
        public int TextureSize = 1024;
        public int WetMaskSize = 256;
        /// <summary>0..1, set by the session when a lick starts (the beach's plankton): above 0, a lick leaves sparks (plan 20).</summary>
        public float SparkStrength;
        /// <summary>Where the sparks' quads look; copied to the sparks when they are made. Null: Camera.main.</summary>
        public Transform SparkEye;
        /// <summary>The sparks on this thing: null until a lick first needs them.</summary>
        public LickSparks Sparks { get; private set; }
        int sparkCalls;   // varies the scatter and the seed per call (Time.frameCount does not advance in EditMode)

        public FoundState State = new FoundState();
        public WetMask Wet;
        SurfaceMap surface;
        /// <summary>The synchronous path: the bake time. The threaded path: the landing time on the main thread (the bake ran on a worker).</summary>
        public float LastBakeMs;
        public FoundKey Key => State.Key;
        /// <summary>The material this view updates every frame; renderers must keep this exact object (no renderer.material clones).</summary>
        public Material Material => material;
        /// <summary>The look of what is shown (tests and the workbench read it); null until a model is shown.</summary>
        internal FoundLook Look => look;

        SkinnedMeshRenderer renderer_;
        MeshCollider collider_;
        Material material;
        FoundLook look;
        MaterialRecipe recipe;
        bool hasSmoothShape;
        FoundTextureSet textures;
        Texture2D wetTexture;
        byte[] wetBytes;
        byte[] layerBytes;       // what the recipe writes from the wet weights: wetBytes.Length x LayerMaskBytes
        FoundTextureData baked;  // Size and Relief of the landed bake only: the colour arrays are megabytes and are not kept
        float writtenSmoothness; // the polish the layer mask was last written for
        float restHeight;
        bool wasWet;
        Vector3 size;
        bool showsItsTop;
        int shownSize;   // the texture size on the material now (TextureSize says it, but a Sharpen moves TextureSize first)

        // Threaded landing. The pending task itself is the request's token: Clear (hence Show, ShowModel, ShowAsync and
        // OnDestroy) nulls these fields, and TryLand only ever lands the task a field holds, so a result that arrives
        // for a superseded request finds no field pointing at it and is never touched.
        Task<FoundBake> firstTask;
        Task<FoundTextureData> sharpenTask;
        bool hasRest;
        Vector3 restSpot;
        Space restSpace;

        /// <summary>A landing (mesh, four textures, collider) costs about 14 ms in the Editor, measured 2026-11-10; the player is to be measured.</summary>
        public const int MaxLandingsPerFrame = 1;
        static LandingBudget budget = new LandingBudget(MaxLandingsPerFrame);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => budget = new LandingBudget(MaxLandingsPerFrame);

        /// <summary>
        /// The budget is static and EditMode never advances Time.frameCount: a test that calls TryLand() without
        /// ignoreBudget, or runs Update, must reset it first.
        /// </summary>
        internal static void ResetLandingBudget() => budget = new LandingBudget(MaxLandingsPerFrame);

        /// <summary>A mesh is shown and no first bake is pending.</summary>
        public bool Ready => material != null && firstTask == null;
        /// <summary>Its bake threw: nothing is shown; logged once.</summary>
        public bool Failed { get; private set; }
        /// <summary>Of the shown shape; zero until Ready.</summary>
        public Vector3 Size => size;
        /// <summary>Of the shown shape: in the hand, its top is turned toward the eye (a shell). False until Ready.</summary>
        public bool ShowsItsTop => showsItsTop;
        /// <summary>The shown shape's RestOffset: how far above its spot the thing is lifted to lie on it; zero until Ready.</summary>
        public float RestHeight => Ready ? restHeight : 0f;
        /// <summary>Uploads of the layer mask so far (a landing, a change of the wet mask, a move of the polish); for tests.</summary>
        internal int LayerMaskWrites { get; private set; }
        /// <summary>The texture the recipe writes its layer mask into; for tests.</summary>
        internal Texture2D LayerMaskTexture => wetTexture;
        /// <summary>
        /// After a first bake landed (not after a Sharpen). When <see cref="FoundBakery.Synchronous"/> it fires inside
        /// <see cref="ShowAsync"/>: subscribe before the call, or check <see cref="Ready"/> after it.
        /// </summary>
        public event Action<FoundView> Landed;

        /// <summary>The task a landing waits for, null when none (tests wait on it).</summary>
        internal Task PendingTask => firstTask != null ? (Task)firstTask : sharpenTask;

        public void Show(FoundKey key, float smoothness) => ShowModel(key, FoundGenerators.Get(key.Version).Build(key), smoothness);

        /// <summary>Show a model built elsewhere (the workbench forces families this way).</summary>
        public void ShowModel(FoundKey key, FoundModel model, float smoothness)
        {
            Clear();
            State = new FoundState { Key = key, Smoothness = Mathf.Clamp01(smoothness) };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var data = model.Look.Bake(key.Seed, TextureSize);
            Present(model, data);
            shownSize = TextureSize;
            LastBakeMs = sw.ElapsedMilliseconds;
        }

        /// <summary>
        /// Sets the key and smoothness at once and clears what was shown; the mesh, collider and material come when the
        /// bake lands (<see cref="TryLand"/>, called by Update under the budget). null: starts a bake at TextureSize.
        /// A bake still running for an earlier request is dropped when it finishes. When <see cref="FoundBakery.Synchronous"/>
        /// it has landed before this returns.
        /// </summary>
        public void ShowAsync(FoundKey key, float smoothness, Task<FoundBake> bake = null)
        {
            Clear();
            State = new FoundState { Key = key, Smoothness = Mathf.Clamp01(smoothness) };
            firstTask = bake ?? FoundBakery.Start(key, TextureSize);
            if (FoundBakery.Synchronous)
            {
                // The synchronous contract holds whatever task is passed: a bake runs on the pool and needs nothing from this thread.
                try { firstTask.Wait(); } catch (AggregateException) { }   // a failure is read by TryLand
                TryLand(true);
            }
        }

        /// <summary>
        /// The same thing, sharper: only the textures are baked again; mesh, collider, wet mask, smoothness and glow
        /// stay, and the old textures stay until the new ones land. Before Ready it only changes the size (the pending
        /// first bake is replaced by one at the new size). The current size does nothing.
        /// </summary>
        public void Sharpen(int textureSize)
        {
            if (textureSize == TextureSize) return;
            TextureSize = textureSize;
            if (firstTask != null)
            {
                Observe(firstTask);
                firstTask = FoundBakery.Start(Key, textureSize);
                if (FoundBakery.Synchronous) TryLand(true);
                return;
            }
            if (material == null) return;   // nothing shown (never shown, cleared, or failed)
            Observe(sharpenTask);
            sharpenTask = FoundBakery.StartTextures(look, Key.Seed, textureSize);
            if (FoundBakery.Synchronous) TryLand(true);
        }

        /// <summary>
        /// Lies on that spot, lifted by <see cref="RestHeight"/> along that space's y (Space.Self: in its parent's
        /// space, a slot of the lining). When Ready it places and lifts at once; before that it stands on the unlifted
        /// spot at once (so a layout sees the tide before it lands) and lifts when it lands. A new request (ShowAsync, Show,
        /// ShowModel, Clear) forgets the spot: call RestOn after ShowAsync, not before.
        /// </summary>
        public void RestOn(Vector3 spot, Space space = Space.World)
        {
            hasRest = true; restSpot = spot; restSpace = space;
            ApplyRest(Ready);
        }

        void ApplyRest(bool lift)
        {
            var lifted = lift ? restSpot + Vector3.up * restHeight : restSpot;
            if (restSpace == Space.Self) transform.localPosition = lifted; else transform.position = lifted;
        }

        /// <summary>
        /// Main thread. Lands a finished bake if there is one (a first bake, else a sharper set of textures), true when
        /// it did something. Update calls it under the landing budget; a failed bake costs no budget.
        /// </summary>
        public bool TryLand(bool ignoreBudget = false)
        {
            if (this == null) return false;   // destroyed (EditMode does not call OnDestroy on a plain component): nothing to land on
            if (firstTask != null)
            {
                var task = firstTask;
                if (!task.IsCompleted) return false;
                if (task.Status != TaskStatus.RanToCompletion)
                {
                    firstTask = null;
                    Failed = true;
                    Debug.LogError("FoundView: the bake of " + Key + " failed: " + Describe(task));
                    return true;
                }
                if (!ignoreBudget && !budget.Take(Time.frameCount)) return false;
                firstTask = null;
                var bake = task.Result;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    Present(bake.Model, bake.Textures);
                }
                catch (Exception e)
                {
                    // Never half built: nothing shown, and the waiters are told it is over.
                    var key = Key;
                    Clear();
                    Failed = true;
                    Debug.LogError("FoundView: the bake of " + key + " failed: " + e.Message);
                    return true;
                }
                TextureSize = shownSize = bake.TextureSize;
                LastBakeMs = sw.ElapsedMilliseconds;
                if (hasRest) ApplyRest(true);
                Landed?.Invoke(this);
                return true;
            }
            if (sharpenTask != null)
            {
                var task = sharpenTask;
                if (!task.IsCompleted) return false;
                if (task.Status != TaskStatus.RanToCompletion)
                {
                    sharpenTask = null;   // the old textures stay: the thing is still shown
                    TextureSize = shownSize;   // so the same Sharpen can be tried again
                    Debug.LogError("FoundView: the sharper bake of " + Key + " failed: " + Describe(task));
                    return true;
                }
                if (!ignoreBudget && !budget.Take(Time.frameCount)) return false;
                sharpenTask = null;
                var old = textures;
                var oldBaked = baked;
                FoundTextureSet fresh = null;
                try
                {
                    fresh = FoundTextureSet.From(task.Result);
                    textures = fresh;
                    baked = Reduce(task.Result);
                    BindMaterial();   // the new textures are on the material before the old ones are destroyed
                    WriteLayerMask();   // from the current wet weights and polish, with the new bake
                }
                catch (Exception e)
                {
                    textures = old; baked = oldBaked; fresh?.Destroy();
                    TextureSize = shownSize;
                    try { BindMaterial(); } catch (Exception) { }
                    Debug.LogError("FoundView: the sharper bake of " + Key + " failed: " + e.Message);
                    return true;
                }
                old?.Destroy();
                shownSize = TextureSize;
                return true;
            }
            return false;
        }

        /// <summary>A dropped task that faulted must not raise UnobservedTaskException later. Reads only the exception: touches no Unity object.</summary>
        internal static void Observe(Task task)
        {
            if (task == null) return;
            task.ContinueWith(t => { var ignored = t.Exception; }, TaskContinuationOptions.ExecuteSynchronously);
        }

        static string Describe(Task task)
        {
            var e = task.Exception;
            if (e == null) return "cancelled";
            return e.GetBaseException().Message;
        }

        /// <summary>Main thread: makes the mesh, collider, textures and material of a bake. The view is clear and has its State.</summary>
        void Present(FoundModel model, FoundTextureData data)
        {
            Wet = new WetMask(WetMaskSize);
            var mesh = model.Shape.ToMesh();
            surface = new SurfaceMap(mesh);
            look = model.Look;
            recipe = look.Recipe;
            hasSmoothShape = mesh.blendShapeCount > 0;
            size = model.Shape.Size;
            showsItsTop = model.Shape.ShowsItsTop;
            restHeight = model.Shape.RestOffset;
            textures = FoundTextureSet.From(data);
            baked = Reduce(data);

            wetBytes = new byte[WetMaskSize * WetMaskSize];
            layerBytes = new byte[wetBytes.Length * recipe.LayerMaskBytes];
            wetTexture = new Texture2D(WetMaskSize, WetMaskSize, recipe.LayerMaskFormat, false, true) { name = "PebbleWet", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            WriteLayerMask();

            material = new Material(recipe.Template(Materials)) { name = "Pebble_" + State.Key };
            BindMaterial();

            renderer_ = gameObject.GetComponent<SkinnedMeshRenderer>();
            if (renderer_ == null) renderer_ = gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer_.sharedMesh = mesh;
            renderer_.sharedMaterial = material;
            renderer_.localBounds = mesh.bounds;
            renderer_.updateWhenOffscreen = true;

            collider_ = gameObject.GetComponent<MeshCollider>();
            if (collider_ == null) collider_ = gameObject.AddComponent<MeshCollider>();
            collider_.sharedMesh = mesh;

            ApplySmoothness();
        }

        /// <summary>Only what a recipe may read back later (Size, Relief): a reference to the baked relief, not a copy; the colour arrays are left to be collected.</summary>
        static FoundTextureData Reduce(FoundTextureData data) => new FoundTextureData { Size = data.Size, Relief = data.Relief };

        /// <summary>The recipe turns the wet weights (and the polish) into the layer mask; uploads it.</summary>
        void WriteLayerMask()
        {
            recipe.WriteLayerMask(layerBytes, wetBytes, WetMaskSize, baked, State.Smoothness);
            wetTexture.SetPixelData(layerBytes, 0);
            wetTexture.Apply(false, false);
            writtenSmoothness = State.Smoothness;
            LayerMaskWrites++;
        }

        void BindMaterial()
        {
            recipe.Bind(material, look, textures, wetTexture);   // textures first: the keywords HDRP validates depend on them
            HDMaterial.ValidateMaterial(material);
            WritesMotionVectors.Enable(material);   // after validation, which turns the pass off: the held pebble moves with the hand (TAA trail, 2026-11-06)
        }

        /// <summary>Hover glow (HDR emissive, hundreds at 11 EV); black to clear. Writes to the view's own material.</summary>
        public void SetGlow(Color emissive)
        {
            if (material == null) return;
            material.SetColor("_EmissiveColor", emissive);
            material.SetFloat("_EmissiveExposureWeight", 1f);
        }

        /// <summary>Wet a cap of the pebble around a pebble-local direction (the tongue's contact), mapped to the texture through the mesh.</summary>
        public void PaintWetDirection(Vector3 localDir, float radiusRadians)
        {
            if (Wet == null) return;
            Wet.PaintDirection(surface != null ? surface.TextureDirection(localDir) : localDir, radiusRadians, Time.time);
            if (SparkStrength > 0f && surface != null) AddSpark(localDir);
        }

        /// <summary>A spark where the tongue is, scattered a little so that they do not line up. Add keeps them spaced and few.</summary>
        void AddSpark(Vector3 localDir)
        {
            var sparks = EnsureSparks();
            if (sparks == null) return;
            int variation = unchecked(Time.frameCount * 73856093) ^ sparkCalls++;
            int seed = unchecked(Key.Seed * 31 + (int)LickSparks.Hash(variation));
            uint h1 = LickSparks.Hash(seed), h2 = LickSparks.Hash(seed + 1), h3 = LickSparks.Hash(seed + 2), h4 = LickSparks.Hash(seed + 3);
            var axis = new Vector3(LickSparks.Unit(h1) * 2f - 1f, LickSparks.Unit(h2) * 2f - 1f, LickSparks.Unit(h3) * 2f - 1f);
            if (axis.sqrMagnitude < 1e-6f) axis = Vector3.up;
            var scattered = Quaternion.AngleAxis(LickSparks.Unit(h4) * 0.25f * Mathf.Rad2Deg, axis.normalized) * localDir.normalized;
            var p = surface.LocalPointToward(scattered);
            sparks.Add(p, p, Time.time, seed);   // the point seen from the centre is the outward direction of a pebble
        }

        LickSparks EnsureSparks()
        {
            if (Materials == null || Materials.Spark == null) return null;
            if (Sparks == null) { Sparks = gameObject.GetComponent<LickSparks>(); if (Sparks == null) Sparks = gameObject.AddComponent<LickSparks>(); }
            Sparks.Material = Materials.Spark;
            if (SparkEye != null) Sparks.Eye = SparkEye;
            Sparks.Ensure();
            return Sparks;
        }

        /// <summary>The point of the stone (world) seen from its centre along worldDir: where a finger meets it (plan 10).</summary>
        public Vector3 SurfacePoint(Vector3 worldDir)
        {
            if (surface == null) return transform.position;
            return transform.TransformPoint(surface.LocalPointToward(transform.InverseTransformDirection(worldDir)));
        }

        /// <summary>
        /// The whole face that looks toward worldDir, heights along worldUp from the thing's origin, depths toward worldDir, in metres
        /// (see <see cref="SurfaceMap.Profile"/>; plan 27: what a tongue reads each frame of a lick). False when nothing is shown.
        /// </summary>
        public bool FaceProfile(Vector3 worldDir, Vector3 worldUp, float step, float halfWidth, System.Span<float> depths, System.Span<bool> met, out float foot, out float head)
        {
            foot = float.NaN; head = float.NaN;
            float scale = transform.lossyScale.x;
            if (surface == null || scale <= 0f)
            {
                for (int i = 0; i < met.Length; i++) met[i] = false;
                return false;
            }
            bool any = surface.Profile(transform.InverseTransformDirection(worldDir), transform.InverseTransformDirection(worldUp), step / scale, halfWidth / scale, depths, met, out foot, out head);
            if (!any) return false;
            foot *= scale; head *= scale;
            for (int i = 0; i < depths.Length && i < met.Length; i++) if (met[i]) depths[i] *= scale;
            return true;
        }

        /// <summary>The same, the line along worldDir passing through the centre moved by worldOffset (a thumb holding a shell low on its face, plan 15).</summary>
        public Vector3 SurfacePoint(Vector3 worldDir, Vector3 worldOffset)
        {
            if (surface == null) return transform.position;
            return transform.TransformPoint(surface.LocalPointToward(transform.InverseTransformDirection(worldDir), transform.InverseTransformVector(worldOffset)));
        }

        public void Clear()
        {
            if (Sparks != null) Sparks.Clear();
            SparkStrength = 0f; sparkCalls = 0;
            if (renderer_ != null && renderer_.sharedMesh != null) Release(renderer_.sharedMesh);
            if (renderer_ != null) renderer_.sharedMesh = null;
            if (collider_ != null) collider_.sharedMesh = null;
            if (material != null) Release(material);
            if (wetTexture != null) Release(wetTexture);
            textures?.Destroy();
            material = null; wetTexture = null; textures = null; baked = null; layerBytes = null; wetBytes = null; restHeight = 0f; look = null; recipe = null; Wet = null; surface = null; wasWet = false;
            Observe(firstTask); Observe(sharpenTask);
            firstTask = null; sharpenTask = null; Failed = false; hasRest = false; size = Vector3.zero; showsItsTop = false;   // a request still running is dropped
        }

        void Update() => Tick();

        /// <summary>One frame of the view (Update); tests call it, EditMode never runs Update.</summary>
        internal void Tick()
        {
            if (Sparks != null && Sparks.enabled) Sparks.Tick(Time.time, transform.InverseTransformPoint(Sparks.EyeWorld()));
            if (firstTask != null || sharpenTask != null) TryLand();
            if (material == null) return;
            ApplySmoothness();
            bool wet = Wet.AnyWet(Time.time);
            bool wetChanged = wet || wasWet;
            if (wetChanged) Wet.WriteR8(Time.time, wetBytes);
            if (wetChanged || (recipe.MaskFollowsPolish && Mathf.Abs(State.Smoothness - writtenSmoothness) > 1f / 255f)) WriteLayerMask();
            wasWet = wet;
        }

        void ApplySmoothness()
        {
            float s = State.Smoothness;
            if (hasSmoothShape) renderer_.SetBlendShapeWeight(0, 100f * s);
            recipe.Apply(material, s);
        }

        void OnDestroy() => Clear();

        static void Release(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
