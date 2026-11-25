using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class TongueTests
    {
        // Plan 27 (2026-11-24: make the tongue more anatomically correct): the tongue one sees changed, what a lick
        // wets and when did not. These tests hold the second half: the wet path is the arithmetic of 2026-11-05, to the letter.

        GameObject eyeGo, tongueGo, thingGo;
        Tongue tongue; FoundView thing; int ended;

        [SetUp]
        public void Rig()
        {
            eyeGo = new GameObject("Eye");
            tongueGo = new GameObject("Tongue");
            tongue = tongueGo.AddComponent<Tongue>();
            thingGo = new GameObject("Thing");
            thingGo.transform.position = new Vector3(0.02f, -0.08f, 0.28f);
            thing = thingGo.AddComponent<FoundView>();
            ended = 0;
        }

        [TearDown]
        public void Clear()
        {
            foreach (var go in new[] { eyeGo, tongueGo, thingGo }) if (go != null) Object.DestroyImmediate(go);
        }

        int TickUntilDone(int most = 600)
        {
            int n = 0;
            while (tongue.Passing && n < most) { tongue.Tick(1f / 60f); n++; }
            return n;
        }

        [Test]
        public void WetPoint_IsTheRuleOf2026_11_05_ToTheLetter()
        {
            Vector3 pebble = new Vector3(0.06f, -0.075f, 0.35f), eye = Vector3.zero, up = new Vector3(0.02f, 0.99f, -0.05f).normalized;
            float radius = 0.033f, startBelow = 0.22f;
            for (int i = 0; i <= 20; i++)
            {
                float e = i / 20f;
                // The pass as Tongue.PassRoutine wrote it before plan 27.
                Vector3 toCam = (eye - pebble).normalized;
                float sweep = Mathf.Lerp(-1.1f, 0.9f, e);
                Vector3 onSurface = pebble + toCam * radius + up * (sweep * radius);
                Vector3 below = pebble - up * startBelow;
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e * 3f));
                Vector3 tip = Vector3.Lerp(below, onSurface, rise);

                Assert.That(Tongue.Sweep(e), Is.EqualTo(sweep), "sweep at " + e);
                Assert.That(Tongue.Rise(e), Is.EqualTo(rise), "rise at " + e);
                Assert.That(Tongue.Wets(e), Is.EqualTo(sweep > -1f && sweep < 1f), "wets at " + e);
                Assert.That((Tongue.WetPoint(pebble, toCam, up, radius, startBelow, e) - tip).magnitude, Is.LessThan(1e-7f), "the wet point at " + e);
            }
            Assert.That(Tongue.Wets(0f), Is.False, "under the thing's foot: nothing is wet yet");
            Assert.That(Tongue.Wets(0.5f), Is.True);
        }

        [Test]
        public void Lay_FreeOnTheWayIn_LaidForTheDrag_FreeAtTheTop()
        {
            Assert.That(Tongue.Lay(0f), Is.EqualTo(0f));
            Assert.That(Tongue.Lay(Tongue.LayFrom), Is.EqualTo(0f));
            Assert.That(Tongue.Lay(Tongue.LayTo), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Tongue.Lay((Tongue.LayTo + Tongue.LiftFrom) * 0.5f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(Tongue.Lay(Tongue.LiftTo), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(Tongue.Lay(1f), Is.EqualTo(0f));
            float last = 0f;
            for (float e = Tongue.LayFrom; e <= Tongue.LayTo; e += 0.01f) { Assert.That(Tongue.Lay(e), Is.GreaterThanOrEqualTo(last)); last = Tongue.Lay(e); }
        }

        // The face's slope under the contact, from readings every 5 mm going down (index 0 the highest). The readings come
        // from a map of vertices: they hop by a millimetre, and a stone has facets that look at the sky.
        static Vector3 Face(float slopePerMetre, float noise, float index, float maxTilt = 30f, bool[] met = null)
        {
            var depths = new float[10]; var seen = met ?? new bool[10];
            for (int i = 0; i < 10; i++)
            {
                depths[i] = 0.02f + slopePerMetre * (-i * 0.005f) + ((i % 2 == 0) ? noise : -noise);
                if (met == null) seen[i] = true;
            }
            return Tongue.FaceNormal(Vector3.back, Vector3.up, 0.005f, depths, seen, index, maxTilt);
        }

        [Test]
        public void FaceNormal_AFaceSquareToTheEye_LooksAtTheEye()
        {
            Assert.That(Vector3.Angle(Face(0f, 0f, 4f), Vector3.back), Is.LessThan(0.01f));
        }

        [Test]
        public void FaceNormal_ALeaningFace_LeansTheSameWay()
        {
            // depth grows with height: the top of the face is nearer the eye, so it looks down a little
            var n = Face(Mathf.Tan(20f * Mathf.Deg2Rad), 0f, 4f);
            Assert.That(Vector3.Angle(n, Vector3.back), Is.EqualTo(20f).Within(0.5f));
            Assert.That(n.y, Is.LessThan(0f));
            var m = Face(-Mathf.Tan(20f * Mathf.Deg2Rad), 0f, 4f);
            Assert.That(m.y, Is.GreaterThan(0f), "the top further from the eye: it looks up a little");
        }

        [Test]
        public void FaceNormal_AFacetThatLooksAtTheSky_IsHeldToWhatATongueCanLie()
        {
            var n = Face(-Mathf.Tan(75f * Mathf.Deg2Rad), 0f, 4f);
            Assert.That(Vector3.Angle(n, Vector3.back), Is.EqualTo(30f).Within(0.01f), "no more than the limit: beyond, the tongue would have to fold right over");
            Assert.That(n.y, Is.GreaterThan(0f));
        }

        [Test]
        public void FaceNormal_VerticesThatHopAMillimetre_HardlyTurnIt()
        {
            Assert.That(Vector3.Angle(Face(0f, 0.0005f, 4f), Vector3.back), Is.LessThan(6f), "a fit over several readings, not the difference of two");
            Assert.That(Vector3.Angle(Face(0f, 0.0005f, 4.5f), Vector3.back), Is.LessThan(6f));
        }

        [Test]
        public void FaceNormal_TooFewReadings_LooksAtTheEye()
        {
            var met = new bool[10]; met[4] = true;
            Assert.That(Face(5f, 0f, 4f, 30f, met), Is.EqualTo(Vector3.back));
            Assert.That(Face(5f, 0f, 4f, 30f, new bool[10]), Is.EqualTo(Vector3.back));
        }

        [Test]
        public void Build_ASkinOnARowOfBones_Hidden()
        {
            tongue.Build();
            var skin = tongueGo.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skin, Is.Not.Null);
            Assert.That(skin.enabled, Is.False, "hidden until a pass");
            Assert.That(skin.bones.Length, Is.EqualTo(TongueShape.Bones));
            Assert.That(skin.sharedMesh.bindposes.Length, Is.EqualTo(TongueShape.Bones));
            foreach (var b in skin.bones) Assert.That(b.parent, Is.EqualTo(tongueGo.transform), "side by side: a bone's spread must not reach the next");
            tongue.Build();
            Assert.That(tongueGo.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.EqualTo(1), "built once");
            Assert.That(tongue.BonesNow.Length, Is.EqualTo(TongueShape.Bones));
        }

        [Test]
        public void Build_OnAnOlderScenesMeshRenderer_TheSkinTakesItsMaterial()
        {
            var go = new GameObject("OldTongue");
            try
            {
                go.AddComponent<MeshFilter>();
                var old = go.AddComponent<MeshRenderer>();
                var mat = new Material(Shader.Find("Hidden/Internal-Colored"));
                old.sharedMaterial = mat;
                var t = go.AddComponent<Tongue>();
                t.Build();
                var skin = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.That(skin, Is.Not.Null);
                Assert.That(skin.sharedMaterial, Is.SameAs(mat));
                Assert.That(old.enabled, Is.False);
                Object.DestroyImmediate(mat);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Pass_Shows_Ends_Hides_AndSaysSoOnce()
        {
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            Assert.That(tongue.Passing, Is.True);
            var skin = tongueGo.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.That(skin.enabled, Is.True);
            int frames = TickUntilDone();
            Assert.That(tongue.Passing, Is.False);
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(skin.enabled, Is.False);
            float seconds = frames / 60f;
            Assert.That(seconds, Is.EqualTo(tongue.PassSeconds + Tongue.BackSeconds).Within(0.1f), "1.6 s up and 0.5 s back, as before");
            tongue.Tick(1f / 60f);
            Assert.That(ended, Is.EqualTo(1), "a tick after the end says nothing more");
        }

        [Test]
        public void Pass_WhileOneIsUnderWay_IsIgnored()
        {
            int second = 0;
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            for (int i = 0; i < 20; i++) tongue.Tick(1f / 60f);
            tongue.Pass(thing, eyeGo.transform, () => second++);
            TickUntilDone();
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(0));
        }

        [Test]
        public void Pass_TheThingGoneMidway_TheTongueGoesBack_NoException_DoneOnce()
        {
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            for (int i = 0; i < 40; i++) tongue.Tick(1f / 60f);
            Object.DestroyImmediate(thingGo); thingGo = null;
            int frames = 0;
            Assert.DoesNotThrow(() => frames = TickUntilDone());
            Assert.That(tongue.Passing, Is.False);
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(frames / 60f, Is.EqualTo(Tongue.BackSeconds).Within(0.1f), "straight back, without the rest of the pass");
        }

        [Test]
        public void Pass_TheEyeGoneMidway_Ends_NoException()
        {
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            for (int i = 0; i < 10; i++) tongue.Tick(1f / 60f);
            Object.DestroyImmediate(eyeGo); eyeGo = null;
            Assert.DoesNotThrow(() => TickUntilDone());
            Assert.That(tongue.Passing, Is.False);
            Assert.That(ended, Is.EqualTo(1));
        }

        [Test]
        public void Pass_SeenByACamera_TheTipComesIntoTheFrame_TheRootsOpenEndNever()
        {
            // 2026-11-24: at 12 cm the root's open end came into the frame at the top of a big stone, and only the eye found it.
            var cam = eyeGo.AddComponent<Camera>();
            cam.fieldOfView = 50f; cam.aspect = 1.6f; cam.nearClipPlane = 0.05f;
            thingGo.transform.position = new Vector3(0.02f, -0.095f, 0.28f);   // where the hand brings a thing to be licked
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            Assert.That(float.IsNegativeInfinity(tongue.TipHighest) || tongue.TipHighest < 0f, "nothing seen before the first tick");
            TickUntilDone();
            Assert.That(tongue.TipHighest, Is.GreaterThan(0.05f), "the tip came up into the frame");
            Assert.That(tongue.RootHighest, Is.LessThan(-0.05f), "the root stayed under it");
        }

        // A stone with a face to read (review, 2026-11-24: on the bare rig every reading misses and the fold, the wait at the foot,
        // the edge's stop at the head were never run by a test). The largest and the smallest of a dozen pebbles.
        FoundView RealStone(bool largest, out Material template)
        {
            template = new Material(Shader.Find("HDRP/LayeredLit"));
            thing.Materials = thingGo.AddComponent<FoundMaterials>();
            thing.Materials.Stone = template; thing.Materials.Reveal = template; thing.Materials.Glass = template;
            thing.TextureSize = 32;
            int best = 1; float bestSize = largest ? 0f : float.MaxValue;
            for (int seed = 1; seed <= 12; seed++)
            {
                thing.Show(new FoundKey(seed, FoundGenerators.CurrentPebble, Beach.GrandePlage), 0f);
                float size = Mathf.Max(thing.Size.x, Mathf.Max(thing.Size.y, thing.Size.z));
                if (largest ? size > bestSize : size < bestSize) { bestSize = size; best = seed; }
            }
            thing.Show(new FoundKey(best, FoundGenerators.CurrentPebble, Beach.GrandePlage), 0f);
            return thing;
        }

        void PassOnARealStone(bool largest, bool clearMidway)
        {
            var stone = RealStone(largest, out var template);
            try
            {
                var cam = eyeGo.AddComponent<Camera>();
                cam.fieldOfView = 50f; cam.aspect = 1.6f; cam.nearClipPlane = 0.05f;
                thingGo.transform.position = new Vector3(0.02f, -0.095f, 0.28f);
                tongue.Pass(stone, eyeGo.transform, () => ended++);
                var bones = tongue.BonesNow; var last = new Vector3[bones.Length];
                float laidMost = 0f, biggestMove = 0f; int frame = 0;
                for (int i = 0; i < bones.Length; i++) last[i] = bones[i].position;
                while (tongue.Passing && frame < 600)
                {
                    if (clearMidway && frame == 55) stone.Clear();   // re-baked: its face cannot be read any more
                    tongue.Tick(1f / 60f); frame++;
                    laidMost = Mathf.Max(laidMost, tongue.LayNow);
                    for (int i = 0; i < bones.Length; i++)
                    {
                        var p = bones[i].position;
                        Assert.That(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z), "bone " + i + " at frame " + frame);
                        biggestMove = Mathf.Max(biggestMove, (p - last[i]).magnitude); last[i] = p;
                    }
                }
                string what = (largest ? "the largest" : "the smallest") + (clearMidway ? ", cleared midway" : "");
                Assert.That(ended, Is.EqualTo(1), what);
                Assert.That(laidMost, Is.GreaterThan(0.9f), what + ": the front lay on its face");
                Assert.That(biggestMove, Is.LessThan(0.03f), what + ": no bone jumps (the tongue darts out at 2 cm a frame; a missed reading or a cleared stone must not add to that)");
                Assert.That(tongue.TipHighest, Is.GreaterThan(0.05f), what + ": the tip was seen");
                Assert.That(tongue.RootHighest, Is.LessThan(-0.03f), what + ": the root's open end never");
            }
            finally { Object.DestroyImmediate(template); }
        }

        [Test] public void Pass_OnTheLargestPebble_LiesOnItsFace_NoJump_TheRootOutOfTheFrame() => PassOnARealStone(true, false);
        [Test] public void Pass_OnTheSmallestPebble_LiesOnItsFace_NoJump_TheRootOutOfTheFrame() => PassOnARealStone(false, false);
        [Test] public void Pass_TheStoneRebakedMidway_NoJump_EndsAsEver() => PassOnARealStone(true, true);

        [Test]
        public void Pass_OnATongueThatCannotTick_EndsAtOnce_SoTheHandIsNotLeftLicking()
        {
            // The session leaves its Licking state only when the tongue says it is done (review, 2026-11-24).
            tongue.enabled = false;
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(tongue.Passing, Is.False);
            tongue.enabled = true;
            tongue.Pass(null, eyeGo.transform, () => ended++);
            Assert.That(ended, Is.EqualTo(2), "nothing to lick: over at once");
            tongue.Pass(thing, null, () => ended++);
            Assert.That(ended, Is.EqualTo(3), "no eye: over at once");
        }

        [Test]
        public void Pass_TheTongueDisabledMidway_Ends()
        {
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            for (int i = 0; i < 20; i++) tongue.Tick(1f / 60f);
            tongue.Stop();   // what OnDisable calls (an EditMode component does not run it by itself)
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(tongue.Passing, Is.False);
        }

        [Test]
        public void Pass_Paused_NothingMoves()
        {
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            for (int i = 0; i < 50; i++) tongue.Tick(1f / 60f);
            var before = new Vector3[TongueShape.Bones];
            for (int i = 0; i < before.Length; i++) before[i] = tongue.BonesNow[i].position;
            for (int i = 0; i < 30; i++) tongue.Tick(0f);
            for (int i = 0; i < before.Length; i++) Assert.That((tongue.BonesNow[i].position - before[i]).magnitude, Is.LessThan(1e-6f), "bone " + i);
            Assert.That(tongue.Passing, Is.True);
        }

        [Test]
        public void Pass_TheTongueComesFromTheMouth_TipTowardTheThing_AllFinite()
        {
            tongue.Pass(thing, eyeGo.transform, () => ended++);
            for (int i = 0; i < 60; i++) tongue.Tick(1f / 60f);   // one second in: on the face
            var bones = tongue.BonesNow;
            foreach (var b in bones)
            {
                var p = b.position; var s = b.localScale;
                Assert.That(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z));
                Assert.That(float.IsFinite(s.x) && s.x > 0.5f && s.x < 1.5f);
                Assert.That(s.x * s.y, Is.EqualTo(1f).Within(1e-4f), "wider, thinner: the section's area holds");
            }
            Vector3 root = bones[0].position, front = bones[bones.Length - 1].position, target = thingGo.transform.position;
            Assert.That((front - target).magnitude, Is.LessThan(0.06f), "the front is at the thing");
            Assert.That(root.z, Is.LessThan(front.z), "the root is nearer the eye than the front");
            Assert.That(root.y, Is.LessThan(front.y), "and lower: it comes up from under the frame");
            Assert.That(Mathf.Abs(root.x), Is.LessThan(0.02f), "on the midline");
        }
    }
}
