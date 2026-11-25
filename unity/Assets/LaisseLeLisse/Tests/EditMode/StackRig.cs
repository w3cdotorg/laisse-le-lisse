using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>A flat ground (top at y = 0) and real, Ready FoundViews, as StackPhysicsTests makes them (plan 22).</summary>
    internal sealed class StackRig
    {
        public GameObject Root, Ground;
        public Material Template;
        public readonly List<GameObject> Extras = new List<GameObject>();

        /// <summary>The sand as the session lays things on it: a collider that follows SandRelief.Height (the beach mesh), not the flat ground.</summary>
        public GameObject Sand;

        public StackRig()
        {
            FoundView.ResetLandingBudget();
            FoundBakery.ForceSynchronous = true;
            Root = new GameObject("Root");
            Template = new Material(Shader.Find("HDRP/LayeredLit"));
            Ground = new GameObject("Ground");
            Ground.transform.position = new Vector3(0f, -0.5f, 0f);
            Ground.AddComponent<BoxCollider>().size = new Vector3(4f, 1f, 4f);
            Physics.SyncTransforms();
        }

        /// <summary>Takes the y = 0 ground away and puts the sand in its place: for tests that work at field coordinates (z 0.6 to 1.2).</summary>
        public void UseSand()
        {
            if (Sand != null) return;
            Object.DestroyImmediate(Ground);
            Ground = null;
            Sand = new GameObject("Sand");
            Sand.AddComponent<MeshCollider>().sharedMesh = SandMesh.Build(30f, 0.25f, SandRelief.WaterlineZ);
            Physics.SyncTransforms();
        }

        public void Dispose()
        {
            FoundBakery.ForceSynchronous = null;
            foreach (var go in Extras) if (go != null) Object.DestroyImmediate(go);
            Extras.Clear();
            if (Ground != null) Object.DestroyImmediate(Ground);
            if (Sand != null) { Object.DestroyImmediate(Sand.GetComponent<MeshCollider>().sharedMesh); Object.DestroyImmediate(Sand); }
            Object.DestroyImmediate(Root);
            Object.DestroyImmediate(Template);
        }

        public FoundView NewView(int seed, Vector3 position)
        {
            var go = new GameObject("Pebble" + seed);
            go.transform.SetParent(Root.transform, false);
            var view = go.AddComponent<FoundView>();
            view.Materials = go.AddComponent<FoundMaterials>();
            view.Materials.Stone = Template; view.Materials.Reveal = Template; view.Materials.Glass = Template; view.Materials.Shell = Template;
            view.TextureSize = 64;
            view.Show(new FoundKey(seed, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
            Assert.That(view.Ready, Is.True, "a view made synchronously is Ready");
            go.transform.position = position;
            Physics.SyncTransforms();
            return view;
        }

        public static Collider ColliderOf(FoundView v) => v.GetComponent<MeshCollider>();

        /// <summary>Puts the view where its collider's lowest point is at the given height, over x, z.</summary>
        public static void PlaceBottomAt(FoundView v, float x, float z, float bottom)
        {
            v.transform.position = new Vector3(x, 1f, z);
            Physics.SyncTransforms();
            var dy = bottom - ColliderOf(v).bounds.min.y;
            v.transform.position += new Vector3(0f, dy, 0f);
            Physics.SyncTransforms();
        }
    }
}
