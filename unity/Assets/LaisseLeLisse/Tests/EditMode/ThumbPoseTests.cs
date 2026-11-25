using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ThumbPoseTests
    {
        // Plan 24b (2026-11-23, with a video of a hand): the thumb nearly straight in the line of the hand, its back and nail
        // toward the eye, rubbing by stretching and bending along its length.
        // Plan 24c (2026-11-24, of the same video at 0:07): the joints were not in the right places, the thumb's movement
        // itself was right but not the carpometacarpal joint: the pad keeps plan 24b's path; behind it the whole column turns
        // about its true base near the wrist, each joint stays in a thumb's range, and the big knuckle goes toward the index as it bends.

        static readonly Vector3 Face = Vector3.back;   // the face looks at an eye on -z
        static readonly Vector3 J2 = new Vector3(0.05f, -0.01f, -0.012f);   // thumb_02's root: in front of the face, to its right

        [Test]
        public void Joints_TipOnTheFace_BonesKeepTheirLengths()
        {
            Assert.That(ThumbPose.Joints(J2, 0.03f, 0.025f, Vector3.zero, Face, -J2, ThumbPose.Flex(0f), out var j3, out var tip), Is.True);
            Assert.That(Vector3.Dot(tip, Face), Is.EqualTo(0f).Within(1e-4f), "the pad meets the face's plane");
            Assert.That(Vector3.Distance(J2, j3), Is.EqualTo(0.03f).Within(1e-4f));
            Assert.That(Vector3.Distance(j3, tip), Is.EqualTo(0.025f).Within(1e-4f));
            Assert.That(Vector3.Dot(j3, Face), Is.GreaterThan(0f), "the joint stays on the eye's side of the face");
        }

        [Test]
        public void Joints_NearlyStraight_InTheLineFromTheBase()
        {
            ThumbPose.Joints(J2, 0.03f, 0.025f, Vector3.zero, Face, -J2, ThumbPose.Flex(1f), out var j3, out var tip);
            Assert.That(Vector3.Angle(j3 - J2, tip - j3), Is.EqualTo(Mathf.Abs(ThumbPose.FlexStretched)).Within(0.5f), "stretched: barely bent (a little past straight, as a pressing thumb)");
            var u = Vector3.ProjectOnPlane(-J2, Face).normalized;
            Assert.That(Vector3.Angle(Vector3.ProjectOnPlane(tip - J2, Face), u), Is.LessThan(0.5f), "pointing from the base toward the contact");
        }

        [Test]
        public void Stroke_StretchesAndBendsAlongTheThumb()
        {
            ThumbPose.Joints(J2, 0.03f, 0.025f, Vector3.zero, Face, -J2, ThumbPose.Flex(1f), out _, out var stretched);
            ThumbPose.Joints(J2, 0.03f, 0.025f, Vector3.zero, Face, -J2, ThumbPose.Flex(-1f), out _, out var bent);
            var u = Vector3.ProjectOnPlane(-J2, Face).normalized;
            // 2026-11-23: the area covered by the thumb was not large enough, it could fold back a little more:
            // the 2 to 50 degree bend swept 5 mm here. The video: the tip travels about half the thumb; at least 40 per cent of these two bones.
            Assert.That(Vector3.Dot(stretched - J2, u), Is.GreaterThan(Vector3.Dot(bent - J2, u) + 0.4f * (0.03f + 0.025f)), "stretched reaches farther along the thumb, over about half its length");
            Assert.That(ThumbPose.Flex(-1f), Is.EqualTo(ThumbPose.FlexBent));
            Assert.That(ThumbPose.Flex(1f), Is.EqualTo(ThumbPose.FlexStretched));
        }

        [Test]
        public void Joints_FaceOutOfReach_UsesTheNearestTilt()
        {
            var high = new Vector3(0.05f, -0.01f, -0.3f);   // far in front of the face: no tilt reaches it
            Assert.That(ThumbPose.Joints(high, 0.03f, 0.025f, Vector3.zero, Face, -high, 10f, out var j3, out _), Is.False);
            Assert.That(Vector3.Distance(high, j3), Is.EqualTo(0.03f).Within(1e-4f));
        }

        static Transform[] Chain(out GameObject root, bool mirrored = false)
        {
            root = new GameObject("ThumbRoot");
            if (mirrored) root.transform.localScale = new Vector3(-1f, 1f, 1f);   // the left hand's root
            root.transform.position = new Vector3(0.09f, -0.03f, -0.01f);
            root.transform.rotation = Quaternion.Euler(10f, 40f, 70f);
            var a = new GameObject("t1").transform; a.SetParent(root.transform, false);
            var b = new GameObject("t2").transform; b.SetParent(a, false); b.localPosition = new Vector3(0.04f, 0f, 0f);
            var c = new GameObject("t3").transform; c.SetParent(b, false); c.localPosition = new Vector3(0.03f, 0f, 0f);
            return new[] { a, b, c };
        }

        const float L1 = 0.054f, L2 = 0.04f, L3 = 0.03f;   // a thumb's column from its base: metacarpal, first phalanx, last phalanx to the pad
        static readonly Vector3 Base = new Vector3(0.09f, -0.02f, 0.02f);   // the base of the column: behind the face's plane, to its right

        /// <summary>The bend from a to b, degrees, positive toward the stone (the pads below lie to the left of <see cref="Base"/>).</summary>
        static float Bend(Vector3 a, Vector3 b) => Vector3.SignedAngle(a, b, Vector3.Cross(Face, Vector3.left));

        [Test]
        public void Chain_PadOnTheTarget_BonesKeepTheirLengths()
        {
            var pad = new Vector3(0.005f, -0.002f, 0f);
            Assert.That(ThumbPose.Chain(Base, L1, L2, L3, pad, Face, 30f, out var j2, out var j3, out var tip, out _, out _), Is.True);
            Assert.That(Vector3.Distance(tip, pad), Is.LessThan(2e-4f), "the pad goes where it is asked");
            Assert.That(Vector3.Distance(Base, j2), Is.EqualTo(L1).Within(1e-4f));
            Assert.That(Vector3.Distance(j2, j3), Is.EqualTo(L2).Within(1e-4f));
            Assert.That(Vector3.Distance(j3, tip), Is.EqualTo(L3).Within(1e-4f));
        }

        [Test]
        public void Chain_EveryJointInAThumbsRange_AndBentTowardThePad()
        {
            // The ranges of a thumb (AAOS: the middle joint bends 0 to 50 or 60 degrees and does not go back; the last one 80, and a
            // little past straight). Plan 24b bent the last joint 110 degrees and left the first two bones at any angle to each other.
            for (float reach = 0.035f; reach <= 0.125f; reach += 0.005f)
                for (float lift = -0.02f; lift <= 0.021f; lift += 0.01f)
                    foreach (float wanted in new[] { ThumbPose.IpStretched, 0f, 40f, ThumbPose.IpBent })
                    {
                        var pad = Base + Vector3.left * reach + Face * lift;
                        ThumbPose.Chain(Base, L1, L2, L3, pad, Face, wanted, out var j2, out var j3, out var tip, out float mcp, out float ip);
                        string at = "reach " + reach + " lift " + lift + " wanted " + wanted;
                        Assert.That(mcp, Is.InRange(ThumbPose.McpMin - 0.01f, ThumbPose.McpMax + 0.01f), "the middle joint, " + at);
                        Assert.That(ip, Is.InRange(ThumbPose.IpMin - 0.01f, ThumbPose.IpMax + 0.01f), "the last joint, " + at);
                        Assert.That(Bend(j2 - Base, j3 - j2), Is.EqualTo(mcp).Within(0.2f), "the middle joint's bend is the one reported, toward the pad's side, " + at);
                        Assert.That(Bend(j3 - j2, tip - j3), Is.EqualTo(ip).Within(0.2f), "the last joint's bend is the one reported, " + at);
                    }
        }

        [Test]
        public void Chain_KeepsTheLastJointsBend_WhenTheMiddleOneCanMakeTheReach()
        {
            var pad = Base + Vector3.left * 0.1f;
            Assert.That(ThumbPose.Chain(Base, L1, L2, L3, pad, Face, 40f, out _, out _, out _, out float mcp, out float ip), Is.True);
            Assert.That(ip, Is.EqualTo(40f).Within(0.01f), "the stroke's bend is kept");
            Assert.That(mcp, Is.InRange(1f, ThumbPose.McpMax - 1f), "the middle joint makes the reach");
        }

        [Test]
        public void Chain_TooNear_TheLastJointBendsMore()
        {
            var pad = Base + Vector3.left * 0.09f;   // nearer than the middle joint alone can fold to with the last one straight (11 cm), within a folded thumb's reach (7.8 cm)
            Assert.That(ThumbPose.Chain(Base, L1, L2, L3, pad, Face, 0f, out _, out _, out var tip, out float mcp, out float ip), Is.True);
            Assert.That(mcp, Is.EqualTo(ThumbPose.McpMax).Within(0.01f));
            Assert.That(ip, Is.GreaterThan(10f));
            Assert.That(Vector3.Distance(tip, pad), Is.LessThan(2e-4f));
        }

        [Test]
        public void Chain_AlmostTooFar_TheLastJointStraightensUntilItReaches()
        {
            var pad = Base + Vector3.left * 0.12f;   // farther than the column reaches with its last joint bent 45 degrees (11.7 cm), nearer than straight (12.4)
            Assert.That(ThumbPose.Chain(Base, L1, L2, L3, pad, Face, 45f, out _, out _, out var tip, out float mcp, out float ip), Is.True, "review, 2026-11-24: this branch's tip was pinned by nothing");
            Assert.That(mcp, Is.EqualTo(ThumbPose.McpMin).Within(0.01f));
            Assert.That(ip, Is.InRange(5f, 40f));
            Assert.That(Vector3.Distance(tip, pad), Is.LessThan(2e-4f));
        }

        [Test]
        public void Chain_TooFar_StraightTowardThePad()
        {
            var pad = Base + Vector3.left * 0.3f;
            Assert.That(ThumbPose.Chain(Base, L1, L2, L3, pad, Face, 60f, out var j2, out var j3, out var tip, out float mcp, out float ip), Is.False);
            Assert.That(mcp, Is.EqualTo(ThumbPose.McpMin).Within(0.01f));
            Assert.That(ip, Is.EqualTo(0f).Within(0.01f), "unbent to reach as far as it can");
            Assert.That(Vector3.Angle(tip - Base, pad - Base), Is.LessThan(0.5f));
        }

        [Test]
        public void Chain_TooNearForAnyBend_FoldsAsFarAsAThumbDoes()
        {
            var pad = Base + Vector3.left * 0.01f;
            Assert.That(ThumbPose.Chain(Base, L1, L2, L3, pad, Face, 0f, out _, out _, out _, out float mcp, out float ip), Is.False);
            Assert.That(mcp, Is.EqualTo(ThumbPose.McpMax).Within(0.01f));
            Assert.That(ip, Is.EqualTo(ThumbPose.IpMax).Within(0.01f));
        }

        [Test]
        public void Ip_FollowsTheStroke()
        {
            Assert.That(ThumbPose.Ip(1f), Is.EqualTo(ThumbPose.IpStretched));
            Assert.That(ThumbPose.Ip(-1f), Is.EqualTo(ThumbPose.IpBent));
            Assert.That(ThumbPose.Ip(0f), Is.EqualTo(0.5f * (ThumbPose.IpStretched + ThumbPose.IpBent)).Within(1e-4f));
            Assert.That(ThumbPose.IpBent, Is.GreaterThan(ThumbPose.IpStretched + 30f), "the eye reads the bend");
            Assert.That(ThumbPose.IpBent, Is.LessThanOrEqualTo(ThumbPose.IpMax), "no more than a thumb's last joint bends (plan 24b went to 110)");
            Assert.That(ThumbPose.IpStretched, Is.GreaterThanOrEqualTo(ThumbPose.IpMin));
        }

        [Test]
        public void Roll_NoneStretched_TowardTheIndexBent()
        {
            Assert.That(ThumbPose.Roll(1f), Is.EqualTo(ThumbPose.RollStretched));
            Assert.That(ThumbPose.Roll(-1f), Is.EqualTo(ThumbPose.RollBent));
            Assert.That(ThumbPose.RollStretched, Is.EqualTo(0f), "stretched, the knuckles and the nail face the eye (plan 24b)");
            Assert.That(ThumbPose.RollBent, Is.InRange(20f, 45f), "bent, the big knuckle goes up toward the index; 50 pinched the skin under it");
        }

        [Test]
        public void Bulge_SquareToTheThumbsLine_RolledTowardTheIndex()
        {
            var pad = new Vector3(0.005f, -0.002f, 0f); var index = Base + new Vector3(-0.03f, 0.06f, -0.01f);   // the index above the thumb's line
            var line = (pad - Base).normalized;
            var none = ThumbPose.Bulge(Base, pad, Face, index, 0f);
            Assert.That(none.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Vector3.Dot(none, line), Is.EqualTo(0f).Within(1e-4f), "square to the line from the base to the pad");
            Assert.That(Vector3.Angle(none, Face), Is.LessThan(15f), "and as near the face's normal as that allows");
            var rolled = ThumbPose.Bulge(Base, pad, Face, index, 35f);
            Assert.That(Vector3.Dot(rolled, line), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(Vector3.Angle(none, rolled), Is.EqualTo(35f).Within(0.01f));
            Assert.That(Vector3.Dot(rolled - none, index - Base), Is.GreaterThan(0f), "toward the index's side");
            var below = Base + new Vector3(-0.03f, -0.06f, -0.01f);
            Assert.That(Vector3.Dot(ThumbPose.Bulge(Base, pad, Face, below, 35f) - none, below - Base), Is.GreaterThan(0f), "whichever side the index is on (the left hand is a mirror)");
        }

        [Test]
        public void Bulge_TheIndexNearThePlane_RollsLess_AndNotAtAllOnIt()
        {
            // Review, 2026-11-24: the side was a sign, and a knuckle crossing the plane threw the roll from one side to the other in a frame.
            var pad = new Vector3(0.005f, -0.002f, 0f);
            var none = ThumbPose.Bulge(Base, pad, Face, Base, 0f);
            var side = Vector3.Cross((pad - Base).normalized, none);
            var onThePlane = Base + (pad - Base) * 0.5f + none * 0.03f;
            Assert.That(Vector3.Angle(ThumbPose.Bulge(Base, pad, Face, onThePlane, 35f), none), Is.LessThan(0.01f), "no side to roll to");
            float half = 0.5f * ThumbPose.RollFadeMetres;
            Assert.That(Vector3.Angle(ThumbPose.Bulge(Base, pad, Face, onThePlane + side * half, 35f), none), Is.EqualTo(17.5f).Within(0.05f));
            Assert.That(Vector3.Angle(ThumbPose.Bulge(Base, pad, Face, onThePlane - side * half, 35f), none), Is.EqualTo(17.5f).Within(0.05f));
            Assert.That(Vector3.Angle(ThumbPose.Bulge(Base, pad, Face, onThePlane + side * half, 35f), ThumbPose.Bulge(Base, pad, Face, onThePlane - side * half, 35f)), Is.EqualTo(35f).Within(0.1f), "to either side, through none");
            Assert.That(Vector3.Angle(ThumbPose.Bulge(Base, pad, Face, onThePlane + side * 0.06f, 35f), none), Is.EqualTo(35f).Within(0.01f), "the whole roll once the knuckle is well off the plane");
        }

        [Test]
        public void Bulge_NoLineToRollAbout_IsTheFacesNormal()
        {
            Assert.That(ThumbPose.Bulge(Base, Base, Face, Vector3.up, 35f), Is.EqualTo(Face));
            Assert.That(ThumbPose.Bulge(Base, Base + Face * 0.05f, Face, Vector3.up, 35f), Is.EqualTo(Face), "the pad straight toward the eye");
        }

        static readonly Vector3 TipLocal = new Vector3(0.025f, 0f, 0f);

        static Vector3 Tip(Transform[] bones) => bones[2].TransformPoint(TipLocal);

        /// <summary>The thumb's base as <see cref="ThumbPose"/> places it: behind thumb_01's root, in the line of the metacarpal.</summary>
        static Vector3 Pivot(Transform[] bones) => bones[0].position - (bones[1].position - bones[0].position) * ThumbPose.CmcBackShare;

        /// <summary>A face 1.5 cm beyond thumb_02's root, the contact 3.5 cm from it and 50 degrees off the metacarpal's line (as the
        /// held stone lies: the thumb leaves the hand at an angle), so the pad's whole path is within a thumb's reach from its base.</summary>
        static Vector3 Target(Transform[] bones)
        {
            var line = Vector3.ProjectOnPlane(bones[1].position - bones[0].position, Face).normalized;
            return bones[1].position + Quaternion.AngleAxis(50f, Face) * line * 0.035f - Face * 0.015f;
        }

        /// <summary>A point on the index's side: across the thumb's line, in the face's plane.</summary>
        static Vector3 Index(Transform[] bones) => bones[1].position + Vector3.Cross(Face, Vector3.ProjectOnPlane(bones[1].position - bones[0].position, Face).normalized) * 0.06f;

        static void CheckPose(bool mirrored)
        {
            var bones = Chain(out var root, mirrored);
            try
            {
                Vector3 j2 = bones[1].position, pivot = Pivot(bones);
                float metacarpal = Vector3.Distance(pivot, j2);
                var target = Target(bones);
                float l2 = Vector3.Distance(j2, bones[2].position), l3 = Vector3.Distance(bones[2].position, Tip(bones));
                ThumbPose.Joints(j2, l2, l3, target, Face, target - j2, ThumbPose.Flex(1f), out _, out var path);   // where plan 24b put the pad, stretched
                Vector3 rootBefore = bones[0].position;
                ThumbPose.Pose(bones, TipLocal, target, Face, 1f, Vector3.forward, Index(bones));
                Assert.That(Vector3.Distance(Tip(bones), path), Is.LessThan(5e-4f), "the pad goes where plan 24b put it: the movement itself is kept");
                Assert.That(Vector3.Dot(Tip(bones) - target, Face), Is.EqualTo(0f).Within(0.001f), "the pad on the face's plane");
                Assert.That(Vector3.Distance(bones[1].position, j2), Is.GreaterThan(0.002f), "the metacarpal takes part: thumb_02's root has moved");
                Assert.That(Vector3.Distance(pivot, bones[1].position), Is.EqualTo(metacarpal).Within(1e-4f), "about the thumb's base, behind thumb_01's root");
                Assert.That(Vector3.Distance(pivot, bones[0].position), Is.EqualTo(Vector3.Distance(pivot, rootBefore)).Within(1e-4f), "thumb_01's root turns about that base with it");
                Assert.That(Vector3.Angle(bones[0].position - pivot, bones[1].position - pivot), Is.LessThan(0.1f), "the base, thumb_01's root and thumb_02's stay in one line: one bone");
                Assert.That(Vector3.Distance(bones[1].position, bones[2].position), Is.EqualTo(l2).Within(1e-4f));
                foreach (var bone in new[] { bones[1], bones[2] })
                    Assert.That(Vector3.Dot(bone.TransformVector(Vector3.forward).normalized, -Face), Is.GreaterThan(0.3f), bone.name + ": stretched, its pad side looks into the stone (the nail to the eye)");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void Pose_PadOnPlan24bsPath_TheColumnTurnsAboutItsBase() => CheckPose(false);

        [Test] public void Pose_OnAMirroredHand_PadOnPlan24bsPath() => CheckPose(true);

        static void CheckStroke(bool mirrored)
        {
            Vector3[] m = new Vector3[2], knuckle = new Vector3[2]; float[] middle = new float[2], last = new float[2];
            Vector3 toIndex = Vector3.zero;
            for (int i = 0; i < 2; i++)
            {
                var bones = Chain(out var root, mirrored);
                try
                {
                    var pivot = Pivot(bones); var j2 = bones[1].position; var target = Target(bones);
                    float stroke = i == 0 ? 1f : -1f;   // stretched, then bent
                    float l2 = Vector3.Distance(j2, bones[2].position), l3 = Vector3.Distance(bones[2].position, Tip(bones));
                    ThumbPose.Joints(j2, l2, l3, target, Face, target - j2, ThumbPose.Flex(stroke), out _, out var path);
                    toIndex = Index(bones) - pivot;
                    ThumbPose.Pose(bones, TipLocal, target, Face, stroke, Vector3.forward, Index(bones));
                    Assert.That(Vector3.Distance(Tip(bones), path), Is.LessThan(5e-4f), "the pad on plan 24b's path, stroke " + stroke);
                    m[i] = bones[1].position - pivot; knuckle[i] = bones[1].position;
                    middle[i] = Vector3.Angle(bones[1].position - pivot, bones[2].position - bones[1].position);
                    last[i] = Vector3.Angle(bones[2].position - bones[1].position, Tip(bones) - bones[2].position);
                }
                finally { Object.DestroyImmediate(root); }
            }
            Assert.That(Vector3.Angle(m[0], m[1]), Is.GreaterThan(8f), "the metacarpal swings with the stroke (it stood still in plan 24b)");
            Assert.That(Vector3.Dot(knuckle[1] - knuckle[0], toIndex.normalized), Is.GreaterThan(0.002f), "bent, the big knuckle has gone toward the index, by millimetres on this 4 cm metacarpal (the video's frame at 0:07)");
            Assert.That(last[1], Is.GreaterThan(last[0] + 20f), "the last joint bends as the thumb draws back");
            foreach (float a in middle) Assert.That(a, Is.LessThanOrEqualTo(ThumbPose.McpMax + 0.2f));
            foreach (float a in last) Assert.That(a, Is.LessThanOrEqualTo(ThumbPose.IpMax + 0.2f));
        }

        [Test] public void Pose_TheStroke_SwingsTheBase_TheKnuckleTowardTheIndex() => CheckStroke(false);

        static void CheckBentNail(bool mirrored)
        {
            var bones = Chain(out var root, mirrored);
            try
            {
                Vector3 j2 = bones[1].position, pivot = Pivot(bones), target = Target(bones), index = Index(bones);
                float l2 = Vector3.Distance(j2, bones[2].position), l3 = Vector3.Distance(bones[2].position, Tip(bones));
                ThumbPose.Joints(j2, l2, l3, target, Face, target - j2, ThumbPose.Flex(-1f), out _, out var path);
                var bulge = ThumbPose.Bulge(pivot, path, Face, index, ThumbPose.Roll(-1f));
                Assert.That(Vector3.Angle(bulge, Face), Is.GreaterThan(20f), "bent, the plane has rolled");
                ThumbPose.Pose(bones, TipLocal, target, Face, -1f, Vector3.forward, index);
                var across = Vector3.Cross((path - pivot).normalized, bulge);   // square to the plane the column bends in
                foreach (var bone in new[] { bones[1], bones[2] })
                {
                    // A hinge bends toward its pad: the pad side lies IN the rolled plane, on the side away from the knuckles. Rolled to the
                    // face's normal instead it would stand 35 degrees out of it (0.57 here; review, 2026-11-24: that passed every test).
                    var padSide = bone.TransformVector(Vector3.forward).normalized;
                    Assert.That(Mathf.Abs(Vector3.Dot(padSide, across)), Is.LessThan(0.02f), bone.name + ": bent, its pad side lies in the rolled plane: the nail has rolled with it");
                    Assert.That(Vector3.Dot(padSide, -bulge), Is.GreaterThan(0.1f), bone.name + ": away from the knuckles' side (the last phalanx comes down steeply when bent: 0.24 here)");
                }
                foreach (var joint in new[] { bones[1].position, bones[2].position })
                    Assert.That(Mathf.Abs(Vector3.Dot(joint - pivot, Vector3.Cross((path - pivot).normalized, bulge))), Is.LessThan(2e-4f), "the column lies in the rolled plane");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void Pose_Bent_TheNailRollsWithThePlane() => CheckBentNail(false);

        [Test] public void Pose_Bent_OnAMirroredHand_TheNailRollsWithThePlane() => CheckBentNail(true);

        [Test]
        public void Pose_ARigWithoutAnIndex_DoesNotRoll()
        {
            var bones = Chain(out var root);
            try
            {
                Vector3 j2 = bones[1].position, pivot = Pivot(bones), target = Target(bones);
                float l2 = Vector3.Distance(j2, bones[2].position), l3 = Vector3.Distance(bones[2].position, Tip(bones));
                ThumbPose.Joints(j2, l2, l3, target, Face, target - j2, ThumbPose.Flex(-1f), out _, out var path);
                var flat = ThumbPose.Bulge(pivot, path, Face, pivot, 0f);
                ThumbPose.Pose(bones, TipLocal, target, Face, -1f, Vector3.forward, null);
                Assert.That(Vector3.Distance(Tip(bones), path), Is.LessThan(5e-4f));
                foreach (var joint in new[] { bones[1].position, bones[2].position })
                    Assert.That(Mathf.Abs(Vector3.Dot(joint - pivot, Vector3.Cross((path - pivot).normalized, flat))), Is.LessThan(2e-4f), "the column in the plane of the face's normal: no side to roll to");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void Pose_TheStroke_OnAMirroredHand() => CheckStroke(true);
    }
}
