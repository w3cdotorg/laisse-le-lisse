using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HermitBodyTests
    {
        GameObject root;
        Material template, leg, eye;

        [SetUp]
        public void SetUp() { FoundView.ResetLandingBudget(); }

        [TearDown]
        public void TearDown()
        {
            FoundBakery.ForceSynchronous = null;
            if (root != null) Object.DestroyImmediate(root);
            if (template != null) Object.DestroyImmediate(template);
            if (leg != null) Object.DestroyImmediate(leg);
            if (eye != null) Object.DestroyImmediate(eye);
            root = null; template = null; leg = null; eye = null;
        }

        static CoilParams Periwinkle() => new CoilParams { Height = 0.027f, Turns = 5.1f, Expansion = 1.9f, Translation = 3.15f, ApertureRatio = 1.1f, Squash = 1.4f };

        static FoundKey DogWhelkKey(int after = 0)
        {
            var gen = (ShellGeneratorV101)FoundGenerators.Get(101);
            for (int seed = after + 1; seed < 500; seed++)
            {
                var key = new FoundKey(seed, 101, Beach.CriqueAuMole);
                if (gen.SpeciesOf(key) == ShellSpecies.DogWhelk) return key;
            }
            Assert.Fail("no dog whelk seed in 1..499");
            return default;
        }

        FoundView NewShellView(FoundKey key)
        {
            FoundBakery.ForceSynchronous = true;
            FoundGenerators.PrepareAll();
            root = new GameObject("Root");
            template = new Material(Shader.Find("HDRP/LayeredLit"));
            var go = new GameObject("Shell");
            go.transform.SetParent(root.transform, false);
            var view = go.AddComponent<FoundView>();
            view.Materials = go.AddComponent<FoundMaterials>();
            view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.Materials.Shell = template;
            view.TextureSize = 64;
            view.Show(key, 0f);
            return view;
        }

        static void AssertSame(Vector3 a, Vector3 b, float tol, string what) =>
            Assert.That((a - b).magnitude, Is.LessThan(tol), what + ": " + a.ToString("F6") + " vs " + b.ToString("F6"));

        // ---- the mouth ----

        [Test]
        public void Mouth_OfAPeriwinkle_IsLowAndOutward()
        {
            var p = Periwinkle();
            var v = ShellCoil.Build(p, 1).Vertices;
            Assert.That(CoilMouth.TryOf(v, out var mouth), Is.True);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var q in v) { lo = Mathf.Min(lo, q.y); hi = Mathf.Max(hi, q.y); }
            Assert.That(mouth.Centre.y, Is.LessThan(lo + (hi - lo) / 3f), "the mouth is in the lowest third");
            Assert.That(Vector3.Dot(mouth.Out, mouth.Centre), Is.GreaterThan(0f), "it faces away from the shell's middle");
            Assert.That(mouth.Out.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(mouth.Radius, Is.InRange(0.15f * p.Height, 0.5f * p.Height));
        }

        [Test]
        public void Mouth_OfADogWhelk_TooAndOfTheViewsMesh()
        {
            var key = DogWhelkKey();
            var view = NewShellView(key);
            var mesh = view.GetComponent<SkinnedMeshRenderer>().sharedMesh;
            Assert.That(CoilMouth.TryOf(mesh.vertices, out var fromMesh), Is.True);
            var shape = FoundGenerators.Get(101).Build(key).Shape;
            Assert.That(CoilMouth.TryOf(shape.Vertices, out var fromShape), Is.True);
            AssertSame(fromMesh.Centre, fromShape.Centre, 1e-5f, "centre");
            AssertSame(fromMesh.Out, fromShape.Out, 1e-5f, "out");
            Assert.That(fromMesh.Radius, Is.EqualTo(fromShape.Radius).Within(1e-5f));
        }

        [Test]
        public void Mouth_OfAPebble_IsNone()
        {
            FoundGenerators.PrepareAll();
            var v = FoundGenerators.Get(FoundGenerators.CurrentPebble).Build(new FoundKey(3, FoundGenerators.CurrentPebble, Beach.GreveDuSoir)).Shape.Vertices;
            Assert.That(CoilMouth.TryOf(v, out _), Is.False);
            Assert.That(CoilMouth.TryOf(null, out _), Is.False);
            Assert.That(CoilMouth.TryOf(new Vector3[10], out _), Is.False);
        }

        [Test]
        public void Frame_IsSquare_AndScaledByTheRadius()
        {
            var mouth = new CoilMouth(new Vector3(1f, 2f, 3f), new Vector3(0f, 0f, 1f), 0.01f);
            var f = HermitPose.Of(mouth);
            AssertSame(f.Origin, mouth.Centre, 1e-6f, "origin");
            AssertSame(f.Rotation * Vector3.forward, mouth.Out, 1e-5f, "+z");
            AssertSame(f.Rotation * Vector3.up, Vector3.up, 1e-5f, "+y");
            Assert.That(f.Scale, Is.EqualTo(0.01f));
            var vertical = HermitPose.Of(new CoilMouth(Vector3.zero, Vector3.up, 1f));
            AssertSame(vertical.Rotation * Vector3.forward, Vector3.up, 1e-5f, "+z vertical");
            Assert.That(Mathf.Abs(Vector3.Dot(vertical.Rotation * Vector3.up, Vector3.up)), Is.LessThan(0.01f), "+y is the shell's +z, square to Out");
        }

        // ---- the pose (crab frame, in units of the mouth's radius) ----

        static Pose[] NewPoses() => new Pose[HermitBody.Segments];

        [Test]
        public void Segments_AreCountedByPart()
        {
            Assert.That(HermitBody.Segments, Is.EqualTo(3 * 2 + 3 * 4 + 2 * 2 + 1 * 2));
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (HermitPart part in System.Enum.GetValues(typeof(HermitPart)))
                for (int k = 0; k < HermitBody.SegmentsOf(part); k++) Assert.That(seen.Add(HermitBody.SegmentIndex(part, k)), Is.True);
            Assert.That(seen.Count, Is.EqualTo(HermitBody.Segments));
        }

        [Test]
        public void Pose_Withdrawn_IsAllInside()
        {
            var poses = NewPoses();
            foreach (float ground in new[] { -1f, float.NaN })
                foreach (float gait in new[] { 0f, 0.3f, 0.5f, 0.8f })
                    foreach (float feel in new[] { 0f, 1f })
                    {
                        HermitPose.Pose(0f, gait, feel, ground, poses);
                        for (int i = 0; i < poses.Length; i++)
                            Assert.That(poses[i].position.z, Is.LessThan(0f), "segment " + i + " gait " + gait + " feel " + feel);
                    }
        }

        [Test]
        public void Pose_Out_ClawsInFront()
        {
            var poses = NewPoses();
            HermitPose.Pose(1f, 0.2f, 0f, -1f, poses);
            foreach (var claw in new[] { HermitPart.ClawR, HermitPart.ClawL })
            {
                var hand = poses[HermitBody.SegmentIndex(claw, 2)];
                Assert.That(hand.position.z, Is.InRange(0.5f, 2.5f), claw + " hand in front of the mouth");
                float side = claw == HermitPart.ClawR ? 1f : -1f;
                var end = HermitPose.End(poses, claw, 2);
                Assert.That((end.x - hand.position.x) * side, Is.LessThan(0f), claw + " folds across the mouth");
            }
        }

        [Test]
        public void Pose_OnTheSand_TipsTouchTheGround()
        {
            var poses = NewPoses();
            foreach (float ground in new[] { -0.7f, -1f, -1.4f })
            {
                // gait 0: 1R and 2L stand; gait 0.5: 1L and 2R stand (the other pair has just begun its stance)
                HermitPose.Pose(1f, 0f, 0f, ground, poses);
                foreach (var leg in new[] { HermitPart.Leg1R, HermitPart.Leg2L })
                    Assert.That(HermitPose.End(poses, leg, 2).y, Is.EqualTo(ground).Within(0.05f), leg + " at gait 0, ground " + ground);
                HermitPose.Pose(1f, 0.5f, 0f, ground, poses);
                foreach (var leg in new[] { HermitPart.Leg1L, HermitPart.Leg2R })
                    Assert.That(HermitPose.End(poses, leg, 2).y, Is.EqualTo(ground).Within(0.05f), leg + " at gait 0.5, ground " + ground);
                HermitPose.Pose(1f, 0.49f, 0f, ground, poses);
                foreach (var leg in new[] { HermitPart.Leg1R, HermitPart.Leg2L })
                    Assert.That(HermitPose.End(poses, leg, 2).y, Is.EqualTo(ground).Within(0.05f), leg + " at the end of stance, ground " + ground);
                // a quarter in, the stance legs still stand, the others are lifted
                HermitPose.Pose(1f, 0.25f, 0f, ground, poses);
                Assert.That(HermitPose.End(poses, HermitPart.Leg1R, 2).y, Is.EqualTo(ground).Within(0.05f), "1R mid stance");
                Assert.That(HermitPose.End(poses, HermitPart.Leg1L, 2).y, Is.GreaterThan(ground + 0.1f), "1L mid swing");
            }
        }

        [Test]
        public void Pose_InTheHand_LegsMove()
        {
            var a = NewPoses(); var b = NewPoses();
            HermitPose.Pose(1f, 0f, 0f, float.NaN, a);
            HermitPose.Pose(1f, 0.25f, 0f, float.NaN, b);
            foreach (var leg in new[] { HermitPart.Leg1R, HermitPart.Leg2R, HermitPart.Leg1L, HermitPart.Leg2L })
            {
                var ta = HermitPose.End(a, leg, 2); var tb = HermitPose.End(b, leg, 2);
                Assert.That((ta - tb).magnitude, Is.GreaterThan(0.2f), leg + " paddles");
                Assert.That(ta.z, Is.GreaterThan(-0.5f)); Assert.That(tb.z, Is.GreaterThan(-0.5f));
                Assert.That(float.IsNaN(ta.x + ta.y + ta.z), Is.False);
            }
        }

        [Test]
        public void Pose_ChainsStayJoined()
        {
            var poses = NewPoses();
            HermitPose.Pose(0.6f, 0.37f, 0.5f, -1f, poses);
            foreach (HermitPart part in System.Enum.GetValues(typeof(HermitPart)))
                for (int k = 0; k + 1 < HermitBody.SegmentsOf(part); k++)
                    AssertSame(HermitPose.End(poses, part, k), poses[HermitBody.SegmentIndex(part, k + 1)].position, 1e-4f, part + " joint " + k);
        }

        // ---- the body ----

        [Test]
        public void Bind_MakesChildrenWithoutColliders_AndUnbindRemovesThem()
        {
            var view = NewShellView(DogWhelkKey());
            leg = new Material(Shader.Find("HDRP/Lit")); eye = new Material(Shader.Find("HDRP/Lit"));
            var body = root.AddComponent<HermitBody>();
            body.Shell = template; body.Leg = leg; body.Eye = eye;
            Assert.That(body.Bind(view), Is.True);
            var hermit = view.transform.Find("Hermit");
            Assert.That(hermit, Is.Not.Null);
            Assert.That(hermit.childCount, Is.EqualTo(HermitBody.Segments));
            Assert.That(hermit.GetComponentsInChildren<Collider>(true), Is.Empty);
            foreach (var r in hermit.GetComponentsInChildren<MeshRenderer>(true))
            {
                Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.On));
                Assert.That(r.gameObject.activeSelf, Is.False, "inactive at emerge 0");
            }
            Assert.That(body.Bind(view), Is.True, "a second Bind keeps one Hermit");
            Assert.That(view.transform.childCount, Is.EqualTo(1));
            body.Unbind();
            Assert.That(view.transform.Find("Hermit"), Is.Null);
        }

        [Test]
        public void Bind_AfterTheViewIsReShownWithAnotherMouth_RebuildsToItsSize()
        {
            var key1 = DogWhelkKey();
            var view = NewShellView(key1);
            var body = root.AddComponent<HermitBody>();
            body.Shell = template;
            Assert.That(body.Bind(view), Is.True);
            var hermit = view.transform.Find("Hermit");
            var first = hermit.GetChild(0).GetComponent<MeshFilter>().sharedMesh.bounds.size;
            // another dog whelk whose mouth radius differs
            FoundKey key2 = default; float r1 = 0f, r2 = 0f;
            CoilMouth.TryOf(view.GetComponent<SkinnedMeshRenderer>().sharedMesh.vertices, out var m1); r1 = m1.Radius;
            for (int after = key1.Seed; ; )
            {
                key2 = DogWhelkKey(after);
                var model = FoundGenerators.Get(101).Build(key2);
                CoilMouth.TryOf(model.Shape.Vertices, out var m2); r2 = m2.Radius;
                if (Mathf.Abs(r2 - r1) > 1e-4f) break;
                after = key2.Seed;
            }
            view.Show(key2, 0f);
            Assert.That(body.Bind(view), Is.True);
            hermit = view.transform.Find("Hermit");
            Assert.That(hermit, Is.Not.Null);
            Assert.That(hermit.childCount, Is.EqualTo(HermitBody.Segments));
            var again = hermit.GetChild(0).GetComponent<MeshFilter>().sharedMesh.bounds.size;
            Assert.That(again.z / first.z, Is.EqualTo(r2 / r1).Within(1e-3f), "the segments are rebuilt to the new mouth's radius");
            body.Show(1f, 0f, 0f, -0.01f);
            var a = hermit.GetChild(0); var b = hermit.GetChild(1);   // merus and carpus of the right claw stay joined
            var end = a.localPosition + a.localRotation * new Vector3(0f, 0f, HermitPose.Length(HermitPart.ClawR, 0) * r2);
            AssertSame(end, b.localPosition, 1e-6f, "joint");
        }

        [Test]
        public void Bind_AfterTheViewIsReShownAsNoCoil_LeavesNoCrab()
        {
            var view = NewShellView(DogWhelkKey());
            var body = root.AddComponent<HermitBody>();
            Assert.That(body.Bind(view), Is.True);
            view.Show(new FoundKey(3, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
            Assert.That(body.Bind(view), Is.False);
            Assert.That(view.transform.Find("Hermit"), Is.Null);
        }

        [Test]
        public void Bind_PlacesTheCrabAtTheFrame()
        {
            var view = NewShellView(DogWhelkKey());
            view.transform.position = new Vector3(1f, 2f, 3f);
            view.transform.rotation = Quaternion.Euler(10f, 70f, 20f);
            var body = root.AddComponent<HermitBody>();
            Assert.That(body.Bind(view), Is.True);
            CoilMouth.TryOf(view.GetComponent<SkinnedMeshRenderer>().sharedMesh.vertices, out var mouth);
            var frame = HermitPose.Of(mouth);
            var hermit = view.transform.Find("Hermit");
            AssertSame(hermit.position, view.transform.TransformPoint(mouth.Centre), 1e-5f, "position");
            Assert.That(Quaternion.Angle(hermit.rotation, view.transform.rotation * frame.Rotation), Is.LessThan(0.01f));
        }

        [Test]
        public void Mouth_OfAGridSizedCloud_IsNone()
        {
            var v = new Vector3[(ShellCoil.TubeSteps + 1) * 8];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(i, i * i * 0.01f, -i);
            Assert.That(CoilMouth.TryOf(v, out _), Is.False);
        }

        [Test]
        public void Bind_OnAShellWithoutACoil_IsFalse()
        {
            FoundBakery.ForceSynchronous = true;
            var empty = new GameObject("Nothing"); root = empty;
            var body = empty.AddComponent<HermitBody>();
            Assert.That(body.Bind(empty.AddComponent<FoundView>()), Is.False);
            Assert.That(body.Bind(null), Is.False);
        }

        [Test]
        public void Show_Zero_HidesEverything()
        {
            var view = NewShellView(DogWhelkKey());
            var body = root.AddComponent<HermitBody>();
            body.Shell = template;   // Leg and Eye stay null: tolerated
            Assert.That(body.Bind(view), Is.True);
            var hermit = view.transform.Find("Hermit");
            body.Show(1f, 0.1f, 0.2f, -0.01f);
            int active = 0;
            foreach (Transform c in hermit) if (c.gameObject.activeSelf) active++;
            Assert.That(active, Is.EqualTo(HermitBody.Segments));
            body.Show(0f, 0.1f, 0.2f, -0.01f);
            foreach (Transform c in hermit) Assert.That(c.gameObject.activeSelf, Is.False);
        }
    }
}
