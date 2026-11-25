using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LaisseLeLisse
{
    /// <summary>
    /// Hover a pebble: a faint warm glow. Click it (press and release, <see cref="ClickDetector"/>): Picked. Nothing else is
    /// interactive (spec §3.3). Picking on the press made a drag that started on a pebble pick it (plan 9).
    /// </summary>
    public sealed class FoundPicker : MonoBehaviour
    {
        public Camera Camera;
        public bool Enabled = true;
        public float MaxDistance = 3f;
        public Color Glow = new Color(1f, 0.85f, 0.6f);
        public float GlowIntensity = 250f;   // HDR nits-ish: the scene sits at 11 EV, a faint glow needs hundreds
        /// <summary>Multiplies the glow: the session sets it from the light every frame, and the hovered pebble follows it (<see cref="RefreshGlow"/>), so the glow looks the same at any exposure.</summary>
        public float GlowScale = 1f;
        float shownScale = 1f;   // the scale the hovered pebble's glow was last set with
        public FoundView Hovered { get; private set; }
        /// <summary>Which pebbles may be hovered and picked right now (null = all): the beach or the satchel's lining, never both.</summary>
        public System.Func<FoundView, bool> Filter;
        /// <summary>
        /// Whether the assist may run when the ray's first hit is this collider (null = any): false for the closed bag, whose click opens it,
        /// so a thing lying against the bag does not glow for a click that would not pick it.
        /// </summary>
        public System.Func<Collider, bool> AssistFrom;
        public event System.Action<FoundView> Picked;
        const float AssistRadius = 0.06f;   // reach of the search around the hit point; the slop decides within it
        readonly Collider[] buffer = new Collider[32];   // the sand, the bag and at most a dozen things lie within 6 cm
        readonly List<FoundView> views = new List<FoundView>(16);
        readonly List<float> gaps = new List<float>(16);
        readonly List<float> centreDistances = new List<float>(16);
        readonly ClickDetector click = new ClickDetector();

        void Update()
        {
            var ctl = Controls.Current;
            if (!Enabled || !ctl.HasPointer || Camera == null) { SetHovered(null); Controls.Hovering = false; click.Reset(); return; }
            var ray = Camera.ScreenPointToRay(ctl.Pointer);
            SetHovered(Choose(ray));
            Controls.Hovering = Hovered != null;   // the pad's pointer slows over a thing (read next frame)
            RefreshGlow();
            int id = click.Step(ctl.PrimaryPressed, ctl.PrimaryReleased, ctl.Pointer,
                Hovered != null ? Hovered.GetHashCode() : 0, Time.unscaledTime);
            if (id != 0 && Hovered != null && Hovered.GetHashCode() == id) Picked?.Invoke(Hovered);
        }

        /// <summary>The view under the ray: a direct hit, else (the ray landed on something else, e.g. the sand) the small thing whose edge is just beside the hit point.</summary>
        internal FoundView Choose(Ray ray)
        {
            if (!Physics.Raycast(ray, out var h, MaxDistance)) return null;   // the sky: nothing to assist
            var direct = h.collider.GetComponent<FoundView>();
            if (direct != null) return Passes(direct) ? direct : null;   // a direct hit always wins, assisted or not
            if (AssistFrom != null && !AssistFrom(h.collider)) return null;
            // OverlapSphere skips disabled colliders (a view in hand has its collider off), so none needs checking here.
            int n = Physics.OverlapSphereNonAlloc(h.point, AssistRadius, buffer);
            views.Clear(); gaps.Clear(); centreDistances.Clear();
            for (int i = 0; i < n; i++)
            {
                var mesh = buffer[i] as MeshCollider;
                if (mesh == null || mesh.sharedMesh == null) continue;
                var v = mesh.GetComponent<FoundView>();
                if (v == null || !v.Ready || !Passes(v)) continue;
                Vector3 c = mesh.bounds.center;
                float dx = c.x - h.point.x, dz = c.z - h.point.z;
                views.Add(v);
                gaps.Add(PickAssist.Gap(h.point, v.transform.localToWorldMatrix, mesh.sharedMesh.bounds));
                centreDistances.Add(Mathf.Sqrt(dx * dx + dz * dz));
            }
            int best = PickAssist.Nearest(gaps, centreDistances, PickAssist.SlopMetres);
            return best >= 0 ? views[best] : null;
        }

        bool Passes(FoundView v) => Filter == null || Filter(v);

        internal void SetHovered(FoundView view)
        {
            if (view == Hovered) return;
            if (Hovered != null) Highlight(Hovered, false);
            Hovered = view;
            if (Hovered != null) Highlight(Hovered, true);
        }

        void Highlight(FoundView view, bool on)
        {
            if (on) shownScale = GlowScale;
            view.SetGlow(on ? Glow * (GlowIntensity * GlowScale) : Color.black);
        }

        /// <summary>Shows the hovered pebble's glow again when the scale changed since it was last set (the light moves on under a resting cursor).</summary>
        internal void RefreshGlow()
        {
            if (Hovered != null && GlowScale != shownScale) Highlight(Hovered, true);
        }

        void OnDisable() => SetHovered(null);
    }
}
