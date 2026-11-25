using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A tumbled shard of sea glass: a thin closed solid lying flat (thin along y). Its outline is a polygon of a few
    /// corners with jittered angles and radii, rounded by smoothing; the top and bottom sheets are joined by a rounded
    /// rim (tumbled: no sharp edge); the whole is bent about the long axis like a bottle's side when the curve radius is
    /// above zero. One grid, Segments + 1 columns (the last repeats the first: the UV seam) by Rows rows: the top sheet
    /// from its centre to just inside the rim, the rim over its half circle, then the bottom sheet back to its centre.
    /// Wound as the drift lens is: up on the top, out on the rim, down underneath. Pure (plain arrays, no Unity object):
    /// runs on any thread.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public static class GlassShard
    {
        public const int Segments = 64;
        public const int SheetRings = 6, RimRows = 7;
        public const int Rows = SheetRings + RimRows + SheetRings;

        // Smoothing passes over the outline's radii: the more, the rounder the corners (first values, by eye later).
        const int BasePasses = 2;
        const float PassesPerRound = 12f;
        // How far a corner's angle strays from its even place, in sectors. Under 0.5 the corners keep their order; at 0.35 a triangle's
        // biggest gap passed 170 degrees in a quarter of the seeds (the origin then lies nearly outside the polygon: a notch).
        const float AngleJitter = 0.15f;

        /// <summary>
        /// Pure. A thin closed solid lying flat (thin along y): a rounded outline of <paramref name="corners"/> corners
        /// (3 or more), a wall of <paramref name="thickness"/>, bent like a bottle's side when <paramref name="curveRadius"/> is above zero
        /// (convex face up; the bend is about the x axis, along the long side). The box is <paramref name="longest"/> long (x) and
        /// <paramref name="longest"/> * <paramref name="aspect"/> wide (z) before the bend.
        /// </summary>
        public static FoundShape Build(string name, float longest, float aspect, int corners, float cornerRound, float thickness, float curveRadius, int outlineSeed)
        {
            corners = Mathf.Max(3, corners);
            float h = 0.5f * Mathf.Max(thickness, 0f);

            // The outline's radius at each column, from a polygon seen from its own origin.
            var r = RawOutline(corners, outlineSeed, out float phase);
            int passes = BasePasses + Mathf.RoundToInt(Mathf.Clamp01(cornerRound) * PassesPerRound);
            var tmp = new float[Segments];
            for (int p = 0; p < passes; p++)
            {
                for (int i = 0; i < Segments; i++)
                    tmp[i] = 0.25f * r[(i + Segments - 1) % Segments] + 0.5f * r[i] + 0.25f * r[(i + 1) % Segments];
                System.Array.Copy(tmp, r, Segments);
            }

            // Scale the outline's box to longest x longest * aspect (the pole stays where the polygon's origin is).
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            var ox = new float[Segments]; var oz = new float[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float theta = phase + 2f * Mathf.PI * i / Segments;
                ox[i] = r[i] * Mathf.Cos(theta); oz[i] = r[i] * Mathf.Sin(theta);
                minX = Mathf.Min(minX, ox[i]); maxX = Mathf.Max(maxX, ox[i]);
                minZ = Mathf.Min(minZ, oz[i]); maxZ = Mathf.Max(maxZ, oz[i]);
            }
            float sx = longest / Mathf.Max(maxX - minX, 1e-6f), sz = longest * aspect / Mathf.Max(maxZ - minZ, 1e-6f);
            float midX = 0.5f * (minX + maxX), midZ = 0.5f * (minZ + maxZ);
            var centre = new Vector2(-sx * midX, -sz * midZ);   // where the pole lies, relative to the box's middle

            var dir = new Vector2[Segments];   // outward, in the scaled plane
            var len = new float[Segments];     // pole to outline
            for (int i = 0; i < Segments; i++)
            {
                var w = new Vector2(sx * ox[i] - sx * midX, sz * oz[i] - sz * midZ) - centre;
                len[i] = w.magnitude;
                dir[i] = len[i] > 1e-9f ? w / len[i] : Vector2.right;
            }

            int cols = Segments + 1;
            var v = new Vector3[cols * Rows];
            var uv = new Vector2[cols * Rows];
            float rimLat = GlassTextures.RimLatitude;   // the rim band's latitude on the virtual sphere: just either side of the equator
            for (int row = 0; row < Rows; row++)
            {
                float f = 1f, y, lat, alpha = 0f;   // f: how far out a sheet ring is (0..1 of the inset outline)
                bool onRim = row >= SheetRings && row < SheetRings + RimRows;
                if (row < SheetRings) { f = (float)row / SheetRings; y = h; lat = 0.5f * Mathf.PI - (0.5f * Mathf.PI - rimLat) * f; }   // the face runs from the pole to the rim's latitude at f = 1 (the rim's first row): one latitude for one radius, so no ring of the face smears a single row of texels (by eye, 2026-11-18: streaks toward the edge)
                else if (onRim)
                {
                    alpha = 0.5f * Mathf.PI * (1f - 2f * (row - SheetRings) / (RimRows - 1));   // from the top over the edge to the underside
                    y = h * Mathf.Sin(alpha); lat = rimLat * Mathf.Sin(alpha);
                }
                else
                {
                    f = (float)(Rows - 1 - row) / SheetRings;   // back toward the pole, the last row
                    y = -h; lat = -(0.5f * Mathf.PI - (0.5f * Mathf.PI - rimLat) * f);
                }
                for (int i = 0; i < cols; i++)
                {
                    int c = i % Segments;   // the seam column is column 0's own numbers, bit for bit
                    float inset = Mathf.Max(len[c] - h, 0f);
                    Vector2 p = onRim ? centre + dir[c] * (inset + h * Mathf.Cos(alpha)) : centre + dir[c] * (inset * f);
                    float x = p.x, z = p.y, yy = y;
                    if (curveRadius > 0f)
                    {
                        float phi = Mathf.Clamp(z / curveRadius, -0.5f * Mathf.PI, 0.5f * Mathf.PI);
                        z = curveRadius * Mathf.Sin(phi);
                        yy -= curveRadius * (1f - Mathf.Cos(phi));
                    }
                    v[row * cols + i] = new Vector3(x, yy, z);
                    uv[row * cols + i] = new Vector2((float)i / Segments, lat / Mathf.PI + 0.5f);
                }
            }

            // Wound (i, r) (i + 1, r) (i, r + 1). The triangle that would collapse on a pole is not emitted.
            var tris = new System.Collections.Generic.List<int>(6 * Segments * (Rows - 1));
            for (int row = 0; row < Rows - 1; row++)
            {
                for (int i = 0; i < Segments; i++)
                {
                    int a0 = row * cols + i, a1 = a0 + 1, b0 = a0 + cols, b1 = b0 + 1;
                    if (row != 0) { tris.Add(a0); tris.Add(a1); tris.Add(b0); }
                    if (row != Rows - 2) { tris.Add(a1); tris.Add(b1); tris.Add(b0); }
                }
            }
            var triangles = tris.ToArray();
            var normals = ShellKernel.GridNormals(v, triangles, cols, Rows);
            var shape = ShellKernel.Finish(name, v, normals, uv, triangles);
            shape.ShowsItsTop = true;
            return shape;
        }


        /// <summary>
        /// The polygon outline's radius at each of the Segments columns, before any smoothing: a polygon of
        /// <paramref name="corners"/> corners (angles and radii jittered from the seed), seen from its origin.
        /// Column i looks along angle phase + 2 PI i / Segments.
        /// </summary>
        internal static float[] RawOutline(int corners, int outlineSeed, out float phase)
        {
            var rng = new System.Random(outlineSeed);
            var angle = new float[corners + 1];
            var radius = new float[corners + 1];
            phase = (float)rng.NextDouble() * 2f * Mathf.PI;
            for (int k = 0; k < corners; k++)
            {
                angle[k] = phase + 2f * Mathf.PI * (k + AngleJitter * (2f * (float)rng.NextDouble() - 1f)) / corners;
                radius[k] = 0.78f + 0.22f * (float)rng.NextDouble();
            }
            angle[corners] = angle[0] + 2f * Mathf.PI; radius[corners] = radius[0];

            var r = new float[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float theta = phase + 2f * Mathf.PI * i / Segments;
                // Corner 0 is not at phase (its angle is jittered): wrap into [angle[0], angle[0] + 2 PI), so the columns on either side of
                // phase find the closing edge (last corner to corner 0), not edge 0 to 1 or the last edge extended past corner 0.
                if (theta < angle[0]) theta += 2f * Mathf.PI;
                else if (theta >= angle[corners]) theta -= 2f * Mathf.PI;   // corner 0 before phase: the last columns lie past the closing edge's end
                int k = 0;
                while (k < corners - 1 && theta >= angle[k + 1]) k++;
                r[i] = PolygonRadius(theta, angle[k], radius[k], angle[k + 1], radius[k + 1]);
            }
            return r;
        }

        // The distance from the origin to the edge between two polygon corners, along the ray at theta.
        static float PolygonRadius(float theta, float a0, float r0, float a1, float r1)
        {
            var p0 = new Vector2(r0 * Mathf.Cos(a0), r0 * Mathf.Sin(a0));
            var p1 = new Vector2(r1 * Mathf.Cos(a1), r1 * Mathf.Sin(a1));
            var d = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
            var e = p1 - p0;
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-6f) return Mathf.Max(r0, r1);
            float t = (p0.x * e.y - p0.y * e.x) / den;
            return t > 0f ? t : Mathf.Max(r0, r1);
        }
    }
}
