using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// One runtime material instance per renderer, shared by every component that needs to write to it. Reading
    /// <c>renderer.material</c> clones the shared material on each first call and never destroys the clone; here the
    /// clone is made once, assigned to <c>sharedMaterial</c>, and destroyed when the last owner lets go, with the
    /// renderer given back the material it had so an Editor session or a test is left as it was found.
    /// </summary>
    public static class RuntimeMaterial
    {
        sealed class Entry
        {
            public Material Original, Instance;
            public int Owners;
        }

        // Keyed by renderer. Domain reload is off in the Editor, so the registry is cleared when a play session starts.
        static readonly Dictionary<Renderer, Entry> entries = new Dictionary<Renderer, Entry>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach (var e in entries.Values) Destroy(e.Instance);
            entries.Clear();
        }

        /// <summary>The renderer's single runtime instance (made on the first call), counted as one more owner.</summary>
        public static Material Acquire(Renderer r)
        {
            DropDeadRenderers();
            if (!entries.TryGetValue(r, out var e))
            {
                var original = r.sharedMaterial;
                e = new Entry { Original = original, Instance = new Material(original) { name = original.name + " (runtime)" } };
                entries.Add(r, e);
                r.sharedMaterial = e.Instance;
            }
            e.Owners++;
            return e.Instance;
        }

        /// <summary>One owner lets go; the last one gives the renderer its original material back and destroys the instance.</summary>
        public static void Release(Renderer r)
        {
            if (!entries.TryGetValue(r, out var e) || --e.Owners > 0) return;
            entries.Remove(r);
            if (r != null && r.sharedMaterial == e.Instance) r.sharedMaterial = e.Original;
            Destroy(e.Instance);
        }

        // A renderer destroyed with its object (scene unload) never reaches Release through a living owner.
        static void DropDeadRenderers()
        {
            List<Renderer> dead = null;
            foreach (var pair in entries) if (pair.Key == null) (dead ??= new List<Renderer>()).Add(pair.Key);
            if (dead == null) return;
            foreach (var r in dead) { Destroy(entries[r].Instance); entries.Remove(r); }
        }

        static void Destroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
