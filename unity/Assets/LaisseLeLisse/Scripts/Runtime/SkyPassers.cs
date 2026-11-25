using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>
    /// What crosses the sky of one who lies down (plan 25): a gull by day, a shooting star once the stars are out. Only while lying are new ones
    /// started (<see cref="PasserSchedule"/>), one at a time; one on its way finishes even if the eye sits up. Never counted for the player, never
    /// announced, no sound. The gull is built once (a body and two wings of two plates each, under one root) and hidden between crossings; its path
    /// is drawn around the eye's position when it starts and stays where it was drawn. The streak is one quad drawn at <see cref="StreakDistance"/>
    /// from the camera, additive and emissive (<see cref="StreakNits"/> times the light's <see cref="LightState.EmissiveScale"/> times the
    /// brightness), its vertices written through a preallocated array. No allocation in <see cref="Tick"/>. The session ticks it every frame after the lie.
    /// </summary>
    public sealed class SkyPassers : MonoBehaviour
    {
        public const float StreakNits = 8000f, StreakDistance = 800f, StreakWidthDeg = 0.15f;
        /// <summary>How much of the path behind the head the streak's tail trails, as a share of the streak's life.</summary>
        public const float TrailShare = 0.6f;
        const int IgnoreRaycastLayer = 2;
        static readonly int EmissiveColorId = Shader.PropertyToID("_EmissiveColor");
        static readonly Vector3 StreakTint = new Vector3(1f, 0.93f, 0.82f);

        public Material GullMaterial, StreakMaterial;
        public Camera Camera;

        /// <summary>The passer on its way, null between crossings.</summary>
        public PasserKind? Passing { get; private set; }
        /// <summary>Crossings finished since the component was made: for the smoke only, never shown.</summary>
        public int Passed { get; private set; }

        public Transform GullRoot { get; private set; }
        public Transform StreakRoot { get; private set; }
        /// <summary>Where the streak's head is now in the world (the eye plus the head's direction times <see cref="StreakDistance"/>); only meaningful while a star passes.</summary>
        public Vector3 StreakHead { get; private set; }
        /// <summary>Meshes made and not yet released (the gull's three and the streak's).</summary>
        public int MeshesAlive => (bodyMesh != null ? 1 : 0) + (innerMesh != null ? 1 : 0) + (outerMesh != null ? 1 : 0) + (streakMesh != null ? 1 : 0);

        PasserSchedule schedule;
        System.Random rng;
        int seed, flapSeed;
        bool seeded;
        Mesh bodyMesh, innerMesh, outerMesh, streakMesh;
        Transform innerL, innerR, outerL, outerR;
        MeshRenderer streakRenderer;
        Material streakInstance, gullInstance;
        readonly Vector3[] quad = new Vector3[4];
        static readonly Vector3 Mirrored = new Vector3(-1f, 1f, 1f);   // the left wing is the right wing's mirror (turned round instead, it swept forward: a slanted bar from below)
        /// <summary>
        /// The underside of a gull overhead is lit by the sand alone: it was a dirty tan against the blue (seen 2026-11-23). The sky's light on
        /// and through the feathers is stood for by a glow of its own, the light's emissive scale keeping it a pale grey at every exposure,
        /// warmed a third of the way toward the sun's colour.
        /// </summary>
        public const float GullGlowNits = 1800f, GullSunShare = 0.35f;   // by eye, 2026-11-23: white with a little shade left, not as bright as the cumulus

        GullPath path;
        StarStreak streak;
        float age;
        bool ready;

        void Awake() => Ensure();
        void OnDestroy() { ReleaseMeshes(); }
        void OnDisable() => Cancel();   // nothing stays hung in the sky of a component switched off

        /// <summary>
        /// Takes the passer on its way out of the sky, uncounted (the session, when the beach changes behind the black: a gull of the old
        /// sky crossed la mer de lait's Milky Way as a pale grey bird). Nothing when none is on its way.
        /// </summary>
        public void Cancel() { if (Passing.HasValue) Hide(); }

        /// <summary>Draws a new schedule and new paths from this seed (the session gives its launch seed).</summary>
        public void Reseed(int newSeed)
        {
            seed = newSeed; seeded = true;
            schedule = new PasserSchedule(seed);
            rng = new System.Random(seed ^ 0x2F6E2B1);
            flapSeed = seed;
        }

        /// <summary>Idempotent: the gull (inactive), the streak (inactive), their meshes and materials.</summary>
        public void Ensure()
        {
            if (!seeded) Reseed(BeachLayout.NewLaunchSeed());
            if (bodyMesh == null) bodyMesh = CreatureMeshes.GullBody();
            if (innerMesh == null) innerMesh = CreatureMeshes.GullWingInner();
            if (outerMesh == null) outerMesh = CreatureMeshes.GullWingOuter();
            if (streakMesh == null) streakMesh = MakeStreakMesh();
            WritesMotionVectors.Enable(GullMaterial);   // HDRP turns the pass off again whenever the asset is imported
            if (gullInstance == null && GullMaterial != null) { gullInstance = new Material(GullMaterial) { name = "GullBody (instance)" }; WritesMotionVectors.Enable(gullInstance); }
            if (GullRoot == null)
            {
                var found = transform.Find("Gull");
                var go = found != null ? found.gameObject : new GameObject("Gull");
                go.transform.SetParent(transform, false);
                go.layer = IgnoreRaycastLayer;
                GullRoot = go.transform;
            }
            var body = Part(GullRoot, "Body", bodyMesh);
            body.localPosition = Vector3.zero;
            innerR = Part(GullRoot, "InnerR", innerMesh); innerR.localPosition = CreatureMeshes.GullShoulder;
            innerL = Part(GullRoot, "InnerL", innerMesh); innerL.localPosition = new Vector3(-CreatureMeshes.GullShoulder.x, CreatureMeshes.GullShoulder.y, CreatureMeshes.GullShoulder.z);
            var wrist = new Vector3(CreatureMeshes.GullInnerLength, 0f, -CreatureMeshes.GullInnerSweep);   // where the arm's tip chord is
            outerR = Part(innerR, "OuterR", outerMesh); outerR.localPosition = wrist;
            outerL = Part(innerL, "OuterL", outerMesh); outerL.localPosition = wrist;
            innerL.localScale = Mirrored; innerL.localRotation = Quaternion.identity; outerL.localRotation = Quaternion.identity;
            if (Passing != PasserKind.Gull) GullRoot.gameObject.SetActive(false);

            if (StreakRoot == null)
            {
                var found = transform.Find("Streak");
                var go = found != null ? found.gameObject : new GameObject("Streak");
                go.transform.SetParent(transform, false);
                go.layer = IgnoreRaycastLayer;
                StreakRoot = go.transform;
                var filter = go.GetComponent<MeshFilter>(); if (filter == null) filter = go.AddComponent<MeshFilter>();
                streakRenderer = go.GetComponent<MeshRenderer>(); if (streakRenderer == null) streakRenderer = go.AddComponent<MeshRenderer>();
                streakRenderer.shadowCastingMode = ShadowCastingMode.Off;
                streakRenderer.receiveShadows = false;
                streakRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                streakRenderer.allowOcclusionWhenDynamic = false;
            }
            StreakRoot.GetComponent<MeshFilter>().sharedMesh = streakMesh;
            if (streakInstance == null && StreakMaterial != null) streakInstance = new Material(StreakMaterial) { name = "ShootingStar (instance)" };
            if (streakRenderer == null) streakRenderer = StreakRoot.GetComponent<MeshRenderer>();
            streakRenderer.sharedMaterial = streakInstance != null ? streakInstance : StreakMaterial;
            if (Passing != PasserKind.Star) StreakRoot.gameObject.SetActive(false);
            ready = true;
        }

        Transform Part(Transform parent, string name, Mesh mesh)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.layer = IgnoreRaycastLayer;
                t = go.transform;
            }
            var filter = t.GetComponent<MeshFilter>(); if (filter == null) filter = t.gameObject.AddComponent<MeshFilter>();
            var r = t.GetComponent<MeshRenderer>(); if (r == null) r = t.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            r.sharedMaterial = gullInstance != null ? gullInstance : GullMaterial;   // the instance carries the glow; the asset is never written
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            return t;
        }

        /// <summary>A unit quad (uv 0..1) whose four vertices <see cref="Tick"/> rewrites each frame; dynamic.</summary>
        static Mesh MakeStreakMesh()
        {
            var m = new Mesh { name = "ShootingStar" };
            m.MarkDynamic();
            m.vertices = new Vector3[4];
            // the glow's map is a round spot: the head sits on its centre (u 0.5, the brightest), the tail runs out to its rim (u 0), so the
            // streak is a bright head with a trail that fades, not a lens bright in the middle
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };   // one face: the material is double-sided (both windings as well drew every pixel twice)
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            return m;
        }

        /// <summary>Destroys the meshes and the two material instances (EditMode does not send OnDestroy); a later <see cref="Ensure"/> makes new ones.</summary>
        public void ReleaseMeshes()
        {
            Kill(ref bodyMesh); Kill(ref innerMesh); Kill(ref outerMesh); Kill(ref streakMesh);
            ReleaseInstance();
            ready = false;
        }

        void ReleaseInstance()
        {
            if (streakInstance != null) { if (Application.isPlaying) Destroy(streakInstance); else DestroyImmediate(streakInstance); streakInstance = null; }
            if (gullInstance != null) { if (Application.isPlaying) Destroy(gullInstance); else DestroyImmediate(gullInstance); gullInstance = null; }
        }

        static void Kill(ref Mesh m)
        {
            if (m == null) return;
            if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            m = null;
        }

        /// <summary>The next tick while lying starts one (when none is on its way).</summary>
        public void Force() { if (schedule == null) Reseed(BeachLayout.NewLaunchSeed()); schedule.Force(); }

        /// <summary>A gull while the stars' gain is 0, a shooting star otherwise; one at a time; a passer on its way finishes even if one sits up.</summary>
        public void Tick(float dt, bool lying, in LightState light)
        {
            if (!ready) Ensure();
            if (!(dt >= 0f)) dt = 0f;   // not a number is no time: a gull's age must never stick
            var kind = light.StarsGain > 0f ? PasserKind.Star : PasserKind.Gull;
            if (schedule.Tick(dt, lying, kind) && !Passing.HasValue && Camera != null) Begin(kind);
            if (!Passing.HasValue) return;
            age += dt;
            if (Passing == PasserKind.Gull) StepGull(light); else StepStar(light);
        }

        void Begin(PasserKind kind)
        {
            age = 0f;
            Passing = kind;
            var cam = Camera.transform;
            if (kind == PasserKind.Gull)
            {
                path = GullPath.Draw(rng, cam.position, cam.forward);   // through what the eye looks at now; it stays there if the gaze moves on
                flapSeed = rng.Next();
                GullRoot.gameObject.SetActive(true);
                PoseGull();
            }
            else
            {
                streak = StarStreak.Draw(rng, cam.forward);
                StreakRoot.gameObject.SetActive(true);
            }
        }

        void StepGull(in LightState light)
        {
            if (age >= path.Seconds) { Finish(); return; }
            PoseGull();
            if (gullInstance != null)
            {
                float nits = GullGlowNits * light.EmissiveScale * Mathf.Pow(2f, -light.ZenithEv);   // the eye that sees it has opened by ZenithEv: the same grey at sunset's +3 as at noon's +1.5
                var sun = light.SunColor;
                gullInstance.SetColor(EmissiveColorId, new Color(nits * Mathf.Lerp(1f, sun.r, GullSunShare), nits * Mathf.Lerp(1f, sun.g, GullSunShare), nits * Mathf.Lerp(1f, sun.b, GullSunShare), 1f));
            }
        }

        void PoseGull()
        {
            var at = path.At(age);
            var dir = path.To - path.From;
            GullRoot.SetPositionAndRotation(at, Quaternion.LookRotation(dir));
            GullFlight.Wings(age, flapSeed, out float inner, out float outer);
            innerR.localRotation = Quaternion.AngleAxis(inner, Vector3.forward);
            outerR.localRotation = Quaternion.AngleAxis(outer, Vector3.forward);
            innerL.localRotation = Quaternion.AngleAxis(-inner, Vector3.forward);   // mirrored by its scale: the same lift is the opposite turn
            outerL.localRotation = Quaternion.AngleAxis(outer, Vector3.forward);
        }

        void StepStar(in LightState light)
        {
            float t01 = age / streak.Seconds;
            if (t01 >= 1f || Camera == null) { Finish(); return; }
            var eye = Camera.transform.position;
            var head = eye + streak.Head(t01) * StreakDistance;
            var tail = eye + streak.Head(Mathf.Max(0f, t01 - TrailShare)) * StreakDistance;
            StreakHead = head;
            var along = head - tail;
            var view = (0.5f * (head + tail) - eye).normalized;
            var across = Vector3.Cross(along, view);
            across = across.sqrMagnitude > 1e-10f ? across.normalized * (0.5f * StreakDistance * StreakWidthDeg * Mathf.Deg2Rad) : Vector3.zero;
            var to = StreakRoot;
            quad[0] = to.InverseTransformPoint(tail - across); quad[1] = to.InverseTransformPoint(head - across);
            quad[2] = to.InverseTransformPoint(head + across); quad[3] = to.InverseTransformPoint(tail + across);
            streakMesh.SetVertices(quad);
            if (streakInstance != null)
            {
                float nits = StreakNits * light.EmissiveScale * Mathf.Pow(2f, -light.ZenithEv) * streak.Brightness(t01);   // as the gull's glow: the same on screen whatever the eye's opening (la greve's dusk has stars under 2.5 stops)
                streakInstance.SetColor(EmissiveColorId, new Color(StreakTint.x * nits, StreakTint.y * nits, StreakTint.z * nits, 1f));
            }
        }

        void Finish() { Passed++; Hide(); }

        void Hide()
        {
            Passing = null;
            if (GullRoot != null) GullRoot.gameObject.SetActive(false);
            if (StreakRoot != null) StreakRoot.gameObject.SetActive(false);
        }
    }
}
