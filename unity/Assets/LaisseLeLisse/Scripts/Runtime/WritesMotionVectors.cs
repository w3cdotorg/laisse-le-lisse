using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Makes the renderers under this object write per-object motion vectors. HDRP's material validation disables the
    /// MotionVectors pass on opaque materials, so TAA took a moving hand for a still one and blended it with the
    /// previous frames: a trail behind the hand (2026-11-06). Each renderer gets its own copies of its
    /// materials with the pass on; vendor assets are never edited. Put on whatever moves against the scene: the hand,
    /// the tongue, the satchel flap. FoundView enables the pass on its own material.
    /// </summary>
    public sealed class WritesMotionVectors : MonoBehaviour
    {
        public const string PassName = "MotionVectors";

        bool applied;
        // What Apply replaced, so OnDestroy can give the renderers their materials back and destroy the clones.
        readonly List<(Renderer renderer, Material[] original)> originals = new List<(Renderer, Material[])>();
        readonly List<Material> clones = new List<Material>();

        public static void Enable(Material m)
        {
            if (m != null) m.SetShaderPassEnabled(PassName, true);
        }

        void Awake() => Apply();

        void OnDestroy()
        {
            foreach (var (r, original) in originals) if (r != null) r.sharedMaterials = original;
            foreach (var c in clones)
            {
                if (c == null) continue;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            originals.Clear(); clones.Clear();
        }

        public void Apply()
        {
            if (applied) return;
            applied = true;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                var own = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    own[i] = new Material(shared[i]) { name = shared[i].name + " (motion vectors)" };
                    Enable(own[i]);
                    clones.Add(own[i]);
                }
                originals.Add((r, shared));
                r.sharedMaterials = own;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                if (r is SkinnedMeshRenderer s) s.skinnedMotionVectors = true;
            }
        }
    }
}
