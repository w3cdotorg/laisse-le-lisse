using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>
    /// The sandhoppers (plan 23) that tumble out from under a lifted thing and dig back in: a pool of <see cref="Pool"/> tiny meshes (ticked by the orchestrator, <see cref="SmallLives"/>: no Update of its own),
    /// each flown along a <see cref="HopperFlight"/>. The orchestrator rolls the chance (<see cref="LifeTables.HopChance"/>); here a
    /// <see cref="Scatter"/> always scatters. No collider, no allocation in <see cref="Tick"/>; the pool is made once by <see cref="Ensure"/>.
    /// </summary>
    public sealed class Sandhoppers : MonoBehaviour
    {
        public const int Pool = 12;
        const float MinLength = 0.013f, MaxLength = 0.022f;   // by eye (2026-11-20): at 0.9 m a 1 cm hopper was a speck of dirt; Talitrus grows to 2.5 cm

        /// <summary>Set by the builder; null is tolerated (the hoppers then draw with the default material).</summary>
        public Material Material;
        public Func<float, float, float> Ground = SandRelief.Height;

        struct Slot
        {
            public Transform T;
            public MeshRenderer Renderer;
            public HopperFlight Flight;
            public bool Alive, Pending;
            public float Start;
            public int Serial;
        }

        readonly Slot[] slots = new Slot[Pool];
        Mesh mesh;
        int serial;
        bool ready;

        public int Alive { get { int n = 0; for (int i = 0; i < Pool; i++) if (slots[i].Alive) n++; return n; } }

        void Awake() => Ensure();

        void OnDestroy() => ReleaseMesh();

        /// <summary>Idempotent: the pool's children "Sandhopper0".."Sandhopper11" (found again by name), mesh, material, shadows, motion vectors.</summary>
        public void Ensure()
        {
            if (mesh == null) mesh = CreatureMeshes.Sandhopper();
            WritesMotionVectors.Enable(Material);   // HDRP turns the pass off again whenever the asset is imported: on at runtime, for small fast things under TAA
            for (int i = 0; i < Pool; i++)
            {
                string name = "Sandhopper" + i;
                var t = transform.Find(name);
                if (t == null)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(transform, false);
                    go.SetActive(false);
                    t = go.transform;
                }
                var filter = t.GetComponent<MeshFilter>(); if (filter == null) filter = t.gameObject.AddComponent<MeshFilter>();
                var renderer = t.GetComponent<MeshRenderer>(); if (renderer == null) renderer = t.gameObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = Material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                slots[i].T = t; slots[i].Renderer = renderer;
            }
            ready = true;
        }

        /// <summary>Destroys the shared mesh (EditMode does not call OnDestroy); a later <see cref="Ensure"/> makes a new one.</summary>
        public void ReleaseMesh()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }

        /// <summary>Sends this beach's number of hoppers (<see cref="LifeTables.HopCount"/>) out of <paramref name="origin"/>; when the pool is full the oldest are reused. They start at the next <see cref="Tick"/>.</summary>
        public void Scatter(Vector3 origin, Beach beach, System.Random rng)
        {
            if (!ready) Ensure();
            var range = LifeTables.HopCount(beach);
            int count = rng.Next(range.x, range.y + 1);
            for (int n = 0; n < count; n++)
            {
                int k = FreeOrOldest();
                float length = Mathf.Lerp(MinLength, MaxLength, (float)rng.NextDouble());
                slots[k].Flight = HopperFlight.Draw(rng, origin, length);
                slots[k].Alive = true; slots[k].Pending = true; slots[k].Serial = ++serial;
            }
        }

        int FreeOrOldest()
        {
            int oldest = 0;
            for (int i = 0; i < Pool; i++)
            {
                if (!slots[i].Alive) return i;
                if (slots[i].Serial < slots[oldest].Serial) oldest = i;
            }
            return oldest;
        }

        /// <summary>Poses the living at <paramref name="time"/> and deactivates the finished.</summary>
        public void Tick(float time)
        {
            for (int i = 0; i < Pool; i++)
            {
                if (!slots[i].Alive) continue;
                if (slots[i].Pending) { slots[i].Start = time; slots[i].Pending = false; }
                if (slots[i].Flight.Pose(time - slots[i].Start, Ground, out var position, out var rotation))
                {
                    slots[i].T.SetPositionAndRotation(position, rotation);
                    slots[i].T.localScale = Vector3.one * slots[i].Flight.Length;
                    if (!slots[i].T.gameObject.activeSelf) slots[i].T.gameObject.SetActive(true);
                }
                else Retire(i);
            }
        }

        /// <summary>Every hopper inactive, none alive.</summary>
        public void Forget()
        {
            for (int i = 0; i < Pool; i++) if (slots[i].T != null) Retire(i);
        }

        void Retire(int i)
        {
            slots[i].Alive = false; slots[i].Pending = false;
            if (slots[i].T != null && slots[i].T.gameObject.activeSelf) slots[i].T.gameObject.SetActive(false);
        }
    }
}
