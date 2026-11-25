using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HandRigTests
    {
        GameObject camera, hand;

        [SetUp]
        public void SetUp()
        {
            camera = new GameObject("TestCamera");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandRig.PrefabPath);
            Assert.That(prefab, Is.Not.Null, "hand prefab missing at " + HandRig.PrefabPath);
            hand = (GameObject)Object.Instantiate(prefab);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(hand);
            Object.DestroyImmediate(camera);
        }

        static bool Under(Transform t, string ancestorName)
        {
            for (var p = t.parent; p != null; p = p.parent) if (p.name == ancestorName) return true;
            return false;
        }

        [Test]
        public void HandRig_FindsRightThumbBones()
        {
            var rig = hand.AddComponent<HandRig>();
            rig.Attach(camera.transform);
            Assert.That(rig.ThumbBones.Length, Is.EqualTo(3));
            foreach (var b in rig.ThumbBones) Assert.That(Under(b, "hand_r"), b.name + " not under hand_r");
            Assert.That(rig.Socket, Is.Not.Null);
            Assert.That(Under(rig.Socket, "hand_r"), "socket must follow the right hand");
            Assert.That(rig.transform.parent, Is.EqualTo(camera.transform));
            Assert.That(rig.transform.localPosition, Is.EqualTo(new Vector3(0f, -1.6f, 0f)));
        }

        [Test]
        public void HandRig_LeftHandedMirrorsX()
        {
            var rig = hand.AddComponent<HandRig>();
            rig.Handedness = Handedness.Left;
            rig.Attach(camera.transform);
            Assert.That(rig.transform.localScale.x, Is.LessThan(0f));
            rig.Handedness = Handedness.Right;
            rig.Attach(camera.transform);
            Assert.That(rig.transform.localScale.x, Is.GreaterThan(0f));
        }

        [Test]
        public void HandRig_OnlyRightHandRendered()
        {
            var rig = hand.AddComponent<HandRig>();
            rig.Attach(camera.transform);
            var renderers = hand.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.First(r => r.name == "Bare_Male_Hands_l").enabled, Is.False);
            Assert.That(renderers.First(r => r.name == "Bare_Male_Hands_r").enabled, Is.True);
        }
        const string GrabFbx = "Assets/FPCivilianArms/FPArms_Animations/CHANM_FPArms_Unarmed_Grab_SmallObject.fbx";

        static float Pinch(HandRig rig) => Vector3.Distance(rig.FindBone("thumb_03_r").position, rig.FindBone("index_03_r").position);

        HandRig RigWithGrab()
        {
            var rig = hand.AddComponent<HandRig>();
            rig.GrabClip = AssetDatabase.LoadAllAssetsAtPath(GrabFbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            rig.Attach(camera.transform);
            return rig;
        }

        [Test]
        public void HoldPose_ClosesThePinchToThePebble()
        {
            var rig = RigWithGrab();
            rig.PoseFor(new Vector3(0.088f, 0.04f, 0.07f));          // middle extent 7 cm: the pinch closes to PinchFactor x 7 cm
            Assert.That(Pinch(rig), Is.EqualTo(0.07f * HandRig.PinchFactor).Within(0.008f));
            float large = rig.HoldFrame01;
            rig.PoseFor(new Vector3(0.031f, 0.015f, 0.025f));        // tighter than the clip can close: its most closed usable frame
            Assert.That(Pinch(rig), Is.LessThan(0.045f));
            Assert.That(rig.HoldFrame01, Is.GreaterThan(large), "a smaller pebble closes the hand further");
        }

        [Test]
        public void HoldPose_SocketSitsBetweenPosedFingertips()
        {
            var rig = RigWithGrab();
            var idleSocket = rig.Socket.localPosition;
            rig.PoseFor(new Vector3(0.031f, 0.015f, 0.025f));
            var thumb = rig.FindBone("thumb_03_r").position; var index = rig.FindBone("index_03_r").position;
            Assert.That(Vector3.Distance(rig.Socket.position, (thumb + index) * 0.5f), Is.LessThan(0.002f));
            Assert.That(rig.Socket.localPosition, Is.Not.EqualTo(idleSocket), "the posed fingertips are not where the idle ones were");
        }

        // Plan 24c (2026-11-24: the joints were not in the right places, the carpometacarpal one in particular):
        // on the real rig the thumb's column turns about a base behind thumb_01's root, and its joints stay in a thumb's range.
        static Vector3 ThumbBase(HandRig rig) => rig.ThumbBones[0].position - (rig.ThumbBones[1].position - rig.ThumbBones[0].position) * ThumbPose.CmcBackShare;

        [Test]
        public void PlaceThumb_OnTheRig_TheColumnTurnsAboutItsBase_InAThumbsRange()
        {
            var rig = hand.AddComponent<HandRig>();
            rig.Attach(camera.transform);
            var b = rig.ThumbBones;
            var rest = b.Select(t => (t.localPosition, t.localRotation)).ToArray();
            var pivot = ThumbBase(rig);
            var tip = b[2].TransformPoint(rig.ThumbTipLocal);
            var normal = (b[1].position - rig.IndexKnuckle.position).normalized;   // a face the thumb's pad can lie on: looking away from the index
            var target = Vector3.Lerp(b[2].position, tip, 0.5f) - normal * 0.01f;
            rig.ThumbOnFace = true; rig.TickFace(1f);
            Assert.That(rig.FaceWeight, Is.EqualTo(1f));
            foreach (float stroke in new[] { -1f, 0f, 1f })
            {
                for (int i = 0; i < b.Length; i++) { b[i].localPosition = rest[i].Item1; b[i].localRotation = rest[i].Item2; }
                rig.PlaceThumb(target, normal, stroke);
                Assert.That(Vector3.Distance(ThumbBase(rig), pivot), Is.LessThan(1e-4f), "the base stays where it is, stroke " + stroke);
                Assert.That(Vector3.Distance(b[0].localPosition, rest[0].Item1), Is.GreaterThan(0.0005f), "thumb_01's root is carried round the base, stroke " + stroke);
                var end = b[2].TransformPoint(rig.ThumbTipLocal);
                Assert.That(Vector3.Angle(b[1].position - pivot, b[2].position - b[1].position), Is.LessThanOrEqualTo(ThumbPose.McpMax + 0.5f), "the middle joint, stroke " + stroke);
                Assert.That(Vector3.Angle(b[2].position - b[1].position, end - b[2].position), Is.LessThanOrEqualTo(ThumbPose.IpMax + 0.5f), "the last joint, stroke " + stroke);
            }
        }

        [Test]
        public void PlaceThumb_AQuarterOntoTheFace_TheRootIsAQuarterOfTheWay()
        {
            var rig = hand.AddComponent<HandRig>();
            rig.Attach(camera.transform);
            var b = rig.ThumbBones;
            var rest = b.Select(t => (t.localPosition, t.localRotation)).ToArray();
            var tip = b[2].TransformPoint(rig.ThumbTipLocal);
            var normal = (b[1].position - rig.IndexKnuckle.position).normalized;
            var target = Vector3.Lerp(b[2].position, tip, 0.5f) - normal * 0.01f;
            rig.ThumbOnFace = true; rig.TickFace(1f);
            rig.PlaceThumb(target, normal, 0f);
            var full = b[0].localPosition;
            for (int i = 0; i < b.Length; i++) { b[i].localPosition = rest[i].Item1; b[i].localRotation = rest[i].Item2; }
            Assert.That(Vector3.Distance(full, rest[0].Item1), Is.GreaterThan(0.0005f), "on the face, the root has moved");
            rig.ThumbOnFace = false; rig.TickFace(0.75f * HandRig.FaceRampSeconds);
            Assert.That(rig.FaceWeight, Is.EqualTo(0.25f).Within(1e-4f), "a quarter: a half would read the same with the blend the wrong way round (review, 2026-11-24)");
            rig.PlaceThumb(target, normal, 0f);
            Assert.That(Vector3.Distance(b[0].localPosition, Vector3.Lerp(rest[0].Item1, full, 0.25f)), Is.LessThan(1e-5f), "the thumb goes onto the face without a jump: its root too");
            for (int i = 0; i < b.Length; i++) { b[i].localPosition = rest[i].Item1; b[i].localRotation = rest[i].Item2; }
            rig.TickFace(1f);
            rig.PlaceThumb(target, normal, 0f);
            Assert.That(b[0].localPosition, Is.EqualTo(rest[0].Item1), "off the face, the root is where the animation put it");
        }
    }
}
