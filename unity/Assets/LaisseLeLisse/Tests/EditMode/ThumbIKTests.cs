using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ThumbIKTests
    {
        // Plan 10 (2026-11-06): the thumb rubs the pebble's face, not its edge.

        static Transform[] Chain(out GameObject root)
        {
            root = new GameObject("ThumbRoot");
            var a = new GameObject("t1").transform; a.SetParent(root.transform, false);
            var b = new GameObject("t2").transform; b.SetParent(a, false); b.localPosition = new Vector3(0.03f, 0f, 0f);
            var c = new GameObject("t3").transform; c.SetParent(b, false); c.localPosition = new Vector3(0.03f, 0f, 0f);
            return new[] { a, b, c };
        }

        [Test]
        public void Solve_PutsTheTipOnAReachableTarget()
        {
            var bones = Chain(out var root);
            try
            {
                var tipLocal = new Vector3(0.025f, 0f, 0f);
                var target = new Vector3(0.05f, 0.03f, 0.01f);   // within the 8.5 cm chain
                ThumbIK.Solve(bones, tipLocal, target);
                Assert.That(Vector3.Distance(bones[2].TransformPoint(tipLocal), target), Is.LessThan(0.002f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Solve_ReachesTowardAnUnreachableTarget()
        {
            var bones = Chain(out var root);
            try
            {
                var tipLocal = new Vector3(0.025f, 0f, 0f);
                var target = new Vector3(0f, 0.3f, 0f);
                float before = Vector3.Distance(bones[2].TransformPoint(tipLocal), target);
                ThumbIK.Solve(bones, tipLocal, target);
                float after = Vector3.Distance(bones[2].TransformPoint(tipLocal), target);
                Assert.That(after, Is.LessThan(before - 0.05f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Contact_SweepsAcrossTheFaceThatFacesTheCamera()
        {
            Vector3 toCam = Vector3.back, right = Vector3.right, up = Vector3.up;
            var mid = ThumbContact.Direction(toCam, right, up, 0f);
            var left = ThumbContact.Direction(toCam, right, up, -1f);
            var rightSide = ThumbContact.Direction(toCam, right, up, 1f);
            Assert.That(Vector3.Dot(mid, toCam), Is.GreaterThan(0.9f), "on the face we see");
            Assert.That(Vector3.Dot(rightSide - left, right), Is.GreaterThan(0.3f), "the stroke moves it across the face");
            Assert.That(Vector3.Dot(left, toCam), Is.GreaterThan(0.7f)); Assert.That(Vector3.Dot(rightSide, toCam), Is.GreaterThan(0.7f));
        }

        [Test]
        public void Surface_PointTowardADirectionIsOnThePebble()
        {
            var mesh = FoundGenerators.Get(3).Build(new FoundKey(4, 3, Beach.GreveDuSoir)).Shape.ToMesh();
            var map = new SurfaceMap(mesh);
            var p = map.LocalPointToward(Vector3.forward);
            Assert.That(Vector3.Angle(p, Vector3.forward), Is.LessThan(8f));
            Assert.That(p.magnitude, Is.GreaterThan(0.005f));
            bool isVertex = false; foreach (var v in mesh.vertices) if ((v - p).sqrMagnitude < 1e-12f) { isVertex = true; break; }
            Assert.That(isVertex, Is.True);
        }

        [Test]
        public void Solve_WorksUnderAMirroredRoot()
        {
            // Review of plan 10: the left hand is the right one under a root scaled (-1, 1, 1).
            var bones = Chain(out var root);
            try
            {
                root.transform.localScale = new Vector3(-1f, 1f, 1f);
                var tipLocal = new Vector3(0.025f, 0f, 0f);
                var target = new Vector3(-0.05f, 0.03f, 0.01f);
                ThumbIK.Solve(bones, tipLocal, target);
                Assert.That(Vector3.Distance(bones[2].TransformPoint(tipLocal), target), Is.LessThan(0.002f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        static HandRig Rig(out GameObject root, out GameObject camera)
        {
            camera = new GameObject("Cam");
            root = new GameObject("Hand");
            var hand = new GameObject("hand_r").transform; hand.SetParent(root.transform, false);
            var t1 = new GameObject("thumb_01_r").transform; t1.SetParent(hand, false);
            var t2 = new GameObject("thumb_02_r").transform; t2.SetParent(t1, false); t2.localPosition = new Vector3(0.03f, 0f, 0f);
            var t3 = new GameObject("thumb_03_r").transform; t3.SetParent(t2, false); t3.localPosition = new Vector3(0.03f, 0f, 0f);
            var i3 = new GameObject("index_03_r").transform; i3.SetParent(hand, false); i3.localPosition = new Vector3(0f, 0.04f, 0f);
            var rig = root.AddComponent<HandRig>();
            rig.Attach(camera.transform);
            return rig;
        }

        [Test]
        public void Face_RampsInAndOutInsteadOfPopping()
        {
            var rig = Rig(out var root, out var cam);
            try
            {
                rig.ThumbOnFace = true;
                rig.TickFace(HandRig.FaceRampSeconds * 0.4f);
                Assert.That(rig.FaceWeight, Is.EqualTo(0.4f).Within(1e-3f));
                var t3 = rig.ThumbBones[2];
                var target = t3.TransformPoint(rig.ThumbTipLocal) + new Vector3(0f, 0.02f, 0f);
                var startTip = t3.TransformPoint(rig.ThumbTipLocal);
                rig.PlaceThumb(target, Vector3.back);
                float moved = Vector3.Distance(t3.TransformPoint(rig.ThumbTipLocal), startTip);
                Assert.That(moved, Is.GreaterThan(0.002f)); Assert.That(moved, Is.LessThan(0.018f), "partway, not snapped");
                rig.ThumbOnFace = false;
                rig.TickFace(HandRig.FaceRampSeconds);
                Assert.That(rig.FaceWeight, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(cam); }
        }
    }
}
