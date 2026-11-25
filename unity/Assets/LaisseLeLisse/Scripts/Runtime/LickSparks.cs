using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A few points of light on a licked thing (plan 20): one small mesh of camera-facing quads, a child of the thing,
    /// alive only while a spark is. Nothing exists before the first <see cref="Add"/> needs it, and the component
    /// disables itself when the last spark ends, so a thing without sparks costs nothing per frame.
    /// </summary>
    public sealed class LickSparks : MonoBehaviour
    {
        public const int Max = 14;
        public const float MinSeconds = 6f, MaxSeconds = 26f, SizeMetres = 0.0045f, MinSpacingMetres = 0.006f, LiftMetres = 0.0008f;
        const float RiseSeconds = 0.3f;

        /// <summary>Shared, never instanced.</summary>
        public Material Material;
        /// <summary>The viewer; when null, <see cref="Tick"/>'s caller falls back to Camera.main once (see <see cref="EyeWorld"/>).</summary>
        public Transform Eye;

        readonly Vector3[] position = new Vector3[Max];
        readonly float[] birth = new float[Max];
        readonly float[] life = new float[Max];
        readonly float[] twinkle = new float[Max];
        readonly bool[] used = new bool[Max];
        readonly Vector3[] vertices = new Vector3[Max * 4];
        Mesh mesh;
        MeshRenderer meshRenderer;
        Transform cachedCamera;

        public int Alive { get; private set; }

        /// <summary>The child renderer and the mesh, once. Idempotent; refreshes the material from <see cref="Material"/>.</summary>
        public void Ensure()
        {
            if (mesh == null)
            {
                mesh = new Mesh { name = "LickSparks" };
                mesh.MarkDynamic();
                var uvs = new Vector2[Max * 4];
                var tris = new int[Max * 6];
                for (int i = 0; i < Max; i++)
                {
                    uvs[i * 4] = new Vector2(0f, 0f); uvs[i * 4 + 1] = new Vector2(1f, 0f);
                    uvs[i * 4 + 2] = new Vector2(1f, 1f); uvs[i * 4 + 3] = new Vector2(0f, 1f);
                    int v = i * 4, t = i * 6;
                    tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                    tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
                }
                mesh.vertices = vertices;
                mesh.uv = uvs;
                mesh.triangles = tris;
                mesh.RecalculateBounds();
            }
            if (meshRenderer == null)
            {
                var child = transform.Find("Sparks");
                var go = child != null ? child.gameObject : new GameObject("Sparks");
                go.transform.SetParent(transform, false);
                var filter = go.GetComponent<MeshFilter>();
                if (filter == null) filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                meshRenderer = go.GetComponent<MeshRenderer>();
                if (meshRenderer == null) meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
                meshRenderer.enabled = Alive > 0;
                enabled = Alive > 0;
            }
            meshRenderer.sharedMaterial = Material;
        }

        void Awake() => Ensure();

        /// <summary>A spark at a point of the thing's surface (local), unless one is nearer than MinSpacingMetres or Max are alive. Deterministic in <paramref name="seed"/>.</summary>
        public bool Add(Vector3 localPoint, Vector3 localNormal, float now, int seed)
        {
            if (mesh == null || Alive >= Max) return false;
            var n = localNormal.sqrMagnitude > 1e-12f ? localNormal.normalized : Vector3.up;
            var p = localPoint + n * LiftMetres;
            float minSq = MinSpacingMetres * MinSpacingMetres;
            int slot = -1;
            for (int i = 0; i < Max; i++)
            {
                if (!used[i]) { if (slot < 0) slot = i; continue; }
                if ((position[i] - p).sqrMagnitude < minSq) return false;
            }
            if (slot < 0) return false;
            float r1 = Unit(Hash(seed)), r2 = Unit(Hash(seed ^ 0x5bd1e995));
            used[slot] = true;
            position[slot] = p;
            birth[slot] = now;
            life[slot] = Mathf.Lerp(MinSeconds, MaxSeconds, r1);
            twinkle[slot] = r2;
            Alive++;
            meshRenderer.enabled = true;
            enabled = true;
            return true;
        }

        /// <summary>The viewer's world position: <see cref="Eye"/>, else Camera.main (looked up once and kept).</summary>
        public Vector3 EyeWorld()
        {
            if (Eye != null) return Eye.position;
            if (cachedCamera == null) { var cam = Camera.main; if (cam != null) cachedCamera = cam.transform; }
            return cachedCamera != null ? cachedCamera.position : transform.position + Vector3.up;
        }

        public void Tick(float now, Vector3 eyeLocal)
        {
            if (mesh == null) return;
            for (int i = 0; i < Max; i++)
            {
                if (!used[i]) continue;
                float age = now - birth[i];
                if (age >= life[i]) { used[i] = false; Alive--; Collapse(i); continue; }
                float b = Brightness(age, life[i], twinkle[i]);
                float half = SizeMetres * 0.5f * Mathf.Sqrt(b);
                var c = position[i];
                var n = eyeLocal - c;
                n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                var right = Vector3.Cross(Mathf.Abs(n.y) > 0.99f ? Vector3.forward : Vector3.up, n).normalized * half;
                var up = Vector3.Cross(n, right.normalized) * half;
                int v = i * 4;
                vertices[v] = c - right - up;
                vertices[v + 1] = c + right - up;
                vertices[v + 2] = c + right + up;
                vertices[v + 3] = c - right + up;
            }
            Upload();
            if (Alive == 0) { meshRenderer.enabled = false; enabled = false; }
        }

        /// <summary>No spark, the mesh emptied and kept. Safe when never ensured.</summary>
        public void Clear()
        {
            for (int i = 0; i < Max; i++) used[i] = false;
            Alive = 0;
            if (mesh == null) return;
            System.Array.Clear(vertices, 0, vertices.Length);
            Upload();
            if (meshRenderer != null) meshRenderer.enabled = false;
            enabled = false;
        }

        void Collapse(int i)
        {
            int v = i * 4;
            vertices[v] = vertices[v + 1] = vertices[v + 2] = vertices[v + 3] = position[i];
        }

        void Upload()
        {
            mesh.SetVertices(vertices);
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }

        /// <summary>0 at birth, up in 0.3 s, a straight fade to the end of the life with a slow twinkle on it, 0 at the end.</summary>
        public static float Brightness(float age, float life, float twinkleSeed)
        {
            if (age <= 0f || age >= life) return 0f;
            float rise = Mathf.Min(1f, age / RiseSeconds);
            float level = 1f - age / life;
            float tw = 0.65f + 0.35f * Mathf.Sin(age * (3f + 2f * twinkleSeed) + twinkleSeed * 6.283f);
            return Mathf.Clamp01(rise * level * tw);
        }

        /// <summary>A small integer hash (no allocation, no Random).</summary>
        internal static uint Hash(int x)
        {
            unchecked
            {
                uint h = (uint)x + 0x9e3779b9u;
                h ^= h >> 16; h *= 0x85ebca6bu; h ^= h >> 13; h *= 0xc2b2ae35u; h ^= h >> 16;
                return h;
            }
        }

        internal static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;
    }
}
