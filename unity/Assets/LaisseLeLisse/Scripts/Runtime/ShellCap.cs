using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The numbers that make a cap-shaped shell: a limpet (a low cone) or one valve of a cockle (a dome whose apex sits near an edge).</summary>
    public struct CapParams
    {
        public float Length;         // metres, along x
        public float WidthRatio;     // width / length
        public float HeightRatio;    // height / length
        public Vector2 Apex;         // where the apex stands over the base, in half-lengths (x) and half-widths (z): (0, 0) the middle
        public float Dome;           // 1 a cone, 2 a dome: y = h (1 - rho^Dome)
        public int RimRibs;          // scallops of the rim, 0 for none
        public float RimRibDepth;    // their depth, fraction of the radius
        public float Thickness;      // metres
        public bool BowlUp;          // rests on its back, the inside showing
        public float Squareness;     // 0 off; a superellipse exponent, 2 the ellipse, 5 nearly a rectangle (a razor shell)
        public float Taper;          // 0 off, 0..1; the width shrinks toward -x by this fraction (a mussel's umbo)
        public float Ears;           // 0 off; the outline widens along x on the -z side by this fraction of a (a scallop's hinge)
        public float? RimPhase;      // where the scallops start round the rim; null draws it from the seed
    }

    /// <summary>
    /// A thin two-sided shell from a cone or a dome on an elliptical base. One grid, Segments + 1 columns (the last
    /// repeats the first: the UV seam) by (OuterRings + 1) + (InnerRings + 1) rows: the outer surface from its apex
    /// (a pole) to the rim, then the inner surface from the rim to its apex (the other pole). The lip is the strip
    /// between the two rim rows. Pure: the same (params, seed) always gives the same arrays.
    /// </summary>
    public static class ShellCap
    {
        public const int Segments = 96, OuterRings = 16, InnerRings = 10;

        // The rim point (x, z) at an angle, for one surface's radii. One function for both surfaces, so the lip keeps its thickness.
        static Vector2 RimPoint(CapParams p, float theta, float ra, float rb)
        {
            float cx = Mathf.Cos(theta), sz = Mathf.Sin(theta);
            float rimX = ra * cx, rimZ = rb * sz;
            if (p.Squareness > 0f)   // a superellipse: 2 is the ellipse, 5 nearly a rectangle (a razor shell)
            {
                float e = 2f / p.Squareness;
                rimX = ra * Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), e);
                rimZ = rb * Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), e);
            }
            if (p.Taper != 0f) rimZ *= 1f - p.Taper * (0.5f - 0.5f * rimX / ra);   // narrower toward -x: a mussel's umbo
            if (p.Ears > 0f)   // a scallop's hinge: the outline widens along x on the -z side
                rimX += p.Ears * ra * PebbleTextures.SmoothStep(0.55f, 0.8f, -sz) * Mathf.Clamp(4f * cx, -1f, 1f);
            return new Vector2(rimX, rimZ);
        }

        public static FoundShape Build(CapParams p, int seed)
        {
            // phase is the only draw: where the scallops start round the rim (unless the caller gives it: then nothing is drawn).
            float phase = p.RimPhase ?? (float)(new System.Random(PebbleKernel.MixSeed(seed)).NextDouble() * 2.0 * System.Math.PI);

            float a = 0.5f * p.Length, b = a * p.WidthRatio, h = p.Length * p.HeightRatio, t = p.Thickness;
            var apexXz = new Vector2(p.Apex.x * a, p.Apex.y * b);

            int cols = Segments + 1, rows = (OuterRings + 1) + (InnerRings + 1);
            var v = new Vector3[cols * rows];
            var uv = new Vector2[cols * rows];
            for (int r = 0; r < rows; r++)
            {
                bool outer = r <= OuterRings;
                int ring = outer ? r : InnerRings - (r - (OuterRings + 1));
                float rho = (float)ring / (outer ? OuterRings : InnerRings);
                float ra = outer ? a : a - t, rb = outer ? b : b - t, rh = outer ? h : h - t;
                float lat = (outer ? 0.5f : -0.5f) * Mathf.PI * (1f - rho);
                float y = rh * (1f - Mathf.Pow(rho, p.Dome));
                for (int i = 0; i < cols; i++)
                {
                    float theta = 2f * Mathf.PI * i / Segments;
                    Vector2 rim = RimPoint(p, theta, ra, rb);
                    float rimX = rim.x, rimZ = rim.y;
                    float k = rho;
                    if (outer && p.RimRibs > 0) k *= 1f + p.RimRibDepth * rho * Mathf.Cos(p.RimRibs * theta + phase);
                    v[r * cols + i] = new Vector3(apexXz.x + (rimX - apexXz.x) * k, y, apexXz.y + (rimZ - apexXz.y) * k);
                    uv[r * cols + i] = new Vector2((float)i / Segments, lat / Mathf.PI + 0.5f);
                }
            }

            // Every strip is wound (i, r) (i + 1, r) (i, r + 1): up and out on the outer surface, down on the lip, into
            // the cavity on the inner surface. The triangle that would collapse on a pole is not emitted.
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

            if (p.BowlUp)
            {
                // half a turn about x
                for (int i = 0; i < v.Length; i++)
                {
                    v[i] = new Vector3(v[i].x, -v[i].y, -v[i].z);
                    normals[i] = new Vector3(normals[i].x, -normals[i].y, -normals[i].z);
                }
            }
            var shape = ShellKernel.Finish("Shell_Cap", v, normals, uv, triangles);
            shape.ShowsItsTop = true;
            return shape;
        }
    }
}
