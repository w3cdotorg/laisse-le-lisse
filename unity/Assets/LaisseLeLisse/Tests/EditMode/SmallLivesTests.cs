using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 23, task 8: the orchestrator. Tests do not run Start or Update: they call Wire, NewTide and Step themselves.
    public class SmallLivesTests
    {
        const float Dt = 0.05f;
        GameObject root, host, sessionGo;
        Material template, plain;
        BeachLayout layout;
        SmallLives lives;
        BeachSession session;
        string dir;
        float clock;

        [SetUp]
        public void SetUp()
        {
            FoundView.ResetLandingBudget();
            FoundBakery.ForceSynchronous = true;
            FoundGenerators.PrepareAll();
            SmallLives.ForceHops = false;
            root = new GameObject("Layout");
            template = new Material(Shader.Find("HDRP/LayeredLit"));
            plain = new Material(Shader.Find("HDRP/Lit"));
            layout = root.AddComponent<BeachLayout>();
            layout.Materials = root.AddComponent<FoundMaterials>();
            layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template;
            layout.TextureSize = 64; layout.Count = 24;
            layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
            layout.Frame = new RestFrame(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(18.97f, 0f, 0f), 50f, 1.6f);
            host = new GameObject("Lives");
            lives = host.AddComponent<SmallLives>();
            lives.Hoppers = host.AddComponent<Sandhoppers>(); lives.Hoppers.Material = plain; lives.Hoppers.Ensure();
            lives.Birds = host.AddComponent<Sanderlings>(); lives.Birds.Body = plain; lives.Birds.Dark = plain; lives.Birds.Ensure();
            lives.Sail = host.AddComponent<Sail>(); lives.Sail.Hull = plain; lives.Sail.Cloth = plain; lives.Sail.Ensure();
            lives.Hermit = host.AddComponent<Hermit>(); lives.Hermit.Body = host.AddComponent<HermitBody>();
            dir = Path.Combine(Path.GetTempPath(), "lll-smalllives-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            clock = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            SmallLives.ForceHops = false;
            FoundBakery.ForceSynchronous = null;
            lives.Hoppers.ReleaseMesh(); lives.Birds.ReleaseMeshes(); lives.Sail.ReleaseMesh();
            UnityEngine.Object.DestroyImmediate(host);
            if (sessionGo != null) UnityEngine.Object.DestroyImmediate(sessionGo);
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(template); UnityEngine.Object.DestroyImmediate(plain);
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }

        /// <summary>A session as the others tests make one: a bare component; Start (run by reflection) only when its save is wanted.</summary>
        void MakeSession(bool start, bool withLayout)
        {
            sessionGo = new GameObject("session");
            session = sessionGo.AddComponent<BeachSession>();
            session.SatchelPath = Path.Combine(dir, Satchel.FileName);   // the player's save is never read or written
            if (withLayout) session.Layout = layout;
            session.Lives = lives;
            lives.Session = session; lives.Hermit.Session = session;
            if (start) typeof(BeachSession).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(session, null);
        }

        void Step(float seconds)
        {
            int n = (int)(seconds / Dt + 0.5f);
            for (int i = 0; i < n; i++) { clock += Dt; lives.Step(Dt, clock, clock); }
        }

        static bool IsCoiled(FoundView v)
        {
            if (v == null || BeachSession.KindOf(v) != FoundKind.Shell) return false;
            if (!FoundGenerators.TryGet(v.Key.Version, out var g) || !(g is IShellGenerator sg)) return false;
            var s = sg.SpeciesOf(v.Key);
            return s == ShellSpecies.Periwinkle || s == ShellSpecies.DogWhelk;
        }

        /// <summary>Lays tides of la crique until one has a coiled shell among its things; the shell.</summary>
        FoundView LayWithACoil(out int seed)
        {
            layout.Beach = Beach.CriqueAuMole;
            for (seed = 1; seed < 400; seed++)
            {
                layout.Build(seed);
                for (int i = 0; i < layout.Count && i < layout.Pebbles.Count; i++) if (IsCoiled(layout.Pebbles[i])) return layout.Pebbles[i];
            }
            Assert.Fail("no coiled shell in 400 tides");
            return null;
        }

        [Test]
        public void NewTide_MakesThePlan_AndForgetsTheOld()
        {
            lives.NewTide(Beach.GrandePlage, 77);
            var plan = LifeDraw.For(Beach.GrandePlage, 77);
            Assert.That(lives.Plan.Beach, Is.EqualTo(plan.Beach));
            Assert.That(lives.Plan.LaunchSeed, Is.EqualTo(77));
            Assert.That(lives.Plan.FlockSize, Is.EqualTo(plan.FlockSize));
            Assert.That(lives.Plan.HopperSeed, Is.EqualTo(plan.HopperSeed));
            Assert.That(lives.Plan.SailSeed, Is.EqualTo(plan.SailSeed));
            Assert.That(lives.Plan.SailUnderWay, Is.EqualTo(plan.SailUnderWay));
            Assert.That(lives.Birds.Flock, Is.Not.Null, "la grande plage always has a flock");
            lives.Hoppers.Scatter(new Vector3(0f, 0f, 1f), Beach.GrandePlage, new System.Random(1));
            Assert.That(lives.Hoppers.Alive, Is.GreaterThan(0));
            lives.NewTide(Beach.MerDeLait, 78);
            Assert.That(lives.Plan.Beach, Is.EqualTo(Beach.MerDeLait));
            Assert.That(lives.Hoppers.Alive, Is.EqualTo(0));
            Assert.That(lives.Birds.Flock, Is.Null, "no flock on la mer de lait");
            Assert.That(lives.Sail.Visible, Is.False);
        }

        [Test]
        public void NewTide_ForgetsEveryLife()
        {
            var shell = LayWithACoil(out _);
            lives.Hermit.Layout = layout; lives.Hermit.Stacks = new Stacks();
            lives.NewTide(Beach.GrandePlage, 5);   // no session: no crab of its own
            lives.ForceHermit(shell);
            Assert.That(lives.Lives(shell), Is.True);
            Assert.That(shell.transform.Find(HermitBody.ChildName), Is.Not.Null);
            lives.Hermit.OnLanded(shell, shell.transform.position);   // set down on the sand: it walks off
            Step(20f);   // the hoppers of a first scatter would be long buried by now: scatter after
            for (int i = 0; i < 400 && lives.Hermit.Logic.Current != HermitLogic.Mood.Walking; i++) Step(Dt);
            lives.Hoppers.Scatter(new Vector3(0f, 0f, 1f), Beach.GrandePlage, new System.Random(2));
            lives.Birds.Scare(lives.Birds.Flock.Birds[0].Position);
            Step(0.5f);
            Assert.That(lives.Hoppers.Alive, Is.GreaterThan(0), "hoppers are out");
            Assert.That(lives.Hermit.Logic.Current, Is.EqualTo(HermitLogic.Mood.Walking), "the crab is walking");
            Assert.That(lives.Birds.Flock.Birds.Any(b => b.Act == FlockLogic.Act.Fly), Is.True, "a bird is in flight");

            lives.NewTide(Beach.GrandePlage, 6);
            var plan = LifeDraw.For(Beach.GrandePlage, 6);
            Assert.That(plan.FlockSize, Is.GreaterThan(0), "la grande plage always has a flock");
            Assert.That(lives.Hoppers.Alive, Is.EqualTo(0));
            Assert.That(lives.Hermit.View, Is.Null);
            Assert.That(lives.Lives(shell), Is.False);
            Assert.That(shell == null || shell.transform.Find(HermitBody.ChildName) == null, Is.True, "the old shell's crab is gone");
            Assert.That(lives.Birds.Flock, Is.Not.Null);
            Assert.That(lives.Birds.Flock.Birds.Count, Is.EqualTo(plan.FlockSize));
            Assert.That(lives.Birds.Flock.Birds.All(b => b.Act == FlockLogic.Act.Run), Is.True, "every new bird starts on the sand");
            Assert.DoesNotThrow(() => Step(5f), "100 ticks of the new tide");
        }

        [Test]
        public void NewTide_WiresTheCreatures_WhateverTheOrderOfStart()
        {
            MakeSession(false, true);
            Assert.That(lives.Birds.Peak, Is.Null, "Start has not run");
            lives.NewTide(Beach.GrandePlage, 5);
            Assert.That(lives.Birds.Peak, Is.Not.Null);
            Assert.That(lives.Hermit.Peak, Is.Not.Null);
            Assert.That(lives.Birds.EveningMinutes, Is.Not.Null);
            lives.NewTide(Beach.GrandePlage, 6);   // idempotent
            Assert.That(lives.Birds.Peak, Is.Not.Null);
        }

        [Test]
        public void AHermit_OnlyInACoiledShell()
        {
            MakeSession(false, true);
            layout.Beach = Beach.CriqueAuMole;
            int lived = 0;
            for (int seed = 1; seed <= 100; seed++)
            {
                layout.Build(seed);
                lives.NewTide(Beach.CriqueAuMole, seed);
                var view = lives.Hermit.View;
                if (view == null) continue;
                lived++;
                Assert.That(IsCoiled(view), Is.True, "seed " + seed + ": a crab in a coiled shell");
                int index = layout.Pebbles.ToList().IndexOf(view);
                Assert.That(index, Is.InRange(0, layout.Count - 1), "seed " + seed + ": one of the tide's own things");
                Assert.That(lives.Lives(view), Is.True);
            }
            Assert.That(lived, Is.GreaterThan(10), "la crique has coiled shells: a crab in a fair share of its tides");
            // a thing adopted from the bag (it comes after the tide's own) is never a candidate
            layout.Build(1);
            var adopted = new GameObject("Adopted").AddComponent<FoundView>();
            layout.Adopt(adopted);
            var flags = new List<bool>();
            lives.CoiledFlags(layout, flags);
            Assert.That(flags.Count, Is.EqualTo(layout.Count));
            Assert.That(layout.Pebbles.Count, Is.EqualTo(layout.Count + 1));
        }

        [Test]
        public void TheHermit_WaitsForTheLayoutToLand_AndTakesNoDraw()
        {
            MakeSession(false, true);
            layout.Beach = Beach.CriqueAuMole;
            int seed = 1;
            var flags = new List<bool>();
            for (; seed < 400; seed++)
            {
                layout.Build(seed);
                lives.CoiledFlags(layout, flags);
                if (LifeDraw.HermitIndex(Beach.CriqueAuMole, seed, flags) >= 0) break;
            }
            Assert.That(seed, Is.LessThan(400), "a tide with a crab");
            int index = LifeDraw.HermitIndex(Beach.CriqueAuMole, seed, flags);
            var shell = layout.Pebbles[index];
            var blank = new GameObject("Baking").AddComponent<FoundView>();   // a thing that has not landed: the layout is not ready
            layout.Adopt(blank);
            Assert.That(layout.Ready, Is.False);
            lives.NewTide(Beach.CriqueAuMole, seed);
            Assert.That(lives.Hermit.View, Is.Null, "nothing chosen while things are landing");
            Assert.That(lives.HermitPending, Is.True);
            lives.Step(Dt, 1f, 1f);
            Assert.That(lives.Hermit.View, Is.Null);
            layout.Remove(blank); UnityEngine.Object.DestroyImmediate(blank.gameObject);
            Assert.That(layout.Ready, Is.True);
            lives.Step(Dt, 1.05f, 1.05f);
            Assert.That(lives.HermitPending, Is.False);
            Assert.That(lives.Hermit.View, Is.SameAs(shell), "the draw's shell, once it has landed");
            lives.Step(Dt, 1.1f, 1.1f);
            Assert.That(lives.Hermit.View, Is.SameAs(shell), "begun once");
        }

        [Test]
        public void Keep_IsAPutBack_ForTheCrabsShell()
        {
            MakeSession(true, false);
            var shell = LayWithACoil(out _);
            lives.ForceHermit(shell);
            Assert.That(lives.Lives(shell), Is.True);
            session.Pick(shell);
            session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding));
            int kept = session.Data.kept.Count;
            session.Keep();
            Assert.That(session.Data.kept.Count, Is.EqualTo(kept), "no record");
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning), "after Keep()");
            session.Logic.Tick(5f, false); session.FinishReturn();
            Assert.That(session.Held, Is.Null);

            // K as the key says it
            session.Pick(shell);
            session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Holding), "held again");
            session.KeyStep(true, false);
            Assert.That(session.Data.kept.Count, Is.EqualTo(kept));
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Returning), "after K");
            session.Logic.Tick(5f, false); session.FinishReturn();

            // a thing without a crab is kept as ever
            FoundView other = null;
            for (int i = 0; i < layout.Pebbles.Count; i++) if (layout.Pebbles[i] != shell && !lives.Lives(layout.Pebbles[i])) { other = layout.Pebbles[i]; break; }
            session.Pick(other);
            session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
            session.Keep();
            Assert.That(session.Logic.Current, Is.EqualTo(SessionLogic.State.Keeping));
            Assert.That(session.Data.kept.Count, Is.EqualTo(kept + 1));
        }

        [Test]
        public void Hops_OnlyFromTheSand()
        {
            MakeSession(false, false);
            lives.Wire();
            lives.NewTide(Beach.CriqueAuMole, 9);
            SmallLives.ForceHops = true;
            layout.Beach = Beach.CriqueAuMole; layout.Build(3);
            var a = layout.Pebbles[0]; var b = layout.Pebbles[1];
            session.Pick(a);
            Assert.That(lives.Hoppers.Alive, Is.GreaterThan(0), "a thing lifted off the sand lets them out");
            session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
            session.PutBack(); session.Logic.Tick(5f, false); session.FinishReturn();
            lives.Hoppers.Forget();

            session.Stacks.Seat(a, b);   // a rests on b: a pick from a pile
            session.Pick(a);
            Assert.That(lives.Hoppers.Alive, Is.EqualTo(0), "from a pile: nothing under it");

            Assert.That(SmallLives.MayHop(new HeldObject()), Is.True);
            Assert.That(SmallLives.MayHop(new HeldObject { WasFalling = true }), Is.False, "picked in the air");
            Assert.That(SmallLives.MayHop(new HeldObject { WasOn = b }), Is.False);
            Assert.That(SmallLives.MayHop(new HeldObject { Record = new FoundRecord() }), Is.False, "from the bag");
            Assert.That(SmallLives.MayHop(null), Is.False);
        }

        [Test]
        public void Hops_RollTheBeachsChance_WithoutForce()
        {
            MakeSession(false, false);
            lives.Wire();
            layout.Beach = Beach.CriqueAuMole; layout.Build(3);
            int up = 0, tides = 60;
            for (int seed = 1; seed <= tides; seed++)
            {
                lives.NewTide(Beach.GreveDuSoir, seed);   // la grève: a chance of 0.25
                session.Pick(layout.Pebbles[0]);
                if (lives.Hoppers.Alive > 0) up++;
                session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
                session.PutBack(); session.Logic.Tick(5f, false); session.FinishReturn();
            }
            Assert.That(up, Is.InRange(1, tides - 1), "sometimes, not always, not never");
            // the same tide rolls the same way
            lives.NewTide(Beach.GreveDuSoir, 4);
            session.Pick(layout.Pebbles[0]);
            bool first = lives.Hoppers.Alive > 0;
            session.Logic.Tick(session.Logic.LiftSeconds + 0.01f, false);
            session.PutBack(); session.Logic.Tick(5f, false); session.FinishReturn();
            lives.NewTide(Beach.GreveDuSoir, 4);
            session.Pick(layout.Pebbles[0]);
            Assert.That(lives.Hoppers.Alive > 0, Is.EqualTo(first));
        }

        [Test]
        public void ThrowNear_ScaresTheFlock()
        {
            MakeSession(false, false);
            lives.NewTide(Beach.GrandePlage, 11);
            lives.Step(Dt, 1f, 1f);
            var flock = lives.Birds.Flock;
            Assert.That(flock, Is.Not.Null);
            bool Flying() => flock.Birds.Any(b => b.Act == FlockLogic.Act.Fly);
            Assert.That(Flying(), Is.False);
            lives.OnSkipped(flock.Birds[0].Position, 1, 5f);
            Assert.That(Flying(), Is.True, "a stone skipping beside them");

            lives.NewTide(Beach.GrandePlage, 11);
            flock = lives.Birds.Flock;
            lives.Step(Dt, 1f, 1f);
            lives.OnSank(flock.Birds[0].Position, 3, 5f);
            Assert.That(flock.Birds.Any(b => b.Act == FlockLogic.Act.Fly), Is.True, "a stone sinking beside them");

            // a thing thrown away, then landed: the sand point scares
            lives.NewTide(Beach.GrandePlage, 11);
            flock = lives.Birds.Flock;
            lives.Step(Dt, 1f, 1f);
            var thing = new GameObject("thrown").AddComponent<FoundView>();
            lives.OnLanded(thing, flock.Birds[0].Position);
            Assert.That(flock.Birds.Any(b => b.Act == FlockLogic.Act.Fly), Is.False, "a landing of a thing not thrown away does not");
            lives.OnThrownAway(thing);
            lives.OnLanded(thing, flock.Birds[0].Position);
            Assert.That(flock.Birds.Any(b => b.Act == FlockLogic.Act.Fly), Is.True);
            UnityEngine.Object.DestroyImmediate(thing.gameObject);
        }

        [Test]
        public void Wire_IsIdempotent_AndDestroyLetsGo()
        {
            MakeSession(false, false);
            session.Thrown = host.AddComponent<ThrownThings>();
            lives.Wire(); lives.Wire();
            int Count(object target, string name)
            {
                var f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(f, Is.Not.Null, name + " is no longer a field-like event");
                var d = (Delegate)f.GetValue(target);
                return d == null ? 0 : d.GetInvocationList().Count(x => x.Target == lives);
            }
            foreach (var e in new[] { "Picked", "ThrownAway", "Landed" }) Assert.That(Count(session, e), Is.EqualTo(1), e);
            foreach (var e in new[] { "Skipped", "Sank" }) Assert.That(Count(session.Thrown, e), Is.EqualTo(1), e);
            var onDestroy = typeof(SmallLives).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);   // EditMode does not send OnDestroy
            Assert.That(onDestroy, Is.Not.Null);
            onDestroy.Invoke(lives, null);
            foreach (var e in new[] { "Picked", "ThrownAway", "Landed" }) Assert.That(Count(session, e), Is.EqualTo(0), e + " after OnDestroy");
            foreach (var e in new[] { "Skipped", "Sank" }) Assert.That(Count(session.Thrown, e), Is.EqualTo(0), e + " after OnDestroy");
        }

        [Test]
        public void Wire_GivesThePeaksAndTheEveningToTheCreatures()
        {
            MakeSession(false, false);
            lives.Wire();
            Assert.That(lives.Birds.Peak, Is.Not.Null);
            Assert.That(lives.Hermit.Peak, Is.Not.Null);
            Assert.That(lives.Birds.EveningMinutes, Is.Not.Null);
            Assert.That(lives.Sail.EveningMinutes, Is.Not.Null);
            Assert.That(lives.Birds.Peak(), Is.EqualTo(0.07f), "no dresser: la grève's peak");
            Assert.That(lives.Hermit.Peak(), Is.EqualTo(0.07f));
            Assert.That(lives.Sail.EveningMinutes(), Is.Null, "no dresser: no evening");
            Assert.That(lives.Birds.EveningMinutes(), Is.Null);
        }

        [Test]
        public void Ensure_PutsTheMaterialsOnTheRenderers_EveryTime()
        {
            var other = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                other.SetShaderPassEnabled(WritesMotionVectors.PassName, false);
                lives.Hoppers.Material = other; lives.Hoppers.Ensure();
                Assert.That(other.GetShaderPassEnabled(WritesMotionVectors.PassName), Is.True, "motion vectors on at runtime (the asset's flag does not survive an import)");
                Assert.That(host.transform.Find("Sandhopper0").GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(other));
                lives.Birds.Body = other; lives.Birds.Ensure();
                Assert.That(host.transform.Find("Sanderling0/Body").GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(other));
                lives.Sail.Cloth = other; lives.Sail.Ensure();
                Assert.That(host.transform.Find("Sail").GetComponent<MeshRenderer>().sharedMaterials[1], Is.SameAs(other));
            }
            finally { UnityEngine.Object.DestroyImmediate(other); }
        }

        [Test]
        public void TheSail_VisitsAtEveryTide()
        {
            lives.NewTide(Beach.GrandePlage, 21);
            lives.Sail.ForceMidCrossing();
            lives.Step(Dt, 1f, Time.unscaledTimeAsDouble);
            Assert.That(lives.Sail.Visible, Is.True);
            lives.NewTide(Beach.MerDeLait, 22);
            lives.Step(Dt, 1f, Time.unscaledTimeAsDouble);
            Assert.That(lives.Sail.Visible, Is.False, "none on la mer de lait");
        }

        [Test]
        public void ForceHops_IsResetWithTheDomain()
        {
            var m = typeof(SmallLives).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(m, Is.Not.Null);
            Assert.That(m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>(), Is.Not.Null);
            SmallLives.ForceHops = true;
            m.Invoke(null, null);
            Assert.That(SmallLives.ForceHops, Is.False);
        }
    }
}
