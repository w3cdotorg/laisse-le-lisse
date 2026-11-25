using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HermitTests
    {
        const float Dt = 0.05f;
        GameObject root, hermitGo, sessionGo;
        Material template, leg, eye;
        BeachLayout layout;
        Hermit hermit;
        float clock;

        [SetUp]
        public void SetUp()
        {
            FoundView.ResetLandingBudget();
            FoundBakery.ForceSynchronous = true;
            FoundGenerators.PrepareAll();
            root = new GameObject("Root");
            template = new Material(Shader.Find("HDRP/LayeredLit"));
            layout = root.AddComponent<BeachLayout>();
            layout.Materials = root.AddComponent<FoundMaterials>();
            layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template;
            layout.TextureSize = 64;
            layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
            hermitGo = new GameObject("Hermit");
            hermit = hermitGo.AddComponent<Hermit>();
            hermit.Body = hermitGo.AddComponent<HermitBody>();
            hermit.Layout = layout;
            hermit.Stacks = new Stacks();
            clock = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            FoundBakery.ForceSynchronous = null;
            if (hermitGo != null) UnityEngine.Object.DestroyImmediate(hermitGo);
            if (sessionGo != null) UnityEngine.Object.DestroyImmediate(sessionGo);
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            if (template != null) UnityEngine.Object.DestroyImmediate(template);
            if (leg != null) UnityEngine.Object.DestroyImmediate(leg);
            if (eye != null) UnityEngine.Object.DestroyImmediate(eye);
        }

        static FoundKey DogWhelkKey()
        {
            var gen = (ShellGeneratorV101)FoundGenerators.Get(101);
            for (int seed = 1; seed < 500; seed++)
            {
                var key = new FoundKey(seed, 101, Beach.CriqueAuMole);
                if (gen.SpeciesOf(key) == ShellSpecies.DogWhelk) return key;
            }
            Assert.Fail("no dog whelk seed in 1..499");
            return default;
        }

        FoundView NewView(FoundKey key, float x, float z)
        {
            var go = new GameObject("View");
            go.transform.SetParent(root.transform, false);
            var view = go.AddComponent<FoundView>();
            view.Materials = layout.Materials;
            view.TextureSize = 64;
            view.Show(key, 0f);
            Assert.That(view.Ready, Is.True);
            view.transform.position = new Vector3(x, SandRelief.Height(x, z) + view.RestHeight, z);
            layout.Adopt(view);
            return view;
        }

        FoundView NewShell(float x, float z) => NewView(DogWhelkKey(), x, z);

        FoundView NewStone(float x, float z) => NewView(new FoundKey(3, 100, Beach.CriqueAuMole), x, z);

        void Tick(float seconds)
        {
            int n = (int)(seconds / Dt + 0.5f);
            for (int i = 0; i < n; i++) { clock += Dt; hermit.Tick(Dt, clock); }
        }

        void SetDownOnSand(FoundView v) => hermit.OnLanded(v, v.transform.position);

        static Vector2 Xz(Vector3 p) => new Vector2(p.x, p.z);

        [Test]
        public void Begin_BindsTheBody()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            Assert.That(hermit.View, Is.SameAs(shell));
            Assert.That(shell.transform.Find(HermitBody.ChildName), Is.Not.Null);
            Assert.That(hermit.Lives(shell), Is.True);
            Assert.That(hermit.Lives(NewStone(0.4f, 0.8f)), Is.False, "another thing");
            Assert.That(hermit.Lives(null), Is.False);
            hermit.Forget();
            Assert.That(hermit.View, Is.Null);
            Assert.That(shell.transform.Find(HermitBody.ChildName), Is.Null);
            Assert.That(hermit.Lives(shell), Is.False);
        }

        [Test]
        public void Begin_OnAStone_BindsNothing()
        {
            var stone = NewStone(0f, 0.8f);
            hermit.Begin(stone, 1);
            Assert.That(hermit.View, Is.Null);
            Assert.That(hermit.Lives(stone), Is.False);
        }

        [Test]
        public void Begin_SubscribesOnce_AndForgetLetsGo()
        {
            sessionGo = new GameObject("session");
            var session = sessionGo.AddComponent<BeachSession>();
            session.Layout = layout;
            hermit.Session = session;
            hermit.Layout = null; hermit.Stacks = null;
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            hermit.Begin(shell, 2);
            int Count(string name)
            {
                var f = typeof(BeachSession).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(f, Is.Not.Null, name + " is no longer a field-like event");
                var d = (Delegate)f.GetValue(session);
                return d == null ? 0 : d.GetInvocationList().Count(x => x.Target == hermit);
            }
            foreach (var e in new[] { "Picked", "Landed", "ThrownAway", "Rubbed" }) Assert.That(Count(e), Is.EqualTo(1), e);
            hermit.Forget();
            foreach (var e in new[] { "Picked", "Landed", "ThrownAway", "Rubbed" }) Assert.That(Count(e), Is.EqualTo(0), e + " after Forget");
            hermit.Begin(shell, 3);
            var onDestroy = typeof(Hermit).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);   // EditMode does not send OnDestroy to a plain MonoBehaviour
            Assert.That(onDestroy, Is.Not.Null);
            onDestroy.Invoke(hermit, null);
            foreach (var e in new[] { "Picked", "Landed", "ThrownAway", "Rubbed" }) Assert.That(Count(e), Is.EqualTo(0), e + " after OnDestroy");
        }

        [Test]
        public void ThePickedShell_IsHeld_TheSetDownOnAStone_Waits()
        {
            var shell = NewShell(0f, 0.8f);
            var stone = NewStone(0.4f, 0.8f);
            hermit.Begin(shell, 1);
            hermit.OnPicked(stone);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Hidden), "another thing is picked");
            hermit.OnPicked(shell);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Held));
            hermit.OnThrownAway(shell);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Held), "nothing until it lands");
            hermit.Stacks.Seat(shell, stone);
            hermit.OnLanded(shell, shell.transform.position);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Waiting));
            Tick(600f);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Waiting), "on a stone it never walks");
        }

        [Test]
        public void Walk_GoesSeaward()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            float z0 = shell.transform.position.z;
            Tick(60f);
            Assert.That(shell.transform.position.z - z0, Is.GreaterThanOrEqualTo(0.5f));
            Assert.That(shell.transform.position.y, Is.EqualTo(SandRelief.Height(shell.transform.position.x, shell.transform.position.z) + shell.RestHeight).Within(1e-4f));
        }

        [Test]
        public void Walk_TurnsTheMouthTowardTheHeading()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 2);
            SetDownOnSand(shell);
            var renderer = shell.GetComponent<SkinnedMeshRenderer>();
            Assert.That(CoilMouth.TryOf(renderer.sharedMesh.vertices, out var mouth), Is.True);
            int checkedTimes = 0, walking = 0;
            for (int i = 0; i < 60 / Dt; i++)
            {
                Tick(Dt);
                walking = hermit.Logic.Current == HermitLogic.Mood.Walking ? walking + 1 : 0;
                if (walking < 20) continue;   // a second into the walk, the turn is made
                var o = shell.transform.rotation * mouth.Out;
                float outAngle = Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg;
                if (new Vector2(o.x, o.z).magnitude < 0.3f) continue;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(outAngle, hermit.HeadingDegrees)), Is.LessThan(8f), "the mouth leads");
                Assert.That(Vector3.Angle(shell.transform.up, Vector3.up), Is.LessThan(5f), "upright but for the rock");
                checkedTimes++;
            }
            Assert.That(checkedTimes, Is.GreaterThan(50));
        }

        [Test]
        public void Walk_NeverEntersAnotherThingOrTheBag()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 4);
            SetDownOnSand(shell);
            while (hermit.Logic.Current != HermitLogic.Mood.Walking && clock < 40f) Tick(Dt);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Walking));
            float c = hermit.Logic.Course * Mathf.Deg2Rad;
            var at = shell.transform.position;
            var pebble = NewStone(at.x + Mathf.Sin(c) * 0.12f, at.z + Mathf.Cos(c) * 0.12f);   // right in its course
            float radius = 0.5f * Mathf.Max(pebble.Size.x, pebble.Size.z) + 0.5f * Mathf.Max(shell.Size.x, shell.Size.z) - 0.003f;   // edge to edge, to within 3 mm
            var box = new Rect(0.03f, 0.85f, 0.4f, 0.6f);   // the bag's ground, to its right and ahead
            hermit.Bag = p => box.Contains(new Vector2(p.x, p.z));
            Vector3 start = shell.transform.position;
            float moved = 0f;
            for (int i = 0; i < 120 / Dt; i++)
            {
                Tick(Dt);
                var p = shell.transform.position;
                Assert.That((Xz(p) - Xz(pebble.transform.position)).magnitude, Is.GreaterThanOrEqualTo(radius), "step " + i + " in the pebble");
                Assert.That(box.Contains(Xz(p)), Is.False, "step " + i + " in the bag's ground");
                moved = Mathf.Max(moved, (p - start).magnitude);
            }
            Assert.That(moved, Is.GreaterThan(0.05f), "it did walk, round the pebble");
        }

        [Test]
        public void NoWalk_WhenSeatedCarryingHeldOrFalling()
        {
            var shell = NewShell(0f, 0.8f);
            var other = NewStone(0.5f, 0.8f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            var p0 = shell.transform.position;
            hermit.Stacks.Seat(other, shell);   // a stone seated on it
            Tick(60f);
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f), "carrying");
            hermit.Stacks.Forget(other);
            hermit.HeldView = () => shell;
            Tick(60f);
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f), "held");
            hermit.HeldView = null;
            hermit.Falling = v => v == shell;
            Tick(60f);
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f), "falling");
            hermit.Falling = null;
            Tick(60f);
            Assert.That((shell.transform.position - p0).magnitude, Is.GreaterThan(0.05f), "free again: it walks");
            p0 = shell.transform.position;
            hermit.Stacks.Seat(shell, other);   // seated on a stone: it waits for good
            Tick(60f);
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f), "seated");
        }

        [Test]
        public void Walk_StartingBesideALongStone_WalksOffAndAway()
        {
            var stone = NewStone(0.5f, 0.8f);
            var shell = NewShell(0f, 0.8f);
            float d = 0.5f * Mathf.Max(stone.Size.x, stone.Size.z);   // the shell's centre inside the old reach, beside the stone
            shell.transform.position = new Vector3(0.5f - d, SandRelief.Height(0.5f - d, 0.8f) + shell.RestHeight, 0.8f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            var p0 = shell.transform.position;
            Tick(120f);
            Assert.That((shell.transform.position - p0).magnitude, Is.GreaterThan(0.1f), "a shell set down close to a stone still walks");
        }

        [Test]
        public void Walk_AShellSetDownRightAgainstTheSideOfAStone_Walks()
        {
            var stone = NewStone(0.5f, 0.8f);
            var shell = NewShell(0f, 0.8f);
            float d = 0.5f * stone.Size.x + 0.5f * shell.Size.x + 0.001f;   // 1 mm from the stone's side by their boxes
            shell.transform.position = new Vector3(0.5f - d, SandRelief.Height(0.5f - d, 0.8f) + shell.RestHeight, 0.8f);
            hermit.Begin(shell, 5);
            SetDownOnSand(shell);
            var p0 = shell.transform.position;
            Tick(120f);
            Assert.That((shell.transform.position - p0).magnitude, Is.GreaterThan(0.1f));
        }

        void WalkUntilWalking()
        {
            while (hermit.Logic.Current != HermitLogic.Mood.Walking && clock < 60f) Tick(Dt);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Walking));
            Tick(2f);
        }

        [Test]
        public void ACarryingShell_DoesNotYaw()
        {
            var shell = NewShell(0f, 0.8f);
            var other = NewStone(0.5f, 0.8f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            WalkUntilWalking();
            hermit.Stacks.Seat(other, shell);   // a stone comes to rest on it
            Tick(Dt);
            var r0 = shell.transform.rotation; var p0 = shell.transform.position;
            Tick(40f);
            Assert.That(Quaternion.Angle(r0, shell.transform.rotation), Is.LessThan(0.01f), "the stone on it does not turn with it");
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void AShellThatIsASetOnTarget_StaysPut_AndStaysTurned()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            WalkUntilWalking();
            hermit.Targeted = v => v == shell;   // a stone is being lowered onto it
            Tick(Dt);
            var r0 = shell.transform.rotation; var p0 = shell.transform.position;
            Tick(20f);
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f), "it holds still under the descending stone");
            Assert.That(Quaternion.Angle(r0, shell.transform.rotation), Is.LessThan(0.01f));
            hermit.Targeted = null;
            Tick(60f);
            Assert.That((shell.transform.position - p0).magnitude, Is.GreaterThan(0.05f), "target gone: it walks again");
        }

        [Test]
        public void ThrownAwayHalfOut_PullsIn()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            hermit.OnPicked(shell);
            hermit.HeldView = () => shell;
            Tick(15f);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.HeldOut));
            Assert.That(hermit.Logic.Emerge, Is.GreaterThan(0.3f));
            hermit.HeldView = null;
            hermit.OnThrownAway(shell);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Held), "pulled in as it leaves the hand");
            Tick(1f);
            Assert.That(hermit.Logic.Emerge, Is.EqualTo(0f), "no paddling through the flight");
        }

        [Test]
        public void BackInTheField_TheColliderIsOnAgain()
        {
            var shell = NewShell(0f, 1.38f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            var col = shell.GetComponent<Collider>();
            for (int i = 0; i < 200 / Dt && col.enabled; i++) Tick(Dt);
            Assert.That(col.enabled, Is.False, "it left the field");
            hermit.HeldView = () => shell;
            shell.transform.position = new Vector3(0f, SandRelief.Height(0f, 0.8f) + shell.RestHeight, 0.8f);
            Tick(Dt);
            Assert.That(col.enabled, Is.False, "held: the session's business");
            hermit.HeldView = null;
            Tick(Dt);
            Assert.That(col.enabled, Is.True, "set down in the field again");
        }

        [Test]
        public void Held_PosesNothing_AndDisturbanceWakesItBack()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            hermit.OnPicked(shell);
            hermit.HeldView = () => shell;
            var p0 = shell.transform.position; var r0 = shell.transform.rotation;
            Tick(15f);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.HeldOut));
            Assert.That(shell.transform.position, Is.EqualTo(p0));
            Assert.That(shell.transform.rotation, Is.EqualTo(r0));
            Assert.That(hermit.Logic.Emerge, Is.GreaterThan(0.3f));
            int pulls = 0;
            hermit.Logic.PulledIn += () => pulls++;
            hermit.OnRubbed();
            Tick(Dt);
            Assert.That(pulls, Is.EqualTo(1), "a rub");
            hermit.Busy = () => true;   // licking or carrying
            Tick(2f);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Held));
            Assert.That(hermit.Logic.Emerge, Is.EqualTo(0f));
        }

        [Test]
        public void AShellThatLeansOnAStoneAfterwards_WaitsForGood()
        {
            var shell = NewShell(0f, 0.8f);
            var stone = NewStone(0.5f, 0.8f);
            hermit.Begin(shell, 1);
            hermit.OnPicked(shell);
            Tick(Dt);   // no longer held and no Landed: taken as set down on the sand
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Waiting));
            hermit.Stacks.Seat(shell, stone, leaning: true);   // it came to rest leaning on a stone
            Tick(Dt);
            hermit.Stacks.Forget(shell);   // the support is gone again: still, it was a stone
            var p0 = shell.transform.position;
            Tick(300f);
            Assert.That(hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Waiting));
            Assert.That((shell.transform.position - p0).magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void Begin_WithoutARenderer_BindsNothing()
        {
            var shell = NewShell(0f, 0.8f);
            UnityEngine.Object.DestroyImmediate(shell.GetComponent<SkinnedMeshRenderer>());
            Assert.DoesNotThrow(() => hermit.Begin(shell, 1));
            Assert.That(hermit.View, Is.Null);
            Assert.That(hermit.Lives(shell), Is.False);
        }

        [Test]
        public void OutOfTheField_CannotBePicked()
        {
            var shell = NewShell(0f, 1.38f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            var col = shell.GetComponent<Collider>();
            Assert.That(col.enabled, Is.True);
            bool wasOut = false;
            for (int i = 0; i < 200 / Dt && !wasOut; i++)
            {
                Tick(Dt);
                bool inField = layout.InField(shell.transform.position);
                Assert.That(col.enabled, Is.EqualTo(inField), "at z " + shell.transform.position.z);
                wasOut = !inField;
            }
            Assert.That(wasOut, Is.True, "it left the field");
            Tick(10f);
            Assert.That(col.enabled, Is.False);
        }

        [Test]
        public void TheSea_TakesIt()
        {
            var shell = NewShell(0f, 1.3f);
            hermit.Peak = () => 0.3f;   // a surge that tops the whole dry sand
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            float coveredAt = -1f;
            bool destroyed = false;
            for (int i = 0; i < 400 / Dt && !destroyed; i++)
            {
                if (coveredAt < 0f && shell != null)
                {
                    var p = shell.transform.position;
                    if (ShoreFront.Z(p.x, clock + Dt, 0.3f) <= p.z) coveredAt = clock + Dt;
                }
                Tick(Dt);
                destroyed = shell == null;
            }
            Assert.That(coveredAt, Is.GreaterThan(0f), "the water reached it");
            Assert.That(destroyed, Is.True);
            Assert.That(clock - coveredAt, Is.LessThanOrEqualTo(HermitLogic.TakenSeconds + 1f));
            Assert.That(layout.Pebbles.Any(v => v == null), Is.False);
            Assert.That(hermit.View, Is.Null);
            Assert.That(hermit.Lives(null), Is.False);
        }

        [Test]
        public void TheSea_ListsItNoMore()
        {
            var shell = NewShell(0f, 1.3f);
            hermit.Peak = () => 0.3f;
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            Tick(300f);
            Assert.That(layout.Pebbles.Contains(shell), Is.False);
            Assert.That(hermit.Lives(shell), Is.False);
        }

        [Test]
        public void ADestroyedShell_IsForgotten()
        {
            var shell = NewShell(0f, 0.8f);
            hermit.Begin(shell, 1);
            SetDownOnSand(shell);
            Tick(30f);
            layout.Remove(shell);
            UnityEngine.Object.DestroyImmediate(shell.gameObject);   // a sink, say
            Assert.That(hermit.Lives(shell), Is.False);
            Assert.DoesNotThrow(() => Tick(5f));
            Assert.That(hermit.View, Is.Null);
            Assert.That(hermit.Lives(shell), Is.False);
            Assert.DoesNotThrow(() => hermit.Forget());
        }

        [Test]
        public void ANewBegin_ForgetsTheOldOne()
        {
            var a = NewShell(0f, 0.8f);
            var b = NewShell(0.5f, 0.8f);
            hermit.Begin(a, 1);
            hermit.Begin(b, 2);
            Assert.That(a.transform.Find(HermitBody.ChildName), Is.Null);
            Assert.That(b.transform.Find(HermitBody.ChildName), Is.Not.Null);
            Assert.That(hermit.Lives(a), Is.False);
            Assert.That(hermit.Lives(b), Is.True);
        }
    }
}
