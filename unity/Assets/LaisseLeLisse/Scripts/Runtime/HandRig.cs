using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The first-person right hand (Ironbelly bare male arms, legacy rig). Lives on the prefab's
    /// root, parented under the camera. Only the right hand renders; a left-hander gets the same
    /// hand mirrored (negative x scale, Unity flips the culling). The hold pose is a frozen frame
    /// of the pack's Grab_SmallObject clip; the thumb stroke is procedural, applied after the
    /// Animation component has posed the hand.
    /// </summary>
    public sealed class HandRig : MonoBehaviour
    {
        public const string PrefabPath = "Assets/FPCivilianArms/FPHands/FPArms_Bare-Male/_prefabs/FPArms_Bare-Male_prefab.prefab";
        public static readonly Vector3 CameraOffset = new Vector3(0f, -1.6f, 0f);
        public static readonly string[] ThumbBoneNames = { "thumb_01_r", "thumb_02_r", "thumb_03_r" };

        public Handedness Handedness = Handedness.Right;
        public AnimationClip IdleClip;
        public AnimationClip GrabClip;
        [Range(0f, 1f)] public float HoldFrame01 = 0.4f;   // Grab_SmallObject frame in use; PoseFor sets it from the pebble's size
        public const float PinchFactor = 0.9f;             // the pinch closes to this fraction of the pebble's middle extent: fingertips press in a little
        public const float ClosingStart = 0.60f, ClosingEnd = 0.30f;   // Grab_SmallObject is open (14 cm) at 0.30-0.35 and closed (4.2 cm) from 0.60; scanned from closed to open (measured 2026-11-05)
        const float ClosingStep = 0.01f;
        public float SocketInset = 0f;                     // metres from the fingertip midpoint toward the palm (by eye, 2026-11-05)
        public float ThumbSweepDegrees = 18f;      // polishing, toward the palm (stroke < 0): the thumb sweeps along the pebble's edge, following the mouse (2026-11-06)
        public float ThumbSweepPlusDegrees = 8f;   // away from the palm (stroke > 0): shorter, or the tip leaves the stone (review of plan 5b)
        public float ThumbRestDegrees = 35f;       // while holding, the thumb lies over the facing side (probe captures: +X on thumb_01 lays it across; Y sweeps it left-right)
        public Vector3 ThumbSweepAxis = Vector3.up;
        public Transform Socket;

        public Transform[] ThumbBones { get; private set; } = new Transform[0];
        public Transform HandBone { get; private set; }
        public Transform ThumbTip { get; private set; }
        public Transform IndexTip { get; private set; }
        /// <summary>The index's first knuckle (index_01): the side of the hand a bending thumb's knuckle goes to (plan 24c).</summary>
        public Transform IndexKnuckle { get; private set; }
        /// <summary>The thumb's tip in thumb_03's space: the rig has no tip bone, so the last phalanx is prolonged (plan 10).</summary>
        public Vector3 ThumbTipLocal { get; private set; }
        /// <summary>Set by the session each frame the thumb is placed on the pebble's face: the procedural sweep then stands aside.</summary>
        public bool ThumbOnFace;
        /// <summary>The thumb goes onto the face and back off it over this time (review of plan 10: it popped on pick and release).</summary>
        public const float FaceRampSeconds = 0.25f;
        public float FaceWeight { get; private set; }
        Quaternion[] faceBefore = new Quaternion[0];

        public void TickFace(float dt) => FaceWeight = Mathf.MoveTowards(FaceWeight, ThumbOnFace ? 1f : 0f, dt / FaceRampSeconds);
        public const float TipExtension = 0.8f;   // the distal phalanx, as a share of the middle one

        Animation anim;
        float thumbStroke;
        bool holding;

        public void Attach(Transform camera)
        {
            transform.SetParent(camera, false);
            transform.localPosition = CameraOffset;
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(Handedness == Handedness.Left ? -1f : 1f, 1f, 1f);

            foreach (var r in GetComponentsInChildren<Renderer>(true))
                r.enabled = r.name == "Bare_Male_Hands_r";

            HandBone = FindBone("hand_r");
            ThumbTip = FindBone("thumb_03_r");
            IndexTip = FindBone("index_03_r");
            IndexKnuckle = FindBone("index_01_r");
            var thumbs = new List<Transform>();
            foreach (var n in ThumbBoneNames) { var b = FindBone(n); if (b != null) thumbs.Add(b); }
            ThumbBones = thumbs.ToArray();
            if (ThumbBones.Length >= 2)
            {
                Transform t2 = ThumbBones[ThumbBones.Length - 2], t3 = ThumbBones[ThumbBones.Length - 1];
                ThumbTipLocal = t3.InverseTransformPoint(t3.position + (t3.position - t2.position) * TipExtension);
            }

            if (Socket == null && HandBone != null)
            {
                var s = new GameObject("PebbleSocket").transform;
                s.SetParent(HandBone, false);
                if (ThumbTip != null && IndexTip != null)
                    s.position = (ThumbTip.position + IndexTip.position) * 0.5f;
                Socket = s;
            }

            anim = GetComponentInChildren<Animation>();
            if (anim != null)
            {
                if (IdleClip != null && anim.GetClip("Idle") == null) { IdleClip.legacy = true; IdleClip.wrapMode = WrapMode.Loop; anim.AddClip(IdleClip, "Idle"); }
                if (GrabClip != null && anim.GetClip("Hold") == null) { GrabClip.legacy = true; GrabClip.wrapMode = WrapMode.ClampForever; anim.AddClip(GrabClip, "Hold"); }
                if (IdleClip != null && Application.isPlaying) anim.Play("Idle");
            }
        }

        /// <summary>Exact-name bone lookup in the rig (null when absent).</summary>
        public Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>Thumb-to-index distance with the Hold clip sampled alone at this frame. The bones stay posed there until RestorePose.</summary>
        public float PinchAt(float frame01)
        {
            var st = anim != null && GrabClip != null ? anim["Hold"] : null;
            if (st == null || ThumbTip == null || IndexTip == null) return -1f;
            if (saved == null)
            {
                saved = new List<AnimationState>(); savedEnabled = new List<bool>(); savedWeight = new List<float>();
                foreach (AnimationState other in anim) { saved.Add(other); savedEnabled.Add(other.enabled); savedWeight.Add(other.weight); other.enabled = false; }
            }
            st.enabled = true; st.weight = 1f; st.time = GrabClip.length * frame01;
            anim.Sample();
            return Vector3.Distance(ThumbTip.position, IndexTip.position);
        }

        /// <summary>Puts the animation states back as they were before the first PinchAt and re-samples, so no sampled frame leaks into the rendered pose.</summary>
        public void RestorePose()
        {
            if (saved == null) return;
            for (int i = 0; i < saved.Count; i++) { saved[i].enabled = savedEnabled[i]; saved[i].weight = savedWeight[i]; }
            saved = null;
            if (anim.isPlaying) anim.Sample();
        }

        List<AnimationState> saved; List<bool> savedEnabled; List<float> savedWeight;

        /// <summary>The most closed frame of the closing segment whose pinch still fits a gap (scanned from closed to open in 1 % steps).</summary>
        public float FrameForPinch(float gap)
        {
            int steps = Mathf.RoundToInt((ClosingStart - ClosingEnd) / ClosingStep);
            for (int i = 0; i <= steps; i++)
            {
                float f = ClosingStart - i * ClosingStep;
                if (PinchAt(f) >= gap) return f;
            }
            return ClosingEnd;
        }

        /// <summary>
        /// Closes the hand on a pebble of this size (axis extents, any order): picks the frame whose
        /// pinch matches PinchFactor x the middle extent, re-centres the socket between the posed
        /// thumb and index tips (plus SocketInset toward the palm), then holds.
        /// </summary>
        public void PoseFor(Vector3 pebbleSize)
        {
            float a = pebbleSize.x, b = pebbleSize.y, c = pebbleSize.z;
            float middle = Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));
            HoldFrame01 = FrameForPinch(middle * PinchFactor);
            if (anim != null && GrabClip != null && anim["Hold"] != null)
            {
                PinchAt(HoldFrame01);   // bones posed at the chosen frame for the measurement below
                if (Socket != null && HandBone != null && ThumbTip != null && IndexTip != null)
                {
                    Vector3 mid = (ThumbTip.position + IndexTip.position) * 0.5f;
                    Vector3 towardPalm = (HandBone.position - mid).normalized;
                    Socket.position = mid + towardPalm * SocketInset;
                }
                RestorePose();
            }
            holding = false;   // force SetHoldPose to re-freeze at the new frame
            SetHoldPose(1f);
        }

        /// <summary>1 = closed on the pebble (Grab_SmallObject frozen at HoldFrame01), 0 = idle.</summary>
        public void SetHoldPose(float blend)
        {
            if (anim == null) return;
            bool wantHold = blend >= 0.5f;
            if (wantHold == holding && anim.isPlaying) return;
            holding = wantHold;
            if (wantHold && GrabClip != null)
            {
                var st = anim["Hold"];
                if (st == null) return;
                st.time = GrabClip.length * HoldFrame01;
                st.speed = 0f;
                anim.CrossFade("Hold", 0.3f);
            }
            else if (IdleClip != null)
            {
                anim.CrossFade("Idle", 0.3f);
            }
        }

        /// <summary>The thumb bones' pad side in their own space (plan 24b): -Y, so the nail (+Y) faces the eye. Found on 2026-11-23 by
        /// turning the thumb about itself on 4K captures (-Z put the nail on top, as seen on screen: the nail faced up instead of
        /// toward the camera); the same on the mirrored left hand.</summary>
        public static readonly Vector3 ThumbPadLocal = Vector3.down;

        /// <summary>
        /// Lays the thumb's pad on a point of the stone's face (plan 10, plans 24b and 24c: <see cref="ThumbPose"/>, the knuckles toward the eye,
        /// the whole column from its base),
        /// blended by <see cref="FaceWeight"/> so it does not pop. <paramref name="faceNormal"/> points out of the stone toward the eye;
        /// <paramref name="stroke"/> (-1..1, the session's) stretches and bends the thumb along its length, as a thumb rubs.
        /// Call after the hand is placed for the frame (the session's LateUpdate).
        /// </summary>
        public void PlaceThumb(Vector3 target, Vector3 faceNormal, float stroke = 0f)
        {
            if (ThumbBones.Length == 0 || FaceWeight <= 0f) return;
            if (faceBefore.Length != ThumbBones.Length) faceBefore = new Quaternion[ThumbBones.Length];
            for (int i = 0; i < faceBefore.Length; i++) faceBefore[i] = ThumbBones[i].localRotation;
            var rootBefore = ThumbBones[0].localPosition;   // plan 24c: thumb_01 swings about a base behind its root, so its root moves (the animation writes it back each frame)
            if (ThumbBones.Length == 3) ThumbPose.Pose(ThumbBones, ThumbTipLocal, target, faceNormal, -stroke, ThumbPadLocal, IndexKnuckle != null ? IndexKnuckle.position : (Vector3?)null);   // the session's stroke > 0 draws the tip back toward the hand: bent
            else ThumbIK.Solve(ThumbBones, ThumbTipLocal, target);
            if (FaceWeight >= 1f) return;
            for (int i = 0; i < faceBefore.Length; i++) ThumbBones[i].localRotation = Quaternion.Slerp(faceBefore[i], ThumbBones[i].localRotation, FaceWeight);   // local: parent to child stays consistent
            ThumbBones[0].localPosition = Vector3.Lerp(rootBefore, ThumbBones[0].localPosition, FaceWeight);
        }

        /// <summary>Thumb position across the pebble, -1..1, applied after the animation each frame.</summary>
        public void Thumb(float stroke) => thumbStroke = Mathf.Clamp(stroke, -1f, 1f);

        float restWeight;   // follows the 0.3 s crossfade of the hold pose so the rest does not pop

        void LateUpdate()
        {
            // The Animation component rewrites every bone each frame (a state stays "playing" at speed 0), so these multiplies do not accumulate.
            if (ThumbBones.Length == 0) return;
            TickFace(Time.deltaTime);
            restWeight = Mathf.MoveTowards(restWeight, holding ? 1f : 0f, Time.deltaTime / 0.3f);
            if (restWeight > 0f) ThumbBones[0].localRotation *= Quaternion.AngleAxis(ThumbRestDegrees * restWeight, Vector3.right);   // rest over the pebble's edge: thumb_01 only, the tip stays on the stone
            if (FaceWeight > 0f || Mathf.Approximately(thumbStroke, 0f)) return;
            float degrees = thumbStroke * (thumbStroke > 0f ? ThumbSweepPlusDegrees : ThumbSweepDegrees);
            if (Handedness == Handedness.Left) degrees = -degrees;   // the mirrored root flips the world sense of a local rotation
            ThumbBones[0].localRotation *= Quaternion.AngleAxis(degrees, ThumbSweepAxis);
            if (ThumbBones.Length > 1) ThumbBones[1].localRotation *= Quaternion.AngleAxis(degrees * 0.35f, ThumbSweepAxis);
        }
    }
}
