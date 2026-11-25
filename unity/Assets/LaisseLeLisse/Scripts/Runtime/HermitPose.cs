using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The crab's parts; each is a chain of segments (a claw: merus, carpus, hand; a walking leg: three; an eye: stalk, eye; an antenna: one).</summary>
    public enum HermitPart { ClawR, ClawL, Leg1R, Leg2R, Leg1L, Leg2L, EyeR, EyeL, AntennaR, AntennaL }

    /// <summary>
    /// The hermit crab's pose, pure maths. THE CRAB FRAME: origin at the shell's mouth centre, +z along the mouth's <c>Out</c>, +y the shell's up
    /// made square to it, +x the crab's right. The shell lies at negative z; "inside" is z &lt; 0. EVERY NUMBER HERE IS IN UNITS OF THE MOUTH'S
    /// RADIUS <c>s</c> (<see cref="Frame.Scale"/>): poses, <c>groundY</c>, segment lengths. <see cref="HermitBody"/> multiplies by <c>s</c>.
    /// A segment's pose is its joint (position) and its direction (local +z along the segment): a chain is posed by forward kinematics
    /// from a base and the segments' local turns. Every angle is a named constant; the look values are first guesses (Task 9 tunes them by eye).
    /// Rotations are Euler(pitchDownDegrees, yawDegrees): a positive yaw turns toward +x, so on the left (side -1) yaws are mirrored.
    /// </summary>
    public static class HermitPose
    {
        /// <summary>The crab's frame in the shell's local space.</summary>
        public readonly struct Frame
        {
            public readonly Vector3 Origin;
            public readonly Quaternion Rotation;
            public readonly float Scale;
            public Frame(Vector3 origin, Quaternion rotation, float scale) { Origin = origin; Rotation = rotation; Scale = scale; }
        }

        /// <summary>Origin at the mouth centre, +z along Out, +y the shell's local up made square to Out (the shell's +z when Out is near vertical), Scale the mouth's radius.</summary>
        public static Frame Of(CoilMouth mouth)
        {
            var o = mouth.Out.normalized;
            var up = Mathf.Abs(o.y) > 0.95f ? Vector3.forward : Vector3.up;
            up = (up - o * Vector3.Dot(up, o)).normalized;
            return new Frame(mouth.Centre, Quaternion.LookRotation(o, up), mouth.Radius);
        }

        // ---- sizes, in units of s ----
        public static readonly float[] ClawLengths = { 1.4f, 1.0f, 1.7f };
        static readonly float[] ClawRadiusBase = { 0.30f, 0.26f, 0.45f }, ClawRadiusTip = { 0.26f, 0.24f, 0.12f };   // the hand is 0.9 wide
        public const float LeftClawScale = 0.7f;
        public static readonly float[] LegLengths = { 1.6f, 1.3f, 1.5f };
        static readonly float[] LegRadiusBase = { 0.18f, 0.14f, 0.10f }, LegRadiusTip = { 0.14f, 0.10f, 0.07f };
        public const float EyeStalkLength = 1.0f, EyeLength = 0.2f, EyeRadius = 0.25f, EyeStalkRadius = 0.12f;
        public const float AntennaLength = 3.5f, AntennaRadius = 0.03f;

        public static float Length(HermitPart part, int k)
        {
            switch (part)
            {
                case HermitPart.ClawR: return ClawLengths[k];
                case HermitPart.ClawL: return ClawLengths[k] * LeftClawScale;
                case HermitPart.EyeR: case HermitPart.EyeL: return k == 0 ? EyeStalkLength : EyeLength;
                case HermitPart.AntennaR: case HermitPart.AntennaL: return AntennaLength;
                default: return LegLengths[k];
            }
        }

        /// <summary>The radii of a segment at its joint and at its far end.</summary>
        public static void Radii(HermitPart part, int k, out float atJoint, out float atEnd)
        {
            switch (part)
            {
                case HermitPart.ClawR: atJoint = ClawRadiusBase[k]; atEnd = ClawRadiusTip[k]; break;
                case HermitPart.ClawL: atJoint = ClawRadiusBase[k] * LeftClawScale; atEnd = ClawRadiusTip[k] * LeftClawScale; break;
                case HermitPart.EyeR: case HermitPart.EyeL:
                    if (k == 0) { atJoint = EyeStalkRadius; atEnd = 0.8f * EyeStalkRadius; } else { atJoint = EyeRadius; atEnd = 0.8f * EyeRadius; }
                    break;
                case HermitPart.AntennaR: case HermitPart.AntennaL: atJoint = AntennaRadius; atEnd = AntennaRadius / 3f; break;
                default: atJoint = LegRadiusBase[k]; atEnd = LegRadiusTip[k]; break;
            }
        }

        /// <summary>The far end of segment k of a part, in the frame the poses are in (the "tip" of a leg is <c>End(poses, leg, 2)</c>).</summary>
        public static Vector3 End(UnityEngine.Pose[] poses, HermitPart part, int k)
        {
            var p = poses[HermitBody.SegmentIndex(part, k)];
            return p.position + p.rotation * new Vector3(0f, 0f, Length(part, k));
        }

        // ---- the withdrawn pose: everything folded behind the mouth, every joint at z < 0 ----
        const float InsideZ = -1.4f, InsideEyeZ = -1.0f;
        const float FoldBackYaw = 180f, FoldAcrossYaw = 150f;   // the first segment points back, the second turns forward again, the third back

        // ---- the claws ----
        const float ClawShoulderX = 0.55f, ClawShoulderY = 0f, ClawShoulderZ = 0f;
        const float MerusPitch = 15f, MerusYaw = 30f, CarpusYaw = -60f, HandYaw = -45f;   // out and across the mouth
        const float ClawRaiseDegrees = 25f, ClawWaveDegrees = 10f, ClawWaveCycles = 1f;

        // ---- the walking legs ----
        const float HipX = 0.7f, HipY = -0.35f, Hip1Z = 0.15f, Hip2Z = -0.25f;
        const float FootOut = 1.0f, FootAhead = 0.9f;        // a foot's rest point, beside and ahead of its hip
        const float Stride = 0.5f, LiftHeight = 0.6f;       // half a step along z; how high the swing lifts the foot
        const float DactylDownDegrees = 60f;                // the last segment's slope as it meets the sand
        const float PaddleDrop = 1.0f, PaddleRadiusZ = 0.5f, PaddleRadiusY = 0.5f;   // in the hand: a foot circles a point this far under the hip
        const float StanceHalf = 0.5f;                      // a leg stands for the first half of its cycle

        // ---- the eyes and the antennae ----
        const float EyeBaseX = 0.3f, EyeBaseY = 0.45f, EyeBaseZ = 0.25f, EyeStalkPitch = -50f, EyeStalkYaw = 10f, EyePitch = 30f, EyeYaw = 5f;
        const float AntennaBaseX = 0.2f, AntennaBaseY = 0.35f, AntennaBaseZ = 0.3f;
        const float AntennaPitch = -10f, AntennaYaw = 25f, AntennaRaiseDegrees = 20f, AntennaWaveDegrees = 20f;

        // Scratch shared by every call: Pose is not re-entrant, main thread only.
        static readonly Quaternion[] outTurns = new Quaternion[3], inTurns = new Quaternion[3];

        static Quaternion Q(float pitchDown, float yaw) => Quaternion.Euler(pitchDown, yaw, 0f);

        /// <summary>
        /// Writes the crab-frame pose (units of s) of every segment into <paramref name="segments"/>, indexed by <see cref="HermitBody.SegmentIndex"/>.
        /// <paramref name="emerge"/> 0..1 (0: all inside, 1: out; eased), <paramref name="gait"/> in cycles (a leg's phase; also the clock of the waving),
        /// <paramref name="feel"/> 0..1 (antennae raised and waving, a claw raised), <paramref name="groundY"/> the sand's y in the frame (negative, units of s;
        /// NaN: in the hand, the legs paddle). No allocation.
        /// </summary>
        public static void Pose(float emerge, float gait, float feel, float groundY, UnityEngine.Pose[] segments)
        {
            float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(emerge));
            feel = Mathf.Clamp01(feel);
            for (int s = 0; s < 2; s++)
            {
                float sg = s == 0 ? 1f : -1f;
                Claw(s == 0 ? HermitPart.ClawR : HermitPart.ClawL, sg, e, gait, feel, segments);
                Eye(s == 0 ? HermitPart.EyeR : HermitPart.EyeL, sg, e, segments);
                Antenna(s == 0 ? HermitPart.AntennaR : HermitPart.AntennaL, sg, e, gait, feel, segments);
            }
            // 1R and 2L stand together while 1L and 2R swing: the alternating tripod-like gait
            Leg(HermitPart.Leg1R, 1f, Hip1Z, gait, e, groundY, segments);
            Leg(HermitPart.Leg2L, -1f, Hip2Z, gait, e, groundY, segments);
            Leg(HermitPart.Leg1L, -1f, Hip1Z, gait + 0.5f, e, groundY, segments);
            Leg(HermitPart.Leg2R, 1f, Hip2Z, gait + 0.5f, e, groundY, segments);
        }

        static void Fold(float sg, int n, Quaternion[] t)
        {
            t[0] = Q(0f, FoldBackYaw);
            if (n > 1) t[1] = Q(0f, -sg * FoldAcrossYaw);
            if (n > 2) t[2] = Q(0f, sg * FoldAcrossYaw);
        }

        // Forward kinematics from a base: the base and every local turn are blended between the folded and the out pose.
        static void Chain(HermitPart part, int n, Vector3 baseIn, Vector3 baseOut, float e, UnityEngine.Pose[] dst)
        {
            var pos = Vector3.Lerp(baseIn, baseOut, e);
            var rot = Quaternion.identity;
            for (int k = 0; k < n; k++)
            {
                rot = rot * Quaternion.Slerp(inTurns[k], outTurns[k], e);
                dst[HermitBody.SegmentIndex(part, k)] = new UnityEngine.Pose(pos, rot);
                pos += rot * new Vector3(0f, 0f, Length(part, k));
            }
        }

        static void Claw(HermitPart part, float sg, float e, float gait, float feel, UnityEngine.Pose[] dst)
        {
            Fold(sg, 3, inTurns);
            float wave = Mathf.Sin(2f * Mathf.PI * (gait * ClawWaveCycles + (sg > 0f ? 0f : 0.5f)));
            outTurns[0] = Q(MerusPitch - feel * (ClawRaiseDegrees + ClawWaveDegrees * wave), sg * MerusYaw);
            outTurns[1] = Q(0f, sg * CarpusYaw);
            outTurns[2] = Q(0f, sg * HandYaw);
            Chain(part, 3, new Vector3(sg * ClawShoulderX, -0.1f, InsideZ), new Vector3(sg * ClawShoulderX, ClawShoulderY, ClawShoulderZ), e, dst);
        }

        static void Eye(HermitPart part, float sg, float e, UnityEngine.Pose[] dst)
        {
            inTurns[0] = Q(0f, FoldBackYaw); inTurns[1] = Quaternion.identity;
            outTurns[0] = Q(EyeStalkPitch, sg * EyeStalkYaw);
            outTurns[1] = Q(EyePitch, sg * EyeYaw);
            Chain(part, 2, new Vector3(sg * EyeBaseX, 0.3f, InsideEyeZ), new Vector3(sg * EyeBaseX, EyeBaseY, EyeBaseZ), e, dst);
        }

        static void Antenna(HermitPart part, float sg, float e, float gait, float feel, UnityEngine.Pose[] dst)
        {
            inTurns[0] = Q(0f, FoldBackYaw);
            float wave = Mathf.Sin(2f * Mathf.PI * (gait + (sg > 0f ? 0f : 0.25f)));
            outTurns[0] = Q(AntennaPitch - feel * AntennaRaiseDegrees, sg * (AntennaYaw + feel * AntennaWaveDegrees * wave));
            Chain(part, 1, new Vector3(sg * AntennaBaseX, 0.2f, InsideEyeZ), new Vector3(sg * AntennaBaseX, AntennaBaseY, AntennaBaseZ), e, dst);
        }

        static void Leg(HermitPart part, float sg, float hipZ, float phase, float e, float groundY, UnityEngine.Pose[] dst)
        {
            var hip = new Vector3(sg * HipX, HipY, hipZ);
            float u = phase - Mathf.Floor(phase);
            float zc = hipZ + FootAhead, x = hip.x + sg * FootOut;
            Vector3 foot;
            if (float.IsNaN(groundY))
            {
                // in the hand: the foot circles a point under the hip, once a cycle
                float a = 2f * Mathf.PI * u;
                foot = new Vector3(x, HipY - PaddleDrop + PaddleRadiusY * Mathf.Sin(a), zc + PaddleRadiusZ * Mathf.Cos(a));
            }
            else if (u < StanceHalf)
            {
                // stance: on the sand, carried from ahead to behind
                float t = u / StanceHalf;
                foot = new Vector3(x, groundY, zc + Stride * (1f - 2f * t));
            }
            else
            {
                // swing: lifted and carried back ahead
                float t = (u - StanceHalf) / (1f - StanceHalf);
                foot = new Vector3(x, groundY + LiftHeight * Mathf.Sin(Mathf.PI * t), zc - Stride + 2f * Stride * t);
            }
            Fold(sg, 3, inTurns);
            Reach(hip, foot, outTurns);
            Chain(part, 3, new Vector3(sg * HipX * 0.85f, -0.3f, InsideZ), hip, e, dst);
        }

        /// <summary>
        /// The three local turns that put the end of the leg on <paramref name="foot"/>: the last segment is held at <see cref="DactylDownDegrees"/>
        /// (down and away from the body), so the wrist is known, and the first two are a two-bone solution in the vertical plane through the hip and the foot, knee up.
        /// A foot out of reach is approached as far as the leg stretches.
        /// </summary>
        static void Reach(Vector3 hip, Vector3 foot, Quaternion[] turns)
        {
            var flat = new Vector3(foot.x - hip.x, 0f, foot.z - hip.z);
            var d = flat.sqrMagnitude > 1e-8f ? flat.normalized : Vector3.forward;
            float down = DactylDownDegrees * Mathf.Deg2Rad;
            var dactyl = d * Mathf.Cos(down) + Vector3.down * Mathf.Sin(down);
            var w = foot - dactyl * LegLengths[2] - hip;
            float wu = Vector3.Dot(w, d), wv = w.y;
            float l1 = LegLengths[0], l2 = LegLengths[1];
            float dist = Mathf.Clamp(Mathf.Sqrt(wu * wu + wv * wv), Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.01f);
            float a = Mathf.Atan2(wv, wu);
            float alpha = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
            float t1 = a + alpha;                                           // the thigh rises above the hip-wrist line: the knee is up
            float kneeU = l1 * Mathf.Cos(t1), kneeV = l1 * Mathf.Sin(t1);
            float s2u = dist * Mathf.Cos(a) - kneeU, s2v = dist * Mathf.Sin(a) - kneeV;
            var dir1 = d * Mathf.Cos(t1) + Vector3.up * Mathf.Sin(t1);
            var dir2 = (d * s2u + Vector3.up * s2v).normalized;
            var r1 = Quaternion.LookRotation(dir1, Vector3.up);
            var r2 = Quaternion.LookRotation(dir2, Vector3.up);
            var r3 = Quaternion.LookRotation(dactyl, Vector3.up);
            turns[0] = r1;
            turns[1] = Quaternion.Inverse(r1) * r2;
            turns[2] = Quaternion.Inverse(r2) * r3;
        }
    }
}
