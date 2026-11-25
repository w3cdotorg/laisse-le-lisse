using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The pebbles within reach on the sand. Re-seeded on every launch (spec §3.3, "a new tide"):
    /// the launch seed is never saved, only a kept pebble's own seed is.
    /// </summary>
    public sealed class BeachLayout : MonoBehaviour
    {
        public Beach Beach = Beach.GreveDuSoir;
        /// <summary>How many things the spawn table draws for a tide; the drift things of <see cref="Drift"/> come on top, so <see cref="Pebbles"/> may hold more.</summary>
        public int Count = 24;
        public FoundMaterials Materials;
        public int TextureSize = 256;
        public float MinZ = 0.45f, MaxZ = 1.1f, HalfWidth = 0.55f;
        public int LaunchSeed { get; private set; }
        /// <summary>Where no pebble may lie (the satchel's footprint); null = anywhere.</summary>
        public Func<Vector3, bool> Forbidden;
        /// <summary>The z of the line most shells lie along at an x: the eye-side edge of the wrack; null = no strand, the tide is laid as it always was.</summary>
        public Func<float, float> Strand;
        /// <summary>Where the tide's drift things lie (the wrack's composer says); null = none. Laid first, on no draw of the layout's generators.</summary>
        public IReadOnlyList<DriftSpot> Drift;
        /// <summary>The share of a tide's shells sent to the strand.</summary>
        public const float ShellsOnStrand = 0.7f;
        /// <summary>How far in front of the strand (the eye's side) a shell lies, metres.</summary>
        public const float StrandReach = 0.12f;
        /// <summary>The frame at rest every spot must lie in; null = no frame test (tests, the workbench): the field rectangle plus <see cref="Clearance"/>.</summary>
        public RestFrame? Frame;
        /// <summary>A pebble's centre keeps this far inside the frame, viewport units, four sides; by eye, 2026-11-10.</summary>
        public float FrameMargin = 0.06f;
        /// <summary>Metres between two centres on the sand. The longest pebble is 8.8 cm; at 10 cm two big ones still touched on screen, the view is so low (by eye, 2026-11-10).</summary>
        public float Clearance = 0.12f;
        /// <summary>
        /// This tide's cairn (plan 22), set by the session before <see cref="Stage"/> and <see cref="Build"/> from the same beach and launch seed
        /// the layout is given; null = no cairn (tests, older scenes): the tide is laid exactly as it was.
        /// </summary>
        public CairnDraw.Plan? Cairn;

        readonly List<FoundView> pebbles = new List<FoundView>();
        public IReadOnlyList<FoundView> Pebbles => pebbles;

        public static float SandHeight(float x, float z) => SandRelief.Height(x, z);

        public static int NewLaunchSeed() { long t = DateTime.UtcNow.Ticks; return unchecked((int)(t ^ (t >> 32))); }

        /// <summary>Distinct pebble seeds for one launch, deterministic for a launch seed.</summary>
        public static int[] SeedsFor(int launchSeed, int count)
        {
            var rng = new System.Random(launchSeed);
            var set = new HashSet<int>();
            var list = new List<int>(count);
            while (list.Count < count)
            {
                int s = rng.Next(1, int.MaxValue);
                if (set.Add(s)) list.Add(s);
            }
            return list.ToArray();
        }

        public static Vector3 Spot(System.Random rng, float minZ, float maxZ, float halfWidth, Func<float, float, float> sandHeight, Func<Vector3, bool> forbidden = null)
        {
            Vector3 spot = default;
            for (int attempt = 0; attempt < 64; attempt++)   // rejection sampling: the forbidden rect is a small part of the field
            {
                float z = minZ + (float)rng.NextDouble() * (maxZ - minZ);
                float x = ((float)rng.NextDouble() * 2f - 1f) * halfWidth;
                spot = new Vector3(x, sandHeight(x, z), z);
                if (forbidden == null || !forbidden(spot)) return spot;
            }
            return spot;
        }

        /// <summary>Forces every thing to one kind (a test points it at one this build does not know); null = the beach's <see cref="SpawnTable"/>.</summary>
        internal int? PebbleVersion;

        /// <summary>The generator version of each thing of a tide: the spawn table's draw, on its own generator so seeds and spots are untouched. Shared by Stage and Build.</summary>
        internal int[] VersionsFor(Beach beach, int launchSeed)
        {
            var rng = new System.Random(launchSeed ^ 0x2545F491);
            var versions = new int[Count];
            for (int i = 0; i < versions.Length; i++) versions[i] = PebbleVersion ?? SpawnTable.Pick(beach, rng.NextDouble());
            return versions;
        }

        /// <summary>Shells and sea glass are the light things the tide leaves in its wrack: both take the strand rule (and its one extra draw).</summary>
        static bool LiesInTheWrack(int version)
        {
            var kind = (FoundKind)(version / 100);
            return kind == FoundKind.Shell || kind == FoundKind.Glass;
        }

        const float CentreLift = 0.02f;   // a pebble's centre is above the sand: the frame test uses the spot lifted by this

        bool InFrame(Vector3 spot) => Frame == null || Frame.Value.Contains(spot + Vector3.up * CentreLift, FrameMargin);

        /// <summary>
        /// Whether a carried thing may be set down at a point of the sand (plan 22; see also <see cref="InField"/>): within the field (|x| at most <see cref="HalfWidth"/>, z from
        /// <see cref="MinZ"/> to <see cref="MaxZ"/> + 0.15), in the frame with <see cref="FrameMargin"/> when a frame is set, and not <see cref="Forbidden"/>.
        /// </summary>
        public bool Reachable(Vector3 point) => InField(point) && (Forbidden == null || !Forbidden(point));

        /// <summary>
        /// Whether a carry may pass over a point of the sand (plan 22b): the field and the frame of <see cref="Reachable"/>, the forbidden places
        /// included (the bag, the wrack): a thing is carried over them, never set down on them.
        /// </summary>
        public bool InField(Vector3 point)
        {
            if (Mathf.Abs(point.x) > HalfWidth || point.z < MinZ || point.z > MaxZ + 0.15f) return false;
            return InFrame(point);
        }

        /// <summary>
        /// Up to 64 draws of <see cref="Spot"/>: the first not forbidden, in frame and at least <paramref name="clearance"/> (by
        /// <paramref name="gapTo"/>, the xz distance to the nearest neighbour) from the others; else the in-frame, not forbidden
        /// draw farthest from its nearest neighbour; else the last not forbidden draw (the last draw only if all were forbidden). Never loops without bound.
        /// </summary>
        Vector3 Place(System.Random rng, float clearance, Func<Vector3, float> gapTo) =>
            Place(rng, clearance, gapTo, r => Spot(r, MinZ, MaxZ, HalfWidth, SandHeight, Forbidden), out _);

        /// <summary>The loop of <see cref="Place"/> with its own way to draw a spot; <paramref name="allowedInFrame"/> tells whether any draw was both allowed and in frame.</summary>
        Vector3 Place(System.Random rng, float clearance, Func<Vector3, float> gapTo, Func<System.Random, Vector3> draw, out bool allowedInFrame)
        {
            Vector3 best = default, lastAllowed = default, lastDrawn = default; bool found = false, anyAllowed = false; float bestGap = float.NegativeInfinity;
            for (int attempt = 0; attempt < 64; attempt++)
            {
                var spot = draw(rng);
                lastDrawn = spot;
                if (Forbidden != null && Forbidden(spot)) continue;   // this draw is refused: the next one
                lastAllowed = spot; anyAllowed = true;
                if (!InFrame(spot)) continue;
                float gap = gapTo(spot);
                if (gap >= clearance) { allowedInFrame = true; return spot; }
                if (gap > bestGap) { bestGap = gap; best = spot; found = true; }
            }
            allowedInFrame = found;
            return found ? best : anyAllowed ? lastAllowed : lastDrawn;
        }

        /// <summary>A spot on the eye's side of the strand, within <see cref="StrandReach"/> of it: a shell is not hidden behind the weed.</summary>
        Vector3 StrandSpot(System.Random rng)
        {
            float x = ((float)rng.NextDouble() * 2f - 1f) * HalfWidth;
            float z = Strand(x) - (float)rng.NextDouble() * StrandReach;
            return new Vector3(x, SandHeight(x, z), z);
        }

        static float GapXZ(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // A tide started ahead of its Build (the beach switch stages it during the fade out): only tasks, no GameObject.
        Task<FoundBake>[] staged;
        Beach stagedBeach; int stagedLaunchSeed;
        /// <summary>The bakes of the staged tide, null when none; tests wait on them.</summary>
        internal Task<FoundBake>[] StagedTasks => staged;

        /// <summary>Every pebble of the tide has landed or failed (true for an empty layout): the black screen may lift.</summary>
        public bool Ready
        {
            get
            {
                foreach (var v in pebbles) if (v != null && !v.Ready && !v.Failed) return false;
                return cairnState == CairnState.None;   // a cairn on its way (its shapes chosen, its stones landing, not yet raised) holds the black
            }
        }

        /// <summary>
        /// Starts the bakes of the tide <see cref="Build"/> will lay for this beach and launch seed; nothing on the sand
        /// changes and no GameObject is made. A second Stage replaces the first: the bakes it started finish and are forgotten.
        /// </summary>
        public void Stage(Beach beach, int launchSeed)
        {
            DropStaged();
            var seeds = SeedsFor(launchSeed, Count);
            var versions = VersionsFor(beach, launchSeed);
            var tasks = new Task<FoundBake>[seeds.Length];
            for (int i = 0; i < seeds.Length; i++) tasks[i] = FoundBakery.Start(new FoundKey(seeds[i], versions[i], beach), TextureSize);
            staged = tasks; stagedBeach = beach; stagedLaunchSeed = launchSeed;
            if (Cairn.HasValue) { stagedCairnPlan = Cairn; stagedCairn = StartCairnTask(Cairn.Value); }
        }

        void DropStaged()
        {
            if (staged != null) foreach (var t in staged) FoundView.Observe(t);
            staged = null;
            stagedCairn = null;   // never faults (the work catches), so nothing is left unobserved
            stagedCairnPlan = null;
        }

        /// <summary>
        /// Lays a new tide for <see cref="Beach"/>: each pebble stands on its spot at once (so <see cref="FreeSpot"/> and the
        /// picker see the whole tide) and shows its bake when it lands: the staged ones when (Beach, launchSeed) are those
        /// staged, else its own. Spots, seeds and yaws are those of the launch seed, whatever the threads do.
        /// </summary>
        public void Build(int launchSeed)
        {
            var tasks = staged != null && stagedBeach == Beach && stagedLaunchSeed == launchSeed && staged.Length == Count ? staged : null;
            if (tasks != null) staged = null;   // the views own them now
            var cairnStage = Cairn.HasValue && stagedCairn != null && stagedCairnPlan.HasValue && stagedCairnPlan.Value.Same(Cairn.Value) ? stagedCairn : null;
            Clear();                             // drops whatever staging is left
            LaunchSeed = launchSeed;
            var seeds = SeedsFor(launchSeed, Count);
            var versions = VersionsFor(Beach, launchSeed);
            var rng = new System.Random(launchSeed ^ 0x5bd1e995);
            var laid = new List<Vector3>(seeds.Length);
            if (Drift != null)
            {
                // First, from the spots alone (no draw of rng: the 24 are drawn as ever); the 24 keep clear of them through laid.
                foreach (var spot in Drift)
                {
                    if (Forbidden != null && Forbidden(spot.Position)) continue;
                    if (!InFrame(spot.Position)) continue;
                    var dgo = new GameObject("Drift_" + spot.Key.Seed);
                    dgo.transform.SetParent(transform, false);
                    dgo.transform.rotation = Quaternion.Euler(0f, spot.Yaw, 0f);
                    var dview = dgo.AddComponent<FoundView>();
                    dview.Materials = Materials;
                    dview.TextureSize = TextureSize;
                    dview.ShowAsync(spot.Key, 0f);   // not staged: its bake starts now
                    dview.RestOn(spot.Position);
                    laid.Add(spot.Position);
                    pebbles.Add(dview);
                }
            }
            for (int i = 0; i < seeds.Length; i++)
            {
                var go = new GameObject("Pebble_" + seeds[i]);
                go.transform.SetParent(transform, false);
                Func<Vector3, float> gapToLaid = s =>
                {
                    float gap = float.PositiveInfinity;
                    foreach (var o in laid) gap = Mathf.Min(gap, GapXZ(o, s));
                    return gap;
                };
                Vector3 spot = default; bool placed = false;
                if (Strand != null && LiesInTheWrack(versions[i]) && rng.NextDouble() < ShellsOnStrand)
                {
                    spot = Place(rng, Clearance, gapToLaid, StrandSpot, out placed);
                }
                if (!placed) spot = Place(rng, Clearance, gapToLaid);   // the ordinary field (a shell the strand could not take falls back here)
                laid.Add(spot);
                go.transform.rotation = Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f);
                var view = go.AddComponent<FoundView>();
                view.Materials = Materials;
                view.TextureSize = TextureSize;
                view.ShowAsync(new FoundKey(seeds[i], versions[i], Beach), 0f, tasks != null ? tasks[i] : null);
                view.RestOn(spot);   // on the sand now, lifted by its RestOffset when its bake lands
                pebbles.Add(view);
            }
            // Last of all, on a stream of its own: the cairn takes no draw and no spot of the things above.
            if (Cairn.HasValue && BeginCairn(Cairn.Value, cairnStage)) AdvanceCairn();
        }

        /// <summary>Views of the tide landed per frame behind black (measured 2026-11-10: 24 at once was a 351 ms frame in the Editor).</summary>
        public const int LandingsPerFrameBehindBlack = 6;

        /// <summary>A tide only comes in behind black: whatever has finished baking lands now, at most <see cref="LandingsPerFrameBehindBlack"/> a frame, outside the shared budget.</summary>
        internal void Update()
        {
            int landed = 0;
            foreach (var v in pebbles)
            {
                if (landed >= LandingsPerFrameBehindBlack) break;
                if (v != null && !v.Ready && v.TryLand(true) && v.Ready) landed++;
            }
            AdvanceCairn();
        }

        internal void OnDestroy() => DropStaged();

        public void Clear()
        {
            DropStaged();
            foreach (var v in pebbles) if (v != null) { if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject); }
            pebbles.Clear();
            cairnStones.Clear(); cairnBuilding.Clear(); cairnState = CairnState.None; cairnTask = null; CairnGivenUpCount = 0; CairnFailure = null;
        }

        public void Remove(FoundView view) { pebbles.Remove(view); cairnStones.Remove(view); }

        /// <summary>
        /// A spot on the sand within reach, not <see cref="Forbidden"/>, at least <paramref name="clearance"/> (xz) from every
        /// pebble on the beach and from every spot of <paramref name="alsoAvoid"/> (spots promised to pebbles still on their
        /// way): the first of 64 draws that is clear and in the frame, else the in-frame draw farthest from its nearest pebble.
        /// </summary>
        public Vector3 FreeSpot(System.Random rng, float clearance = 0.06f, IReadOnlyList<Vector3> alsoAvoid = null)
        {
            return Place(rng, clearance, spot =>
            {
                float gap = float.PositiveInfinity;
                foreach (var v in pebbles) if (v != null) gap = Mathf.Min(gap, GapXZ(v.transform.position, spot));
                if (alsoAvoid != null) foreach (var p in alsoAvoid) gap = Mathf.Min(gap, GapXZ(p, spot));
                return gap;
            });
        }

        // ---- a cairn (plan 22) ----

        const float CairnHeight = 0.22f;   // metres: above the sand, the centre of the top stone of five flat ones (up to 5 cm thick each) lies lower than this
        enum CairnState { None, Pending, Building }
        readonly List<FoundView> cairnStones = new List<FoundView>();      // raised: bottom first
        readonly List<FoundView> cairnBuilding = new List<FoundView>();    // listed in Pebbles, landing, not yet raised
        CairnState cairnState;
        CairnDraw.Plan cairnPlan;
        Vector3 cairnSpot;
        Task<FoundBake[]> cairnTask, stagedCairn;
        CairnDraw.Plan? stagedCairnPlan;

        /// <summary>The stones of the cairn that stands, bottom first; empty when none stands (or not yet).</summary>
        public IReadOnlyList<FoundView> CairnStones => cairnStones;

        /// <summary>Once per cairn, when it stands: the stones, bottom first, each swept down onto the one under it.</summary>
        public event Action<IReadOnlyList<FoundView>> CairnRaised;

        /// <summary>
        /// Raises a cairn on the present tide (the dev key and the smoke): false when one stands or is on its way, or when no spot is free.
        /// Its stones have their own bakes (not staged) and the cairn is raised from <see cref="Update"/> when they have landed.
        /// </summary>
        public bool AddCairn(CairnDraw.Plan plan)
        {
            if (cairnState != CairnState.None || cairnStones.Count > 0) return false;
            if (!BeginCairn(plan, null)) return false;
            AdvanceCairn();
            return true;
        }

        /// <summary>How many cairn tasks this layout started (tests tell a staged task adopted from one restarted).</summary>
        internal int CairnTasksStarted;

        /// <summary>
        /// The shapes of the candidates (the generator's Build alone: no texture), the choice, then the bake of the chosen: pure, on a pool
        /// thread, or inside the call where bakes are synchronous (tests). Null when it failed; fewer than MinStones: no cairn.
        /// </summary>
        Task<FoundBake[]> StartCairnTask(CairnDraw.Plan plan)
        {
            CairnTasksStarted++;
            int textureSize = TextureSize;
            try { FoundGenerators.Get(FoundGenerators.CurrentPebble).Prepare(); } catch (Exception) { }   // main thread, as FoundBakery.Start does
            FoundBake[] Work()
            {
                try
                {
                    var generator = FoundGenerators.Get(FoundGenerators.CurrentPebble);
                    var seeds = plan.CandidateSeeds;
                    var models = new FoundModel[seeds.Length];
                    var sizes = new Vector3[seeds.Length];
                    for (int i = 0; i < seeds.Length; i++)
                    {
                        models[i] = generator.Build(new FoundKey(seeds[i], FoundGenerators.CurrentPebble, plan.Beach));
                        sizes[i] = models[i].Shape.Size;
                    }
                    var chosen = CairnDraw.Choose(sizes, plan.Count);
                    var bakes = new FoundBake[chosen.Length];
                    for (int k = 0; k < chosen.Length; k++)
                    {
                        var key = new FoundKey(seeds[chosen[k]], FoundGenerators.CurrentPebble, plan.Beach);
                        bakes[k] = new FoundBake { Key = key, TextureSize = textureSize, Model = models[chosen[k]], Textures = models[chosen[k]].Look.Bake(key.Seed, textureSize) };
                    }
                    return bakes;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("BeachLayout: no cairn this tide, its shapes failed: " + e.Message);
                    return null;
                }
            }
            return FoundBakery.Synchronous ? Task.FromResult(Work()) : Task.Run((Func<FoundBake[]>)Work);
        }

        /// <summary>
        /// Which things the layout may give up to make room for a cairn (the session says: not a held, falling or stacked one); null = every thing
        /// (a tide being laid).
        /// </summary>
        public Func<FoundView, bool> Removable;

        /// <summary>Raised for each thing given up for a cairn, just before it is destroyed.</summary>
        public event Action<FoundView> GivenUp;

        /// <summary>How many things the last cairn's spot gave up (0: a clear spot, or no cairn); read by the measures.</summary>
        public int CairnGivenUpCount { get; private set; }

        /// <summary>Why the last cairn did not stand (which step said no); null when it stands or none was tried; read by the measures.</summary>
        public string CairnFailure { get; private set; }

        /// <summary>A spot is eligible when it is in the frame (the top of the pile too), not forbidden, and the four points <see cref="CairnDraw.BagMargin"/> away along x and z are not forbidden either.</summary>
        bool CairnEligible(Vector3 spot)
        {
            if (Forbidden != null)
            {
                if (Forbidden(spot)) return false;
                float m = CairnDraw.BagMargin;
                for (int k = 0; k < 4; k++)
                {
                    float x = spot.x + (k == 0 ? m : k == 1 ? -m : 0f), z = spot.z + (k == 2 ? m : k == 3 ? -m : 0f);
                    if (Forbidden(new Vector3(x, SandHeight(x, z), z))) return false;
                }
            }
            if (!InFrame(spot)) return false;
            return Frame == null || Frame.Value.Contains(spot + Vector3.up * CairnHeight, FrameMargin);   // the top of the pile is in the frame too
        }

        /// <summary>
        /// The first eligible spot of the plan that is at least <see cref="CairnDraw.Clearance"/> (xz) from every thing laid; else the eligible spot with the
        /// fewest things within the clearance (at most <see cref="CairnDraw.MaxGivenUp"/>, all removable; ties to the earliest), whose things are given up;
        /// null when no spot is eligible.
        /// </summary>
        Vector3? CairnSpotFor(CairnDraw.Plan plan, out List<FoundView> giveUp)
        {
            giveUp = null;
            Vector3? best = null; List<FoundView> bestNear = null;
            foreach (var u in plan.Spots)
            {
                float x = (2f * u.x - 1f) * HalfWidth, z = CairnDraw.MinZ + u.y * (CairnDraw.MaxZ - CairnDraw.MinZ);
                var spot = new Vector3(x, SandHeight(x, z), z);
                if (!CairnEligible(spot)) continue;
                var near = new List<FoundView>();
                foreach (var v in pebbles) if (v != null && GapXZ(v.transform.position, spot) < CairnDraw.Clearance) near.Add(v);
                if (near.Count == 0) { giveUp = near; return spot; }   // a clear spot: nothing is removed
                if (near.Count > CairnDraw.MaxGivenUp) continue;
                bool removable = true;
                if (Removable != null) foreach (var v in near) if (!Removable(v)) { removable = false; break; }
                if (!removable) continue;
                if (bestNear == null || near.Count < bestNear.Count) { best = spot; bestNear = near; }
            }
            giveUp = bestNear;
            return best;
        }

        bool BeginCairn(CairnDraw.Plan plan, Task<FoundBake[]> task)
        {
            var spot = CairnSpotFor(plan, out var giveUp);
            if (!spot.HasValue) { CairnGivenUpCount = 0; CairnFailure = "no eligible spot"; return false; }   // no spot: no cairn this tide
            CairnGivenUpCount = giveUp.Count; CairnFailure = null;
            foreach (var v in giveUp)   // the things in its way are given up, for good, before its stones are made
            {
                GivenUp?.Invoke(v);
                pebbles.Remove(v);
                if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject);
            }
            cairnPlan = plan; cairnSpot = spot.Value;
            cairnTask = task ?? StartCairnTask(plan);
            cairnState = CairnState.Pending;
            return true;
        }

        /// <summary>Pending: once the shapes are chosen, the stones are made (listed after every other thing). Building: once they have landed, the cairn is raised.</summary>
        void AdvanceCairn()
        {
            if (cairnState == CairnState.Pending)
            {
                if (cairnTask == null || !cairnTask.IsCompleted) return;
                var bakes = cairnTask.IsFaulted ? null : cairnTask.Result;
                cairnTask = null;
                if (bakes == null || bakes.Length < CairnDraw.MinStones) { CairnFailure = bakes == null ? "the shapes failed" : "fewer than three flat stones"; cairnState = CairnState.None; return; }
                for (int i = 0; i < bakes.Length; i++)
                {
                    var go = new GameObject("Cairn_" + bakes[i].Key.Seed);
                    go.transform.SetParent(transform, false);
                    go.transform.rotation = Quaternion.Euler(0f, cairnPlan.Yaws[i], 0f);
                    var view = go.AddComponent<FoundView>();
                    view.Materials = Materials;
                    view.TextureSize = TextureSize;
                    view.ShowAsync(bakes[i].Key, 0f, Task.FromResult(bakes[i]));
                    view.RestOn(cairnSpot);   // the bottom one lies on the sand as any thing; the others are set by Raise
                    pebbles.Add(view);
                    cairnBuilding.Add(view);
                }
                cairnState = CairnState.Building;
            }
            if (cairnState != CairnState.Building) return;
            foreach (var v in cairnBuilding)
            {
                if (v == null || v.Failed) { CairnFailure = "a bake failed"; AbortCairn(); return; }   // known that it cannot be
                if (!v.Ready) return;
            }
            if (!Raise()) AbortCairn();   // the pile cannot stand: no cairn on this tide, its stones gone, nothing raised or announced
        }

        /// <summary>Test seam: PlacePile fails, as if no stone could be set on the one under it.</summary>
        internal bool PilePlacementFails;

        void AbortCairn()
        {
            foreach (var v in cairnBuilding)
            {
                if (v == null) continue;
                pebbles.Remove(v);
                if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject);
            }
            cairnBuilding.Clear();
            cairnState = CairnState.None;
        }

        static Vector3 CentreOf(FoundView view)
        {
            var collider = view.GetComponent<MeshCollider>();
            return collider != null && collider.sharedMesh != null ? view.transform.TransformPoint(collider.sharedMesh.bounds.center) : view.transform.position;
        }

        /// <summary>
        /// Each stone above the bottom one is swept down onto the one under it, its centre at the lower one's centre plus the plan's offset
        /// (in the lower one's yawed axes), with the same rule the hand uses. If the balance rule names a stone of the pile the offsets are
        /// halved and the pile is raised again, down to zero. False when even that fails: the caller removes the stones.
        /// </summary>
        bool Raise()
        {
            var pile = new List<FoundView>(cairnBuilding);
            float scale = 1f;
            for (; ; )
            {
                bool placed = !PilePlacementFails && PlacePile(pile, scale);
                if (PilePlacementFails) CairnFailure = "forced";
                bool falls = placed && PileFalls(pile);
                if (placed && !falls) { CairnFailure = null; break; }
                if (placed) CairnFailure = "the balance rule names a stone at scale " + scale;
                if (scale <= 0f) return false;   // nothing finer to try: the pile cannot stand
                scale = scale > 0.1f ? scale * 0.5f : 0f;
            }
            cairnBuilding.Clear();
            cairnStones.Clear(); cairnStones.AddRange(pile);
            cairnState = CairnState.None;
            CairnRaised?.Invoke(cairnStones);
            return true;
        }

        bool PlacePile(List<FoundView> pile, float scale)
        {
            for (int i = 1; i < pile.Count; i++) pile[i].GetComponent<MeshCollider>().enabled = false;   // a stone not yet set must not be struck by the sweep of another
            bool ok = true;
            for (int i = 1; i < pile.Count && ok; i++)
            {
                var lower = pile[i - 1]; var v = pile[i];
                var collider = v.GetComponent<MeshCollider>();
                var lowerCentre = CentreOf(lower); var lowerSize = lower.Size;
                var off = cairnPlan.Offsets[i] * (CairnDraw.MaxOffset * StackSeat.SeatFraction * scale);
                var target = lowerCentre + StackSeat.Flat(lower.transform.rotation) * new Vector3(off.x * lowerSize.x * 0.5f, 0f, off.y * lowerSize.z * 0.5f);
                var rotation = Quaternion.Euler(0f, cairnPlan.Yaws[i], 0f);
                var origin = target - rotation * collider.sharedMesh.bounds.center;   // the origin whose centre is the target, in xz
                var top = lowerCentre.y + lowerSize.y * 0.5f;
                var probe = StackSeat.SweepDown(v, new Vector3(origin.x, top, origin.z), rotation, v.Size.y + 0.02f);
                if (!probe.Hit || probe.Support != lower)
                {
                    var why = "sweep of stone " + i + (!probe.Hit ? " hit nothing" : probe.Support == null ? " hit a collider that is no stone:" : " hit another stone");
                    if (probe.Hit && probe.Support == null)
                        foreach (var o in Physics.OverlapSphere(new Vector3(origin.x, top, origin.z), 0.08f)) if (o.GetComponent<FoundView>() == null) why += " " + o.name;
                    CairnFailure = why; ok = false; break;
                }
                v.transform.SetPositionAndRotation(new Vector3(origin.x, probe.Y, origin.z), rotation);
                collider.enabled = true;
                Physics.SyncTransforms();
            }
            for (int i = 1; i < pile.Count; i++) pile[i].GetComponent<MeshCollider>().enabled = true;
            Physics.SyncTransforms();
            return ok;
        }

        static bool PileFalls(List<FoundView> pile)
        {
            var stones = new List<StackBalance.Stone>();
            for (int i = 0; i < pile.Count; i++)
                stones.Add(new StackBalance.Stone(i + 1, i, CentreOf(pile[i]), pile[i].Size, pile[i].transform.rotation, StackSettings.Mass(pile[i].Size), false));
            return StackBalance.Falls(stones).Count > 0;
        }

        /// <summary>Takes a view lying on the sand into the layout (a pebble released from the bag): listed, so the next tide clears it.</summary>
        public void Adopt(FoundView view)
        {
            if (view == null) return;
            view.transform.SetParent(transform, true);
            if (!pebbles.Contains(view)) pebbles.Add(view);
        }
    }
}
