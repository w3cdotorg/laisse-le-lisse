using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The satchel on the sand (spec §3.6): a hinged flap over a lining where the kept pebbles lie in
    /// the slots SatchelLogic lays out. Placeholder meshes built by the scene builder; a modelled bag
    /// may replace them, the hinge, lining and slots stay.
    /// </summary>
    public sealed class SatchelView : MonoBehaviour
    {
        public Transform Hinge;             // flap pivot at the back-top edge
        public Transform Lining;            // slots are local to this
        public Collider BodyCollider;       // click-to-open
        public Transform TiltPivot;         // holds the body, lining and hinge: what SetTilt turns (the strap stays on the sand)
        public FoundMaterials Materials;
        public int TextureSize = 256;
        public float FlapOpenDegrees = 110f;

        sealed class Entry
        {
            public FoundRecord Record; public FoundKey Key; public FoundView View;
            public bool InTransit; public Vector3 HomePosition; public Quaternion HomeRotation;   // on its way out: the layout leaves it alone
        }

        readonly List<Entry> entries = new List<Entry>();   // the readable records, display order: index 0 = the newest; View is null until its row is within reach
        readonly ViewList views;   // the views that exist, read off entries (one source of truth), in the same display order (newest first)
        SatchelLogic lastLayout;
        /// <summary>The views that exist, in display order (Views[0] is the newest when it exists); only the rows near the scroll are built.</summary>
        public IReadOnlyList<FoundView> Views => views;

        public SatchelView() { views = new ViewList(entries); }

        /// <summary>The entries' views, in order: derived on each read, never stored, so it cannot drift from <see cref="entries"/>.</summary>
        sealed class ViewList : IReadOnlyList<FoundView>
        {
            readonly List<Entry> entries;
            public ViewList(List<Entry> entries) { this.entries = entries; }
            public int Count { get { int n = 0; foreach (var e in entries) if (e.View != null) n++; return n; } }
            public FoundView this[int index]
            {
                get
                {
                    if (index >= 0) foreach (var e in entries) if (e.View != null && index-- == 0) return e.View;
                    throw new System.ArgumentOutOfRangeException(nameof(index));
                }
            }
            public bool Contains(FoundView view) { if (view == null) return false; foreach (var e in entries) if (e.View == view) return true; return false; }
            public IEnumerator<FoundView> GetEnumerator() { foreach (var e in entries) if (e.View != null) yield return e.View; }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
        /// <summary>The SatchelData.Revision the current views were built from; -1 when cleared (the session rebuilds when it differs).</summary>
        public int BuiltRevision { get; private set; } = -1;
        bool contentVisible = true;
        bool tilted; Vector3 restPosition; Quaternion restRotation;

        /// <summary>Hides or shows the kept pebbles as a whole (hidden while the flap is down over them).</summary>
        public void SetContentVisible(bool visible, SatchelLogic layout)
        {
            if (contentVisible == visible) return;
            contentVisible = visible;
            ApplyLayout(layout);
        }

        public void SetOpen(float open01)
        {
            if (Hinge != null) Hinge.localRotation = Quaternion.Euler(FlapOpenDegrees * Mathf.Clamp01(open01), 0f, 0f);   // positive: the flap's free edge (-z) swings up and back; negative sent it into the sand (review of plan 11)
        }

        /// <summary>
        /// Display order of the readable records, index 0 = the newest (kept[^1]). Reconciles with what is shown (plan 14): a
        /// record still kept keeps its view, a record gone loses it, a new one gets an entry; so a keep or a release bakes one
        /// pebble, not the whole bag. Records match by id (by reference when they have none). A pebble (smoothness as left, dry)
        /// is built only for a row within two rows of the visible ones, the others when
        /// ApplyLayout or <see cref="Warm"/> brings them within reach.
        /// </summary>
        public void ShowKept(SatchelData data, SatchelLogic layout)
        {
            int revision = data != null ? data.Revision : 0;
            if (data == null || data.kept == null || Lining == null) { Clear(); BuiltRevision = revision; return; }
            BuiltRevision = revision;
            var old = new List<Entry>(entries);
            var next = new List<Entry>(data.kept.Count);
            for (int i = data.kept.Count - 1; i >= 0; i--)
            {
                var record = data.kept[i];
                if (!record.TryGetKey(out var key)) continue;
                int at = old.FindIndex(e => e.Record == record || (!string.IsNullOrEmpty(record.id) && e.Record.id == record.id));
                if (at >= 0) { var e = old[at]; old.RemoveAt(at); e.Record = record; e.Key = key; next.Add(e); }
                else next.Add(new Entry { Record = record, Key = key });
            }
            foreach (var gone in old)   // no longer kept: its view goes (one in transit belongs to whoever moves it)
                if (gone.View != null && !gone.InTransit) { if (Application.isPlaying) Destroy(gone.View.gameObject); else DestroyImmediate(gone.View.gameObject); }
            entries.Clear(); entries.AddRange(next);
            ApplyLayout(layout);
        }

        /// <summary>
        /// Builds, now, the views of the rows <paramref name="firstRow"/> to <paramref name="lastRow"/> that do not exist yet,
        /// hidden when the content is hidden: a bag that will open finds its pebbles baked and landed (or landing). Needs a
        /// layout, so it does nothing before the first ShowKept.
        /// </summary>
        public void Warm(int firstRow, int lastRow)
        {
            if (lastLayout == null) return;
            if (BuildRows(firstRow, lastRow, lastLayout)) Place(lastLayout);
        }

        /// <summary>Builds the views that came within reach, then positions and shows every view for the current scroll.</summary>
        public void ApplyLayout(SatchelLogic layout)
        {
            lastLayout = layout;
            BuildRows(Mathf.Max(0, Mathf.FloorToInt(layout.Scroll) - 2), Mathf.FloorToInt(layout.Scroll) + SatchelLogic.VisibleRows + 2, layout);   // two rows of margin each side: a fast scroll finds its pebbles landed (plan 14 review)
            Place(layout);
        }

        bool creating;   // a view is being made: its Landed (synchronous when baking is) must not re-enter the layout

        bool BuildRows(int first, int last, SatchelLogic layout)
        {
            bool built = false;
            creating = true;
            try
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    int row = i / SatchelLogic.Columns;
                    if (row > last) break;   // display order: the rest lie further out
                    if (entries[i].View == null && row >= first) { entries[i].View = CreateView(entries[i], i, layout); built = true; }
                }
            }
            finally { creating = false; }
            return built;
        }

        void Place(SatchelLogic layout)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var v = entries[i].View; if (v == null || entries[i].InTransit) continue;
                var p = v.transform.localPosition; var slot = layout.SlotLocal(i);
                v.transform.localPosition = new Vector3(slot.x, p.y, slot.z);
                bool visible = contentVisible && layout.SlotVisible(i);
                var r = v.GetComponent<Renderer>(); if (r != null) r.enabled = visible;   // a view still baking has none: it is placed again when it lands
                var c = v.GetComponent<Collider>(); if (c != null) c.enabled = visible;
            }
        }

        FoundView CreateView(Entry entry, int index, SatchelLogic layout)
        {
            var go = new GameObject("Kept_" + entry.Key.Seed);
            go.transform.SetParent(Lining, false);
            go.transform.localRotation = Quaternion.Euler(0f, (entry.Key.Seed & 0xffff) * (360f / 65536f), 0f);
            var view = go.AddComponent<FoundView>();
            view.Materials = Materials;
            view.TextureSize = TextureSize;
            view.Landed += OnViewLanded;
            view.ShowAsync(entry.Key, entry.Record.smoothness);
            view.RestOn(layout.SlotLocal(index), Space.Self);   // the slot now; lifted by its RestOffset when it lands
            return view;
        }

        /// <summary>A view landed (its renderer and collider exist now, enabled): shown or hidden as the layout says, and put in its slot as it is now.</summary>
        void OnViewLanded(FoundView view)
        {
            if (creating || lastLayout == null || !views.Contains(view)) return;   // while it is being made, the call that made it places it
            Place(lastLayout);
        }

        /// <summary>The record a view shows; null when the view is not in the bag (or was removed).</summary>
        public FoundRecord RecordOf(FoundView view)
        {
            if (view == null) return null;
            foreach (var e in entries) if (e.View == view) return e.Record;
            return null;
        }

        /// <summary>
        /// Takes a view out of the bag's bookkeeping without destroying its GameObject (the caller owns it now) and re-slots the
        /// others. The record itself is not touched: the data holder removes it and bumps Revision.
        /// </summary>
        public bool Remove(FoundView view)
        {
            int i = entries.FindIndex(e => e.View == view);
            if (view == null || i < 0) return false;
            entries.RemoveAt(i);
            if (lastLayout != null) ApplyLayout(lastLayout);
            return true;
        }

        public bool Contains(FoundView view) => view != null && views.Contains(view);

        /// <summary>
        /// A view on its way out of the bag (released onto the sand, or poured out): it stays in the bookkeeping, its record
        /// still the bag's until it lands, but ApplyLayout, SetContentVisible and the slots leave its transform, renderer and
        /// collider alone; whoever moves it owns them (review of plan 13 task 4: ownership went by call order). Back out of
        /// transit (it did not land after all), it returns to where it lay and the layout takes it again. False when not the bag's.
        /// </summary>
        public bool SetInTransit(FoundView view, bool inTransit)
        {
            var e = view != null ? entries.Find(x => x.View == view) : null;
            if (e == null) return false;
            if (inTransit == e.InTransit) return true;
            e.InTransit = inTransit;
            var t = view.transform;
            if (inTransit) { e.HomePosition = t.localPosition; e.HomeRotation = t.localRotation; return true; }
            t.localPosition = e.HomePosition; t.localRotation = e.HomeRotation;
            if (lastLayout != null) ApplyLayout(lastLayout);
            return true;
        }

        /// <summary>
        /// Destroys every view but <paramref name="keep"/> and forgets their entries (their records were released: the bag is
        /// being tipped out), so no later re-slot builds a view for a record that is no longer kept.
        /// </summary>
        public void ClearExcept(ICollection<FoundView> keep)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var v = entries[i].View;
                if (v != null && keep.Contains(v)) continue;
                if (v != null) { if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject); }
                entries.RemoveAt(i);
            }
        }

        /// <summary>World point on the front lip of the bag (the top of its front wall), at <paramref name="x"/> across the lining.</summary>
        public Vector3 Lip(float x)
        {
            var mesh = BodyCollider != null ? BodyCollider.GetComponent<MeshFilter>() : null;
            if (mesh == null || mesh.sharedMesh == null) return Lining.TransformPoint(x, 0.06f, -SatchelLogic.RowPitch);   // no body (tests): in front of the front row
            var b = mesh.sharedMesh.bounds;
            var local = mesh.transform.InverseTransformPoint(Lining.TransformPoint(x, 0f, 0f));
            return mesh.transform.TransformPoint(new Vector3(local.x, b.max.y, b.min.z));
        }

        /// <summary>The tilt last set, in degrees (0 = at rest).</summary>
        public float Tilt { get; private set; }

        /// <summary>
        /// Tips the bag forward about its front bottom edge, toward the camera side (the bag's -z), so its mouth faces the
        /// sand; 0 restores the rest pose exactly. The rest pose is read each time the tilt leaves 0. It turns
        /// <see cref="TiltPivot"/> (body, lining, hinge), so the shoulder strap stays on the sand; the root without one.
        /// </summary>
        public void SetTilt(float degrees)
        {
            Tilt = degrees;
            var t = TiltPivot != null ? TiltPivot : transform;
            if (degrees == 0f)
            {
                if (tilted) { t.SetPositionAndRotation(restPosition, restRotation); tilted = false; }
                return;
            }
            var mesh = BodyCollider != null ? BodyCollider.GetComponent<MeshFilter>() : null;
            if (mesh == null || mesh.sharedMesh == null) return;
            if (!tilted) { restPosition = t.position; restRotation = t.rotation; tilted = true; }
            var b = mesh.sharedMesh.bounds;
            var pivotLocal = t.InverseTransformPoint(mesh.transform.TransformPoint(new Vector3(b.center.x, b.min.y, b.min.z)));
            var pivotWorld = restPosition + restRotation * pivotLocal;
            var rotation = restRotation * Quaternion.Euler(-degrees, 0f, 0f);   // about the bag's x: its top comes toward -z, the front
            t.SetPositionAndRotation(pivotWorld - rotation * pivotLocal, rotation);
        }

        public void Clear()
        {
            foreach (var e in entries) if (e.View != null) { if (Application.isPlaying) Destroy(e.View.gameObject); else DestroyImmediate(e.View.gameObject); }
            entries.Clear();
            BuiltRevision = -1;
        }
    }
}
