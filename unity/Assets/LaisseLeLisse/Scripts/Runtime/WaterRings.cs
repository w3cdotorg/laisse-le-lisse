using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A ring on the water where a thrown thing touches it (plan 18): a small pool of flat quads, each lying
    /// <see cref="Lift"/> above the point the event carries, scaled to the ring's radius, its alpha through a
    /// <see cref="MaterialPropertyBlock"/> (one shared material, no instance per ring). A skip makes one ring, a sink two.
    /// The sea is a plane in the flight's law and rings are drawn on it, not on the moving bore: first guesses throughout,
    /// the look pass decides. Nothing allocates per frame: the blocks, the quads and their mesh are made once, by
    /// <see cref="Ensure"/>. The texture's ring sits at 0.8 of the quad's half-width, so the drawn ring's radius is 0.8 of the
    /// nominal radius (<see cref="RadiusAt"/>); the quad's scale is the diameter, twice the nominal radius.
    /// </summary>
    public sealed class WaterRings : MonoBehaviour
    {
        public const int Pool = 16, PrewarmFrames = 3;
        public const float Lift = 0.06f, Seconds = 2.6f;   // Lift: first guess for the look pass
        const float PrewarmRadius = 0.4f;
        const float SecondRingDelay = 0.25f, SecondRingGrowth = 1.5f, StartShare = 0.12f, MinStartRadius = 0.05f;

        /// <summary>HDRP/Unlit, transparent, its base map a ring drawn by <see cref="RingTexture"/>.</summary>
        public Material Material;
        /// <summary>The rings' colour; its alpha multiplies <see cref="AlphaAt"/>. The beach's own (BeachPreset.RingTint, written by the session at each dress, keeping the builder's alpha): a warm white by day, since plain white read blue against the sunset (plan 18, amendment A), a blue at night (plan 20).</summary>
        public Color Tint = Color.white;
        /// <summary>0..1 multiplier on the alpha written (the light's gleam: rings are display-referred and would glare at dusk). <see cref="Tint"/> itself is never changed.</summary>
        public float Gleam = 1f;
        /// <summary>Ensure subscribes: a ring per Skipped, two per Sank (the second 0.25 s later, larger).</summary>
        public ThrownThings Source;
        /// <summary>Distances (for how large a far ring is drawn) are measured from here; the world's origin when null.</summary>
        public Transform Eye;
        /// <summary>The water surface's transform: every live ring rides its height (the sea rises and falls by centimetres within a ring's life). Null: a ring stays at the height of its touch.</summary>
        public Transform Sea;

        struct Ring
        {
            public Transform Quad;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public bool Live, Shown, Prewarm;
            public int Frames;              // a prewarm's age in Ticks
            public float Age, Start, End;   // Age starts at minus the delay: the ring waits hidden until it reaches 0
            public int Serial;
        }

        static readonly int UnlitColor = Shader.PropertyToID("_UnlitColor");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        readonly Ring[] rings = new Ring[Pool];
        Mesh quad;
        ThrownThings subscribedTo;
        int serial;
        bool ready;

        /// <summary>Rings that have appeared since <see cref="Ensure"/> (a delayed one counts when it shows; a cleared one never does): the smoke reads it.</summary>
        public int Shown { get; private set; }

        public int Live { get { int n = 0; for (int i = 0; i < Pool; i++) if (rings[i].Live) n++; return n; } }

        void Awake() => Ensure();

        void Update() { if (ready) Tick(Time.deltaTime); }

        void OnDestroy()
        {
            Unsubscribe();
            ReleaseMesh();
        }

        /// <summary>
        /// Idempotent setup: the pool's quads are children (found again by name in a saved scene), their shared mesh, material
        /// and shadow settings, the property blocks, the subscription to <see cref="Source"/> (once, whatever the calls).
        /// </summary>
        public void Ensure()
        {
            if (quad == null) quad = BuildQuad();
            for (int i = 0; i < Pool; i++)
            {
                string name = "Ring_" + i.ToString("00");
                var t = transform.Find(name);
                if (t == null)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(transform, false);
                    t = go.transform;
                    go.SetActive(false);
                }
                var filter = t.GetComponent<MeshFilter>(); if (filter == null) filter = t.gameObject.AddComponent<MeshFilter>();
                var renderer = t.GetComponent<MeshRenderer>(); if (renderer == null) renderer = t.gameObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = quad;
                renderer.sharedMaterial = Material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                rings[i].Quad = t;
                rings[i].Renderer = renderer;
                if (rings[i].Block == null) rings[i].Block = new MaterialPropertyBlock();
            }
            ready = true;
            if (subscribedTo != Source)
            {
                Unsubscribe();
                if (Source != null) { Source.Skipped += OnSkipped; Source.Sank += OnSank; subscribedTo = Source; }
            }
        }

        void Unsubscribe()
        {
            if (subscribedTo == null) { subscribedTo = null; return; }
            subscribedTo.Skipped -= OnSkipped;
            subscribedTo.Sank -= OnSank;
            subscribedTo = null;
        }

        /// <summary>Destroys the shared quad (EditMode does not call OnDestroy; the scene builder lets it go before saving); a later <see cref="Ensure"/> makes a new one.</summary>
        public void ReleaseMesh()
        {
            if (quad == null) return;
            if (Application.isPlaying) Destroy(quad); else DestroyImmediate(quad);
            quad = null;
        }

        float DistanceTo(Vector3 at)
        {
            var eye = Eye != null ? Eye.position : Vector3.zero;
            return new Vector2(at.x - eye.x, at.z - eye.z).magnitude;
        }

        void OnSkipped(Vector3 at, int index, float speed)
        {
            float end = EndRadiusFor(DistanceTo(at));
            Show(at, Mathf.Max(MinStartRadius, end * StartShare), end);
        }

        void OnSank(Vector3 at, int skips, float speed)
        {
            float end = EndRadiusFor(DistanceTo(at));
            float start = Mathf.Max(MinStartRadius, end * StartShare);
            Show(at, start, end);
            Show(at, start, end * SecondRingGrowth, SecondRingDelay);
        }

        /// <summary>A ring at a touch point (its y is the water's there; the ring lies <see cref="Lift"/> above). With every ring busy the oldest is taken.</summary>
        public void Show(Vector3 at, float startRadius, float endRadius, float delay = 0f)
        {
            if (!ready) Ensure();
            int slot = -1, oldest = -1;
            for (int i = 0; i < Pool; i++)
            {
                if (!rings[i].Live) { slot = i; break; }
                if (oldest < 0 || rings[i].Serial < rings[oldest].Serial) oldest = i;
            }
            if (slot < 0) slot = oldest;
            ref var r = ref rings[slot];
            r.Live = true; r.Shown = false; r.Prewarm = false;
            r.Age = -Mathf.Max(0f, delay);
            r.Start = startRadius; r.End = endRadius;
            r.Serial = ++serial;
            r.Quad.position = new Vector3(at.x, (Sea != null ? Sea.position.y : at.y) + Lift, at.z);
            r.Quad.gameObject.SetActive(false);
            if (r.Age >= 0f) Present(ref r);
        }

        /// <summary>
        /// Pays the first use of the ring's shader variant (and, with <see cref="SeaGaze"/> moving the far focus while it lives, the depth of
        /// field's) behind the opening's black, so that the first real throw does not hitch (a 260 ms frame was seen on the very first
        /// throw of a machine): a ring really drawn, at an alpha of 1/255, for <see cref="PrewarmFrames"/> frames, then freed. It counts in
        /// <see cref="Live"/> while it lasts, never in <see cref="Shown"/>. With every ring busy nothing is taken: the call is skipped.
        /// </summary>
        public void Prewarm(Vector3 at)
        {
            if (!ready) Ensure();
            int slot = -1;
            for (int i = 0; i < Pool; i++) if (!rings[i].Live) { slot = i; break; }
            if (slot < 0) return;
            ref var r = ref rings[slot];
            r.Live = true; r.Shown = true; r.Prewarm = true; r.Frames = 0;
            r.Age = 0f; r.Start = r.End = PrewarmRadius;
            r.Serial = ++serial;
            r.Quad.position = new Vector3(at.x, (Sea != null ? Sea.position.y : at.y) + Lift, at.z);
            r.Quad.localScale = new Vector3(PrewarmRadius * 2f, 1f, PrewarmRadius * 2f);
            var tint = new Color(Tint.r, Tint.g, Tint.b, 1f / 255f);
            r.Block.SetColor(UnlitColor, tint);
            r.Block.SetColor(BaseColor, tint);
            r.Renderer.SetPropertyBlock(r.Block);
            r.Quad.gameObject.SetActive(true);
        }

        void Present(ref Ring r)
        {
            r.Shown = true;
            Shown++;
            Apply(ref r, 0f);
            r.Quad.gameObject.SetActive(true);
        }

        void Apply(ref Ring r, float age01)
        {
            float radius = RadiusAt(age01, r.Start, r.End);
            r.Quad.localScale = new Vector3(radius * 2f, 1f, radius * 2f);
            var tint = new Color(Tint.r, Tint.g, Tint.b, Tint.a * Gleam * AlphaAt(age01));
            r.Block.SetColor(UnlitColor, tint);
            r.Block.SetColor(BaseColor, tint);
            r.Renderer.SetPropertyBlock(r.Block);
        }

        public void Tick(float dt)
        {
            if (dt < 0f) dt = 0f;
            for (int i = 0; i < Pool; i++)
            {
                ref var r = ref rings[i];
                if (!r.Live) continue;
                r.Age += dt;
                if (Sea != null) { var q = r.Quad.position; q.y = Sea.position.y + Lift; r.Quad.position = q; }
                if (r.Prewarm)
                {
                    if (r.Frames++ >= PrewarmFrames) { r.Live = false; r.Shown = false; r.Prewarm = false; r.Quad.gameObject.SetActive(false); }   // drawn for three frames, freed on the next tick
                    continue;
                }
                if (r.Age >= Seconds) { r.Live = false; r.Shown = false; r.Quad.gameObject.SetActive(false); continue; }
                if (r.Age < 0f) continue;
                if (!r.Shown) { Present(ref r); }
                Apply(ref r, r.Age / Seconds);
            }
        }

        /// <summary>Every ring idle and hidden at once, delayed ones too (a new tide: the old sea's rings must not show on the new).</summary>
        public void Clear()
        {
            for (int i = 0; i < Pool; i++)
            {
                if (rings[i].Quad == null) continue;
                rings[i].Live = false; rings[i].Shown = false;
                rings[i].Quad.gameObject.SetActive(false);
            }
        }

        /// <summary>A 1 m square in the xz plane facing up, UV 0..1.</summary>
        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "WaterRing" };
            m.SetVertices(new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) });
            m.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) });
            m.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetTriangles(new[] { 0, 2, 3, 0, 3, 1 }, 0);   // clockwise seen from above
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Fast then slow: start + (end - start) * (1 - (1 - age01)^2).</summary>
        public static float RadiusAt(float age01, float start, float end)
        {
            float a = Mathf.Clamp01(age01), k = 1f - (1f - a) * (1f - a);
            return start + (end - start) * k;
        }

        /// <summary>0 at 0, 1 by 0.08, back to 0 at 1.</summary>
        public static float AlphaAt(float age01)
        {
            float a = Mathf.Clamp01(age01);
            if (a < 0.08f) return a / 0.08f;
            float t = (a - 0.08f) / 0.92f;
            return (1f - t) * (1f - t);
        }

        /// <summary>Far rings are drawn larger, or they would be a pixel: Lerp(0.6, 2.2, InverseLerp(7, 25, distance)) m.</summary>
        public static float EndRadiusFor(float distance) => Mathf.Lerp(0.6f, 2.2f, Mathf.InverseLerp(7f, 25f, distance));

        /// <summary>A soft white ring on transparent (a gaussian of the radius, peaking at 0.8 of the half-width, nil at the square's edge), one mip chain.</summary>
        public static Texture2D RingTexture(int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "WaterRing", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = (r - 0.8f) / 0.07f;
                    float a = Mathf.Exp(-0.5f * d * d);
                    float e = Mathf.Clamp01((r - 0.9f) / 0.1f), edge = 1f - e * e * (3f - 2f * e);   // exactly nil by the square's edge, so no seam
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * a * edge));
                }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }
    }
}
