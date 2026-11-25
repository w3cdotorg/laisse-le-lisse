using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse.Tests
{
    public class BeachSessionTests
    {
        static SessionLogic Holding(SessionLogic s = null, int id = 7, bool finished = false)
        {
            s ??= new SessionLogic();
            Assert.That(s.Pick(id, finished), Is.True);
            s.Tick(s.LiftSeconds + 0.01f, false);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Holding));
            return s;
        }

        [Test]
        public void KindOf_ReadsTheKindFromTheViewsVersion()
        {
            var go = new GameObject("View");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                FoundBakery.ForceSynchronous = true;
                FoundGenerators.PrepareAll();   // the stone generator loads its shape library here
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.Materials.Shell = template;
                view.TextureSize = 64;
                view.Show(new FoundKey(9, FoundGenerators.CurrentGlass, Beach.GreveDuSoir), 0f);
                Assert.That(BeachSession.KindOf(view), Is.EqualTo(FoundKind.Glass));
                view.Show(new FoundKey(9, FoundGenerators.CurrentDrift, Beach.GreveDuSoir), 0f);
                Assert.That(BeachSession.KindOf(view), Is.EqualTo(FoundKind.Drift));
                view.Show(new FoundKey(9, FoundGenerators.CurrentShell, Beach.GreveDuSoir), 0f);
                Assert.That(BeachSession.KindOf(view), Is.EqualTo(FoundKind.Shell));
                view.Show(new FoundKey(9, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
                Assert.That(BeachSession.KindOf(view), Is.EqualTo(FoundKind.Pebble));
                Assert.That(BeachSession.KindOf(null), Is.EqualTo(FoundKind.Pebble));
            }
            finally { FoundBakery.ForceSynchronous = null; UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(template); }
        }

        [Test]
        public void Session_IgnoresPickWhileHolding()
        {
            var s = new SessionLogic();
            Assert.That(s.Pick(1, false), Is.True);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Lifting));
            Assert.That(s.Pick(2, false), Is.False, "second pick while lifting");
            s.Tick(1f, false);
            Assert.That(s.Pick(2, false), Is.False, "pick while holding");
            Assert.That(s.HeldId, Is.EqualTo(1));
        }

        [Test]
        public void Session_KeepSavesImmediately()
        {
            var s = Holding();
            int saved = 0; int savedId = -1;
            s.SaveRequested += id => { saved++; savedId = id; };
            Assert.That(s.Keep(), Is.True);
            Assert.That(saved, Is.EqualTo(1));
            Assert.That(savedId, Is.EqualTo(7));
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Keeping));
            Assert.That(s.KeepSeconds, Is.GreaterThan(s.LowerSeconds), "the flap opens, the pebble goes in, the flap closes (plan 9)");
            s.Tick(s.LowerSeconds + 0.01f, false);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Keeping));
            s.Tick(s.KeepSeconds, false);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Beach));
            Assert.That(s.Keep(), Is.False, "nothing to keep on the beach");
        }

        [Test]
        public void Throw_FromHolding_GoesStraightToTheBeach()
        {
            var s = Holding();
            s.Tick(s.StillSeconds + 0.1f, false);
            Assert.That(s.HintsVisible, Is.True, "still for a while: the hints are up");
            Assert.That(s.Throw(), Is.True);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Beach));
            Assert.That(s.HeldId, Is.EqualTo(0));
            Assert.That(s.HintsVisible, Is.False);
            Assert.That(s.Pick(8, false), Is.True, "another thing can be picked at once, while the first flies");
        }

        [Test]
        public void Throw_IsRefusedAnywhereElse()
        {
            var s = new SessionLogic();
            Assert.That(s.Throw(), Is.False, "Beach");
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Beach));

            s.Pick(1, false);
            Assert.That(s.Throw(), Is.False, "Lifting");
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Lifting));
            Assert.That(s.HeldId, Is.EqualTo(1));

            s.Tick(s.LiftSeconds + 0.01f, false);
            s.LickStarted();
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Licking));
            Assert.That(s.Throw(), Is.False, "Licking");
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Licking));
            s.LickEnded();

            Assert.That(s.Keep(), Is.True);
            Assert.That(s.Throw(), Is.False, "Keeping");
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Keeping));
            Assert.That(s.HeldId, Is.EqualTo(1));
            s.Tick(s.KeepSeconds + 0.01f, false);

            Holding(s, id: 2);
            Assert.That(s.PutBack(), Is.True);
            Assert.That(s.Throw(), Is.False, "Returning");
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Returning));
            Assert.That(s.HeldId, Is.EqualTo(2));
        }

        [Test]
        public void Throw_DoesNotSave()
        {
            var s = Holding();
            int saved = 0;
            s.SaveRequested += _ => saved++;
            Assert.That(s.Throw(), Is.True);
            Assert.That(saved, Is.EqualTo(0));
        }

        [Test]
        public void Session_PutBackPebbleStaysWorkable()
        {
            var s = Holding(id: 3);
            Assert.That(s.PolishAllowed && s.LickAllowed, Is.True);
            Assert.That(s.PutBack(), Is.True);
            s.Tick(s.LowerSeconds + 0.01f, false);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Beach));

            Holding(s, id: 3);   // picked again from the sand: only a kept pebble is finished (2026-11-06)
            Assert.That(s.PolishAllowed, Is.True);
            Assert.That(s.LickAllowed, Is.True);
        }

        // Plan 22, task 3: Carrying and the set down.
        [Test]
        public void Carry_OnlyFromAReturnThatHasNotLanded()
        {
            var s = Holding();
            Assert.That(s.Carry(), Is.False, "Holding");
            Assert.That(s.PutBack(), Is.True);
            s.Tick(0.1f, false);
            Assert.That(s.Carry(), Is.True);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Carrying));
            Assert.That(s.Carry(), Is.False, "already carrying");
            Assert.That(s.PutBack(), Is.False, "a plain put back is for Holding");
            Assert.That(s.SetDown(0.2f), Is.True);
            s.Tick(1f, false);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Beach));
            Assert.That(s.Carry(), Is.False, "landed");
            Assert.That(new SessionLogic().Carry(), Is.False, "Beach");
        }

        [Test]
        public void SetDown_FromHoldingOrCarrying_ReturnsInItsOwnTime()
        {
            foreach (var seconds in new[] { 0.2f, 0.8f, 1.5f })
            {
                var s = Holding();
                Assert.That(s.SetDown(seconds), Is.True);
                Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Returning));
                Assert.That(s.Phase, Is.EqualTo(0f));
                s.Tick(seconds - 0.02f, false);
                Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Returning), seconds + " s: not yet");
                s.Tick(0.03f, false);
                Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Beach), seconds + " s: landed");
            }
            var c = Holding();
            c.PutBack(); c.Tick(0.1f, false); c.Carry();
            Assert.That(c.SetDown(SessionLogic.SetDownSeconds), Is.True, "from Carrying");
            Assert.That(c.Phase, Is.EqualTo(0f));
            c.Tick(SessionLogic.SetDownSeconds + 0.01f, false);
            Assert.That(c.Current, Is.EqualTo(SessionLogic.State.Beach));
            Assert.That(new SessionLogic().SetDown(0.2f), Is.False, "Beach");

            var p = Holding();
            p.PutBack();
            p.Tick(p.LowerSeconds - 0.02f, false);
            Assert.That(p.Current, Is.EqualTo(SessionLogic.State.Returning), "a plain put back still lasts LowerSeconds");
            p.Tick(0.03f, false);
            Assert.That(p.Current, Is.EqualTo(SessionLogic.State.Beach));
        }

        [Test]
        public void TheOldStates_KeepTheirNumbers()
        {
            Assert.That((int)SessionLogic.State.Beach, Is.EqualTo(0));
            Assert.That((int)SessionLogic.State.Lifting, Is.EqualTo(1));
            Assert.That((int)SessionLogic.State.Holding, Is.EqualTo(2));
            Assert.That((int)SessionLogic.State.Licking, Is.EqualTo(3));
            Assert.That((int)SessionLogic.State.Keeping, Is.EqualTo(4));
            Assert.That((int)SessionLogic.State.Returning, Is.EqualTo(5));
            Assert.That((int)SessionLogic.State.Carrying, Is.EqualTo(6));
        }

        [Test]
        public void Session_HandednessAppliesOnNextPick()
        {
            var s = Holding();
            s.Handedness = Handedness.Left;
            Assert.That(s.ActiveHandedness, Is.EqualTo(Handedness.Right), "no change while holding");
            s.PutBack(); s.Tick(2f, false);
            Holding(s, id: 9);
            Assert.That(s.ActiveHandedness, Is.EqualTo(Handedness.Left));
        }

        [Test]
        public void Session_HintsAfterStillness()
        {
            var s = Holding();
            s.Tick(2.9f, false);
            Assert.That(s.HintsVisible, Is.False);
            s.Tick(0.2f, false);
            Assert.That(s.HintsVisible, Is.True);
            s.Tick(0.1f, true);
            Assert.That(s.HintsVisible, Is.False);
            s.Tick(3.1f, false);
            Assert.That(s.HintsVisible, Is.True);
            s.LickStarted();
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Licking));
            Assert.That(s.HintsVisible, Is.False);
            s.LickEnded();
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Holding));
            Assert.That(s.Keep(), Is.True);
        }

        [Test]
        public void KeptPebble_IsRubOnly()
        {
            var s = new SessionLogic();
            Assert.That(s.Pick(7, true), Is.True);
            Assert.That(s.Current, Is.EqualTo(SessionLogic.State.Lifting));
            Assert.That(s.PolishAllowed, Is.False); Assert.That(s.LickAllowed, Is.False);
        }

        [Test]
        public void EmptyBagHint_AfterStillnessOnlyWhileItCanBeEmptied()
        {
            // Plan 13 task 5: the open bag, the hand empty, the mouse still: "Hold B: empty the bag".
            var h = new StillHint(); float still = new SessionLogic().StillSeconds;
            h.Tick(still - 0.1f, true, false, still);
            Assert.That(h.Visible, Is.False);
            h.Tick(0.2f, true, false, still);
            Assert.That(h.Visible, Is.True, "after the same stillness as the holding hints");
            h.Tick(0.01f, true, true, still);
            Assert.That(h.Visible, Is.False, "any mouse movement, key or scroll hides it");
            h = new StillHint();   // a hint not yet shown: it hides as soon as it no longer applies
            h.Tick(still + 0.1f, true, false, still);
            Assert.That(h.Visible, Is.True);
            h.Tick(0.01f, false, false, still);
            Assert.That(h.Visible, Is.False, "hidden as soon as it no longer applies (bag closing, empty, a pebble in hand)");
            h.Tick(still + 1f, false, false, still);
            Assert.That(h.Visible, Is.False, "never shown while it does not apply");
        }

        [Test]
        public void EmptyBagHint_ShowsOncePerSession()
        {
            var h = new StillHint(); float still = new SessionLogic().StillSeconds;
            h.Tick(still + 0.1f, true, false, still);
            Assert.That(h.Visible, Is.True, "shown after the stillness");
            h.Tick(0.01f, true, true, still);
            Assert.That(h.Visible, Is.False, "hidden on input");
            h.Tick(still + 1f, true, false, still);
            Assert.That(h.Visible, Is.False, "a second stillness does not show it again");
            h.Tick(0.1f, false, false, still); h.Tick(still + 1f, true, false, still);
            Assert.That(h.Visible, Is.False, "not after the bag closed and reopened either");
        }

        // The skip line (plan 18b): the session says when and what. No view is needed: the handlers it reads are internal.
        sealed class SkipRig : IDisposable
        {
            public readonly string Dir, FilePath;
            public readonly GameObject Host;
            public readonly BeachSession Session;
            public readonly SkipReadout Readout;
            public SkipRig(int bestOnDisk, bool withReadout)
            {
                Dir = Path.Combine(Path.GetTempPath(), "lll-skipline-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Dir);
                FilePath = Path.Combine(Dir, Satchel.FileName);
                if (bestOnDisk >= 0) Satchel.Save(FilePath, new SatchelData { bestSkips = bestOnDisk });
                Host = new GameObject("skip-session-test");
                Session = Host.AddComponent<BeachSession>();
                Session.SatchelPath = FilePath;   // the player's save is never read or written
                if (withReadout)
                {
                    Readout = Host.AddComponent<SkipReadout>();
                    Readout.Group = Host.AddComponent<CanvasGroup>();
                    Readout.Label = new GameObject("label").AddComponent<Text>();
                    Readout.Label.transform.SetParent(Host.transform, false);
                    Session.Skips = Readout;
                }
                var start = typeof(BeachSession).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(start, Is.Not.Null, "BeachSession.Start was renamed or removed: the rig loads Data through it");
                start.Invoke(Session, null);   // loads Data from the temp file
            }
            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(Host);
                Directory.Delete(Dir, true);
            }
        }

        [Test]
        public void ASink_ShowsTheThrowAndTheBest_AndKeepsABetterOne()
        {
            using (var rig = new SkipRig(2, true))
            {
                rig.Session.OnThrownSank(Vector3.zero, 4, 10f);
                Assert.That(rig.Readout.Label.text, Is.EqualTo(SkipLine.AfterThrow(4, 4, rig.Session.Language)));
                Assert.That(rig.Session.Data.bestSkips, Is.EqualTo(4));
                Assert.That(Satchel.Load(rig.FilePath).bestSkips, Is.EqualTo(4), "saved when the stone sank");
            }
        }

        [Test]
        public void ASink_BelowTheBest_ChangesNothingInTheFile()
        {
            using (var rig = new SkipRig(5, true))
            {
                var before = File.GetLastWriteTimeUtc(rig.FilePath);
                var text = File.ReadAllText(rig.FilePath);
                System.Threading.Thread.Sleep(30);
                rig.Session.OnThrownSank(Vector3.zero, 1, 10f);
                Assert.That(rig.Readout.Label.text, Is.EqualTo(SkipLine.AfterThrow(1, 5, rig.Session.Language)));
                Assert.That(rig.Session.Data.bestSkips, Is.EqualTo(5));
                Assert.That(File.GetLastWriteTimeUtc(rig.FilePath), Is.EqualTo(before), "not rewritten");
                Assert.That(File.ReadAllText(rig.FilePath), Is.EqualTo(text));
            }
        }

        [Test]
        public void WithoutAReadout_TheBestIsStillKept()
        {
            using (var rig = new SkipRig(-1, false))
            {
                rig.Session.OnThrownSank(Vector3.zero, 3, 10f);
                Assert.That(rig.Session.Data.bestSkips, Is.EqualTo(3));
                Assert.That(Satchel.Load(rig.FilePath).bestSkips, Is.EqualTo(3));
            }
        }

        [Test]
        public void TheOldSeasClears_TakeTheLineWithThem()
        {
            using (var rig = new SkipRig(0, true))
            {
                rig.Readout.Show("Ricochets : 3 · max : 5");
                rig.Readout.Tick(0.5f);
                Assert.That(rig.Readout.Showing, Is.True);
                rig.Session.ForgetTheOldSea();
                Assert.That(rig.Readout.Alpha, Is.EqualTo(0f));
                Assert.That(rig.Readout.Showing, Is.False);
            }
            var bare = new GameObject("bare-session").AddComponent<BeachSession>();
            try { Assert.DoesNotThrow(() => bare.ForgetTheOldSea(), "Rings, Thrown and Skips null"); }
            finally { UnityEngine.Object.DestroyImmediate(bare.gameObject); }
        }
    }
}
