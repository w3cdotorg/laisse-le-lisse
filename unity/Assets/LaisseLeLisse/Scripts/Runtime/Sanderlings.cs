using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>
    /// The sanderlings (plan 23): a pool of <see cref="Pool"/> birds that draw a <see cref="FlockLogic"/> on the swash. Each bird is a
    /// "Sanderling&lt;i&gt;" with the children Body, Head, LegL, LegR, WingL and WingR (MeshFilter + MeshRenderer, no collider). The
    /// orchestrator calls <see cref="NewTide"/>, <see cref="Tick"/> and <see cref="Scare"/>; this component has no Update of its own.
    /// No allocation in <see cref="Tick"/>: the front delegate is made once and reads <c>frontTime</c>.
    /// </summary>
    public sealed class Sanderlings : MonoBehaviour
    {
        public const int Pool = 9;
        const float DefaultPeak = 0.07f;
        public const float BobHeadDrop = 0.02f, BobTipDegrees = 25f, LegSwingDegrees = 35f, FlapDegrees = 55f, FlightLegTrailDegrees = 70f;
        static readonly Vector3 BodyPivot = new Vector3(0f, CreatureMeshes.BirdBelly + 0.5f * CreatureMeshes.BirdDepth, 0f);
        static readonly Vector3 HipL = new Vector3(-0.012f, CreatureMeshes.BirdBelly, -0.005f), HipR = new Vector3(0.012f, CreatureMeshes.BirdBelly, -0.005f);
        static readonly Vector3 ShoulderL = new Vector3(-0.012f, CreatureMeshes.BirdBelly + 0.04f, 0.005f), ShoulderR = new Vector3(0.012f, CreatureMeshes.BirdBelly + 0.04f, 0.005f);
        static readonly Quaternion TurnedAround = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>Set by the builder; null is tolerated.</summary>
        public Material Body, Dark;
        /// <summary>The surge's peak of the beach.</summary>
        public Func<float> Peak;
        public Func<float?> EveningMinutes;
        public Func<float, float, float> Ground = SandRelief.Height;

        /// <summary>The single calls and the flush clip (plan 23b), handed over by the builder; null or empty: silent.</summary>
        public AudioClip[] Calls, Flush;
        /// <summary>0..1, the session's sound level (the bed's volume: master, opening and the black of a switch); the calls follow it like the gulls.</summary>
        public float Level = 1f;
        /// <summary>Calls started since the component was made (the smoke counts the difference).</summary>
        public int CallsStarted { get; private set; }

        /// <summary>Null when there is no flock this tide.</summary>
        public FlockLogic Flock { get; private set; }

        struct Parts
        {
            public Transform Root, Body, Head, LegL, LegR, WingL, WingR;
        }

        public const int CallVoices = 2;
        readonly Parts[] parts = new Parts[Pool];
        readonly AudioSource[] callVoices = new AudioSource[CallVoices];
        readonly AudioLowPassFilter[] callFilters = new AudioLowPassFilter[CallVoices];
        readonly FlockVoice.Call[] due = new FlockVoice.Call[4];
        FlockVoice flockVoice;
        readonly float[] callGain = new float[CallVoices], callEnds = new float[CallVoices], callStarted = new float[CallVoices];
        readonly bool[] callIsFlush = new bool[CallVoices];
        Mesh bodyMesh, headMesh, legMesh, wingMesh;
        readonly Func<float, float> front;
        float frontTime;
        Beach beach;
        bool left, ready;

        public Sanderlings() { front = FrontAt; }

        float FrontAt(float x) => ShoreFront.Z(x, frontTime, Peak != null ? Peak() : DefaultPeak);

        void Awake() => Ensure();

        void OnDestroy() => ReleaseMeshes();

        /// <summary>Idempotent: nine inactive birds (found again by name), meshes, materials, shadows, motion vectors.</summary>
        public void Ensure()
        {
            WritesMotionVectors.Enable(Body); WritesMotionVectors.Enable(Dark);   // HDRP turns the pass off again whenever the asset is imported: on at runtime
            if (bodyMesh == null) bodyMesh = CreatureMeshes.BirdBody();
            if (headMesh == null) headMesh = CreatureMeshes.BirdHead();
            if (legMesh == null) legMesh = CreatureMeshes.BirdLeg();
            if (wingMesh == null) wingMesh = CreatureMeshes.BirdWing();
            for (int i = 0; i < Pool; i++)
            {
                var root = transform.Find("Sanderling" + i);
                if (root == null)
                {
                    var go = new GameObject("Sanderling" + i);
                    go.transform.SetParent(transform, false);
                    go.SetActive(false);
                    root = go.transform;
                }
                parts[i].Root = root;
                parts[i].Body = Part(root, "Body", bodyMesh, ShadowCastingMode.On, Body);
                parts[i].Head = Part(root, "Head", headMesh, ShadowCastingMode.On, Body, Dark);
                parts[i].LegL = Part(root, "LegL", legMesh, ShadowCastingMode.On, Dark);
                parts[i].LegR = Part(root, "LegR", legMesh, ShadowCastingMode.On, Dark);
                parts[i].WingL = Part(root, "WingL", wingMesh, ShadowCastingMode.On, Body);
                parts[i].WingR = Part(root, "WingR", wingMesh, ShadowCastingMode.On, Body);
            }
            for (int i = 0; i < CallVoices; i++) MakeCallVoice(i);
            ready = true;
        }

        /// <summary>"Call0" and "Call1": two 2D voices with a low-pass each (the bird's distance), found again by name; born silent.</summary>
        void MakeCallVoice(int i)
        {
            var t = transform.Find("Call" + i);
            if (t == null)
            {
                var go = new GameObject("Call" + i);
                go.transform.SetParent(transform, false);
                t = go.transform;
            }
            var s = t.GetComponent<AudioSource>(); if (s == null) { s = t.gameObject.AddComponent<AudioSource>(); s.volume = 0f; }
            s.loop = false; s.spatialBlend = 0f; s.playOnAwake = false;
            var f = t.GetComponent<AudioLowPassFilter>(); if (f == null) f = t.gameObject.AddComponent<AudioLowPassFilter>();
            callVoices[i] = s; callFilters[i] = f;
        }

        static Transform Part(Transform root, string name, Mesh mesh, ShadowCastingMode shadows, params Material[] materials)
        {
            var t = root.Find(name);
            if (t == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                t = go.transform;
            }
            var filter = t.GetComponent<MeshFilter>(); if (filter == null) filter = t.gameObject.AddComponent<MeshFilter>();
            var renderer = t.GetComponent<MeshRenderer>(); if (renderer == null) renderer = t.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows;
            renderer.receiveShadows = true;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            return t;
        }

        /// <summary>Destroys the shared meshes (EditMode does not call OnDestroy); a later <see cref="Ensure"/> makes new ones.</summary>
        public void ReleaseMeshes()
        {
            Kill(ref bodyMesh); Kill(ref headMesh); Kill(ref legMesh); Kill(ref wingMesh);
        }

        static void Kill(ref Mesh m)
        {
            if (m == null) return;
            if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            m = null;
        }

        /// <summary>A flock of <c>plan.FlockSize</c> with its centre drawn from the plan's flock seed in -1.5..1.5 (none: every bird inactive).</summary>
        public void NewTide(Beach newBeach, LifeDraw.Plan plan)
        {
            if (!ready) Ensure();
            Forget();
            beach = newBeach;
            left = false;
            frontTime = Time.time;   // the surge's clock now, not the old beach's last tick
            if (plan.FlockSize <= 0) return;
            flockVoice = new FlockVoice(plan.FlockSeed ^ 0x3B9ACA07, Calls != null ? Calls.Length : 0, Flush != null ? Flush.Length : 0);
            float centre = Mathf.Lerp(-1.5f, 1.5f, (float)new System.Random(plan.FlockSeed ^ 0x6D2B79F5).NextDouble());
            Flock = new FlockLogic(plan.FlockSeed, Mathf.Min(plan.FlockSize, Pool), centre, front);
        }

        /// <summary>Steps the flock (<paramref name="time"/> is the clock the surge runs on) and poses the birds.</summary>
        public void Tick(float dt, float time)
        {
            if (Flock == null) return;
            frontTime = time;
            if (!left && beach == Beach.GreveDuSoir && EveningMinutes != null)
            {
                var minutes = EveningMinutes();
                if (minutes.HasValue && minutes.Value >= LifeTables.FlockLeavesAtMinutes) { left = true; Flock.Leave(); }
            }
            Flock.Step(dt);
            var list = Flock.Birds;
            if (flockVoice != null) PlayCalls(dt, time, list);
            FollowLevel();
            for (int i = 0; i < Pool; i++)
            {
                if (i >= list.Count) { Show(i, false); continue; }
                var b = list[i];
                if (b.Act == FlockLogic.Act.Away || b.Act == FlockLogic.Act.Gone) { Show(i, false); continue; }
                Show(i, true);
                Pose(i, b);
            }
        }

        /// <summary>A playing voice keeps its own gain; the session's level scales it every tick, so a call already sounding fades with the black.</summary>
        void FollowLevel()
        {
            float level = Mathf.Clamp01(Level);
            for (int i = 0; i < CallVoices; i++)
                if (callVoices[i] != null && callVoices[i].clip != null) callVoices[i].volume = Mathf.Clamp01(level * callGain[i]);
        }

        /// <summary>A free voice; else one that is not sounding a flush; else the one that started first. Never cut a flush while the other voice can be taken.</summary>
        int ChooseVoice(float time)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < CallVoices; i++)
            {
                bool busy = time < callEnds[i];
                float score = !busy ? callStarted[i] - 2e9f : (callIsFlush[i] ? 1e9f : 0f) + callStarted[i];
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        void PlayCalls(float dt, float time, IReadOnlyList<FlockLogic.Bird> list)
        {
            int n = flockVoice.Step(dt, list, due);
            for (int k = 0; k < n; k++)
            {
                var call = due[k];
                var bank = call.Flush ? Flush : Calls;
                var clip = bank != null && call.Clip >= 0 && call.Clip < bank.Length ? bank[call.Clip] : null;
                if (clip == null) continue;
                int i = ChooseVoice(time);
                var v = callVoices[i];
                v.Stop();
                v.clip = clip;
                v.panStereo = call.Pan;
                v.pitch = call.Pitch;
                callFilters[i].cutoffFrequency = call.CutoffHz;
                callGain[i] = AmbientMix.Linear(call.GainDb);
                callIsFlush[i] = call.Flush; callStarted[i] = time; callEnds[i] = time + clip.length / Mathf.Max(0.1f, call.Pitch);
                v.volume = Mathf.Clamp01(Mathf.Clamp01(Level) * callGain[i]);
                CallsStarted++;
                if (Application.isPlaying) v.Play();
            }
        }

        void Show(int i, bool on)
        {
            var go = parts[i].Root.gameObject;
            if (go.activeSelf != on) go.SetActive(on);
        }

        void Pose(int i, FlockLogic.Bird b)
        {
            var p = parts[i];
            bool flying = b.Act == FlockLogic.Act.Fly;
            float stride = Mathf.Sin(b.LegPhase * 2f * Mathf.PI) * LegSwingDegrees;
            // On the ground the lowest foot sets the bird down on the sand (a swung leg is shorter).
            float drop = flying ? 0f : CreatureMeshes.BirdLegLength * (1f - Mathf.Cos(stride * Mathf.Deg2Rad));
            var pos = b.Position;
            p.Root.SetPositionAndRotation(
                new Vector3(pos.x, Ground(pos.x, pos.z) + pos.y - drop, pos.z),
                Quaternion.Euler(0f, b.HeadingDeg, 0f));

            var pitch = Quaternion.AngleAxis(BobTipDegrees * b.Bob, Vector3.right);
            var shift = BodyPivot - pitch * BodyPivot;
            p.Body.SetLocalPositionAndRotation(shift, pitch);
            p.Head.SetLocalPositionAndRotation(shift + pitch * new Vector3(0f, -BobHeadDrop * b.Bob, 0f), pitch);

            float swingL = flying ? FlightLegTrailDegrees : stride, swingR = flying ? FlightLegTrailDegrees : -stride;
            p.LegL.SetLocalPositionAndRotation(HipL, Quaternion.AngleAxis(swingL, Vector3.right));
            p.LegR.SetLocalPositionAndRotation(HipR, Quaternion.AngleAxis(swingR, Vector3.right));

            bool wings = flying;
            if (p.WingL.gameObject.activeSelf != wings) { p.WingL.gameObject.SetActive(wings); p.WingR.gameObject.SetActive(wings); }
            if (wings)
            {
                float flap = Mathf.Sin(b.WingPhase * 2f * Mathf.PI) * FlapDegrees;
                p.WingR.SetLocalPositionAndRotation(shift + pitch * ShoulderR, pitch * Quaternion.AngleAxis(flap, Vector3.forward));
                p.WingL.SetLocalPositionAndRotation(shift + pitch * ShoulderL, pitch * Quaternion.AngleAxis(-flap, Vector3.forward) * TurnedAround);
            }
        }

        /// <summary>Something came by (the orchestrator tells it where): grounded birds within the radius fly.</summary>
        public void Scare(Vector3 at) => Flock?.Scare(at);

        /// <summary>No flock, every bird inactive, both voices stopped.</summary>
        public void Forget()
        {
            Flock = null;
            flockVoice = null;
            for (int i = 0; i < CallVoices; i++) { callEnds[i] = float.NegativeInfinity; callStarted[i] = 0f; callIsFlush[i] = false; }
            for (int i = 0; i < CallVoices; i++) if (callVoices[i] != null) { callVoices[i].Stop(); callVoices[i].clip = null; }
            for (int i = 0; i < Pool; i++) if (parts[i].Root != null) { Show(i, false); }
        }
    }
}
