using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>
    /// The body of a hermit crab in a coiled shell (plan 23): one child GameObject per segment of <see cref="HermitPart"/>, under a "Hermit" child of
    /// the shell's transform that sits at the shell's mouth (see <see cref="HermitPose.Frame"/>). <see cref="HermitPose"/> does the posing, in units of
    /// the mouth's radius; this multiplies by it. MeshFilter + MeshRenderer, no collider, shadows On. Every material may be null (older scenes and tests).
    /// Pure of Update: the orchestrator calls <see cref="Show"/>. <see cref="Show"/> allocates nothing.
    /// </summary>
    public sealed class HermitBody : MonoBehaviour
    {
        public const string ChildName = "Hermit";

        /// <summary>The builder's: Shell a granular red-brown (the claws), Leg orange with darker bands (legs and antennae), Eye glossy black.</summary>
        public Material Shell, Leg, Eye;

        static readonly int[] counts = { 3, 3, 3, 3, 3, 3, 2, 2, 1, 1 };
        static readonly int[] firsts = MakeFirsts();

        static int[] MakeFirsts()
        {
            var f = new int[counts.Length + 1];
            for (int i = 0; i < counts.Length; i++) f[i + 1] = f[i] + counts[i];
            return f;
        }

        /// <summary>The count of every part's segments.</summary>
        public static int Segments => firsts[counts.Length];

        public static int SegmentsOf(HermitPart part) => counts[(int)part];

        public static int SegmentIndex(HermitPart part, int k)
        {
            if (k < 0 || k >= counts[(int)part]) throw new System.ArgumentOutOfRangeException(nameof(k), k, part + " has " + counts[(int)part] + " segments");
            return firsts[(int)part] + k;
        }

        Transform hermit;
        Transform[] segs;
        Mesh[] meshes;
        HermitPose.Frame frame;
        UnityEngine.Pose[] poses;

        void OnDestroy() => Unbind();

        /// <summary>
        /// False unless the shell's mesh (its SkinnedMeshRenderer's sharedMesh) is a coil with a mouth. Makes, once, the "Hermit" child and its
        /// segments, all inactive (a second call on the same shell keeps them; on another shell it moves them there).
        /// </summary>
        public bool Bind(FoundView shell)
        {
            if (shell == null) return false;
            var renderer = shell.GetComponent<SkinnedMeshRenderer>();
            if (renderer == null || renderer.sharedMesh == null) return false;
            bool bound = hermit != null && hermit.parent == shell.transform;
            if (!CoilMouth.TryOf(renderer.sharedMesh.vertices, out var mouth))
            {
                if (bound) Unbind();   // the view was re-shown as something with no mouth: no crab stays on it
                return false;
            }
            var next = HermitPose.Of(mouth);
            if (bound && Mathf.Abs(next.Scale - frame.Scale) < 1e-6f)
            {
                frame = next;   // the same size: the segments (built at that size) stay
                Place();
                return true;
            }
            Unbind();   // another shell, or another mouth on the same view: rebuilt to the new size
            WritesMotionVectors.Enable(Shell); WritesMotionVectors.Enable(Leg); WritesMotionVectors.Enable(Eye);   // HDRP turns the pass off again whenever the asset is imported: on at runtime
            frame = next;
            var go = new GameObject(ChildName);
            hermit = go.transform;
            hermit.SetParent(shell.transform, false);
            Place();
            segs = new Transform[Segments];
            meshes = new Mesh[Segments];
            poses = new UnityEngine.Pose[Segments];
            foreach (HermitPart part in System.Enum.GetValues(typeof(HermitPart)))
                for (int k = 0; k < SegmentsOf(part); k++)
                {
                    int i = SegmentIndex(part, k);
                    HermitPose.Radii(part, k, out float r0, out float r1);
                    meshes[i] = CreatureMeshes.TaperedCapsule(HermitPose.Length(part, k) * frame.Scale, r0 * frame.Scale, r1 * frame.Scale);
                    meshes[i].name = "Hermit_" + part + k;
                    var child = new GameObject(part + "" + k);
                    child.transform.SetParent(hermit, false);
                    child.SetActive(false);
                    child.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                    var mr = child.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = MaterialOf(part);
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    mr.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                    segs[i] = child.transform;
                }
            return true;
        }

        void Place()
        {
            hermit.localPosition = frame.Origin;
            hermit.localRotation = frame.Rotation;
            hermit.localScale = Vector3.one;
        }

        Material MaterialOf(HermitPart part)
        {
            switch (part)
            {
                case HermitPart.ClawR: case HermitPart.ClawL: return Shell;
                case HermitPart.EyeR: case HermitPart.EyeL: return Eye;
                default: return Leg;
            }
        }

        /// <summary>
        /// Poses the crab: <paramref name="emerge"/> 0 deactivates every part. <paramref name="groundY"/> is the sand's y in METRES along the crab
        /// frame's y axis, from the mouth centre (negative: below it; NaN: in the hand, the legs paddle). <paramref name="gait"/> in cycles.
        /// </summary>
        public void Show(float emerge, float gait, float feel, float groundY)
        {
            if (hermit == null) return;
            if (!(emerge > 0f))
            {
                for (int i = 0; i < segs.Length; i++) if (segs[i].gameObject.activeSelf) segs[i].gameObject.SetActive(false);
                return;
            }
            HermitPose.Pose(emerge, gait, feel, groundY / frame.Scale, poses);
            for (int i = 0; i < segs.Length; i++)
            {
                segs[i].localPosition = poses[i].position * frame.Scale;
                segs[i].localRotation = poses[i].rotation;
                if (!segs[i].gameObject.activeSelf) segs[i].gameObject.SetActive(true);
            }
        }

        /// <summary>Destroys the "Hermit" child and its meshes.</summary>
        public void Unbind()
        {
            if (meshes != null)
                foreach (var m in meshes) Kill(m);
            if (hermit != null) Kill(hermit.gameObject);
            hermit = null; segs = null; meshes = null; poses = null;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
