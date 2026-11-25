using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The thumb on the stone's face. Plan 24b (2026-11-23: the thumb's position was not anatomically correct, its
    /// joints should face the camera; then a video of a hand): the thumb nearly straight in the line
    /// of the hand, its back and nail toward the eye, rubbing by stretching and bending along its own length. Plan 24c (2026-11-24, the same
    /// video: the joints were not in the right places): the pad keeps that path, and the column behind it is a thumb's: three
    /// bones from a base near the wrist, the metacarpal (thumb_01) swinging about it, the two other joints bent within a thumb's range, all
    /// in one plane: the face's normal's when stretched (the knuckles and the nail toward the eye), rolled toward the index as it bends.
    /// </summary>
    public static class ThumbPose
    {
        // Where the pad goes (plan 24b, kept by plan 24c): the place the tip of a two-bone thumb would reach from the animation's thumb_02,
        // its last joint bent by these degrees at the stroke's two ends and thumb_02 tilted onto the face (<see cref="Joints"/>). No bone
        // is posed with them any more: they draw the pad's path and nothing else. 6 to 38, then 2 to 50, swept too little (2026-11-23: the area covered
        // by the thumb was not large enough, and the real range was to be read off a video of a hand). In a reference video of a hand (the first second, the index ring as the
        // fixed mark) the tip travels about 3 cm, half the thumb. So: 15 degrees past straight to 110 bent, the path's thumb_02 free to
        // rise 65 degrees off the face; the tip travels 42 to 50 per cent of the two bones' length (24 mm on the tests' thumb).
        public const float FlexStretched = -15f, FlexBent = 110f;
        public const float TiltMin = -65f, TiltMax = 80f;               // how far the path's thumb_02 may lean toward the face (degrees below the face's plane)

        // Plan 24c. 2026-11-24, of the same video at 0:07: the joints were not in the right places; the thumb's movement
        // itself was right, but not the carpometacarpal joint. Measured that day: thumb_01 stood still while the two
        // phalanges did everything (the last joint to 110 degrees, the middle one at any angle), and the rig roots thumb_01 59 mm from the
        // wrist bone, in the middle of the ball of the thumb, with a 39 mm metacarpal: on a hand of this size (first phalanx 41 mm) the
        // metacarpal is about 53 mm and starts at the trapezium, right after the wrist. So the column turns about a base that share of
        // thumb_01's length BEHIND its root, in its own line (14 mm here), and thumb_01's root is carried round it.
        public const float CmcBackShare = 0.36f;
        // A thumb's ranges, degrees (AAOS: the middle joint bends 50 to 60 and does not go back; the last one 80, and a little past straight:
        // <see cref="Chain"/> takes a wish down to IpMin, the pose itself never asks for less than straight).
        public const float McpMin = 0f, McpMax = 60f, IpMin = -15f, IpMax = 80f;
        // The last joint's bend at the stroke's two ends, by eye against the video's frames at 0:06.6 (stretched) and 0:07.0 (bent), 2026-11-24. The
        // middle joint and the base then make the reach (46 to 60 degrees on a 6 cm pebble); when they cannot, the last joint gives (to 54
        // degrees on that pebble, 60 on an 8.6 cm one).
        public const float IpStretched = 0f, IpBent = 45f;
        // In the video's frame at 0:07 the bent thumb's big knuckle has gone up toward the index, the nail seen from its side: the plane the column
        // bends in rolls about the line from the base to the pad, from the eye's side (stretched: the nail to the eye, plan 24b) toward the
        // index (bent). By eye, 2026-11-24: 30 and 40 both read as the video's frame, 50 pinched the skin under the knuckle. The metacarpal then
        // swings about 24 degrees over a stroke (the video's: about 20 on the screen).
        public const float RollStretched = 0f, RollBent = 35f;
        // The roll fades out as the index's knuckle nears the plane it would roll from (within this distance of it, metres): there the
        // side to roll to is a coin's toss, and a toss that changed between two frames would throw the knuckle across (review, 2026-11-24).
        public const float RollFadeMetres = 0.02f;

        /// <summary>The roll of the bending plane toward the index for a stroke (-1 bent .. 1 stretched), degrees.</summary>
        public static float Roll(float stroke) => Mathf.Lerp(RollBent, RollStretched, (Mathf.Clamp(stroke, -1f, 1f) + 1f) * 0.5f);

        /// <summary>The last joint's bend for a stroke (-1..1): -1 bent toward the palm, +1 stretched.</summary>
        public static float Ip(float stroke) => Mathf.Lerp(IpBent, IpStretched, (Mathf.Clamp(stroke, -1f, 1f) + 1f) * 0.5f);

        /// <summary>
        /// The whole column, from its base <paramref name="c"/> (fixed): metacarpal, first and last phalanx, in the plane that holds the
        /// base, the pad's place <paramref name="pad"/> and <paramref name="n"/>, the side the knuckles bulge to (the face's normal, out
        /// of the stone, or that normal rolled: <see cref="Bulge"/>); every joint bends away from it. The last joint is bent by
        /// <paramref name="ipWanted"/> when the middle one can make the reach within its range; otherwise the middle one stops at its end
        /// and the last gives. False when no pose in a thumb's range puts the tip on <paramref name="pad"/>: too far, it lies straight
        /// toward it; too near, folded as far as a thumb folds. <paramref name="mcp"/> and <paramref name="ip"/>: the bends used, degrees.
        /// </summary>
        public static bool Chain(Vector3 c, float l1, float l2, float l3, Vector3 pad, Vector3 n, float ipWanted, out Vector3 j2, out Vector3 j3, out Vector3 tip, out float mcp, out float ip)
        {
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.back;
            var u = Vector3.ProjectOnPlane(pad - c, n);
            if (u.sqrMagnitude < 1e-12f) u = Vector3.ProjectOnPlane(Vector3.right, n);
            if (u.sqrMagnitude < 1e-12f) u = Vector3.ProjectOnPlane(Vector3.up, n);
            u.Normalize();
            float x = Vector3.Dot(pad - c, u), y = -Vector3.Dot(pad - c, n);   // y grows away from the knuckles' side, as the bends do
            float d = Mathf.Sqrt(x * x + y * y);
            // The tip seen from the base with the metacarpal along +x: reach and bearing for two bends.
            Vector2 Tip(float m, float i) { float a = m * Mathf.Deg2Rad, b = (m + i) * Mathf.Deg2Rad; return new Vector2(l1 + l2 * Mathf.Cos(a) + l3 * Mathf.Cos(b), l2 * Mathf.Sin(a) + l3 * Mathf.Sin(b)); }
            float Reach(float m, float i) => Tip(m, i).magnitude;
            // Bisection between a bend that reaches too far and one that reaches too short: on the last joint (the middle one held), or on
            // the middle one (the last held). Local functions, no delegate: this runs every frame a stone is held.
            float BetweenIp(float far, float near, float m) { for (int k = 0; k < 28; k++) { float mid = 0.5f * (far + near); if (Reach(m, mid) > d) far = mid; else near = mid; } return 0.5f * (far + near); }
            float BetweenMcp(float far, float near, float i) { for (int k = 0; k < 28; k++) { float mid = 0.5f * (far + near); if (Reach(mid, i) > d) far = mid; else near = mid; } return 0.5f * (far + near); }

            bool met = true;
            ip = Mathf.Clamp(ipWanted, IpMin, IpMax);
            if (Reach(McpMin, ip) <= d)
            {
                // Too far for this bend: the last joint straightens (from either side of straight), the middle one already at its end.
                mcp = McpMin;
                if (Reach(McpMin, 0f) <= d) { ip = 0f; met = Reach(McpMin, 0f) >= d - 1e-5f; }
                else ip = BetweenIp(0f, ip, McpMin);
            }
            else if (Reach(McpMax, ip) >= d)
            {
                // Too near: the middle joint is at its end, the last one bends on.
                mcp = McpMax;
                if (Reach(McpMax, IpMax) >= d) { ip = IpMax; met = Reach(McpMax, IpMax) <= d + 1e-5f; }
                else ip = BetweenIp(ip, IpMax, McpMax);
            }
            else mcp = BetweenMcp(McpMin, McpMax, ip);

            var t = Tip(mcp, ip);
            float lean = Mathf.Atan2(y, x) - Mathf.Atan2(t.y, t.x);   // the metacarpal's own lean, so the tip bears on the pad
            Vector3 Dir(float rad) => u * Mathf.Cos(rad) - n * Mathf.Sin(rad);
            j2 = c + Dir(lean) * l1;
            j3 = j2 + Dir(lean + mcp * Mathf.Deg2Rad) * l2;
            tip = j3 + Dir(lean + (mcp + ip) * Mathf.Deg2Rad) * l3;
            return met;
        }

        /// <summary>Plan 24b's bend for a stroke (-1..1; -1 bent toward the palm, +1 stretched): it still says where the pad goes (<see cref="Joints"/>).</summary>
        public static float Flex(float stroke) => Mathf.Lerp(FlexBent, FlexStretched, (Mathf.Clamp(stroke, -1f, 1f) + 1f) * 0.5f);

        /// <summary>
        /// The two joints after the metacarpal: from <paramref name="j2"/> (thumb_02's root, fixed), along <paramref name="toward"/> (in the
        /// face's plane), tilted down toward the face by the angle that puts the tip on the plane through <paramref name="target"/> whose
        /// normal is <paramref name="n"/> (out of the stone). False when no tilt in range reaches the plane (the nearest end is used).
        /// </summary>
        public static bool Joints(Vector3 j2, float l2, float l3, Vector3 target, Vector3 n, Vector3 toward, float flexDegrees, out Vector3 j3, out Vector3 tip)
        {
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.back;
            var u = Vector3.ProjectOnPlane(toward, n);
            if (u.sqrMagnitude < 1e-12f) u = Vector3.ProjectOnPlane(Vector3.right, n);
            u.Normalize();
            float height = Vector3.Dot(j2 - target, n);
            float Gap(float tiltDeg) { float a = tiltDeg * Mathf.Deg2Rad, b = (tiltDeg + flexDegrees) * Mathf.Deg2Rad; return height - l2 * Mathf.Sin(a) - l3 * Mathf.Sin(b); }
            float lo = TiltMin, hi = TiltMax, tilt;
            bool reach = true;
            if (Gap(lo) <= 0f) { tilt = lo; reach = false; }
            else if (Gap(hi) >= 0f) { tilt = hi; reach = false; }
            else
            {
                for (int i = 0; i < 24; i++) { float mid = 0.5f * (lo + hi); if (Gap(mid) > 0f) lo = mid; else hi = mid; }   // the gap falls as the tilt grows
                tilt = 0.5f * (lo + hi);
            }
            Vector3 Dir(float deg) { float r = deg * Mathf.Deg2Rad; return u * Mathf.Cos(r) - n * Mathf.Sin(r); }
            j3 = j2 + Dir(tilt) * l2;
            tip = j3 + Dir(tilt + flexDegrees) * l3;
            return reach;
        }

        /// <summary>
        /// Poses the three bones so the pad rests on the face where plan 24b put it (<see cref="Joints"/> from the animation's thumb_02:
        /// along the thumb, sliding with the stroke), the column solved from its base by <see cref="Chain"/> in the plane
        /// <see cref="Bulge"/> gives: thumb_01 swung about that base, thumb_02 and thumb_03 aimed, each rolled so its pad side
        /// (<paramref name="padLocal"/>, in its own space) looks away from the knuckles' side. <paramref name="indexSide"/>: a point on
        /// the index's side of the hand (its first knuckle); null on a rig without one: the plane then does not roll. When the pad is
        /// out of a thumb's reach the column does what it can (<see cref="Chain"/>) and the tip misses it along the line from the base.
        /// Call after the animation.
        /// </summary>
        public static void Pose(Transform[] bones, Vector3 tipLocal, Vector3 target, Vector3 faceNormal, float stroke, Vector3 padLocal, Vector3? indexSide)
        {
            if (bones == null || bones.Length != 3) return;
            Vector3 root = bones[0].position, j2Now = bones[1].position;
            float l2 = Vector3.Distance(j2Now, bones[2].position);
            float l3 = Vector3.Distance(bones[2].position, bones[2].TransformPoint(tipLocal));
            var n = faceNormal.sqrMagnitude > 1e-12f ? faceNormal.normalized : Vector3.back;
            Joints(j2Now, l2, l3, target, n, target - j2Now, Flex(stroke), out _, out var pad);
            var c = root - (j2Now - root) * CmcBackShare;
            var bulge = Bulge(c, pad, n, indexSide ?? c, indexSide.HasValue ? Roll(stroke) : 0f);
            Chain(c, Vector3.Distance(c, j2Now), l2, l3, pad, bulge, Ip(stroke), out var j2, out var j3, out var tip, out _, out _);
            Swing(bones[0], c, j2Now, j2);
            Aim(bones[1], bones[2].position, j3, bulge, padLocal);
            Aim(bones[2], bones[2].TransformPoint(tipLocal), tip, bulge, padLocal);
        }

        /// <summary>
        /// The side the knuckles bulge to: the face's normal <paramref name="n"/> (toward the eye) made square to the line from the base
        /// <paramref name="c"/> to the pad, then turned about that line by <paramref name="rollDegrees"/> toward
        /// <paramref name="indexSide"/> (a point on the index's side of the hand), less as that point nears the plane of the line and the
        /// normal (<see cref="RollFadeMetres"/>), not at all on it. <paramref name="n"/> itself when the line is the normal.
        /// </summary>
        public static Vector3 Bulge(Vector3 c, Vector3 pad, Vector3 n, Vector3 indexSide, float rollDegrees)
        {
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.back;
            var e = pad - c;
            if (e.sqrMagnitude < 1e-12f) return n;
            e.Normalize();
            var up = Vector3.ProjectOnPlane(n, e);
            if (up.sqrMagnitude < 1e-8f) return n;
            up.Normalize();
            var side = Vector3.Cross(e, up);
            float off = Vector3.Dot(side, indexSide - c);   // how far the index's knuckle is from the plane, and on which side
            float r = rollDegrees * Mathf.Deg2Rad * Mathf.Clamp(off / RollFadeMetres, -1f, 1f);
            return up * Mathf.Cos(r) + side * Mathf.Sin(r);
        }

        /// <summary>
        /// Turns <paramref name="bone"/> about <paramref name="pivot"/> (a point outside it, fixed) by the shortest turn that carries
        /// <paramref name="nextNow"/> to <paramref name="nextWanted"/>: its root goes round the pivot and it keeps its own twist. In the
        /// parent's space, as <see cref="Aim"/>.
        /// </summary>
        static void Swing(Transform bone, Vector3 pivot, Vector3 nextNow, Vector3 nextWanted)
        {
            var parent = bone.parent;
            Vector3 p = pivot, from = nextNow, to = nextWanted;
            if (parent != null) { p = parent.InverseTransformPoint(p); from = parent.InverseTransformPoint(from); to = parent.InverseTransformPoint(to); }
            from -= p; to -= p;
            if (from.sqrMagnitude < 1e-12f || to.sqrMagnitude < 1e-12f) return;
            var turn = Quaternion.FromToRotation(from, to);
            bone.localPosition = p + turn * (bone.localPosition - p);
            bone.localRotation = turn * bone.localRotation;
        }

        /// <summary>
        /// Turns <paramref name="bone"/> so the point <paramref name="nextNow"/> goes to <paramref name="nextWanted"/>, then rolls it about
        /// itself so its pad side looks along -<paramref name="n"/>. Done in the parent's space (vectors through the parent's full matrix):
        /// the left hand's root is mirrored, and a world rotation under a reflection turns the child the other way.
        /// </summary>
        static void Aim(Transform bone, Vector3 nextNow, Vector3 nextWanted, Vector3 n, Vector3 padLocal)
        {
            var parent = bone.parent;
            Vector3 from = nextNow - bone.position, to = nextWanted - bone.position, into = -n;
            if (parent != null) { from = parent.InverseTransformVector(from); to = parent.InverseTransformVector(to); into = parent.InverseTransformVector(into); }
            if (from.sqrMagnitude < 1e-12f || to.sqrMagnitude < 1e-12f) return;
            bone.localRotation = Quaternion.FromToRotation(from, to) * bone.localRotation;
            var axis = to.normalized;
            float intoSq = into.sqrMagnitude;
            var pad = Vector3.ProjectOnPlane(bone.localRotation * padLocal, axis);
            into = Vector3.ProjectOnPlane(into, axis);
            if (pad.sqrMagnitude < 1e-4f || into.sqrMagnitude < 1e-2f * intoSq) return;   // the bone looks straight at the eye: no roll to choose
            bone.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(pad, into, axis), axis) * bone.localRotation;   // a roll about the bone itself: the next joint stays put
        }
    }
}
