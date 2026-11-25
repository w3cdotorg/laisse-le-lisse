using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SatchelViewTests
    {
        [SetUp]
        public void SetUp() => FoundView.ResetLandingBudget();

        [TearDown]
        public void TearDown() => FoundBakery.ForceSynchronous = null;

        [Test]
        public void ShowKept_BuildsOnePebblePerRecordNewestFirst()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
                var kept = new List<FoundRecord> {
                    new FoundRecord { seed = 11, generatorVersion = 3, smoothness = 0.2f, beach = "GreveDuSoir" },
                    new FoundRecord { seed = 22, generatorVersion = 3, smoothness = 0.9f, beach = "GrandePlage" },
                    new FoundRecord { seed = 0, generatorVersion = 99, smoothness = 0f, beach = "?" },   // unreadable: skipped
                };
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); for (int i = 0; i < 60; i++) layout.Tick(1f / 60f);
                var data = new SatchelData { kept = kept };
                view.ShowKept(data, layout);
                Assert.That(view.BuiltRevision, Is.EqualTo(data.Revision));
                Assert.That(view.Views.Count, Is.EqualTo(2));
                Assert.That(view.Views[0].Key.Seed, Is.EqualTo(22), "newest first");
                Assert.That(view.Views[0].State.Smoothness, Is.EqualTo(0.9f).Within(1e-4f));
                Assert.That(view.Views[0].Wet.AnyWet(0f), Is.False, "dried in the bag");
                Assert.That(view.Views[1].transform.localPosition.x, Is.EqualTo(layout.SlotLocal(1).x).Within(1e-4f));
                Assert.That(view.Contains(view.Views[0]), Is.True);
                view.Clear(); Assert.That(view.Views.Count, Is.EqualTo(0)); Assert.That(view.BuiltRevision, Is.EqualTo(-1));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void AKeptDriftRecord_ShowsInTheBagWithItsKey_AndLands()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                FoundBakery.ForceSynchronous = true;
                var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
                var key = new FoundKey(4242, 300, Beach.CriqueAuMole);
                var data = new SatchelData();
                Satchel.Keep(data, key, 0.8f, new System.DateTime(2026, 11, 12, 18, 0, 0, System.DateTimeKind.Utc));
                var layout = new SatchelLogic(); layout.Toggle(true, data.kept.Count); for (int i = 0; i < 60; i++) layout.Tick(1f / 60f);
                view.ShowKept(data, layout);
                Assert.That(view.Views.Count, Is.EqualTo(1));
                Assert.That(view.Views[0].Key, Is.EqualTo(key));
                Assert.That(view.Views[0].Ready, Is.True);
                Assert.That(view.Views[0].State.Smoothness, Is.EqualTo(0.8f).Within(1e-4f));
                Assert.That(view.Views[0].ShowsItsTop, Is.True, "the generator's shape: it lies on its top");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void AKeptShard_IsShown()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                FoundBakery.ForceSynchronous = true;
                var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
                var key = new FoundKey(2468, 200, Beach.GrandePlage);
                var data = new SatchelData();
                Satchel.Keep(data, key, 0.6f, new System.DateTime(2026, 11, 18, 18, 0, 0, System.DateTimeKind.Utc));
                var layout = new SatchelLogic(); layout.Toggle(true, data.kept.Count); for (int i = 0; i < 60; i++) layout.Tick(1f / 60f);
                view.ShowKept(data, layout);
                Assert.That(view.Views.Count, Is.EqualTo(1), "the record's version is known, so it is shown");
                Assert.That(view.Views[0].Key, Is.EqualTo(key));
                Assert.That(view.Views[0].Ready, Is.True);
                Assert.That(view.Views[0].Look, Is.InstanceOf<GlassLook>());
                Assert.That(view.Views[0].State.Smoothness, Is.EqualTo(0.6f).Within(1e-4f));
                Assert.That(view.Views[0].ShowsItsTop, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void KeptPebble_ReturnsToItsSlot()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
                var kept = new List<FoundRecord>();
                for (int i = 0; i < 10; i++) kept.Add(new FoundRecord { seed = 100 + i, generatorVersion = 3, smoothness = 0.5f, beach = "GreveDuSoir" });
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); for (int i = 0; i < 200; i++) layout.Tick(1f / 60f);   // open, glide run out; 10 kept = 4 rows, one beyond the three in view
                view.ShowKept(new SatchelData { kept = kept }, layout);
                for (int i = 0; i < view.Views.Count; i++)
                {
                    var slot = layout.SlotLocal(i); var p = view.Views[i].transform.localPosition;
                    Assert.That(p.x, Is.EqualTo(slot.x).Within(1e-4f)); Assert.That(p.z, Is.EqualTo(slot.z).Within(1e-4f));
                }
                var third = view.Views[6];
                layout.ScrollBy(1f); view.ApplyLayout(layout);
                Assert.That(view.RecordOf(third), Is.SameAs(kept[3]), "the same record across a scroll (display index 6 = kept[3])");
                Assert.That(third.transform.localPosition.z, Is.EqualTo(layout.SlotLocal(6).z).Within(1e-4f), "it follows its slot");
                Assert.That(view.Views[0].GetComponent<Renderer>().enabled, Is.False, "the newest row scrolled out of view");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        static (GameObject go, SatchelView view, Material template) Bag()
        {
            var go = new GameObject("Satchel"); var lining = new GameObject("Lining").transform; lining.SetParent(go.transform, false);
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var view = go.AddComponent<SatchelView>(); view.Lining = lining; view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
            return (go, view, template);
        }

        static List<FoundRecord> Records(int n, int firstSeed = 100)
        {
            var kept = new List<FoundRecord>();
            for (int i = 0; i < n; i++) kept.Add(new FoundRecord { seed = firstSeed + i, generatorVersion = 3, smoothness = 0.5f, beach = "GreveDuSoir" });
            return kept;
        }

        [Test]
        public void RecordOf_FollowsTheRecordNotTheIndex()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = new List<FoundRecord> {
                    new FoundRecord { seed = 11, generatorVersion = 3, smoothness = 0.2f, beach = "GreveDuSoir" },
                    new FoundRecord { seed = 0, generatorVersion = 99, smoothness = 0f, beach = "?" },   // unreadable, in the middle
                    new FoundRecord { seed = 22, generatorVersion = 3, smoothness = 0.9f, beach = "GrandePlage" },
                };
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                Assert.That(view.Views.Count, Is.EqualTo(2));
                Assert.That(view.RecordOf(view.Views[0]), Is.SameAs(kept[2]), "the newest record");
                Assert.That(view.RecordOf(view.Views[1]), Is.SameAs(kept[0]), "the oldest record");
                Assert.That(view.RecordOf(null), Is.Null);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Remove_ReSlotsTheOthers()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = Records(3);
                kept[1] = new FoundRecord { seed = 0, generatorVersion = 99, smoothness = 0f, beach = "?" };
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                var removed = view.Views[0]; var other = view.Views[1];
                Assert.That(view.Remove(removed), Is.True);
                Assert.That(view.Views.Count, Is.EqualTo(1)); Assert.That(view.Views[0], Is.SameAs(other));
                Assert.That(view.Views[0].transform.localPosition.x, Is.EqualTo(layout.SlotLocal(0).x).Within(1e-4f));
                Assert.That(view.Views[0].transform.localPosition.z, Is.EqualTo(layout.SlotLocal(0).z).Within(1e-4f));
                Assert.That(view.RecordOf(removed), Is.Null); Assert.That(view.Contains(removed), Is.False);
                Assert.That(removed != null && removed.gameObject != null, Is.True, "the view's GameObject is the caller's now");
                Assert.That(view.Remove(removed), Is.False, "already out");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ShowKept_BuildsOnlyTheRowsInReach()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = Records(200);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); layout.ScrollBy(-100f);   // scroll 0, whatever the glide did
                view.ShowKept(new SatchelData { kept = kept }, layout);
                Assert.That(view.Views.Count, Is.LessThanOrEqualTo((SatchelLogic.VisibleRows + 3) * SatchelLogic.Columns), "six rows at most: the visible three and two beyond");
                Assert.That(view.Views.Count, Is.GreaterThan(0));
                layout.ScrollBy(10f); view.ApplyLayout(layout);
                for (int index = 27; index < 42; index++)   // rows 9 to 13: the three in view and one either side
                {
                    var record = kept[kept.Count - 1 - index];
                    Assert.That(System.Linq.Enumerable.Any(view.Views, v => view.RecordOf(v) == record), Is.True, "display index " + index + " exists");
                }
                Assert.That(view.Views.Count, Is.LessThanOrEqualTo(60), "never destroyed, but only built on demand");
                for (int i = 1; i < view.Views.Count; i++)
                    Assert.That(view.Views[i].Key.Seed, Is.LessThan(view.Views[i - 1].Key.Seed), "Views stays in display order (newest first) after late builds");
                Assert.That(view.Views[view.Views.Count - 1].transform.localPosition.z, Is.LessThanOrEqualTo(5f * SatchelLogic.RowPitch + 1e-4f), "no further than two rows past the three in view");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ShowKept_BuildsOnlyTheRowsInReach_AtTheScrollTheBagOpensOn()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = Records(40);   // 14 rows: the bag opens MaxGlideRows (2) in
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                Assert.That(layout.Scroll, Is.EqualTo(SatchelLogic.MaxGlideRows), "the scroll the opening starts on");
                view.ShowKept(new SatchelData { kept = kept }, layout);
                Assert.That(view.Views.Count, Is.LessThanOrEqualTo((int)(SatchelLogic.MaxGlideRows + SatchelLogic.VisibleRows + 3) * SatchelLogic.Columns), "from the first row to two beyond the three in view, nothing more");
                for (int index = 0; index < 8 * SatchelLogic.Columns; index++)   // rows 0 to 7: two before the scroll to two after the three in view
                    Assert.That(System.Linq.Enumerable.Any(view.Views, v => view.RecordOf(v) == kept[kept.Count - 1 - index]), Is.True, "display index " + index + " exists");
                Assert.That(view.Views.Count, Is.LessThan(kept.Count), "the far rows are not built");
                Assert.That(view.Views[view.Views.Count - 1].transform.localPosition.z, Is.LessThanOrEqualTo((SatchelLogic.VisibleRows + 2) * SatchelLogic.RowPitch + 1e-4f), "no further than two rows past the three in view");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ApplyLayout_FollowsTheGlide()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = Records(15);   // 5 rows: the bag opens MaxGlideRows in
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                var first = view.Views[3]; int index = 3;   // the window runs two rows before the scroll: row 0 is built already; display index 3 is the first one in view at scroll 2
                Assert.That(view.RecordOf(first), Is.SameAs(kept[kept.Count - 1 - index]));
                float z0 = first.transform.localPosition.z, last = z0;
                Assert.That(z0, Is.EqualTo((1 - SatchelLogic.MaxGlideRows) * SatchelLogic.RowPitch).Within(1e-4f));
                int ticks = 0;
                do
                {
                    layout.Tick(1f / 60f); view.ApplyLayout(layout); ticks++;
                    float z = first.transform.localPosition.z;
                    Assert.That(z, Is.GreaterThanOrEqualTo(last - 1e-5f), "the pebble only moves toward its slot");
                    last = z;
                } while ((layout.Gliding || layout.Current != SatchelLogic.State.Open) && ticks < 400);
                Assert.That(layout.Scroll, Is.EqualTo(0f));
                Assert.That(last, Is.EqualTo(layout.SlotLocal(index).z).Within(1e-4f));
                Assert.That(last - z0, Is.EqualTo(SatchelLogic.MaxGlideRows * SatchelLogic.RowPitch).Within(1e-4f), "it travelled the rows of the glide");
                Assert.That(view.RecordOf(view.Views[0]), Is.SameAs(kept[kept.Count - 1]), "the newest was built ahead of the glide: two rows before the scroll");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void SetTilt_TipsAboutTheFrontBottomEdgeAndZeroRestoresTheRestPose()
        {
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            var mats = new GameObject("Materials").AddComponent<FoundMaterials>(); mats.Stone = template; mats.Reveal = template; mats.Glass = template;
            SatchelView view = null;
            try
            {
                view = LaisseLeLisse.Editor.BeachSceneBuilder.BuildSatchel(mats);
                var t = view.TiltPivot; var bounds = view.TiltPivot.Find("Body").GetComponent<MeshFilter>().sharedMesh.bounds;
                var body = view.TiltPivot.Find("Body");
                Assert.That(view.Lining.parent, Is.SameAs(t)); Assert.That(view.Hinge.parent, Is.SameAs(t));
                var strap = view.transform.Find("Strap"); var strapPos = strap.position; var strapRot = strap.rotation;
                var rootPos = view.transform.position; var rootRot = view.transform.rotation;
                Vector3 frontTop() => body.TransformPoint(new Vector3(0f, bounds.max.y, bounds.min.z));
                Vector3 frontBottom() => body.TransformPoint(new Vector3(0f, bounds.min.y, bounds.min.z));
                var pos = t.position; var rot = t.rotation; float top0 = frontTop().y; var bottom0 = frontBottom();
                view.SetTilt(30f);
                Assert.That(frontTop().y, Is.LessThan(top0 - 0.005f), "the front top edge goes down");
                Assert.That(Vector3.Distance(frontBottom(), bottom0), Is.LessThan(1e-4f), "the front bottom edge is the pivot");
                view.SetTilt(75f); Assert.That(frontTop().y, Is.LessThan(top0 - 0.02f));
                Assert.That(strap.position, Is.EqualTo(strapPos), "the strap stays on the sand"); Assert.That(strap.rotation, Is.EqualTo(strapRot));
                Assert.That(view.transform.position, Is.EqualTo(rootPos)); Assert.That(view.transform.rotation, Is.EqualTo(rootRot));
                view.SetTilt(0f);
                Assert.That(t.position, Is.EqualTo(pos)); Assert.That(t.rotation, Is.EqualTo(rot));
            }
            finally { if (view != null) Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(mats.gameObject); Object.DestroyImmediate(template); }
        }

        [Test]
        public void InTransit_ViewIsLeftAloneByTheLayout()
        {
            // Review of plan 13 task 4: the session re-enabled every frame the renderer the closing bag hid; it worked by call order only.
            var (go, view, template) = Bag();
            try
            {
                var kept = Records(6);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); for (int i = 0; i < 60; i++) layout.Tick(1f / 60f);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                var flying = view.Views[0]; var other = view.Views[1];
                var home = flying.transform.localPosition; var homeRotation = flying.transform.localRotation;
                var r = flying.GetComponent<Renderer>(); var col = flying.GetComponent<Collider>();
                view.SetInTransit(flying, true);
                col.enabled = false;   // the hand holds it
                var away = new Vector3(3f, 1f, 2f); flying.transform.position = away;

                view.ApplyLayout(layout);
                view.SetContentVisible(false, layout);   // the flap comes down over the content
                Assert.That(Vector3.Distance(flying.transform.position, away), Is.LessThan(1e-5f), "not put back in its slot");
                Assert.That(r.enabled, Is.True, "not hidden with the content");
                Assert.That(col.enabled, Is.False, "its collider is the caller's");
                Assert.That(other.GetComponent<Renderer>().enabled, Is.False, "the rest of the content is hidden");
                Assert.That(view.RecordOf(flying), Is.SameAs(kept[kept.Count - 1]), "still the bag's until it lands");
                Assert.That(view.Contains(flying), Is.True);
                Assert.That(view.Remove(other), Is.True);
                Assert.That(Vector3.Distance(flying.transform.position, away), Is.LessThan(1e-5f), "a re-slot leaves it alone too");

                view.SetInTransit(flying, false);   // it did not land after all: back where it lay, under the bag's rules again
                Assert.That(Vector3.Distance(flying.transform.localPosition, home), Is.LessThan(1e-5f));
                Assert.That(Quaternion.Angle(flying.transform.localRotation, homeRotation), Is.LessThan(0.01f));
                Assert.That(r.enabled, Is.False, "hidden with the content");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void InTransit_UnmarkedViewTakesTheSlotOfTheLayoutNow()
        {
            // Plan 13 task 6: a kept pebble in hand is marked in transit from the pick; put back, it must land in the slot the
            // layout has by then (the opening glide may have moved the slots meanwhile), not in the one it left.
            var (go, view, template) = Bag();
            try
            {
                var kept = Records(10);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); for (int i = 0; i < 200; i++) layout.Tick(1f / 60f);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                var held = view.Views[4];
                view.SetInTransit(held, true);
                held.transform.position = new Vector3(3f, 1f, 2f);   // the hand has it
                layout.ScrollBy(0.5f); view.ApplyLayout(layout);      // the slots moved on while it was away
                Assert.That(Vector3.Distance(held.transform.position, new Vector3(3f, 1f, 2f)), Is.LessThan(1e-5f), "the layout leaves it with the hand");

                view.SetInTransit(held, false);
                var slot = layout.SlotLocal(4); var p = held.transform.localPosition;
                Assert.That(p.x, Is.EqualTo(slot.x).Within(1e-4f)); Assert.That(p.z, Is.EqualTo(slot.z).Within(1e-4f), "back in its slot as the layout has it now");
                Assert.That(held.GetComponent<Renderer>().enabled, Is.EqualTo(layout.SlotVisible(4)));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        // ---- plan 14, task 5: reconciling, warming, landing hidden ----

        static List<FoundRecord> WithIds(int n, int firstSeed = 100)
        {
            var kept = Records(n, firstSeed);
            for (int i = 0; i < n; i++) kept[i].id = "id" + (firstSeed + i);
            return kept;
        }

        [Test]
        public void ShowKept_AfterAKeep_KeepsTheOtherViews()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(9);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                var data = new SatchelData { kept = kept };
                view.ShowKept(data, layout);
                var nine = view.Views.ToList();
                Assert.That(nine.Count, Is.EqualTo(9));
                kept.Add(new FoundRecord { id = "idNew", seed = 999, generatorVersion = 3, smoothness = 0.5f, beach = "GreveDuSoir" }); data.Revision++;
                layout.Toggle(true, kept.Count);
                view.ShowKept(data, layout);
                Assert.That(view.BuiltRevision, Is.EqualTo(data.Revision));
                Assert.That(view.Views.Count, Is.EqualTo(10));
                Assert.That(view.Views[0].Key.Seed, Is.EqualTo(999), "the new one is the newest");
                foreach (var v in nine) { Assert.That(v == null, Is.False, "not destroyed"); Assert.That(view.Views, Does.Contain(v), "the same object"); }
                Assert.That(view.RecordOf(nine[0]), Is.SameAs(kept[8]));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ShowKept_AfterARelease_DropsOnlyThatView()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(9);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                var data = new SatchelData { kept = kept };
                view.ShowKept(data, layout);
                var all = view.Views.ToList();
                var gone = all[2];   // display index 2 = kept[6]
                Assert.That(view.RecordOf(gone), Is.SameAs(kept[6]));
                kept.RemoveAt(6); data.Revision++;
                view.ShowKept(data, layout);
                Assert.That(gone == null, Is.True, "its view is destroyed");
                Assert.That(view.Views.Count, Is.EqualTo(8));
                foreach (var v in all) if (v != gone) Assert.That(view.Views, Does.Contain(v), "the others are the same objects");
                for (int i = 0; i < view.Views.Count; i++)
                {
                    var slot = layout.SlotLocal(i); var p = view.Views[i].transform.localPosition;
                    Assert.That(p.x, Is.EqualTo(slot.x).Within(1e-4f)); Assert.That(p.z, Is.EqualTo(slot.z).Within(1e-4f), "re-slotted");
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void Warm_BuildsTheRowsAsked()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(40);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); layout.ScrollBy(-100f);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                view.Warm(0, 5);
                Assert.That(view.Views.Count, Is.EqualTo(18), "rows 0 to 5, three to a row");
                Assert.That(view.Views.Any(v => view.RecordOf(v) == kept[kept.Count - 1 - 18]), Is.False, "none for row 6");
                for (int i = 1; i < view.Views.Count; i++) Assert.That(view.Views[i].Key.Seed, Is.LessThan(view.Views[i - 1].Key.Seed), "display order kept");
                view.Warm(0, 5);
                Assert.That(view.Views.Count, Is.EqualTo(18), "again builds nothing");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        static void LandAll(SatchelView view)
        {
            foreach (var v in view.Views) { try { v.PendingTask.Wait(30000); } catch (System.AggregateException) { } }
            foreach (var v in view.Views) v.TryLand(true);
        }

        [Test]
        public void AViewLandingWhileTheContentIsHidden_IsHidden()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(9);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                view.SetContentVisible(false, layout);
                view.Warm(0, 5);
                Assert.That(view.Views.Count, Is.EqualTo(9));
                Assert.That(view.Views.All(v => v.GetComponent<Renderer>() == null), Is.True, "nothing has landed");
                LandAll(view);
                foreach (var v in view.Views)
                {
                    Assert.That(v.Ready, Is.True);
                    Assert.That(v.GetComponent<Renderer>().enabled, Is.False, "lands hidden");
                    Assert.That(v.GetComponent<Collider>().enabled, Is.False, "and unpickable");
                }
                view.SetContentVisible(true, layout);
                Assert.That(view.Views.Count(v => v.GetComponent<Renderer>().enabled), Is.EqualTo(view.Views.Count(v => layout.SlotVisible(view.Views.ToList().IndexOf(v)))), "shown again where it is in view");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void AViewLandingOutsideTheVisibleRows_IsHidden()
        {
            FoundBakery.ForceSynchronous = false;
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(30);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); layout.ScrollBy(-100f);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                view.SetContentVisible(true, layout);
                view.Warm(0, 5);
                LandAll(view);
                for (int i = 0; i < view.Views.Count; i++)
                {
                    bool inView = layout.SlotVisible(i);
                    Assert.That(view.Views[i].GetComponent<Renderer>().enabled, Is.EqualTo(inView), "view " + i);
                    Assert.That(view.Views[i].GetComponent<Collider>().enabled, Is.EqualTo(inView), "collider " + i);
                }
                Assert.That(view.Views.Any(v => !v.GetComponent<Renderer>().enabled), Is.True, "rows 3 to 5 lie out of view");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ApplyLayout_BuildsTwoRowsEitherSideOfTheScroll()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(60);   // 20 rows
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count); layout.ScrollBy(-100f); layout.ScrollBy(8f);
                view.ShowKept(new SatchelData { kept = kept }, layout);
                int scroll = Mathf.FloorToInt(layout.Scroll);
                for (int row = 0; row < 20; row++)
                {
                    bool built = view.Views.Any(v => view.RecordOf(v) == kept[kept.Count - 1 - row * SatchelLogic.Columns]);
                    Assert.That(built, Is.EqualTo(row >= scroll - 2 && row <= scroll + SatchelLogic.VisibleRows + 2), "row " + row);
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ShowKept_KeepsAViewInTransitAndItsHomePose()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(6);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                var data = new SatchelData { kept = kept };
                view.ShowKept(data, layout);
                var held = view.Views[1];
                var home = held.transform.localPosition;
                view.SetInTransit(held, true);
                var away = new Vector3(3f, 1f, 2f); held.transform.position = away;
                kept.Add(new FoundRecord { id = "idNew", seed = 999, generatorVersion = 3, smoothness = 0.5f, beach = "GreveDuSoir" }); data.Revision++;
                view.ShowKept(data, layout);
                Assert.That(view.Views, Does.Contain(held), "the same object");
                Assert.That(Vector3.Distance(held.transform.position, away), Is.LessThan(1e-5f), "still in transit: the layout leaves it with the hand");
                view.SetInTransit(held, false);
                Assert.That(Vector3.Distance(held.transform.localPosition, layout.SlotLocal(view.Views.ToList().IndexOf(held)) + Vector3.up * held.transform.localPosition.y), Is.LessThan(1e-4f), "back in its slot as the layout has it now");
                Assert.That(home.y, Is.EqualTo(held.transform.localPosition.y).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void ShowKept_SparesAViewInTransitWhoseRecordIsGone()
        {
            var (go, view, template) = Bag();
            try
            {
                var kept = WithIds(6);
                var layout = new SatchelLogic(); layout.Toggle(true, kept.Count);
                var data = new SatchelData { kept = kept };
                view.ShowKept(data, layout);
                var flying = view.Views[0];   // kept[5]
                view.SetInTransit(flying, true);
                kept.RemoveAt(5); data.Revision++;
                view.ShowKept(data, layout);
                Assert.That(flying == null, Is.False, "its owner has it: not destroyed");
                Assert.That(view.Views.Contains(flying), Is.False, "but no longer the bag's");
                Assert.That(view.Views.Count, Is.EqualTo(5));
                Object.DestroyImmediate(flying.gameObject);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }
    }
}
