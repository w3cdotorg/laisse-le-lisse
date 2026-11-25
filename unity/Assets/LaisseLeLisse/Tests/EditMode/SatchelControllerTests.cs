using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LaisseLeLisse.Tests
{
    public class SatchelControllerTests
    {
        const float Dt = 1f / 60f;

        static (GameObject go, SatchelController c, Material template) Bag()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
            var c = go.AddComponent<SatchelController>(); c.View = view;
            return (go, c, template);
        }

        static SatchelData Kept(int n)
        {
            var data = new SatchelData();
            for (int i = 0; i < n; i++) Satchel.Keep(data, new FoundKey(100 + i, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0.5f, new DateTime(2026, 11, 10, 9, 0, 0, DateTimeKind.Utc).AddSeconds(i));
            return data;
        }

        /// <summary>Opens the bag and runs the glide out.</summary>
        static void Open(SatchelController c)
        {
            Assert.That(c.Toggle(true), Is.True);
            for (int i = 0; i < 400 && (c.State.Current != SatchelLogic.State.Open || c.State.Gliding); i++) c.Tick(Dt, false, false, true, default);
            Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Open));
            Assert.That(c.State.Gliding, Is.False);
        }

        [Test]
        public void Toggle_CountsOnlyReadableRecords()
        {
            var (go, c, template) = Bag();
            try
            {
                var data = Kept(10);
                for (int i = 0; i < 4; i++) data.kept[i].generatorVersion = 142;   // a kind this build does not know: kept, never shown
                c.Bind(data, d => true);
                Assert.That(c.Toggle(true), Is.True);
                Assert.That(c.State.Rows, Is.EqualTo(2), "six readable records, two rows (not ten, four)");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Release_MovesTheRecordAndTheView()
        {
            var (go, c, template) = Bag();
            try
            {
                var data = Kept(3); int saves = 0;
                c.Bind(data, d => { saves++; return true; });
                Open(c);
                Assert.That(c.View.Views.Count, Is.EqualTo(3), "bag shown");
                var view = c.View.Views[0]; var record = c.View.RecordOf(view);
                Assert.That(c.Release(view, DateTime.UtcNow), Is.True);
                Assert.That(data.kept.Count, Is.EqualTo(2));
                Assert.That(data.released.Count, Is.EqualTo(1));
                Assert.That(data.released[0], Is.SameAs(record));
                Assert.That(c.View.Views.Count, Is.EqualTo(2));
                Assert.That(saves, Is.EqualTo(1), "saved once");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Released_PebbleIsNoLongerTheBags()
        {
            var (go, c, template) = Bag();
            try
            {
                c.Bind(Kept(3), d => true);
                Open(c);
                var view = c.View.Views[1];
                Assert.That(c.Release(view, DateTime.UtcNow), Is.True);
                Assert.That(c.View.RecordOf(view), Is.Null);
                Assert.That(c.View.Contains(view), Is.False);
                Assert.That(view != null && view.gameObject != null, Is.True, "the view is the caller's now, not destroyed");
                Assert.That(c.Release(view, DateTime.UtcNow), Is.False, "released once only");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Release_SurvivesAFailedSave()
        {
            var (go, c, template) = Bag();
            try
            {
                var data = Kept(3);
                int mode = 0; string written = null;   // 0 = throws, 1 = writes, 2 = refuses (a read-only file)
                c.Bind(data, d =>
                {
                    if (mode == 0) throw new IOException("disk full");
                    if (mode == 2) return false;
                    written = JsonUtility.ToJson(d); return true;
                });
                Open(c);
                var first = c.View.Views[0]; string firstId = c.View.RecordOf(first).id;
                LogAssert.Expect(LogType.Error, new Regex("Satchel"));
                bool released = false;
                Assert.DoesNotThrow(() => released = c.Release(first, DateTime.UtcNow));
                Assert.That(released, Is.True);
                Assert.That(data.released.Exists(r => r.id == firstId), Is.True, "released in memory");

                mode = 1;
                Assert.That(c.Release(c.View.Views[0], DateTime.UtcNow), Is.True);
                Assert.That(written, Does.Contain(firstId), "the next successful save writes it");

                mode = 2;
                LogAssert.Expect(LogType.Error, new Regex("Satchel"));
                Assert.That(c.Release(c.View.Views[0], DateTime.UtcNow), Is.True, "a refused save is logged, the release holds");
                Assert.That(data.kept.Count, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Wheel_ScrollsWheelRowsPerUnit()
        {
            var (go, c, template) = Bag();
            try
            {
                c.Bind(Kept(12), d => true);   // four rows: one beyond the three in view
                Open(c);
                float before = c.State.Scroll;
                c.Tick(Dt, true, false, true, new SatchelInput(wheelY: 1f));
                Assert.That(c.State.Scroll - before, Is.EqualTo(c.WheelRowsPerUnit).Within(1e-5f), "a positive scroll.y brings the older rows forward");
                c.Tick(Dt, true, false, false, new SatchelInput(wheelY: 1f));
                Assert.That(c.State.Scroll - before, Is.EqualTo(c.WheelRowsPerUnit).Within(1e-5f), "no scroll with a pebble in hand");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void BTap_TogglesOnRelease()
        {
            var (go, c, template) = Bag();
            try
            {
                c.Bind(Kept(0), d => true);
                for (int i = 0; i < 6; i++) c.Tick(Dt, true, false, true, new SatchelInput(bHeld: true));
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Closed), "nothing while B is down");
                c.Tick(Dt, true, false, true, new SatchelInput(bHeld: false));
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Opening), "a short press toggles on release");

                var (go2, c2, template2) = Bag();
                try
                {
                    c2.Bind(Kept(0), d => true);
                    for (int i = 0; i < 6; i++) c2.Tick(Dt, false, false, true, new SatchelInput(bHeld: true));
                    c2.Tick(Dt, false, false, true, new SatchelInput(bHeld: false));
                    Assert.That(c2.State.Current, Is.EqualTo(SatchelLogic.State.Closed), "refused when the toggle is not allowed");
                    c2.Tick(Dt, true, false, true, new SatchelInput(clickedBody: true));
                    Assert.That(c2.State.Current, Is.EqualTo(SatchelLogic.State.Opening), "a click on the body opens it");
                }
                finally { Object.DestroyImmediate(go2); Object.DestroyImmediate(template2); }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        static (GameObject bag, SatchelController c, Material template, Camera cam) LeaningBag()
        {
            var (go, c, template) = Bag();
            go.transform.SetPositionAndRotation(new Vector3(0.5f, 0.05f, 0.95f), Quaternion.Euler(0f, -20f, 0f));   // as on the beach
            c.View.Lining.localPosition = new Vector3(0f, 0.02f, -SatchelLogic.RowPitch);
            var cam = new GameObject("Eye").AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 0.9f, 0f); cam.transform.LookAt(new Vector3(0f, 0.35f, 1.6f));
            c.Camera = cam;
            c.Bind(Kept(0), d => true);
            return (go, c, template, cam);
        }

        [Test]
        public void Lean_AimsAtTheMiddleRowWithRowsHorizontal()
        {
            var (go, c, template, cam) = LeaningBag();
            try
            {
                Open(c);
                Assert.That(c.State.Open01, Is.EqualTo(1f));
                var middle = c.View.Lining.TransformPoint(0f, 0f, SatchelLogic.RowPitch);
                var t = cam.transform;
                Assert.That(Vector3.Angle(t.forward, middle - t.position), Is.LessThan(1f), "aimed at the middle row");
                Assert.That(Vector3.Angle(t.right, c.View.transform.right), Is.LessThan(1f), "rows horizontal on screen");
                Assert.That(Vector3.Dot(t.up, c.View.transform.forward), Is.GreaterThan(0.5f), "the older rows (further in) toward the top");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); Object.DestroyImmediate(cam.gameObject); }
        }

        [Test]
        public void Lean_ComesBackToTheRestPose()
        {
            var (go, c, template, cam) = LeaningBag();
            try
            {
                var pos = cam.transform.position; var rot = cam.transform.rotation;
                Open(c);
                Assert.That(Vector3.Distance(cam.transform.position, pos), Is.GreaterThan(0.1f), "leaning");
                Assert.That(c.Close(), Is.True);
                for (int i = 0; i < 120 && c.State.Current != SatchelLogic.State.Closed; i++) c.Tick(Dt, false, false, true, default);
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Closed));
                Assert.That(Vector3.Distance(cam.transform.position, pos), Is.LessThan(1e-5f));
                Assert.That(Quaternion.Angle(cam.transform.rotation, rot), Is.LessThan(0.01f));
                Assert.That(c.Close(), Is.False, "already closed");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); Object.DestroyImmediate(cam.gameObject); }
        }

        // Plan 13, task 5: a long press on B tips the open bag out onto the sand.

        /// <summary>A few beach pebbles to land among; the bag of <see cref="Bag"/> sits at the origin, the field in front of it.</summary>
        static BeachLayout Sand(Material template)
        {
            var layout = new GameObject("Layout").AddComponent<BeachLayout>();
            layout.Materials = layout.gameObject.AddComponent<FoundMaterials>(); layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template; layout.TextureSize = 64; layout.Count = 3;
            layout.Build(17);
            return layout;
        }

        /// <summary>Holds B, with the gates open, until the tip starts; false if it never does.</summary>
        static bool HoldUntilTipping(SatchelController c)
        {
            for (int i = 0; i < 200 && !c.Tipping; i++) c.Tick(Dt, true, true, true, new SatchelInput(bHeld: true));
            return c.Tipping;
        }

        /// <summary>Runs the tip out with B released and the gates as the session would set them (closed while it pours).</summary>
        static void RunOut(SatchelController c, float seconds = TipChoreography.Seconds + 0.2f)
        {
            for (float t = 0f; t < seconds; t += Dt) c.Tick(Dt, !c.Tipping, false, !c.Tipping, default);
        }

        [Test]
        public void Tip_ReleasesEverythingAtOnce()
        {
            var (go, c, template) = Bag(); var layout = Sand(template);
            try
            {
                var data = Kept(9); int saves = 0;
                c.Bind(data, d => { saves++; return true; }); c.Layout = layout;
                int events = 0, poured = -1; c.Poured += n => { events++; poured = n; };
                Open(c);
                int beach = layout.Pebbles.Count;
                Assert.That(HoldUntilTipping(c), Is.True, "a long press tips the open bag");
                Assert.That(data.kept.Count, Is.EqualTo(0), "released on the frame the tip starts");
                Assert.That(data.released.Count, Is.EqualTo(9));
                Assert.That(saves, Is.EqualTo(1), "saved once, before anything moves");

                RunOut(c);
                Assert.That(c.Tipping, Is.False);
                Assert.That(events, Is.EqualTo(1), "one rattle"); Assert.That(poured, Is.EqualTo(9));
                Assert.That(layout.Pebbles.Count, Is.EqualTo(beach + 9), "every pebble adopted by the beach");
                Assert.That(c.View.Views.Count, Is.EqualTo(0), "the bag is empty");
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Closed));
                Assert.That(c.View.Tilt, Is.EqualTo(0f), "upright");
                Assert.That(saves, Is.EqualTo(1));
                for (int i = beach; i < layout.Pebbles.Count; i++)
                {
                    var v = layout.Pebbles[i]; var p = v.transform.position;
                    float sand = BeachLayout.SandHeight(p.x, p.z), height = v.GetComponent<SkinnedMeshRenderer>().localBounds.size.y;
                    Assert.That(p.y - sand, Is.EqualTo(height * 0.45f).Within(1e-4f), v.name + " rests on the sand as a beach pebble does");
                    Assert.That(v.transform.parent, Is.SameAs(layout.transform));
                    Assert.That(v.GetComponent<Renderer>().enabled && v.GetComponent<Collider>().enabled, Is.True, v.name + " seen and pickable");
                    Assert.That(c.View.RecordOf(v), Is.Null, "no longer the bag's");
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(layout.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Tip_PoursAtMostTwelve()
        {
            var (go, c, template) = Bag(); var layout = Sand(template);
            try
            {
                var data = Kept(200);
                c.Bind(data, d => true); c.Layout = layout;
                int poured = -1; c.Poured += n => poured = n;
                Open(c);
                int beach = layout.Pebbles.Count;
                Assert.That(HoldUntilTipping(c), Is.True);
                Assert.That(data.released.Count, Is.EqualTo(200), "every record released, poured or not");
                Assert.That(data.kept.Count, Is.EqualTo(0));
                RunOut(c);
                Assert.That(poured, Is.InRange(1, TipChoreography.MaxPoured));
                Assert.That(layout.Pebbles.Count - beach, Is.EqualTo(poured), "only the views that existed, never more than twelve");
                Assert.That(c.View.Views.Count, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(layout.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Tip_PoursAtMostMaxPoured()
        {
            var (go, c, template) = Bag(); var layout = Sand(template);
            try
            {
                var data = Kept(20); int saves = 0;
                c.Bind(data, d => { saves++; return true; }); c.Layout = layout;
                c.View.Warm(0, 5);
                Assert.That(c.View.Views.Count, Is.EqualTo(18), "six rows built");
                int poured = -1; c.Poured += n => poured = n;
                Open(c);
                foreach (var v in c.View.Views) v.GetComponent<Renderer>().enabled = true;   // more than twelve in sight (three rows show nine, a scroll between rows twelve: the cap is a guard)
                int beach = layout.Pebbles.Count;
                Assert.That(HoldUntilTipping(c), Is.True);
                Assert.That(saves, Is.EqualTo(1), "a tip saves once, before anything moves");
                Assert.That(data.kept.Count, Is.EqualTo(0), "every record released, as a tip always does");
                Assert.That(data.released.Count, Is.EqualTo(20));
                RunOut(c);
                Assert.That(saves, Is.EqualTo(1), "the pour itself saves nothing more");
                Assert.That(poured, Is.EqualTo(TipChoreography.MaxPoured), "reports the cap");
                Assert.That(layout.Pebbles.Count - beach, Is.EqualTo(TipChoreography.MaxPoured), "and that many lie on the sand");
                Assert.That(c.View.Views.Count, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(layout.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Tip_EmptyBag_PoursNothing()
        {
            var (go, c, template) = Bag(); var layout = Sand(template);
            try
            {
                var data = Kept(0); int saves = 0;
                c.Bind(data, d => { saves++; return true; }); c.Layout = layout;
                int events = 0; c.Poured += n => events++;
                Open(c);
                int beach = layout.Pebbles.Count;
                Assert.That(HoldUntilTipping(c), Is.True, "an empty bag tips too");
                RunOut(c, TipChoreography.Seconds - 0.1f);
                Assert.That(c.Tipping, Is.True, "it runs its whole time");
                Assert.That(c.View.Tilt, Is.GreaterThan(0f));
                RunOut(c, 0.3f);
                Assert.That(c.Tipping, Is.False);
                Assert.That(events, Is.EqualTo(0), "no rattle");
                Assert.That(saves, Is.EqualTo(0), "nothing to release, nothing saved");
                Assert.That(layout.Pebbles.Count, Is.EqualTo(beach), "nothing adopted");
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Closed));
                Assert.That(c.View.Tilt, Is.EqualTo(0f));
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(layout.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Tip_HoldLeansTheBagAndLettingGoSettlesIt()
        {
            var (go, c, template) = Bag(); var layout = Sand(template);
            try
            {
                var data = Kept(3);
                c.Bind(data, d => true); c.Layout = layout;
                Open(c);
                float half = HoldToTip.TapSeconds + 0.5f * (HoldToTip.TipSeconds - HoldToTip.TapSeconds);
                for (float t = 0f; t < half - 1e-4f; t += Dt) c.Tick(Dt, true, true, true, new SatchelInput(bHeld: true));
                Assert.That(c.View.Tilt, Is.EqualTo(5f).Within(0.3f), "halfway through the press, half the 10 degrees");
                Assert.That(c.Tipping, Is.False);
                for (int i = 0; i < 60; i++) c.Tick(Dt, true, true, true, default);
                Assert.That(c.View.Tilt, Is.EqualTo(0f), "let go: it settles back");
                Assert.That(c.Tipping, Is.False, "no tip");
                Assert.That(data.kept.Count, Is.EqualTo(3));
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Open), "a long press is not a tap");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(layout.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Tip_RefusedPressCannotFireLater()
        {
            var (go, c, template) = Bag(); var layout = Sand(template);
            try
            {
                var data = Kept(3);
                c.Bind(data, d => true); c.Layout = layout;
                Open(c);
                for (int i = 0; i < 30; i++) c.Tick(Dt, false, false, false, new SatchelInput(bHeld: true));   // B down while a pebble is in hand
                for (int i = 0; i < 180; i++) c.Tick(Dt, true, true, true, new SatchelInput(bHeld: true));    // the hand empties, B still down
                Assert.That(c.Tipping, Is.False, "a press begun while refused never tips");
                Assert.That(c.View.Tilt, Is.EqualTo(0f), "nor leans");
                c.Tick(Dt, true, true, true, default);
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Open), "nor toggles when it ends");
                Assert.That(data.kept.Count, Is.EqualTo(3));

                Assert.That(c.Close(), Is.True);
                for (int i = 0; i < 120 && c.State.Current != SatchelLogic.State.Closed; i++) c.Tick(Dt, true, false, true, default);
                Assert.That(c.Toggle(true), Is.True);   // opening again: B goes down while the bag is still opening
                for (int i = 0; i < 240; i++) c.Tick(Dt, true, c.State.Current == SatchelLogic.State.Open, true, new SatchelInput(bHeld: true));
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Open));
                Assert.That(c.Tipping, Is.False, "pressed before the bag was open: no tip once it is");
                c.Tick(Dt, true, true, true, default);

                Assert.That(HoldUntilTipping(c), Is.True, "a fresh press tips");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(layout.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void TakeOut_MarksAKeptPebbleInTransit()
        {
            var (go, c, template) = Bag();
            var stranger = new GameObject("Stranger");
            try
            {
                var data = Kept(10);
                c.Bind(data, d => true);
                Open(c);
                var view = c.View.Views[0];
                Assert.That(c.TakeOut(view), Is.SameAs(c.View.RecordOf(view)).And.Not.Null, "the bag's record");
                var away = new Vector3(3f, 1f, 2f); view.transform.position = away;   // the hand has it
                var col = view.GetComponent<Collider>(); col.enabled = false;
                for (int i = 0; i < 2; i++) c.Tick(Dt, false, false, true, new SatchelInput(wheelY: 3f));   // the content scrolls under it
                Assert.That(c.State.Scroll, Is.GreaterThan(0f));
                Assert.That(Vector3.Distance(view.transform.position, away), Is.LessThan(1e-5f), "the layout leaves it where the hand put it");
                Assert.That(col.enabled, Is.False);

                var other = stranger.AddComponent<FoundView>(); stranger.transform.position = away;
                Assert.That(c.TakeOut(other), Is.Null, "not the bag's");
                Assert.That(Vector3.Distance(stranger.transform.position, away), Is.LessThan(1e-5f));
            }
            finally { Object.DestroyImmediate(stranger); Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void PutBackIn_ReturnsItToItsSlot()
        {
            var (go, c, template) = Bag();
            try
            {
                c.Bind(Kept(6), d => true);
                Open(c);
                var view = c.View.Views[0];
                c.TakeOut(view);
                view.transform.position = new Vector3(3f, 1f, 2f); view.GetComponent<Collider>().enabled = false;
                c.PutBackIn(view);
                c.Tick(Dt, false, false, true, default);
                var slot = c.State.SlotLocal(0); var p = view.transform.localPosition;
                Assert.That(p.x, Is.EqualTo(slot.x).Within(1e-4f)); Assert.That(p.z, Is.EqualTo(slot.z).Within(1e-4f));
                Assert.That(view.GetComponent<Renderer>().enabled, Is.True);
                Assert.That(view.GetComponent<Collider>().enabled, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        // ---- plan 14, task 5: the bag is warm before it opens ----

        [Test]
        public void Bind_WarmsTheBagWhileClosed()
        {
            var (go, c, template) = Bag();
            try
            {
                var data = Kept(40);
                c.Bind(data, d => true);
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Closed));
                Assert.That(c.View.BuiltRevision, Is.EqualTo(data.Revision));
                Assert.That(c.View.Views.Count, Is.EqualTo(((int)SatchelLogic.MaxGlideRows + SatchelLogic.VisibleRows + 1) * SatchelLogic.Columns), "the rows the opening glide passes through, built before the bag opens");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ACollectionChange_WhileClosed_IsShownWithoutOpening()
        {
            var (go, c, template) = Bag();
            try
            {
                var data = Kept(9);
                c.Bind(data, d => true);
                var before = c.View.Views.ToArray();
                Assert.That(before.Length, Is.EqualTo(9));
                Satchel.Keep(data, new FoundKey(777, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0.5f, new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc));
                c.Tick(Dt, false, false, true, default);
                Assert.That(c.State.Current, Is.EqualTo(SatchelLogic.State.Closed), "never opened");
                Assert.That(c.View.BuiltRevision, Is.EqualTo(data.Revision));
                Assert.That(c.View.Views.Count, Is.EqualTo(10));
                Assert.That(c.View.Views[0].Key.Seed, Is.EqualTo(777));
                foreach (var v in before) Assert.That(c.View.Views, Does.Contain(v), "the nine earlier views are the same objects");
                Assert.That(c.View.Views.All(v => !v.GetComponent<Renderer>().enabled), Is.True, "all hidden under the flap");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }
    }
}
