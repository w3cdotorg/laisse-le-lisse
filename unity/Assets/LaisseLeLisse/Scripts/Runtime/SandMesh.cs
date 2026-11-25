using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A square grid mesh of the beach following <see cref="SandRelief"/>, with planar UV0 over the whole square.</summary>
    public static class SandMesh
    {
        public static Mesh Build(float size = 30f, float cell = 0.25f, float centreZ = SandRelief.WaterlineZ)
        {
            int n = Mathf.RoundToInt(size / cell);
            int verts = (n + 1) * (n + 1);
            var v = new Vector3[verts];
            var uv = new Vector2[verts];
            var normals = new Vector3[verts];
            const float eps = 0.05f;
            for (int j = 0; j <= n; j++)
            {
                float z = centreZ - size * 0.5f + j * cell;
                for (int i = 0; i <= n; i++)
                {
                    float x = -size * 0.5f + i * cell;
                    int k = j * (n + 1) + i;
                    v[k] = new Vector3(x, SandRelief.Height(x, z), z);
                    uv[k] = new Vector2(x / size + 0.5f, (z - centreZ) / size + 0.5f);
                    float dx = (SandRelief.Height(x + eps, z) - SandRelief.Height(x - eps, z)) / (2f * eps);
                    float dz = (SandRelief.Height(x, z + eps) - SandRelief.Height(x, z - eps)) / (2f * eps);
                    normals[k] = new Vector3(-dx, 1f, -dz).normalized;
                }
            }
            var tris = new int[n * n * 6];
            int t = 0;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            var mesh = new Mesh { name = "Sand", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = v; mesh.uv = uv; mesh.normals = normals; mesh.triangles = tris;
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }
    }
}
