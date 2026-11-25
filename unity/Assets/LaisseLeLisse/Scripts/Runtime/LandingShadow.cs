using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A small drawn shadow that lies where a thing on its way down will land (plan 22b): a flat quad, unlit and alpha blended, with a
    /// radial falloff map, faded in and out in <see cref="LandingShadowLogic.FadeSeconds"/>. Not the sun's shadow (which lies far off at
    /// sunset and is absent at night). The session says where (<see cref="Show"/>) and when it goes (<see cref="Hide"/>). Nothing runs while
    /// the renderer is off and nothing is shown. The alpha goes to the material through a property block: no material instance.
    /// </summary>
    public sealed class LandingShadow : MonoBehaviour
    {
        /// <summary>The quad (no collider, no shadows); its transform is what <see cref="Show"/> places.</summary>
        public Renderer Quad;

        static readonly int UnlitColor = Shader.PropertyToID("_UnlitColor");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        float written = -1f;

        /// <summary>The target: true from Show to Hide.</summary>
        public bool Shown { get; private set; }
        public float Alpha { get; private set; }

        /// <summary>Lies at that point (on the surface), lifted by <see cref="LandingShadowLogic.Lift"/>, yawed as <paramref name="flat"/>, the size of the thing.</summary>
        public void Show(Vector3 centreOnTheSurface, Quaternion flat, Vector3 thingSize)
        {
            Shown = true;
            if (Quad == null) return;
            var t = Quad.transform;
            t.SetPositionAndRotation(centreOnTheSurface + Vector3.up * LandingShadowLogic.Lift, Quaternion.Euler(0f, flat.eulerAngles.y, 0f));
            var size = LandingShadowLogic.Size(thingSize);
            var parentScale = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(size.x / Mathf.Max(1e-6f, parentScale.x), 1f, size.y / Mathf.Max(1e-6f, parentScale.z));
        }

        /// <summary>It fades out and the renderer goes off.</summary>
        public void Hide() => Shown = false;

        void Update()
        {
            if (!Shown && (Quad == null || !Quad.enabled)) return;
            Tick(Time.deltaTime);
        }

        /// <summary>Steps the alpha, writes it, and turns the renderer off at 0 (Update calls it; so do the tests).</summary>
        public void Tick(float dt)
        {
            Alpha = LandingShadowLogic.Step(Alpha, Shown, dt);
            if (Quad == null) return;
            if (Alpha <= 0f) { written = -1f; if (Quad.enabled) Quad.enabled = false; return; }
            if (!Quad.enabled) Quad.enabled = true;
            if (Mathf.Approximately(Alpha, written)) return;
            block ??= new MaterialPropertyBlock();
            Quad.GetPropertyBlock(block);
            var colour = new Color(0f, 0f, 0f, Alpha);
            block.SetColor(UnlitColor, colour);
            block.SetColor(BaseColor, colour);
            Quad.SetPropertyBlock(block);
            written = Alpha;
        }

        /// <summary>A 1 x 1 quad in the xz plane, facing up, centred on the origin.</summary>
        public static Mesh FlatQuad()
        {
            var mesh = new Mesh { name = "LandingShadowQuad" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The radial falloff map: white, alpha smoothstep(1, 0.2, r) from the centre to the rim (r = 1 at the edge's middle).</summary>
        public static Texture2D FalloffTexture(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "LandingShadowMap", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size - 0.5f) * 2f, dy = ((y + 0.5f) / size - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float u = Mathf.Clamp01((r - 1f) / (0.2f - 1f));   // smoothstep(1, 0.2, r)
                    float a = u * u * (3f - 2f * u);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}
