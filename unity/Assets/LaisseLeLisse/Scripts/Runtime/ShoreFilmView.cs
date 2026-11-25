using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Puts <see cref="ShoreFilm"/> on screen (plan 8): a transparent, glossy sheet over the swash band, on the sand mesh's
    /// own vertices lifted by <see cref="Lift"/> so it can never dip under the sand, its base map the film's RGBA (tint and
    /// foam in RGB, opacity in A). <see cref="ShoreWetnessUpdater"/> calls <see cref="Refresh"/> on each water readback.
    /// The band covers the screen as a thin strip near the horizon: cheap for a GPU-bound frame (plan 7).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ShoreFilmView : MonoBehaviour
    {
        public const float Lift = 0.01f;
        public float SandSize = 30f, Cell = 0.25f;
        /// <summary>
        /// Aligned on the sand mesh's grid (it spans z -9..21 in 0.25 m cells around the still waterline at 6). Seaward of 8 m
        /// the water is always deeper than the film shows (6 cm and more): the band stops there, a third less work.
        /// </summary>
        public float MinZ = 1.5f, MaxZ = 8f;
        /// <summary>
        /// Columns refreshed per readback: one in <see cref="Stride"/>, alternating. 1, with a readback on every frame
        /// (<see cref="ShoreWetnessUpdater.FilmEveryNthFrame"/>): the whole film at 60 Hz, 3 ms of main thread. The
        /// choice by eye, 2026-11-16, between this and 2 (30 Hz a column); with a pebble held and polished in full screen
        /// both count 60.0 fps, 1 % low 60.0. The throttle of 2026-11-06 was 2 on every second frame (15 Hz): the foam stuttered.
        /// </summary>
        public int Stride = 1;
        public int TextureWidth = 256, TextureHeight = 128;
        /// <summary>The wet sand's colour, written per beach by <see cref="BeachDresser"/>: the sheet adds gloss and foam, not a darker body.</summary>
        public Color32 WaterTint = new Color32(120, 92, 66, 255);
        public Color32 FoamColour = new Color32(236, 232, 224, 255);

        /// <summary>
        /// The sea's own light (plan 20), 0..1, written per beach by <see cref="BeachDresser"/>. At 0 nothing of the glow runs, is
        /// written or is uploaded; above 0 the film remembers where its front arrives and <see cref="GlowRenderer"/> lights it.
        /// </summary>
        public float Plankton;
        public Color32 GlowColour = new Color32(70, 190, 255, 255);
        /// <summary>Emissive nits at full plankton (a white surface is about 1.5 nits at the night's exposure).</summary>
        public float GlowNits = 1.5f;   // by eye, 2026-11-18: a thin line of light at 0.5 EV; at 6 it burned white
        /// <summary>The child "ShoreGlow": additive and unlit, sharing this view's mesh. Null in a scene saved without it: the plankton then does nothing.</summary>
        public Renderer GlowRenderer;
        /// <summary>Uploads of the glow texture so far: a test hook, like FoundView.LayerMaskWrites.</summary>
        public int GlowUploads { get; private set; }
        internal Texture2D GlowTexture => glowTexture;

        public ShoreFilm Film { get; private set; }

        static readonly int BaseColorMap = Shader.PropertyToID("_BaseColorMap");
        static readonly int EmissiveColorMap = Shader.PropertyToID("_EmissiveColorMap");
        static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");
        Texture2D texture, glowTexture;
        byte[] rgba, glowBytes;
        MaterialPropertyBlock glowBlock;
        Material material;
        int phase;
        // Only the mesh rows the sheet is visible in are drawn: shading the whole band, alpha 0 included, from 1.5 m out
        // covered much of the screen and the build dropped frames (2026-11-06). Quads are stored row by row.
        Mesh mesh;
        MeshRenderer meshRenderer;
        int[] triangles;
        int cellsX, cellsZ, drawnFirst = -1, drawnLast = -1;

        void Awake() => Ensure();

        /// <summary>Makes the film, its mesh, texture and material instance once; safe to call again (tests call it in edit mode, where Awake does not run).</summary>
        public void Ensure()
        {
            if (Film == null)
            {
                Film = new ShoreFilm(TextureWidth, TextureHeight, SandSize * 0.5f, MinZ, MaxZ, SandRelief.Height);
                mesh = BuildMesh(SandSize, Cell, MinZ, MaxZ, Lift);
                mesh.MarkDynamic();
                triangles = mesh.triangles;
                cellsX = Mathf.RoundToInt(SandSize / Cell); cellsZ = Mathf.RoundToInt((MaxZ - MinZ) / Cell);
                GetComponent<MeshFilter>().sharedMesh = mesh;
                meshRenderer = GetComponent<MeshRenderer>();
                rgba = new byte[TextureWidth * TextureHeight * 4];
                texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false, false) { name = "ShoreFilm", wrapMode = TextureWrapMode.Clamp };
                texture.SetPixelData(rgba, 0);
                texture.Apply(false, false);
                // An instance of its own, made here and destroyed in OnDestroy (never renderer.material: it errors in edit mode).
                var shared = meshRenderer.sharedMaterial;
                if (shared != null)
                {
                    material = new Material(shared);
                    meshRenderer.sharedMaterial = material;
                    material.SetTexture(BaseColorMap, texture);
                }
            }
            // The glow's renderer shares this mesh, so that DrawVisibleRows serves both.
            if (GlowRenderer != null)
            {
                var glowFilter = GlowRenderer.GetComponent<MeshFilter>();
                if (glowFilter != null && glowFilter.sharedMesh != mesh) glowFilter.sharedMesh = mesh;
            }
        }

        void OnDestroy()
        {
            Free(texture); Free(glowTexture); Free(material); Free(mesh);
        }

        static void Free(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        /// <summary>One look at the water (the updater's readback sampler), then the texture.</summary>
        /// <summary>One look at the water (world height at x, z) with the wet sand's allowance, so the sheet's front and the wet sand's agree.</summary>
        public void Refresh(System.Func<float, float, float> waterAt, float allowance, float now)
        {
            if (Film == null) return;
            Film.TrackArrivals = Plankton > 0f;
            Film.Update(waterAt, allowance, now, phase, Stride);
            Film.WriteRgba(now, rgba, WaterTint, FoamColour, phase, Stride);
            if (Plankton > 0f && GlowRenderer != null) RefreshGlow(now);   // the same phase as the sheet's write
            else if (GlowRenderer != null && GlowRenderer.enabled) GlowRenderer.enabled = false;
            phase = (phase + 1) % Stride;
            DrawVisibleRows();
            texture.SetPixelData(rgba, 0);
            texture.Apply(false, false);
        }

        void RefreshGlow(float now)
        {
            if (glowTexture == null)
            {
                glowBytes = new byte[TextureWidth * TextureHeight * 4];
                glowTexture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false, false)
                    { name = "ShoreGlow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                glowBlock = new MaterialPropertyBlock();
            }
            Film.WriteGlow(now, glowBytes, GlowColour, phase, Stride);
            glowTexture.SetPixelData(glowBytes, 0);
            glowTexture.Apply(false, false);
            GlowUploads++;
            GlowRenderer.GetPropertyBlock(glowBlock);
            glowBlock.SetTexture(EmissiveColorMap, glowTexture);
            glowBlock.SetColor(EmissiveColor, new Color(GlowNits * Plankton, GlowNits * Plankton, GlowNits * Plankton, 1f));
            GlowRenderer.SetPropertyBlock(glowBlock);
            GlowRenderer.enabled = true;
        }

        void DrawVisibleRows()
        {
            if (!Film.VisibleRows(out int first, out int last)) { meshRenderer.enabled = false; drawnFirst = drawnLast = -1; return; }
            meshRenderer.enabled = true;
            float half = (MaxZ - MinZ) / Film.Height * 0.5f;
            int j0 = Mathf.Clamp(Mathf.FloorToInt((Film.Z(first) - half - MinZ) / Cell) - 1, 0, cellsZ - 1);
            int j1 = Mathf.Clamp(Mathf.CeilToInt((Film.Z(last) + half - MinZ) / Cell) + 1, j0, cellsZ - 1);
            if (j0 == drawnFirst && j1 == drawnLast) return;
            drawnFirst = j0; drawnLast = j1;
            mesh.SetTriangles(triangles, j0 * cellsX * 6, (j1 - j0 + 1) * cellsX * 6, 0, false);
        }

        /// <summary>The band's mesh: the sand mesh's vertices from minZ to maxZ, raised by lift; UV 0..1 over the band (x across, z along).</summary>
        public static Mesh BuildMesh(float sandSize, float cell, float minZ, float maxZ, float lift)
        {
            int nx = Mathf.RoundToInt(sandSize / cell), nz = Mathf.RoundToInt((maxZ - minZ) / cell);
            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= nz; j++)
            {
                float z = minZ + j * cell;
                for (int i = 0; i <= nx; i++)
                {
                    float x = -sandSize * 0.5f + i * cell;
                    int k = j * (nx + 1) + i;
                    verts[k] = new Vector3(x, SandRelief.Height(x, z) + lift, z);
                    uvs[k] = new Vector2(i / (float)nx, j / (float)nz);
                }
            }
            var tris = new int[nx * nz * 6];
            int t = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            var mesh = new Mesh { name = "ShoreFilm" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
