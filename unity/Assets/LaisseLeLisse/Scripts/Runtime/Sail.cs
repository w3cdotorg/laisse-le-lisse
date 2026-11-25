using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>
    /// A sail that crosses the horizon in about a quarter of an hour (plan 23): one child "Sail" (hull and cloth in one mesh),
    /// moved along a <see cref="SailCourse"/> by a real-time clock (ticked by the orchestrator, <see cref="SmallLives"/>: no Update of its own). No collider, no shadow, no allocation in <see cref="Tick"/>.
    /// </summary>
    public sealed class Sail : MonoBehaviour
    {
        public const float HeelDeg = 8f, BobMetres = 0.15f, BobHz = 0.15f, PitchDeg = 2f, PitchHz = 0.11f;
        public static readonly Color White = new Color(0.86f, 0.85f, 0.82f), Tan = new Color(0.55f, 0.30f, 0.17f);

        /// <summary>The builder's materials; null is tolerated (the default material is then drawn).</summary>
        public Material Hull, Cloth;
        /// <summary>Minutes of la grève's evening clock, null on beaches without an evening.</summary>
        public Func<float?> EveningMinutes;

        Transform child;
        MeshRenderer meshRenderer;
        Mesh mesh;
        SailCourse course;
        double visitStart;
        bool shown;
        MaterialPropertyBlock block;   // made once in Ensure (not in a field initializer)
        Func<double, bool> mayStart;
        Color clothColour = new Color(-1f, 0f, 0f);

        public bool Visible => shown;

        void Awake() => Ensure();

        void OnDestroy() => ReleaseMesh();

        /// <summary>Idempotent: the child "Sail" with its mesh and materials, inactive.</summary>
        public void Ensure()
        {
            WritesMotionVectors.Enable(Hull); WritesMotionVectors.Enable(Cloth);   // HDRP turns the pass off again whenever the asset is imported: on at runtime
            if (mesh == null) mesh = SailMesh.Build();
            child = transform.Find("Sail");   // posed in WORLD space (the course takes the eye as the origin): the host must sit at the origin, unrotated (the Session object does)
            if (child == null)
            {
                var go = new GameObject("Sail");
                go.transform.SetParent(transform, false);
                go.SetActive(false);
                child = go.transform;
            }
            var filter = child.GetComponent<MeshFilter>(); if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
            meshRenderer = child.GetComponent<MeshRenderer>(); if (meshRenderer == null) meshRenderer = child.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            meshRenderer.sharedMaterials = new[] { Hull, Cloth };
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            if (mayStart == null) mayStart = MayStartNow;
            if (block == null) block = new MaterialPropertyBlock();
        }

        /// <summary>Destroys the mesh (EditMode does not call OnDestroy); a later <see cref="Ensure"/> makes a new one.</summary>
        public void ReleaseMesh()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }

        bool MayStartNow(double startSeconds)
        {
            var minutes = EveningMinutes?.Invoke();
            return minutes == null || minutes.Value < LifeTables.SailLastStartMinutes;
        }

        /// <summary>A new course from the plan (the visit begins at <paramref name="now"/>), or hidden for good where there is no sail.</summary>
        public void Visit(Beach beach, LifeDraw.Plan plan, double now)
        {
            if (child == null) Ensure();
            visitStart = now;
            course = LifeTables.HasSail(beach) ? new SailCourse(plan.SailSeed, plan.SailUnderWay) : null;
            clothColour = new Color(-1f, 0f, 0f);
            Show(false);
        }

        /// <summary>Hidden for good until the next <see cref="Visit"/>.</summary>
        public void Forget()
        {
            course = null;
            Show(false);
        }

        /// <summary>Smoke only: the current visit shows its first crossing at its half (the sail is then in the middle of the frame, whatever the plan said).</summary>
        public void ForceMidCrossing()
        {
            if (course == null) return;
            visitStart = Time.unscaledTimeAsDouble - course.FirstCrossingMid();
            clothColour = new Color(-1f, 0f, 0f);
        }

        void Show(bool on)
        {
            shown = on;
            if (child != null && child.gameObject.activeSelf != on) child.gameObject.SetActive(on);
        }

        /// <summary>Poses the boat at <paramref name="now"/> (real seconds).</summary>
        public void Tick(double now)
        {
            if (course == null || child == null) { Show(false); return; }
            var s = course.At(now - visitStart, EveningMinutes != null ? mayStart : null);
            if (!s.Visible) { Show(false); return; }
            float t = (float)(now - visitStart);
            var p = s.Position; p.y = BobMetres * Mathf.Sin(2f * Mathf.PI * BobHz * t);
            // bow along the direction of travel; heel to starboard, a little pitch
            var rotation = Quaternion.Euler(0f, s.HeadingDeg, 0f)
                         * Quaternion.Euler(PitchDeg * Mathf.Sin(2f * Mathf.PI * PitchHz * t + 1f), 0f, -HeelDeg);
            child.SetPositionAndRotation(p, rotation);
            var colour = s.Tanned ? Tan : White;
            if (colour != clothColour)
            {
                block.SetColor("_BaseColor", colour);
                meshRenderer.SetPropertyBlock(block, 1);
                clothColour = colour;
            }
            Show(true);
        }
    }
}
