using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// One's own tongue, licking the thing in the hand (spec §3.4, plan 27). It comes from the mouth, under the frame on the
    /// midline, its top to the eye; its front is laid top side down on the face of the stone that looks at us, tip trailing,
    /// and dragged up it; then the tip comes free and it goes back. What gets wet and when is the rule of 2026-11-05, kept to
    /// the letter (<see cref="WetPoint"/>): only the tongue one sees changed. The form is <see cref="TongueShape"/>, a mesh
    /// skinned to a row of bones; where the bones go is <see cref="TonguePose"/>; the stone's face is read from the view's own
    /// surface map, whole, in one pass a frame (no physics: a held thing's collider is not where the thing is, the simulation being stepped by script).
    /// </summary>
    [DefaultExecutionOrder(-5)]   // its LateUpdate comes before the hand's and the session's, as its coroutine came between Update and LateUpdate
    public sealed class Tongue : MonoBehaviour
    {
        public float PassSeconds = 1.6f;
        public float ContactRadiusRadians = 0.6f;   // a 35° cap around the contact, whatever the pebble's orientation (2026-11-06; the UV disc vanished near a pole)
        public float StartBelow = 0.22f;            // metres under the pebble: where the wet path starts
        /// <summary>Where the tongue comes from, in the camera's space: under the frame, on the midline (by eye, 2026-11-24).</summary>
        [NonSerialized] public Vector3 Mouth = new Vector3(0f, -0.13f, 0.12f);   // not kept by the scene: the code's value is the look (a scene keeps the value of the day it was built)
        /// <summary>How much of the front lies on the stone at the height of the drag, metres (by eye, 2026-11-24: 2.5 cm folded the tongue where it is widest and the eye saw a board's end; at 1.2 the fold is in the round of the tip).</summary>
        [NonSerialized] public float Laid = 0.012f;
        public bool Passing { get; private set; }

        public const float BackSeconds = 0.5f;
        /// <summary>The front is laid between these two points of the pass and comes free between the next two (by eye, 2026-11-24).</summary>
        public const float LayFrom = 0.16f, LayTo = 0.30f, LiftFrom = 0.82f, LiftTo = 0.98f;
        /// <summary>The tongue is at the stone by this point of the pass (by eye, 2026-11-24): the wet path comes up from far under the thing over a third of the pass and wets its foot on the way; a tongue that came as late left the foot wet before it was licked.</summary>
        public const float ReachBy = 0.16f;
        const int BelowSamples = 8, Bins = 41;
        const float BelowStep = 0.005f;        // metres between two points of the face handed to the solve, under the contact
        const float BinStep = 0.004f;          // the face is read every 4 mm of height, 8 cm either side of the thing's centre
        const float StripHalfWidth = 0.003f;   // from the vertices within 3 mm of the plane of the stroke
        /// <summary>How far the fold's top stands over the contact: the bend's radius and half the tongue there (by eye, 2026-11-24).</summary>
        public const float Hump = TonguePose.BendRadius + 0.004f;
        const float OverHead = 0.01f;          // the wet point this far over the stone's head: the front has left the face
        const float RoomMin = 0.004f;          // under this much face below the edge, the tongue only touches with its tip
        const float MaxTilt = 30f;             // degrees: a facet that looks at the sky is not followed (the tongue would fold right over)
        const float FollowPerSecond = 30f;     // the contact's depth and slope ease toward what is read: a map of vertices hops from one to the next
        const float MouthOut = 0.03f;          // the tip waits this far out of the mouth

        SkinnedMeshRenderer rend;
        Transform[] bones;
        readonly Vector3[] points = new Vector3[TongueShape.Bones];
        readonly Quaternion[] turns = new Quaternion[TongueShape.Bones];
        readonly float[] spreads = new float[TongueShape.Bones];
        readonly Vector3[] below = new Vector3[BelowSamples];
        readonly float[] depths = new float[Bins];
        readonly bool[] met = new bool[Bins];

        FoundView target; Transform eye; Action done; Camera lens;
        float radius, pass, back, depth, lay; bool backing, depthKnown;
        Vector3 slope, lastTip;

        /// <summary>How far up the face the wet path is, in radii of the thing, at a point e of the pass (0 to 1): from under it to over it.</summary>
        public static float Sweep(float e) => Mathf.Lerp(-1.1f, 0.9f, e);

        /// <summary>The path comes up from under the thing over the first third of the pass.</summary>
        public static float Rise(float e) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e * 3f));

        /// <summary>Only between the thing's foot and its head does the path wet it.</summary>
        public static bool Wets(float e) { float s = Sweep(e); return s > -1f && s < 1f; }

        /// <summary>
        /// The point the wet path passes at e (world): from under the thing, up the side that faces the eye, then on above it.
        /// The wetness is painted around the direction of this point seen from the thing's centre.
        /// </summary>
        public static Vector3 WetPoint(Vector3 thing, Vector3 toEye, Vector3 up, float radius, float startBelow, float e)
        {
            Vector3 onSurface = thing + toEye * radius + up * (Sweep(e) * radius);
            Vector3 under = thing - up * startBelow;
            return Vector3.Lerp(under, onSurface, Rise(e));
        }

        /// <summary>How much the front of the tongue lies on the stone at e: 0 free, 1 laid.</summary>
        public static float Lay(float e) => Ramp(LayFrom, LayTo, e) * (1f - Ramp(LiftFrom, LiftTo, e));

        /// <summary>0 under a, 1 over b, eased between (Mathf.SmoothStep is another thing: it blends two values).</summary>
        static float Ramp(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        void Awake() => Build();

        // After every Awake: the renderer's material is then the one that will be drawn (WritesMotionVectors gives it a copy).
        void Start() { if (rend != null) TongueLook.Write(rend.sharedMaterial); }

        /// <summary>Makes the mesh, the bones and the renderer if they are not there (a bare rig, an older scene with a mesh renderer). Hidden until a pass.</summary>
        public void Build()
        {
            if (bones != null) return;
            rend = GetComponent<SkinnedMeshRenderer>();
            if (rend == null)
            {
                var old = GetComponent<MeshRenderer>();
                if (old == null) rend = gameObject.AddComponent<SkinnedMeshRenderer>();
                else
                {
                    // Two renderers do not share an object: the skin goes on a child and takes the old one's material.
                    old.enabled = false;
                    var skin = new GameObject("TongueSkin");
                    skin.transform.SetParent(transform, false);
                    rend = skin.AddComponent<SkinnedMeshRenderer>();
                    rend.sharedMaterial = old.sharedMaterial;
                }
            }
            bones = new Transform[TongueShape.Bones];
            for (int i = 0; i < bones.Length; i++)
            {
                var b = new GameObject("TongueBone" + i).transform;
                b.SetParent(transform, false);   // side by side, not a chain: a bone's spread must not reach the next one
                b.localPosition = new Vector3(0f, 0f, i * TongueShape.Length / TongueShape.Bones);
                bones[i] = b;
            }
            rend.sharedMesh = TongueShape.Build();
            rend.bones = bones;
            rend.rootBone = bones[0];
            rend.updateWhenOffscreen = true;   // the bones go far from where the mesh was bound
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // most of it is out of the frame, some of it behind the eye: its shadow on the sand would be a body's without a body
            rend.enabled = false;
        }

        void OnDestroy()
        {
            if (rend != null && rend.sharedMesh != null)
            {
                var m = rend.sharedMesh; rend.sharedMesh = null;
                if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
            }
        }

        public void Pass(FoundView target, Transform camera, Action done)
        {
            if (Passing) return;
            // Nothing to lick, no eye, or a tongue that will not be ticked: the lick is over at once. The session leaves its licking only on this word.
            if (target == null || camera == null || !isActiveAndEnabled) { done?.Invoke(); return; }
            Build();
            this.target = target; eye = camera; this.done = done;
            var r = target.GetComponent<Renderer>();
            radius = r != null ? r.bounds.extents.magnitude * 0.8f : 0.03f;
            pass = 0f; back = 0f; backing = false; depthKnown = false; slope = Vector3.zero; lay = 0f;
            lens = camera.GetComponent<Camera>(); RootHighest = TipHighest = float.NegativeInfinity;
            Passing = true;
            lastTip = MouthPoint(eye.TransformPoint(Mouth), target.transform.position);
            rend.enabled = true;
            Place(lastTip);
        }

        void LateUpdate()
        {
            if (Passing) Tick(Time.deltaTime);
        }

        void OnDisable() => Stop();

        /// <summary>Ends a pass where it is (the component or its object goes off: nothing would tick it to its end, and the session waits for that end to leave its licking).</summary>
        public void Stop() { if (Passing) Finish(); }

        /// <summary>One frame of a pass (LateUpdate calls it; tests too).</summary>
        public void Tick(float dt)
        {
            if (!Passing) return;
            if (eye == null) { Finish(); return; }
            if (!backing && target == null) backing = true;   // the thing left the hand or the world: the tongue goes back from where it is
            Vector3 mouth = eye.TransformPoint(Mouth);
            if (!backing)
            {
                pass += dt / Mathf.Max(PassSeconds, 1e-3f);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pass));
                var thing = target.transform;
                Vector3 centre = thing.position, up = eye.up;
                Vector3 toEye = (eye.position - centre).normalized;
                if (Wets(e))
                {
                    Vector3 wet = WetPoint(centre, toEye, up, radius, StartBelow, e);
                    target.PaintWetDirection(thing.InverseTransformDirection((wet - centre).normalized).normalized, ContactRadiusRadians);
                }
                Drag(centre, toEye, up, mouth, e, dt);
                if (pass >= 1f) backing = true;
            }
            else
            {
                back += dt / BackSeconds;
                Vector3 home = MouthPoint(mouth, lastTip);
                Place(Vector3.Lerp(lastTip, home, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(back))));
                if (back >= 1f) Finish();
            }
        }

        void Finish()
        {
            if (rend != null) rend.enabled = false;
            Passing = false;
            target = null; eye = null;
            var d = done; done = null;
            d?.Invoke();
        }

        /// <summary>Where the tip waits: a little out of the mouth, toward where it is going.</summary>
        Vector3 MouthPoint(Vector3 mouth, Vector3 toward)
        {
            Vector3 d = toward - mouth;
            return mouth + (d.sqrMagnitude > 1e-8f ? d.normalized : eye.forward) * MouthOut;
        }

        /// <summary>
        /// The tongue at e of the pass: on its way to the stone, then laid on its face, then leaving it. What the eye follows is
        /// the fold's top, the edge of the tongue against the stone: it climbs the face where the wet path is, the laid front
        /// hanging under it. The wet path starts far under the stone and goes on over its head (it is drawn on a sphere larger
        /// than the stone); the tongue does neither: it waits at the stone's foot, its tip on it, lays down as much of its front
        /// as the face under its edge can take, stops at the head and comes free there.
        /// </summary>
        void Drag(Vector3 centre, Vector3 toEye, Vector3 up, Vector3 mouth, float e, float dt)
        {
            float reach = Ramp(0f, ReachBy, e);
            float wetHeight = Sweep(e) * radius;
            float k = 1f - Mathf.Exp(-FollowPerSecond * dt);

            // The face that looks at the eye, read whole from the thing itself in one pass.
            bool face = target.FaceProfile(toEye, up, BinStep, StripHalfWidth, depths, met, out float foot, out float head);
            float edge = face ? Mathf.Clamp(wetHeight, foot, head) : wetHeight;
            float room = face ? edge - foot : 0f;
            float over = face ? Mathf.Max(0f, wetHeight - head) : 0f;
            float wantedLay = Lay(e) * Ramp(0.9f, 1f, reach) * Ramp(RoomMin, Hump + Laid, room) * (1f - Ramp(0f, OverHead, over));
            lay = Mathf.Lerp(lay, wantedLay, k);

            float height = edge - Hump * lay;                 // the contact: where the fold begins, under its top
            if (face) height = Mathf.Max(height, foot);
            float dC = 0f;
            bool known = face && DepthAt(height, out dC);
            float wanted = known ? dC : (depthKnown ? depth : radius);
            depth = depthKnown ? Mathf.Lerp(depth, wanted, k) : wanted; depthKnown = true;

            Vector3 n = known ? FaceNormal(toEye, up, -BinStep, depths, met, height / BinStep + (Bins - 1) * 0.5f, MaxTilt) : toEye;
            slope = slope == Vector3.zero ? n : Vector3.Slerp(slope, n, k);

            int count = 0;
            if (known && lay > 0f)
                for (int i = 1; i <= BelowSamples; i++)
                {
                    float h = height - i * BelowStep;
                    if (h < foot || !DepthAt(h, out float d)) break;
                    below[count++] = centre + up * h + toEye * (d + depth - dC);
                }

            Vector3 contact = centre + up * height + toEye * depth;
            Vector3 tip = Vector3.Lerp(MouthPoint(mouth, contact), contact, reach);
            lastTip = tip;
            Vector3 normal = Vector3.Slerp(toEye, slope, reach);
            TonguePose.Solve(mouth, tip, normal, up, new ReadOnlySpan<Vector3>(below, 0, count), lay, Laid, lay, points, turns, spreads);
            Write();
        }

        /// <summary>The face's depth toward the eye at a height above the thing's centre, between two bins of this frame's reading. False where they met nothing.</summary>
        bool DepthAt(float height, out float depthToEye)
        {
            float x = height / BinStep + (Bins - 1) * 0.5f;
            depthToEye = 0f;
            if (x < -0.5f || x > Bins - 0.5f) return false;
            int i = Mathf.Clamp(Mathf.FloorToInt(x), 0, Bins - 1), j = Mathf.Min(i + 1, Bins - 1);
            if (met[i] && met[j]) { depthToEye = Mathf.Lerp(depths[i], depths[j], Mathf.Clamp01(x - i)); return true; }
            if (met[i] && x - i <= 0.5f) { depthToEye = depths[i]; return true; }
            if (met[j] && x - i > 0.5f) { depthToEye = depths[j]; return true; }
            return false;
        }

        /// <summary>
        /// The way the face looks at a place among readings of its depth toward the eye (one every <paramref name="step"/> going
        /// down, or going up when the step is negative; <paramref name="index"/> the place among them): a line fitted through the readings within a step and a half,
        /// for a map of vertices hops by a millimetre; never more than <paramref name="maxTiltDegrees"/> off the eye, for a
        /// facet that looks at the sky cannot be lain on from below. Fewer than two readings there: it looks at the eye.
        /// </summary>
        public static Vector3 FaceNormal(Vector3 toEye, Vector3 up, float step, ReadOnlySpan<float> depths, ReadOnlySpan<bool> met, float index, float maxTiltDegrees)
        {
            int n = 0; float sh = 0f, sd = 0f, shh = 0f, shd = 0f;
            for (int i = 0; i < depths.Length && i < met.Length; i++)
            {
                if (!met[i] || Mathf.Abs(i - index) > 1.75f) continue;
                float h = -i * step, d = depths[i];
                n++; sh += h; sd += d; shh += h * h; shd += h * d;
            }
            float spread = n * shh - sh * sh;
            if (n < 2 || spread < 1e-12f) return toEye;
            float slope = (n * shd - sh * sd) / spread;             // depth gained per metre going up
            Vector3 along = (up + toEye * slope).normalized;
            Vector3 across = toEye - Vector3.Dot(toEye, along) * along;
            if (across.sqrMagnitude < 1e-10f) return toEye;
            return Vector3.RotateTowards(toEye, across.normalized, maxTiltDegrees * Mathf.Deg2Rad, 0f);
        }

        /// <summary>A straight tongue, its tip at a point (on the way in before the stone is there to read, and on the way back).</summary>
        void Place(Vector3 tip)
        {
            Vector3 mouth = eye.TransformPoint(Mouth);
            Vector3 toMouth = mouth - tip;
            Vector3 normal = toMouth.sqrMagnitude > 1e-8f ? toMouth.normalized : -eye.forward;
            TonguePose.Solve(mouth, tip, normal, eye.up, ReadOnlySpan<Vector3>.Empty, 0f, 0f, 0f, points, turns, spreads);
            Write();
        }

        void Write()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].SetPositionAndRotation(points[i], turns[i]);
                float s = spreads[i];
                bones[i].localScale = new Vector3(s, 1f / s, 1f);   // wider, thinner: the section's area holds
            }
            if (lens != null)
            {
                int last = bones.Length - 1;
                RootHighest = Mathf.Max(RootHighest, HeightInFrame(points[0]));
                TipHighest = Mathf.Max(TipHighest, HeightInFrame(points[last] + turns[last] * Vector3.forward * (TongueShape.Length / TongueShape.Bones)));
            }
        }

        float HeightInFrame(Vector3 world)
        {
            Vector3 v = lens.WorldToViewportPoint(world);
            return v.z > lens.nearClipPlane ? v.y : float.NegativeInfinity;   // behind the eye: not in any frame
        }

        /// <summary>
        /// The highest the root's open end and the tip came in the frame during the last pass (0 the bottom edge, 1 the top; minus
        /// infinity: never in front of the eye, or no camera on the eye). The smoke reads them: a root above 0 is a tongue cut
        /// off in mid air, which only the eye would otherwise find (2026-11-24).
        /// </summary>
        public float RootHighest { get; private set; } = float.NegativeInfinity;
        public float TipHighest { get; private set; } = float.NegativeInfinity;

        /// <summary>The bones as they stand (tests and scripted looks).</summary>
        public Transform[] BonesNow => bones;

        /// <summary>How much of the front lies on the stone now, 0 to 1 (scripted looks).</summary>
        public float LayNow => lay;
    }
}
