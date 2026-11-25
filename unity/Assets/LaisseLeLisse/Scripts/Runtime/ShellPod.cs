using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The numbers that make a pod-shaped shell: a cowrie, a closed ovoid with a flattened, grooved underside.</summary>
    public struct PodParams
    {
        public float Length;        // metres, along x
        public float WidthRatio;    // width / length
        public float HeightRatio;   // height / length
        public float Flat;          // 0 off; the underside's height shrinks by this fraction
        public float Slit;          // 0 off; the groove along the underside's midline rises by this fraction of the flattened height
        public float SlitWidth;     // the groove's half-width, radians round the long axis; 0 or less: no groove
    }

    /// <summary>
    /// A closed ovoid on the long axis x, one grid: Segments + 1 columns round the axis (the last repeats the first: the
    /// UV seam) by Rings + 1 rows from one tip (a pole) to the other. The underside (y &lt; 0) is flattened and a groove
    /// runs along its midline: the cowrie's slit. Pure: the same (params, seed) always gives the same arrays.
    /// </summary>
    public static class ShellPod
    {
        public const int Segments = 48, Rings = 32;

        public static FoundShape Build(PodParams p, int seed)   // the seed is unused: the signature the other builders have
        {
            float a = 0.5f * p.Length, b = a * p.WidthRatio, h = a * p.HeightRatio;
            const float groove = 1.5f * Mathf.PI;   // the underside's midline, as an angle round the axis
            // No width, no groove, and no division by zero. The expression below is left as it was: moving it into a branch moved the cowrie's bytes (float contraction).
            bool grooved = p.SlitWidth > 0f;
            float slit = grooved ? p.Slit : 0f, slitWidth = grooved ? p.SlitWidth : 1f;

            int cols = Segments + 1, rows = Rings + 1;
            var v = new Vector3[cols * rows];
            var uv = new Vector2[cols * rows];
            for (int r = 0; r < rows; r++)
            {
                float lat = ((float)r / Rings - 0.5f) * Mathf.PI;
                bool pole = r == 0 || r == Rings;   // cos(PI / 2) is not quite 0: force it, so a pole is exactly one point (GridNormals welds on that)
                float x = a * Mathf.Sin(lat), s = pole ? 0f : Mathf.Cos(lat);
                for (int i = 0; i < cols; i++)
                {
                    float phi = 2f * Mathf.PI * i / Segments;
                    float uy = Mathf.Sin(phi), uz = Mathf.Cos(phi);
                    float y = h * s * uy, z = b * s * uz;
                    if (uy < 0f) y *= 1f - p.Flat;
                    float d = Mathf.Abs(phi - groove) / slitWidth;
                    y += slit * h * (1f - p.Flat) * s * Mathf.Exp(-d * d);
                    v[r * cols + i] = new Vector3(x, y, z);
                    uv[r * cols + i] = new Vector2((float)i / Segments, lat / Mathf.PI + 0.5f);
                }
            }

            // Wound (i, r) (i, r + 1) (i + 1, r): with phi turning y toward -z at the crest and r running along +x, this faces
            // outward. The triangle that would collapse on a pole is not emitted.
            var tris = new System.Collections.Generic.List<int>(6 * Segments * (rows - 1));
            for (int r = 0; r < rows - 1; r++)
            {
                for (int i = 0; i < Segments; i++)
                {
                    int a0 = r * cols + i, a1 = a0 + 1, b0 = a0 + cols, b1 = b0 + 1;
                    if (r != 0) { tris.Add(a0); tris.Add(b0); tris.Add(a1); }
                    if (r != rows - 2) { tris.Add(a1); tris.Add(b0); tris.Add(b1); }
                }
            }
            var triangles = tris.ToArray();
            var normals = ShellKernel.GridNormals(v, triangles, cols, rows);
            var shape = ShellKernel.Finish("Shell_Pod", v, normals, uv, triangles);
            shape.ShowsItsTop = true;   // held like the other shells, its back toward the eye: held like a pebble, a 2 cm cowrie vanished behind the thumb (by eye, 2026-11-11)
            return shape;
        }
    }
}
