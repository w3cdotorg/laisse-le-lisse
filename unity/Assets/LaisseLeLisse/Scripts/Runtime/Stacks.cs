using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Who rests on whom (plan 22). A thing that was never seated on another is on the sand; a thing recorded as a support
    /// is a stone of the pile until it is forgotten, and what rests on a forgotten or destroyed support must fall.
    /// </summary>
    public sealed class Stacks
    {
        sealed class Entry
        {
            public FoundView View;
            public int Id;
            public FoundView Support;
            public int SupportId;
            public bool Leaning;
        }

        readonly Dictionary<FoundView, Entry> entries = new Dictionary<FoundView, Entry>();
        int nextId = 1;

        /// <summary>How many things are recorded as resting on another.</summary>
        public int Count
        {
            get
            {
                var n = 0;
                foreach (var e in entries.Values) if (e.View != null && e.SupportId != 0) n++;
                return n;
            }
        }

        Entry Get(FoundView view)
        {
            if (!entries.TryGetValue(view, out var e)) entries[view] = e = new Entry { View = view, Id = nextId++ };
            return e;
        }

        /// <summary>Records that thing rests on support (null: on the sand); replaces the old link. A thing that is its own support is ignored.</summary>
        public void Seat(FoundView thing, FoundView support, bool leaning = false)
        {
            if (thing == null || thing == support) return;
            var e = Get(thing);
            e.Support = support;
            e.SupportId = support != null ? Get(support).Id : 0;
            e.Leaning = leaning && support != null;
        }

        /// <summary>The thing is no longer a stone: what rested on it must fall.</summary>
        public void Forget(FoundView thing)
        {
            if (thing != null) entries.Remove(thing);
        }

        /// <summary>Null: on the sand, or unknown, or the support is destroyed.</summary>
        public FoundView SupportOf(FoundView thing)
        {
            if (thing == null || !entries.TryGetValue(thing, out var e)) return null;
            return e.Support != null ? e.Support : null;
        }

        /// <summary>True only for a thing recorded as leaning on its support (a fallen stone that came to rest on another).</summary>
        public bool Leans(FoundView thing) => thing != null && entries.TryGetValue(thing, out var e) && e.SupportId != 0 && e.Leaning;

        /// <summary>Whether anything rests on support (what <see cref="Carried"/> would list is not empty). Allocates nothing: it is asked every frame.</summary>
        public bool CarriesAny(FoundView support)
        {
            if (support == null || !entries.TryGetValue(support, out var root)) return false;
            foreach (var e in entries.Values)
                if (e.SupportId == root.Id && e.View != null) return true;
            return false;
        }

        /// <summary>Everything that rests on support, directly or not.</summary>
        public IReadOnlyList<FoundView> Carried(FoundView support)
        {
            var result = new List<FoundView>();
            if (support == null || !entries.TryGetValue(support, out var root)) return result;
            var seen = new HashSet<int> { root.Id };
            var queue = new Queue<int>();
            queue.Enqueue(root.Id);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                foreach (var e in entries.Values)
                {
                    if (e.SupportId != id || !seen.Add(e.Id)) continue;
                    if (e.View != null) result.Add(e.View);
                    queue.Enqueue(e.Id);
                }
            }
            return result;
        }

        /// <summary>StackBalance.Falls over the live views; a destroyed or forgotten support counts as gone.</summary>
        public List<FoundView> MustFall()
        {
            var stones = new List<StackBalance.Stone>();
            var byId = new Dictionary<int, FoundView>();
            foreach (var e in entries.Values)
            {
                var v = e.View;
                if (v == null) continue;
                byId[e.Id] = v;
                var tr = v.transform;
                var centre = tr.position;
                var collider = v.GetComponent<MeshCollider>();
                if (collider != null && collider.sharedMesh != null) centre = tr.TransformPoint(collider.sharedMesh.bounds.center);
                stones.Add(new StackBalance.Stone(e.Id, e.SupportId, centre, v.Size, tr.rotation, StackSettings.Mass(v.Size), e.Leaning));
            }
            var result = new List<FoundView>();
            foreach (var id in StackBalance.Falls(stones)) result.Add(byId[id]);
            return result;
        }

        public void Clear() => entries.Clear();
    }
}
