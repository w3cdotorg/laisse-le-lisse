using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 3: the session sets down, lets fall, and remembers. The session is built as BeachSessionTests builds one
    // (a bare component, Start run by reflection); time goes by Logic.Tick and FinishReturn, physics by Stack.Settle.
    // The ground is the sand itself (SandMesh), and things stand at field coordinates (z 0.6 to 1.2). Tolerances are millimetres.
    public class StackSessionTests
    {
        sealed class SessionRig : IDisposable
        {
            public readonly StackRig Rig = new StackRig();
            public readonly GameObject Host;
            public readonly BeachSession Session;
            public readonly StackPhysics Stack;
            public readonly LandingShadow Shadow;
            public readonly List<FoundView> Landed = new List<FoundView>();
            readonly string dir;
            GameObject soundGo, synthGo, cameraGo;
            RenderTexture target;
            public StrokeSound Synth;

            public SessionRig()
            {
                Rig.UseSand();
                dir = Path.Combine(Path.GetTempPath(), "lll-stacksession-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                Host = new GameObject("stack-session-test");
                Session = Host.AddComponent<BeachSession>();
                Session.SatchelPath = Path.Combine(dir, Satchel.FileName);   // the player's save is never read or written
                Stack = Host.AddComponent<StackPhysics>();
                Session.Stack = Stack;
                var shadowGo = new GameObject("Shadow"); shadowGo.transform.SetParent(Host.transform, false);
                var quadGo = new GameObject("Quad"); quadGo.transform.SetParent(shadowGo.transform, false);
                quadGo.AddComponent<MeshFilter>().sharedMesh = LandingShadow.FlatQuad();
                var quadRenderer = quadGo.AddComponent<MeshRenderer>(); quadRenderer.enabled = false;
                Shadow = shadowGo.AddComponent<LandingShadow>(); Shadow.Quad = quadRenderer;
                Session.Shadow = Shadow;
                typeof(BeachSession).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Session, null);
                Session.Landed += (v, p) => Landed.Add(v);
            }

            /// <summary>A sound that has no clips: a click goes to the synth, which says whether one is pending.</summary>
            public void GiveSound()
            {
                synthGo = new GameObject("Synth");
                synthGo.AddComponent<AudioSource>();
                Synth = synthGo.AddComponent<StrokeSound>();
                soundGo = new GameObject("Sounds");
                var hand = soundGo.AddComponent<HandSounds>();
                hand.Synth = Synth; hand.Beach = Beach.GreveDuSoir;
                hand.Ensure();
                Session.Sound = hand;
            }

            /// <summary>The game's camera at rest (eye 0, 0.9, 0 looking at 0, 0.35, 1.6, 50 degrees), on a 1280 x 720 target so the screen is the same everywhere.</summary>
            public Camera GiveCamera()
            {
                cameraGo = new GameObject("Eye");
                var camera = cameraGo.AddComponent<Camera>();
                target = new RenderTexture(1280, 720, 16);
                camera.targetTexture = target;
                camera.fieldOfView = 50f;
                cameraGo.transform.position = new Vector3(0f, 0.9f, 0f);
                cameraGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.35f, 1.6f) - new Vector3(0f, 0.9f, 0f));
                Session.Camera = camera;
                return camera;
            }

            /// <summary>The screen point of the sand under a world point.</summary>
            public Vector2 ScreenOf(float x, float z) => Session.Camera.WorldToScreenPoint(new Vector3(x, SandRelief.Height(x, z), z));

            /// <summary>Moves the carry's pointer onto a screen point, in one frame, the way the mouse would.</summary>
            public void PointerTo(Vector2 screen) => Session.StepCarry(0.016f, true, screen - Session.CarryState.Pointer);

            /// <summary>R pressed on a held beach thing, held for a second: it is carried.</summary>
            public void StartCarry()
            {
                Session.PressR();
                Session.StepCarry(CarryLogic.HoldSeconds + 0.05f, true, Vector2.zero);
                Assert.That(Session.Logic.Current, Is.EqualTo(SessionLogic.State.Carrying));
            }

            /// <summary>On the sand as the session lays a thing: at the sand's height plus its rest height, flat.</summary>
            public FoundView Lay(int seed, float x, float z)
            {
                var v = Rig.NewView(seed, new Vector3(x, 0f, z));
                v.transform.position = new Vector3(x, SandRelief.Height(x, z) + v.RestHeight, z);
                Physics.SyncTransforms();
                return v;
            }

            public void Hold(FoundView v)
            {
                Session.Pick(v);
                Assert.That(Session.Held, Is.Not.Null, "picked");
                Session.Logic.Tick(Session.Logic.LiftSeconds + 0.01f, false);
                Assert.That(Session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding));
            }

            /// <summary>The time of the return goes by, and the session finishes it as Update does.</summary>
            public void Finish()
            {
                Session.Logic.Tick(5f, false);
                Assert.That(Session.Logic.Current, Is.EqualTo(SessionLogic.State.Beach));
                Session.FinishReturn();
                Assert.That(Session.Held, Is.Null);
            }

            /// <summary>Picks the thing and sets it so that its centre is over the support's, moved by dx along the support's x (yaw 0).</summary>
            public bool SetOn(FoundView thing, FoundView support, float dx = 0f)
            {
                Hold(thing);
                var p = CentreOf(support) + new Vector3(dx, 0f, 0f) - StackSeat.Flat(thing.transform.rotation) * LocalCentre(thing);
                Assert.That(Session.SetDownAt(p), Is.True);
                var seated = Session.Held.SetOn == support && !Session.Held.Falls;
                Finish();
                return seated;
            }

            public void Dispose()
            {
                Stack.Clear();
                if (Shadow != null && Shadow.Quad != null) UnityEngine.Object.DestroyImmediate(Shadow.Quad.GetComponent<MeshFilter>().sharedMesh);
                UnityEngine.Object.DestroyImmediate(Host);
                if (soundGo != null) UnityEngine.Object.DestroyImmediate(soundGo);
                if (synthGo != null) UnityEngine.Object.DestroyImmediate(synthGo);
                if (cameraGo != null) UnityEngine.Object.DestroyImmediate(cameraGo);
                if (target != null) UnityEngine.Object.DestroyImmediate(target);
                Rig.Dispose();
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }

        static Vector3 LocalCentre(FoundView v) => v.GetComponent<MeshCollider>().sharedMesh.bounds.center;
        static Vector3 CentreOf(FoundView v) => v.transform.TransformPoint(LocalCentre(v));

        SessionRig r;
        [SetUp] public void SetUp() => r = new SessionRig();
        [TearDown] public void TearDown() => r.Dispose();

        [Test]
        public void SetDownAt_BareSand_LiesAsAnyThing()
        {
            var thing = r.Lay(3, -0.4f, 0.9f);
            r.Hold(thing);
            Assert.That(r.Session.SetDownAt(new Vector3(0.3f, 0f, 0.9f)), Is.True);
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Finish();
            var p = thing.transform.position;
            Assert.That(p.x, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(p.z, Is.EqualTo(0.9f).Within(0.001f));
            Assert.That(p.y, Is.EqualTo(SandRelief.Height(0.3f, 0.9f) + thing.RestHeight).Within(0.001f));
            Assert.That(Vector3.Angle(thing.transform.up, Vector3.up), Is.LessThan(0.1f), "flat");
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(0));
            Assert.That(r.Landed, Is.EqualTo(new[] { thing }), "raised once");
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(thing.GetComponent<MeshCollider>().enabled, Is.True);
        }

        [Test]
        public void SetDownAt_TheMiddleOfAStone_SeatsIt()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            Assert.That(r.SetOn(thing, stone), Is.True, "the centre is over the seat");
            Assert.That(r.Session.Stacks.SupportOf(thing), Is.SameAs(stone));
            Assert.That(thing.GetComponent<Rigidbody>() == null, Is.True);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(StackRig.ColliderOf(thing).bounds.min.y, Is.GreaterThan(StackRig.ColliderOf(stone).bounds.center.y), "its lowest point is above the stone's centre");
            Assert.That(r.Landed, Is.Empty, "it is not on the sand");
        }

        [Test]
        public void SetDownAt_TheEdgeOfAStone_LetsItFall()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            Assert.That(r.SetOn(thing, stone, 0.45f * stone.Size.x), Is.False, "beyond the reach (0.9 of the half size): not seated");
            Assert.That(r.Stack.Falling, Is.EqualTo(1));
            Assert.That(r.Session.Stacks.SupportOf(thing), Is.Null);
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0), "at rest");
            Assert.That(thing.GetComponent<Rigidbody>() == null, Is.True);
            Assert.That(thing.GetComponent<MeshCollider>().enabled, Is.True);
            Assert.That(r.Landed.Contains(thing) || r.Session.Stacks.SupportOf(thing) == stone, Is.True, "the fall's end reached the session: on the sand, or leaning on the stone");
            Assert.That(r.Session.Stacks.SupportOf(thing) == null || r.Session.Stacks.Leans(thing), Is.True, "never recorded on that stone as a well-put one");
            Assert.That(r.Session.Held, Is.Null);
        }

        [Test]
        public void ASetDown_NearTheEdgeButOverTheStone_IsSeatedByTheHand()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            Assert.That(r.SetOn(thing, stone, 0.35f * stone.Size.x), Is.True, "0.7 of the half size: the hand seats it");
            Assert.That(r.Session.Stacks.SupportOf(thing), Is.SameAs(stone));
            Assert.That(r.Session.Stacks.Leans(thing), Is.False);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(StackSeat.Seats(StackRig.ColliderOf(thing).bounds.center, CentreOf(stone), stone.transform.rotation, stone.Size), Is.True, "its centre is within the seat ellipse");
            Assert.That(StackRig.ColliderOf(thing).bounds.min.y, Is.GreaterThan(StackRig.ColliderOf(stone).bounds.center.y));
        }

        [Test]
        public void ASetDown_BeyondTheReach_StillFalls()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            Assert.That(r.SetOn(thing, stone, 0.45f * stone.Size.x), Is.False, "0.9 of the half size");
            Assert.That(r.Stack.Falling, Is.EqualTo(1));
            r.Stack.Settle(8f);
            Assert.That(r.Session.Stacks.SupportOf(thing) == null || r.Session.Stacks.Leans(thing), Is.True, "not seated flat on the stone");
        }

        // measured with StackSeat.Gap: negative is the depth of the overlap, else the distance of the closest points
        [Test]
        public void ASetDown_ByTheHand_LeavesTheThingTouchingItsSupport()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            var stone2 = r.Lay(5, -0.6f, 1.1f);   // the same two shapes, over the middle
            var other = r.Lay(9, -0.4f, 1.1f);
            Assert.That(r.SetOn(other, stone2, 0f), Is.True);   // over the middle: no shift, the sweep's own resting gap
            var middle = StackSeat.Gap(other.GetComponent<MeshCollider>(), stone2.GetComponent<MeshCollider>());
            Assert.That(r.SetOn(thing, stone, 0.35f * stone.Size.x), Is.True);   // 0.7 of the half size: shifted, swept again
            var gap = StackSeat.Gap(thing.GetComponent<MeshCollider>(), stone.GetComponent<MeshCollider>());
            // the sweep stops at the 2 mm contact offset of the project's physics: that is "touching" (overlap under 1 mm, gap under 3 mm)
            Assert.That(gap, Is.InRange(-0.001f, 0.003f), "touching; was " + gap);
            Assert.That(gap, Is.EqualTo(middle).Within(0.001f), "the second sweep's height: the same resting gap as over the middle");
        }

        [Test]
        public void ASetDown_WhoseSecondSweepMeetsAnotherThing_IsLetGo()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            r.Hold(thing);
            var flat = StackSeat.Flat(thing.transform.rotation);
            var dx = 0.7f * stone.Size.x * 0.5f;
            var centre = CentreOf(stone) + StackSeat.Flat(stone.transform.rotation) * new Vector3(dx, 0f, 0f);
            var shift = StackSeat.IntoSeat(centre, CentreOf(stone), stone.transform.rotation, stone.Size) - centre;
            Assert.That(shift.magnitude, Is.GreaterThan(0.002f), "the hand has to move it");
            // the collider is off in the hand (its bounds are empty): the half width along x of the mesh's bounds, posed flat
            var mb = thing.GetComponent<MeshCollider>().sharedMesh.bounds.extents;
            var rot = Matrix4x4.Rotate(flat);
            var sc = thing.transform.lossyScale;
            var ext = new Vector3(Mathf.Abs(rot.m00) * mb.x * sc.x + Mathf.Abs(rot.m01) * mb.y * sc.y + Mathf.Abs(rot.m02) * mb.z * sc.z, 0f, 0f);
            // a thin plain box just past the thing's end that the shift carries it over: the first sweep misses it, the second meets it
            var wall = new GameObject("wall");
            r.Rig.Extras.Add(wall);
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(0.002f, 0.04f, 0.2f);
            var towards = shift.x < 0f ? -1f : 1f;
            wall.transform.position = new Vector3(centre.x + towards * (ext.x + shift.magnitude * 0.5f), StackRig.ColliderOf(stone).bounds.max.y + 0.02f, centre.z);
            Physics.SyncTransforms();
            var p = centre - flat * LocalCentre(thing);
            Assert.That(r.Session.SetDownAt(p), Is.True);
            Assert.That(r.Session.Held.SetOn, Is.Null, "not seated: the sweep at the shifted point meets another thing");
            Assert.That(r.Session.Held.Falls, Is.True, "let go just clear");
            r.Finish();
        }

        [Test]
        public void ASetDown_OnAStoneStillFalling_LetsItFall()
        {
            var a = r.Lay(5, -0.3f, 0.9f);
            var other = r.Lay(9, 0.5f, 0.9f);
            r.Hold(a);
            var place = r.Session.Held.ReturnPosition;
            other.transform.position = new Vector3(place.x, SandRelief.Height(place.x, place.z) + other.RestHeight + 0.005f, place.z);
            Physics.SyncTransforms();
            r.Stack.Drop(other);
            Assert.That(r.Stack.IsFalling(other), Is.True);
            r.Session.PutBack();
            Assert.That(r.Session.Held.SetOn, Is.Null, "never seated on a stone that is still falling");
            Assert.That(r.Session.Held.Falls, Is.True);
            r.Finish();
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            var ca = a.GetComponent<MeshCollider>(); var co = other.GetComponent<MeshCollider>();
            var gap = StackSeat.Gap(ca, co);
            Assert.That(gap, Is.GreaterThan(-0.002f), "the two colliders do not overlap");
            Assert.That(r.Session.Stacks.SupportOf(a) != other || r.Session.Stacks.Leans(a), Is.True, "not seated flat on a body that moved");
        }

        [Test]
        public void ALanding_OnASupportThatIsFallingAtTheLanding_DropsTheThing()
        {
            var a = r.Lay(5, -0.3f, 0.9f);
            var other = r.Lay(9, 0.0f, 0.9f);
            Assert.That(r.SetOn(a, other), Is.True);   // seated: its return is over, so set up the landing by hand below
            r.Hold(a);
            Assert.That(r.Session.SetDownAt(CentreOf(other) - StackSeat.Flat(a.transform.rotation) * LocalCentre(a)), Is.True);
            Assert.That(r.Session.Held.SetOn, Is.SameAs(other), "seated at the press");
            r.Stack.Drop(other);   // the support starts to fall while the thing comes down
            r.Finish();
            Assert.That(r.Session.Stacks.SupportOf(a), Is.Not.SameAs(other), "not recorded on a falling stone");
            Assert.That(r.Stack.IsFalling(a), Is.True, "dropped instead of seated");
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
        }

        [Test]
        public void AProppedStone_WithItsCentreOverTheSand_IsRecordedLeaning_AndFallsWithItsProp()
        {
            var s = r.Lay(5, -0.4f, 0.9f);
            var t = r.Lay(9, -0.9f, 0.9f);
            var cs = s.GetComponent<MeshCollider>(); var ct = t.GetComponent<MeshCollider>();
            // t tilted so that its +x end is raised, its lowest point on the sand, slid toward s until it just touches
            t.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
            Physics.SyncTransforms();
            void Settle(float x)
            {
                t.transform.position = new Vector3(x, 1f, 0.9f);
                Physics.SyncTransforms();
                var bottom = ct.bounds.min.y;
                var lowest = SandRelief.Height(ct.bounds.center.x, 0.9f);
                t.transform.position += new Vector3(0f, lowest - bottom + 0.0005f, 0f);
                Physics.SyncTransforms();
            }
            var x0 = -0.9f;
            Settle(x0);
            while (StackSeat.Gap(ct, cs) > 0.0005f && x0 < 0f) { x0 += 0.0005f; Settle(x0); }
            Assert.That(StackSeat.Gap(ct, cs), Is.InRange(-0.002f, 0.001f), "set up: t is propped against s");
            Assert.That(StackSeat.Under(t), Is.Null, "set up: its centre is over the sand");
            r.Session.OnCameToRest(t);
            Assert.That(r.Session.Stacks.Leans(t), Is.True, "recorded as leaning on what it touches");
            Assert.That(r.Session.Stacks.SupportOf(t), Is.SameAs(s));
            Assert.That(r.Landed, Is.Empty, "not on the sand");
            r.Session.Pick(s);
            Assert.That(r.Stack.Falling, Is.EqualTo(1), "the prop is taken: it falls");
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
        }

        [Test]
        public void AStoneLyingOnTheSand_TouchingNothing_RaisesLanded()
        {
            var s = r.Lay(5, -0.4f, 0.9f);
            var t = r.Lay(9, -0.9f, 0.9f);
            Assert.That(StackSeat.Touching(t), Is.Null);
            r.Session.OnCameToRest(t);
            Assert.That(r.Landed, Is.EqualTo(new[] { t }));
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(0));
        }

        [Test]
        public void PickingFromUnder_LetsFallWhatItCarried()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var b = r.Lay(9, 0.5f, 0.9f);
            var c = r.Lay(7, -0.5f, 0.9f);
            Assert.That(r.SetOn(b, a), Is.True);
            Assert.That(r.SetOn(c, b), Is.True);
            Assert.That(r.Session.Stacks.SupportOf(c), Is.SameAs(b));
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(2));
            Assert.That(r.Stack.Falling, Is.EqualTo(0), "a pile that is well put stands");

            r.Session.Pick(a);
            Assert.That(r.Stack.Falling, Is.EqualTo(2), "at once, both");
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(b.GetComponent<Rigidbody>() == null && c.GetComponent<Rigidbody>() == null, Is.True);
            Assert.That(r.Session.Stacks.SupportOf(b), Is.Not.SameAs(a));
            Assert.That(r.Session.Stacks.SupportOf(c), Is.Not.SameAs(a));
            Assert.That(r.Session.Stacks.Carried(a), Is.Empty, "nothing is recorded on the picked one");
            foreach (var v in new[] { b, c })
            {
                var above = StackRig.ColliderOf(v).bounds.min.y - SandRelief.Height(v.transform.position.x, v.transform.position.z);
                Assert.That(above, Is.LessThan(v.Size.y + 0.002f), "nothing hangs at its old height: " + above);
            }
        }

        [Test]
        public void ATap_OnAThingTakenFromAPile_SeatsItAgain()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var b = r.Lay(9, 0.5f, 0.9f);
            Assert.That(r.SetOn(b, a), Is.True);
            r.Hold(b);
            Assert.That(r.Session.Held.WasOn, Is.SameAs(a));
            Assert.That(r.Session.Stacks.SupportOf(b), Is.Null, "forgotten at the pick");
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            Assert.That(r.Session.Held.SetOn, Is.SameAs(a));
            r.Finish();
            Assert.That(r.Session.Stacks.SupportOf(b), Is.SameAs(a));
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
        }

        [Test]
        public void ATap_WhenItsSupportIsGone_SetsItOnWhatIsThere()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var b = r.Lay(9, 0.5f, 0.9f);
            Assert.That(r.SetOn(b, a), Is.True);
            r.Hold(b);
            var where = b.transform.position;
            UnityEngine.Object.DestroyImmediate(a.gameObject);
            Physics.SyncTransforms();
            r.Session.PutBack();
            r.Finish();
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(0));
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(b.transform.position.y, Is.EqualTo(SandRelief.Height(where.x, where.z) + b.RestHeight).Within(0.001f), "on the sand, not in the air");
            Assert.That(r.Landed, Contains.Item(b));
        }

        [Test]
        public void APileSetTooFarOut_ComesDown()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var b = r.Lay(9, 0.6f, 0.9f);
            var c = r.Lay(7, -0.6f, 0.9f);
            var d = r.Lay(11, 0f, 1.2f);
            float Reach(FoundView s) => 0.35f * s.Size.x * 0.5f;   // inside its own seat (0.45 of the half size); 0.3 leaves the three standing, 0.4 tips two at once (seeds 5, 9, 7, 11)
            Assert.That(r.SetOn(b, a, Reach(a)), Is.True);
            Assert.That(r.SetOn(c, b, Reach(b)), Is.True);
            Assert.That(r.Stack.Falling, Is.EqualTo(0), "two stones are still balanced");
            Assert.That(r.SetOn(d, c, Reach(c)), Is.True, "the last one is set inside its seat too");
            Assert.That(r.Stack.Falling, Is.GreaterThanOrEqualTo(2), "the weight of the lot is out of the lowest stone's balance");
        }

        [Test]
        public void AFallenStoneThatLiesOnAnother_IsRecordedLeaning()
        {
            var s = r.Lay(5, 0f, 0.9f);
            var t = r.Lay(9, 0.5f, 0.9f);
            // t lies on s's flank, its centre over s but outside the balance ellipse: a leaning stone is never weighed
            var dx = 0.36f * s.Size.x;
            StackRig.PlaceBottomAt(t, CentreOf(s).x + dx - LocalCentre(t).x, CentreOf(s).z - LocalCentre(t).z, StackRig.ColliderOf(s).bounds.max.y);
            Assert.That(StackSeat.Under(t), Is.SameAs(s), "the precondition: t rests on s");
            r.Session.OnCameToRest(t);
            Assert.That(r.Session.Stacks.SupportOf(t), Is.SameAs(s));
            Assert.That(r.Session.Stacks.MustFall(), Is.Empty, "a leaning stone is not weighed");
            Assert.That(r.Landed, Is.Empty, "it is not on the sand");

            r.Session.Pick(s);
            Assert.That(r.Stack.Falling, Is.EqualTo(1), "it falls again when its support is taken");
        }

        [Test]
        public void ThroughTheRealEvent_TheSessionRecordsWhereAFallenThingCameToRest()
        {
            var s = r.Lay(5, 0f, 0.9f);
            var onTop = r.Lay(9, 0.5f, 0.9f);
            var onSand = r.Lay(7, -0.5f, 0.9f);
            // onTop is let go a few millimetres over the middle of s; onSand a few over the sand
            StackRig.PlaceBottomAt(onTop, CentreOf(s).x - LocalCentre(onTop).x, CentreOf(s).z - LocalCentre(onTop).z, StackRig.ColliderOf(s).bounds.max.y + 0.004f);
            onSand.transform.position += Vector3.up * 0.01f; Physics.SyncTransforms();
            r.Stack.Drop(onTop); r.Stack.Drop(onSand);
            Assert.That(r.Stack.Falling, Is.EqualTo(2));
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(r.Landed, Contains.Item(onSand), "CameToRest reached the session: on the sand");
            Assert.That(r.Session.Stacks.SupportOf(onTop), Is.SameAs(s), "CameToRest reached the session: leaning on the stone");
        }

        [Test]
        public void ATap_OnAThingPickedInMidFall_ComesToRest()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.5f, 0.9f);
            thing.transform.position += new Vector3(0f, 0.15f, 0f); Physics.SyncTransforms();
            r.Stack.Drop(thing);
            for (int i = 0; i < 5; i++) { Physics.Simulate(StackSettings.Step); }
            Assert.That(r.Stack.Falling, Is.EqualTo(1), "still falling");
            var pickedAt = thing.transform.position;
            r.Session.Pick(thing);
            Assert.That(r.Stack.Falling, Is.EqualTo(0), "the body is let go at the pick");
            r.Session.Logic.Tick(r.Session.Logic.LiftSeconds + 0.01f, false);
            Assert.That(r.Session.Held.WasFalling, Is.True);
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Finish();
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(thing.GetComponent<Rigidbody>() == null, Is.True);
            var p = thing.transform.position;
            Assert.That(p.y, Is.LessThan(pickedAt.y - 0.05f), "not where it was picked, in the air");
            var below = StackRig.ColliderOf(thing).bounds.min.y - SandRelief.Height(p.x, p.z);
            Assert.That(below, Is.LessThan(0.004f + 0.001f), "its lowest point is on the sand, or on a thing it rests on: " + below);
        }

        [Test]
        public void AFallenStoneOnTheSand_RaisesLanded()
        {
            var t = r.Lay(9, 0.5f, 0.9f);
            r.Session.OnCameToRest(t);
            Assert.That(r.Landed, Is.EqualTo(new[] { t }));
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(0));
        }

        [Test]
        public void ANewTide_ForgetsEveryStack()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var b = r.Lay(9, 0.5f, 0.9f);
            var c = r.Lay(7, -0.5f, 0.9f);
            Assert.That(r.SetOn(b, a), Is.True);
            r.Stack.Drop(c);
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(1));
            Assert.That(r.Stack.Falling, Is.EqualTo(1));
            r.Session.ForgetTheOldSea();
            Assert.That(r.Session.Stacks.Count, Is.EqualTo(0));
            Assert.That(r.Session.Stacks.SupportOf(b), Is.Null);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(c.GetComponent<Rigidbody>() == null, Is.True, "no body left");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheClickOfAPutBack_IsAtTheLanding(bool throughASeat)
        {
            var under = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.5f, 0.9f);
            if (throughASeat) Assert.That(r.SetOn(thing, under), Is.True);
            r.Hold(thing);
            r.GiveSound();   // after the pick: the pick has its own click
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            Assert.That(r.Synth.ClickPending, Is.False, "not at the press of R");
            r.Finish();
            Assert.That(r.Synth.ClickPending, Is.True, "at the landing");
        }

        [Test]
        public void TheSessionSubscribes_ToTheStacksKnocks()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.5f, 0.9f);
            r.GiveSound();
            r.Stack.RaiseKnocked(thing, 1f, StackRig.ColliderOf(stone));
            Assert.That(r.Synth.ClickPending, Is.True, "a knock raised through the stack is heard");
        }

        [Test]
        public void OnKnocked_IsGated_AndToleratesNoSound()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.5f, 0.9f);
            Assert.DoesNotThrow(() => r.Session.OnKnocked(thing, 1f, StackRig.ColliderOf(stone)));
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            bank.Clicks = new[] { AudioClip.Create("k", 4410, 1, 44100, false) };
            var go = new GameObject("Sounds");
            try
            {
                var hand = go.AddComponent<HandSounds>();
                hand.Bank = bank; hand.Beach = Beach.GreveDuSoir; hand.Ensure();
                r.Session.Sound = hand;
                r.Session.OnKnocked(thing, 1f, StackRig.ColliderOf(stone));
                Assert.That(hand.Played, Is.EqualTo(1));
                r.Session.OnKnocked(thing, 1f, StackRig.ColliderOf(stone));
                Assert.That(hand.Played, Is.EqualTo(1), "the same body twice at once: gated");
                r.Session.OnKnocked(stone, 0.1f, StackRig.ColliderOf(thing));
                Assert.That(hand.Played, Is.EqualTo(1), "too soft");
                r.Session.ForgetTheOldSea();
                r.Session.OnKnocked(thing, 1f, StackRig.ColliderOf(stone));
                Assert.That(hand.Played, Is.EqualTo(2), "a new tide clears the gate");
            }
            finally
            {
                r.Session.Sound = null;
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(bank.Clicks[0]);
                UnityEngine.Object.DestroyImmediate(bank);
            }
        }

        [Test]
        public void SetDownAt_IsRefusedWithoutABeachThingInTheHand()
        {
            Assert.That(r.Session.SetDownAt(new Vector3(0f, 0f, 0.9f)), Is.False, "nothing held");
            var thing = r.Lay(3, 0f, 0.9f);
            r.Session.Pick(thing);
            Assert.That(r.Session.SetDownAt(new Vector3(0f, 0f, 0.9f)), Is.False, "still lifting");
        }

        [Test]
        public void ATap_IntoAFreePlace_IsThePutBackOfBefore()
        {
            var thing = r.Lay(3, 0.2f, 1.0f);
            var was = thing.transform.position; var rot = thing.transform.rotation;
            r.Hold(thing);
            r.Session.PutBack();
            Assert.That(r.Session.Held.SetOn, Is.Null);
            r.Finish();
            Assert.That((thing.transform.position - was).magnitude, Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(thing.transform.rotation, rot), Is.LessThan(0.001f));
            Assert.That(r.Landed, Is.EqualTo(new[] { thing }));
        }

        [Test]
        public void ATap_IntoAPlaceNowTaken_SetsItDownOnWhatLiesThere()
        {
            var a = r.Lay(5, 0f, 0.9f);
            var other = r.Lay(9, 0.5f, 0.9f);
            r.Hold(a);
            var place = r.Session.Held.ReturnPosition;
            other.transform.position = new Vector3(place.x, SandRelief.Height(place.x, place.z) + other.RestHeight, place.z);
            Physics.SyncTransforms();
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Finish();
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            var ca = a.GetComponent<MeshCollider>(); var co = other.GetComponent<MeshCollider>();
            ca.convex = true; co.convex = true;
            Physics.SyncTransforms();
            if (Physics.ComputePenetration(ca, a.transform.position, a.transform.rotation, co, other.transform.position, other.transform.rotation, out _, out var depth))
                Assert.That(depth, Is.LessThan(0.002f), "the two colliders do not overlap");
            var on = r.Session.Stacks.SupportOf(a) == other;
            var onSand = r.Landed.Contains(a);
            Assert.That(on || onSand, Is.True, "recorded on the other one, or lying on the sand beside it");
            if (on) Assert.That(ca.bounds.min.y, Is.GreaterThan(co.bounds.center.y), "seated above its centre");
        }

        // ---- the carry (plan 22, task 4) ----

        [Test]
        public void ACarry_SetsItDownWhereThePointerIs()
        {
            r.GiveCamera();
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            r.Hold(thing);
            r.StartCarry();
            var origin = CentreOf(stone) - StackSeat.Flat(thing.transform.rotation) * LocalCentre(thing);   // where the thing's origin must be for its centre to be over the stone's
            r.PointerTo(r.ScreenOf(origin.x, origin.z));
            for (int i = 0; i < 20; i++) r.Session.StepCarry(0.016f, true, Vector2.zero);   // the thing eases over the stone
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Carrying));
            Assert.That(thing.transform.position.y, Is.GreaterThan(StackRig.ColliderOf(stone).bounds.max.y), "it hovers over the stone, not in it");
            r.Session.StepCarry(0.016f, false, Vector2.zero);   // R let go
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            Assert.That(r.Session.Held.SetOn, Is.SameAs(stone));
            Assert.That(r.Session.Held.Falls, Is.False);
            r.Finish();
            Assert.That(r.Session.Stacks.SupportOf(thing), Is.SameAs(stone), "seated on that stone");
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(r.Session.CarryState.Pressed, Is.False);
        }

        [Test]
        public void ACarry_WithoutMovement_SetsItDownWhereItWas()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            var was = thing.transform.position; var rot = thing.transform.rotation;
            r.Hold(thing);
            r.StartCarry();
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            r.Finish();
            Assert.That((thing.transform.position - was).magnitude, Is.LessThan(0.0005f));
            Assert.That(Quaternion.Angle(thing.transform.rotation, rot), Is.LessThan(0.1f));
            Assert.That(r.Landed, Is.EqualTo(new[] { thing }));
        }

        [Test]
        public void ATapOfR_IsThePutBackOfBefore()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            var was = thing.transform.position; var rot = thing.transform.rotation;
            r.Hold(thing);
            r.Session.PressR();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Session.StepCarry(0.1f, true, Vector2.zero);
            r.Session.StepCarry(0.05f, false, Vector2.zero);   // let go before the hold
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning), "still the put back");
            Assert.That(r.Session.CarryState.Pressed, Is.False);
            r.Finish();
            Assert.That((thing.transform.position - was).magnitude, Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(thing.transform.rotation, rot), Is.LessThan(0.01f));
            Assert.That(r.Landed, Is.EqualTo(new[] { thing }));
        }

        [Test]
        public void AKeptThing_IsNeverCarried()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.Session.Held.Record = new FoundRecord();   // taken out of the bag
            r.Session.KeyStep(false, true);              // R: its own gesture (the release onto the sand), never a put back or a carry
            Assert.That(r.Session.CarryState.Pressed, Is.False);
            r.Session.StepCarry(1f, true, Vector2.zero);
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding));
            r.Session.StepCarry(1f, false, Vector2.zero);
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding));
        }

        [Test]
        public void ThePutBack_IsRefusedWhileCarrying_ForEveryKindOfThing()
        {
            r.GiveCamera();
            var a = r.Lay(5, 0f, 0.9f);
            var b = r.Lay(9, 0.5f, 0.9f);
            Assert.That(r.SetOn(b, a), Is.True);
            r.Hold(b);                       // taken from a pile
            r.StartCarry();
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Carrying), "still carried");
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            r.Finish();

            var c = r.Lay(3, -0.4f, 1.0f);   // taken from the sand
            r.Hold(c);
            r.StartCarry();
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Carrying));
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            r.Finish();
        }

        [Test]
        public void ACarry_HidesTheHints_AndGestures()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.Session.Logic.Tick(10f, false);   // still for long: the hints are up
            Assert.That(r.Session.Logic.HintsVisible, Is.True);
            r.StartCarry();
            Assert.That(r.Session.Logic.HintsVisible, Is.False);
            r.Session.Logic.Tick(10f, false);
            Assert.That(r.Session.Logic.HintsVisible, Is.False, "not in Carrying");
        }

        [Test]
        public void ReturnStartsFromWhereTheThingIs_NotFromTheHold()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.StartCarry();
            r.PointerTo(r.ScreenOf(-0.3f, 1.1f));
            for (int i = 0; i < 30; i++) r.Session.StepCarry(0.016f, true, Vector2.zero);
            var at = thing.transform.position;
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            Assert.That(r.Session.ReturnFrom, Is.EqualTo(at).Using(Vector3EqualityComparer.Instance), "the lerp starts where the thing was when the return began");
            Assert.That((at - r.Session.Held.ReturnPosition).magnitude, Is.GreaterThan(0.01f), "and that is not the hold, nor the place");
        }

        [Test]
        public void ACarryWhoseThingIsDestroyed_IsNotLeftStuck()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.StartCarry();
            UnityEngine.Object.DestroyImmediate(thing.gameObject);
            Assert.DoesNotThrow(() => r.Session.StepCarry(0.016f, true, Vector2.zero));
            Assert.That(r.Session.Logic.Current, Is.Not.EqualTo(SessionLogic.State.Carrying));
            Assert.That(r.Session.CarryState.Pressed, Is.False);
            r.Session.Logic.Tick(5f, false);
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Beach), "a defined state");
        }

        [Test]
        public void ACarryWhoseSetDownIsRefused_GoesBackWhereItWasPicked()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            var was = thing.transform.position;
            r.Hold(thing);
            r.StartCarry();
            r.Session.Held.Record = new FoundRecord();   // a kept thing's set down is refused by SetDownAt
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            Assert.That(r.Session.CarryState.Pressed, Is.False);
            r.Session.Held.Record = null;
            r.Finish();
            Assert.That((thing.transform.position - was).magnitude, Is.LessThan(1e-5f), "back at its place");
        }

        // ---- the landing shadow (plan 22b, task 1) ----

        [TestCase(0f)]
        [TestCase(0.7f)]
        [TestCase(0.9f)]
        public void PlanSetDown_SaysWhatSetDownAtDoes(float fraction)
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.5f, 0.9f);
            r.Hold(thing);
            var flat = StackSeat.Flat(thing.transform.rotation);
            var point = CentreOf(stone) - flat * LocalCentre(thing) + new Vector3(fraction * stone.Size.x * 0.5f, 0f, 0f);
            Assert.That(r.Session.PlanSetDown(thing, point, flat, out var position, out var setOn, out var falls), Is.True);
            Assert.That(r.Session.SetDownAt(point), Is.True);
            Assert.That((position - r.Session.Held.ReturnPosition).magnitude, Is.LessThan(1e-5f));
            Assert.That(setOn, Is.SameAs(r.Session.Held.SetOn));
            Assert.That(falls, Is.EqualTo(r.Session.Held.Falls));
        }

        [Test]
        public void PlanSetDown_OnTheSand_ChangesNothing()
        {
            var thing = r.Lay(9, 0.5f, 0.9f);
            r.Hold(thing);
            var was = thing.transform.position;
            Assert.That(r.Session.PlanSetDown(thing, new Vector3(-0.3f, 0f, 1.0f), Quaternion.identity, out var position, out var setOn, out var falls), Is.True);
            Assert.That(setOn, Is.Null); Assert.That(falls, Is.False);
            Assert.That(position.y, Is.EqualTo(SandRelief.Height(-0.3f, 1.0f) + thing.RestHeight).Within(1e-5f));
            Assert.That(thing.transform.position, Is.EqualTo(was));
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding));
        }

        [Test]
        public void ACarry_ShowsTheShadow_WhereTheThingWillLand()
        {
            r.GiveCamera();
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.4f, 0.9f);
            r.Hold(thing);
            r.StartCarry();
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True, "shown in a carry");
            var origin = CentreOf(stone) - StackSeat.Flat(thing.transform.rotation) * LocalCentre(thing);
            r.PointerTo(r.ScreenOf(origin.x, origin.z));
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True);
            var flat = StackSeat.Flat(r.Session.Held.ReturnRotation);
            var at = r.Session.SandPoint(r.Session.CarryState.Pointer).Value;
            Assert.That(r.Session.PlanSetDown(thing, at, flat, out var position, out var setOn, out _), Is.True);
            Assert.That(setOn, Is.SameAs(stone));
            var expected = r.Session.LandingPoint(thing, position, flat);
            var quad = r.Shadow.Quad.transform.position;
            Assert.That(quad.x, Is.EqualTo(expected.x).Within(0.001f)); Assert.That(quad.z, Is.EqualTo(expected.z).Within(0.001f));
            Assert.That(quad.y, Is.GreaterThan(SandRelief.Height(quad.x, quad.z) + StackRig.ColliderOf(stone).bounds.extents.y), "on the stone, not the sand");
            r.Shadow.Tick(LandingShadowLogic.FadeSeconds);
            Assert.That(r.Shadow.Quad.enabled, Is.True);
            Assert.That(r.Shadow.Alpha, Is.EqualTo(LandingShadowLogic.MaxAlpha).Within(1e-4f));
        }

        // ---- the carry beside its landing place, over the bag (plan 22b, second pass) ----

        void Settle(int steps = 80) { for (int i = 0; i < steps; i++) r.Session.StepCarry(0.016f, true, Vector2.zero); }

        BeachLayout GiveLayout(Func<Vector3, bool> forbidden)
        {
            var layout = r.Host.AddComponent<BeachLayout>();
            layout.Forbidden = forbidden;
            r.Session.Layout = layout;
            return layout;
        }

        [Test]
        public void ACarriedThing_IsHeldBesideTheLandingPlace()
        {
            r.GiveCamera();
            var thing = r.Lay(9, 0.4f, 0.9f);
            r.Hold(thing);
            r.StartCarry();
            r.PointerTo(r.ScreenOf(-0.1f, 1.0f));
            Settle();
            r.Session.StepShadow(0.016f);
            var sand = r.Session.SandPoint(r.Session.CarryState.Pointer).Value;
            var side = r.Session.CarrySide(thing);
            Assert.That(side.x, Is.GreaterThan(0.03f), "to the right for the right hand");
            Assert.That(side.z, Is.GreaterThan(side.x), "and more beyond than across: the place lies in front of the thing (the eye looks along +z)");
            Assert.That(thing.transform.position.x, Is.EqualTo(sand.x + side.x).Within(0.002f));
            Assert.That(thing.transform.position.z, Is.EqualTo(sand.z + side.z).Within(0.002f));
            var quad = r.Shadow.Quad.transform.position;
            float expected = CarryLogic.Offset(Mathf.Max(thing.Size.x, thing.Size.z), false).magnitude;
            var origin = thing.transform.position;   // the origin against the landing point (the shadow's centre is the landing point, under the collider's centre of the planned pose)
            var d = new Vector2(origin.x - quad.x, origin.z - quad.z);
            var centreNow = CentreOf(thing);   // like with like: the thing's collider centre against the shadow's centre (the landing point is under the planned collider centre)
            var dc = new Vector2(centreNow.x - quad.x, centreNow.z - quad.z);
            Assert.That(dc.magnitude, Is.EqualTo(expected).Within(0.003f), "its collider centre is the carry's side from the shadow's centre");
            var flat = StackSeat.Flat(r.Session.Held.ReturnRotation);
            r.Session.PlanSetDown(thing, sand, flat, out var planned, out _, out _);
            var landing = r.Session.LandingPoint(thing, planned, flat);
            Assert.That(quad.x, Is.EqualTo(landing.x).Within(0.002f), "the shadow stays at the landing place");
            Assert.That(quad.z, Is.EqualTo(landing.z).Within(0.002f));
        }

        [Test]
        public void TheLeftHand_HoldsItOnTheOtherSide()
        {
            r.GiveCamera();
            var thing = r.Lay(9, 0.4f, 0.9f);
            r.Session.Logic.Handedness = Handedness.Left;   // before the pick: the hand is the one in use from the pick
            r.Hold(thing);
            Assert.That(r.Session.Logic.ActiveHandedness, Is.EqualTo(Handedness.Left));
            var left = r.Session.CarrySide(thing);
            var offset = CarryLogic.Offset(Mathf.Max(thing.Size.x, thing.Size.z), true);
            Assert.That(offset.x, Is.LessThan(0f));
            Assert.That(left.x, Is.EqualTo(offset.x).Within(1e-4f), "the eye looks along +z: its right is +x, the left hand is held to -x");
            Assert.That(left.z, Is.EqualTo(offset.y).Within(1e-4f), "and beyond the place, as for the right hand");
            r.StartCarry();
            r.PointerTo(r.ScreenOf(0.1f, 1.0f));
            Settle();
            var sand = r.Session.SandPoint(r.Session.CarryState.Pointer).Value;
            Assert.That(thing.transform.position.x, Is.LessThan(sand.x - 0.03f));
            Assert.That(thing.transform.position.z, Is.GreaterThan(sand.z + 0.05f));
        }

        [Test]
        public void ACarry_PassesOverAForbiddenPlace()
        {
            r.GiveCamera();
            GiveLayout(p => p.x > -0.12f && p.x < 0.12f);
            var thing = r.Lay(9, -0.3f, 1.0f);
            r.Hold(thing);
            r.StartCarry();
            var from = r.ScreenOf(-0.3f, 1.0f); var to = r.ScreenOf(0.3f, 1.0f);
            for (int i = 0; i < 12; i++) r.Session.StepCarry(0.016f, true, (to - from) / 12f);   // mouse deltas, as the mouse would
            Settle();
            var sand = r.Session.SandPoint(r.Session.CarryState.Pointer).Value;
            Assert.That(sand.x, Is.GreaterThan(0.25f), "the pointer crossed the strip");
            Assert.That(thing.transform.position.x, Is.GreaterThan(0.25f), "and the thing followed");
        }

        [Test]
        public void LetGoOverAForbiddenPlace_ItGoesBackWhereItWasPicked()
        {
            r.GiveCamera();
            GiveLayout(p => p.x > 0.15f && p.x < 0.45f);
            var thing = r.Lay(9, -0.3f, 1.0f);
            var was = thing.transform.position; var rot = thing.transform.rotation;
            r.Hold(thing);
            r.StartCarry();
            var from = r.ScreenOf(-0.3f, 1.0f); var to = r.ScreenOf(0.3f, 1.0f);
            for (int i = 0; i < 12; i++) r.Session.StepCarry(0.016f, true, (to - from) / 12f);
            Settle();
            r.Session.StepCarry(0.016f, false, Vector2.zero);   // R let go over the forbidden place
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Session.StepShadow(0.016f);
            r.Finish();
            var p = thing.transform.position;
            Assert.That(p.x, Is.EqualTo(was.x).Within(1e-4f)); Assert.That(p.z, Is.EqualTo(was.z).Within(1e-4f));
            Assert.That(p.y, Is.EqualTo(SandRelief.Height(p.x, p.z) + thing.RestHeight).Within(0.001f), "on the sand");
            Assert.That(Vector3.Dot(thing.transform.up, Vector3.up), Is.GreaterThan(0.999f), "flat");
            Assert.That(r.Session.Stacks.SupportOf(thing), Is.Null);
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Beach));
            Assert.That(r.Session.CarryState.Pressed, Is.False);
        }

        [Test]
        public void LetGoOverAForbiddenPlace_AThingFromAPile_IsSeatedBackOnIt()
        {
            r.GiveCamera();
            GiveLayout(p => p.x > 0.15f && p.x < 0.45f);
            var a = r.Lay(5, -0.3f, 0.9f);
            var b = r.Lay(9, 0.0f, 1.1f);
            Assert.That(r.SetOn(b, a), Is.True);
            Assert.That(r.Session.Stacks.SupportOf(b), Is.SameAs(a));
            r.Hold(b);
            r.StartCarry();
            var from = r.Session.CarryState.Pointer; var to = r.ScreenOf(0.3f, 1.0f);
            for (int i = 0; i < 12; i++) r.Session.StepCarry(0.016f, true, (to - from) / 12f);
            Settle();
            Assert.That(r.Session.Layout.Reachable(r.Session.SandPoint(r.Session.CarryState.Pointer).Value), Is.False, "the pointer is over the strip");
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            r.Finish();
            r.Stack.Settle(8f);
            Assert.That(r.Session.Stacks.SupportOf(b), Is.SameAs(a), "seated back on its old support");
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            Assert.That(r.Session.Stacks.Leans(b), Is.False);
        }

        [Test]
        public void LetGoOverAForbiddenPlace_WhenItsOldPlaceIsTaken_ItIsSetDownOnWhatLiesThere()
        {
            r.GiveCamera();
            GiveLayout(p => p.x > 0.15f && p.x < 0.45f);
            var a = r.Lay(5, -0.3f, 1.0f);
            var other = r.Lay(9, -0.5f, 0.7f);
            r.Hold(a);
            var place = r.Session.Held.ReturnPosition;
            r.StartCarry();
            other.transform.position = new Vector3(place.x, SandRelief.Height(place.x, place.z) + other.RestHeight, place.z);   // moved into its place during the carry
            Physics.SyncTransforms();
            var from = r.Session.CarryState.Pointer; var to = r.ScreenOf(0.3f, 1.0f);
            for (int i = 0; i < 12; i++) r.Session.StepCarry(0.016f, true, (to - from) / 12f);
            Settle();
            r.Session.StepCarry(0.016f, false, Vector2.zero);
            r.Finish();
            r.Stack.Settle(8f);
            Assert.That(r.Stack.Falling, Is.EqualTo(0));
            var ca = a.GetComponent<MeshCollider>(); var co = other.GetComponent<MeshCollider>();
            ca.convex = true; co.convex = true;
            Physics.SyncTransforms();
            if (Physics.ComputePenetration(ca, a.transform.position, a.transform.rotation, co, other.transform.position, other.transform.rotation, out _, out var depth))
                Assert.That(depth, Is.LessThan(0.002f), "the two colliders do not overlap");
            Assert.That(r.Session.Stacks.SupportOf(a) == other || r.Landed.Contains(a), Is.True, "recorded on the other one, or lying on the sand beside it");
        }

        [Test]
        public void NoShadow_OverAForbiddenPlace()
        {
            r.GiveCamera();
            GiveLayout(p => p.x > 0.15f && p.x < 0.45f);
            var thing = r.Lay(9, -0.3f, 1.0f);
            r.Hold(thing);
            r.StartCarry();
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True, "over free sand");
            r.PointerTo(r.ScreenOf(0.3f, 1.0f));
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.False, "over the forbidden place");
            r.PointerTo(r.ScreenOf(-0.2f, 1.0f));
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True, "over free sand again");
        }

        [Test]
        public void ACarry_AsksThePlanAgain_OnlyWhenThePointerMovesOrThePlanIsOld()
        {
            r.GiveCamera();
            var thing = r.Lay(9, 0.4f, 0.9f);
            r.Hold(thing);
            r.StartCarry();
            r.Session.StepShadow(0.016f);
            var first = r.Shadow.Quad.transform.position;
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Quad.transform.position, Is.EqualTo(first), "the same plan while nothing moved");
            r.PointerTo(r.ScreenOf(-0.3f, 1.1f));
            r.Session.StepShadow(0.016f);
            Assert.That((r.Shadow.Quad.transform.position - first).magnitude, Is.GreaterThan(0.01f), "it follows the pointer");
        }

        [Test]
        public void ATap_ShowsTheShadow_AtTheOldPlace_UntilItLands()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            var centre = CentreOf(thing);
            r.Hold(thing);
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True);
            var quad = r.Shadow.Quad.transform.position;
            Assert.That(quad.x, Is.EqualTo(centre.x).Within(0.001f)); Assert.That(quad.z, Is.EqualTo(centre.z).Within(0.001f));
            Assert.That(quad.y, Is.EqualTo(SandRelief.Height(quad.x, quad.z) + LandingShadowLogic.Lift).Within(0.001f));
            r.Finish();
            Assert.That(r.Shadow.Shown, Is.False, "gone at the landing");
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.False);
        }

        [Test]
        public void ASetDown_ShowsTheShadow_WhereItLands_OnAStone()
        {
            var stone = r.Lay(5, 0f, 0.9f);
            var thing = r.Lay(9, 0.5f, 0.9f);
            r.Hold(thing);
            var p = CentreOf(stone) - StackSeat.Flat(thing.transform.rotation) * LocalCentre(thing);
            Assert.That(r.Session.SetDownAt(p), Is.True);
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True);
            Assert.That(r.Shadow.Quad.transform.position.y, Is.GreaterThan(StackRig.ColliderOf(stone).bounds.max.y - 0.005f), "on the stone's top");
        }

        [Test]
        public void NoShadow_ForAThingGoingBackIntoTheBag()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.Session.Held.Record = new FoundRecord();   // taken out of the bag
            r.Session.PutBack();
            Assert.That(r.Session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning));
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.False, "into the bag");
            r.Session.Held.ReturnsToSand = true;   // released onto the sand
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True, "onto the sand");
        }

        [Test]
        public void TheShadow_Goes_WhenACarryIsAbandoned()
        {
            r.GiveCamera();
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.StartCarry();
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True);
            UnityEngine.Object.DestroyImmediate(thing.gameObject);   // the thing is gone
            r.Session.StepCarry(0.016f, true, Vector2.zero);
            Assert.That(r.Shadow.Shown, Is.False);
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.False);
        }

        [Test]
        public void TheShadow_Goes_WhenAHeldThingIsDestroyed_WhileReturning()
        {
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.Session.PutBack();
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.True);
            UnityEngine.Object.DestroyImmediate(thing.gameObject);
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.False);
        }

        [Test]
        public void TheShadow_IsHidden_WhenNothingIsOnItsWayDown()
        {
            var thing = r.Lay(3, 0.2f, 1.0f);
            r.Hold(thing);
            r.Session.StepShadow(0.016f);
            Assert.That(r.Shadow.Shown, Is.False, "holding");
        }

        [Test]
        public void PrepareThenSweepDown_NeverRaces()
        {
            for (int i = 0; i < 20; i++)
            {
                var v = r.Rig.NewView(3 + i, new Vector3(0.1f, 0.5f, 0.9f));
                FoundBody.Prepare(v);
                var probe = StackSeat.SweepDown(v, new Vector3(0.1f, 0f, 0.9f), Quaternion.identity);
                Assert.That(probe.Hit, Is.True, "view " + i);
            }
        }

        [Test]
        public void PrepareThenFall_NeverRaces()
        {
            for (int i = 0; i < 20; i++)
            {
                var v = r.Rig.NewView(3 + i, new Vector3(0.1f, SandRelief.Height(0.1f, 0.9f) + 0.05f, 0.9f));
                FoundBody.Prepare(v);
                var body = FoundBody.Fall(v);
                Assert.That(body, Is.Not.Null, "view " + i);
                Assert.That(body.Falling, Is.True);
                r.Stack.Clear();
                UnityEngine.Object.DestroyImmediate(v.gameObject);   // destroyed right after: nothing is cooking
            }
        }
    }
}
