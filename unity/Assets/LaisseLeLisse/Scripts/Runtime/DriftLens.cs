using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The numbers that make a lens-shaped drift thing: a stick, a cuttlebone, a feather, a crab moult, a mermaid's purse.</summary>
    public struct LensParams
    {
        public float Length;       // metres, along x
        public float WidthRatio;   // width / length
        public float TopRatio;     // height of the top above the rim / length
        public float BottomRatio;  // depth of the underside below the rim / length
        public float Edge;         // thickness of the rim, metres
        public float Dome;         // the top's profile: y = h (1 - rho^Dome); the underside's is always 2. 0 or less counts as 2
        public float Squareness;   // 0 or 2: an ellipse; more: toward a rectangle (as ShellCap's)
        public float Taper;        // 0 to under 1: narrower toward -x (at 1 the -x end pinches to slivers)
        public float Horns;        // 0: none; else four corner horns, each stretching the outline there by this fraction of its local radius (at the horn's centre angle)
        public float Bow;          // sideways bend: z += Bow * Length * (1 - (x / halfLength)^2)
        public float Ridge;        // a raised line along x on both faces (a quill), height / length
    }

    /// <summary>
    /// A closed lens over an outline: a top and a convex underside, with a lip between. One grid, Segments + 1 columns
    /// (the last repeats the first: the UV seam) by (TopRings + 1) + (BottomRings + 1) rows: the top from its pole to
    /// the rim, then the underside from the rim to its pole. Wound as ShellCap's: up on the top, out on the lip, down
    /// underneath. Pure: the same params always give the same arrays.
    /// FROZEN with generator 300 (2026-11-12): a changed expression here changes every kept drift thing; a new look is a new generator version.
    /// </summary>
    public static class DriftLens
    {
        public const int Segments = 64, TopRings = 10, BottomRings = 6;

        const float HornAngle = 35f, HornWidth = 9f;   // degrees

        // The outline point at an angle (ShellCap's superellipse and taper, then the horns).
        static Vector2 Outline(LensParams p, float theta, float a, float b)
        {
            float cx = Mathf.Cos(theta), sz = Mathf.Sin(theta);
            float ox = a * cx, oz = b * sz;
            if (p.Squareness > 2f)
            {
                float e = 2f / p.Squareness;
                ox = a * Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), e);
                oz = b * Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), e);
            }
            // a <= 0 (a zero Length) has no end to taper: no 0 / 0
            if (p.Taper != 0f && a > 0f) oz *= 1f - p.Taper * (0.5f - 0.5f * ox / a);
            if (p.Horns > 0f)
            {
                float deg = theta * Mathf.Rad2Deg, bump = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float centre = (k & 1) == 0 ? HornAngle : -HornAngle;
                    if (k >= 2) centre += 180f;
                    float d = Mathf.Abs(Mathf.DeltaAngle(deg, centre)) / HornWidth;
                    bump += Mathf.Exp(-d * d);
                }
                float scale = 1f + p.Horns * bump;
                ox *= scale; oz *= scale;
            }
            return new Vector2(ox, oz);
        }

        public static FoundShape Build(LensParams p)
        {
            float dome = p.Dome > 0f ? p.Dome : 2f;   // a default struct must not give NaN
            float a = 0.5f * p.Length, b = a * p.WidthRatio;
            float topH = p.TopRatio * p.Length, bottomH = p.BottomRatio * p.Length;
            float ridgeH = p.Ridge * p.Length, ridgeW = 0.05f * b;

            int cols = Segments + 1, rows = (TopRings + 1) + (BottomRings + 1);
            var v = new Vector3[cols * rows];
            var uv = new Vector2[cols * rows];
            for (int r = 0; r < rows; r++)
            {
                bool top = r <= TopRings;
                int ring = top ? r : BottomRings - (r - (TopRings + 1));
                float rho = (float)ring / (top ? TopRings : BottomRings);
                float y = top ? 0.5f * p.Edge + topH * (1f - Mathf.Pow(rho, dome))
                              : -0.5f * p.Edge - bottomH * (1f - rho * rho);
                float lat = (top ? 0.5f : -0.5f) * Mathf.PI * (1f - rho);
                for (int i = 0; i < cols; i++)
                {
                    float theta = 2f * Mathf.PI * i / Segments;
                    Vector2 o = Outline(p, theta, a, b);
                    float x = o.x * rho, z = o.y * rho, yy = y;
                    if (ridgeH != 0f && ridgeW > 0f)   // a quill: the face rises along z = 0, most at the pole
                    {
                        float zr = z / ridgeW;
                        float rise = ridgeH * Mathf.Exp(-zr * zr) * (1f - rho * rho * rho * rho);
                        yy += top ? rise : -rise;
                    }
                    z += p.Bow * p.Length * (1f - (a > 0f ? x / a : 0f) * (a > 0f ? x / a : 0f));
                    v[r * cols + i] = new Vector3(x, yy, z);
                    uv[r * cols + i] = new Vector2((float)i / Segments, lat / Mathf.PI + 0.5f);
                }
            }

            // Wound (i, r) (i + 1, r) (i, r + 1), as ShellCap's. The triangle that would collapse on a pole is not emitted.
            var tris = new System.Collections.Generic.List<int>(6 * Segments * (rows - 1));
            for (int r = 0; r < rows - 1; r++)
            {
                for (int i = 0; i < Segments; i++)
                {
                    int a0 = r * cols + i, a1 = a0 + 1, b0 = a0 + cols, b1 = b0 + 1;
                    if (r != 0) { tris.Add(a0); tris.Add(a1); tris.Add(b0); }
                    if (r != rows - 2) { tris.Add(a1); tris.Add(b1); tris.Add(b0); }
                }
            }
            var triangles = tris.ToArray();
            var normals = ShellKernel.GridNormals(v, triangles, cols, rows);
            var shape = ShellKernel.Finish("Drift_Lens", v, normals, uv, triangles);
            shape.ShowsItsTop = true;
            return shape;
        }
    }
}
