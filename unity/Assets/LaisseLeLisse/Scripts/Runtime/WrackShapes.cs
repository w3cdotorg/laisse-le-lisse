using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A cell of the wrack atlas: 4 by 4 cells; cell c is column c % 4, row c / 4, read from the bottom left.</summary>
    public static class WrackCells
    {
        public const int Grid = 4;
        public const int WeedOlive = 0, WeedBrown = 1, WeedBlack = 2, Wood = 3;   // cells 4 to 15 are unused (mid grey)
        public const float Inset = 0.125f;   // of a cell, each side: half a texel at mip 5, so the mips a strap samples from 1.6 m do not bleed a neighbour in

        /// <summary>u, v in 0..1 inside the cell, kept off its edge by Inset.</summary>
        public static Vector2 Uv(int cell, float u, float v)
        {
            float col = cell % Grid, row = cell / Grid;
            return new Vector2((col + Inset + u * (1f - 2f * Inset)) / Grid, (row + Inset + v * (1f - 2f * Inset)) / Grid);
        }

        public static int For(WrackKind kind, int variant)
        {
            switch (kind)
            {
                case WrackKind.Frond: return WeedOlive + Mathf.Clamp(variant, 0, 2);
                case WrackKind.Driftwood: return Wood;
                default: throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "no wrack cell for this kind");   // a stale kind (the old cuttlebone, feather...) is a mistake, not a frond
            }
        }
    }

    /// <summary>
    /// The shapes a wrack line is made of, appended as plain arrays into a MeshBuffer. Pure: the same (kind, length, seed,
    /// variant) always appends the same arrays. Flat things are single-sided strips (the material is double-sided).
    /// </summary>
    public static class WrackShapes
    {
        const float Deg = Mathf.PI / 180f;

        // Layout the tests read: the stick's rows.
        internal const int StickSides = 8, StickRings = 10;
        internal const int StickRows = StickRings + 4;   // pole, cap ring, the rings, cap ring, pole; StickSides + 1 vertices each

        /// <summary>Appends one piece, in its own space: lying on y = 0, its length along +x, centred on the origin in xz.</summary>
        public static void Append(MeshBuffer buffer, WrackKind kind, float length, int seed, int variant)
        {
            int v0 = buffer.Vertices.Count, t0 = buffer.Triangles.Count;
            var rng = new System.Random(seed);
            int cell = WrackCells.For(kind, variant);
            switch (kind)
            {
                case WrackKind.Frond: Frond(buffer, length, rng, seed, cell); RotateLongestAlongX(buffer, v0); break;
                case WrackKind.Driftwood: Driftwood(buffer, length, rng, cell); break;
                default: throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "no wrack shape for this kind");
            }
            Finish(buffer, v0, t0);
        }

        // ---- frond ----------------------------------------------------------------------------------------------

        const float FrondWidth = 0.028f, MidribRise = 0.0015f;   // at 0.012 a frond read as a twig from 1.6 m (by eye, 2026-11-12)
        internal const int FrondDepth = 3, BranchSteps = 3;

        static void Frond(MeshBuffer b, float length, System.Random rng, int seed, int cell)
        {
            Branch(b, rng, seed, cell, Vector2.zero, 0f, FrondWidth, 0.38f * length, 0, 0f);
        }

        static float EdgeHeight(Vector2 p, int seed) => 0.003f + 0.012f * Mathf.Abs(Noise3.Fbm(new Vector3(p.x * 40f, 0.37f, p.y * 40f), seed, 3));   // dried wrack curls: its edges stand off the sand

        // A branch: BranchSteps steps, a cross-section (edge, midrib, edge) at each. p is on the xz plane (x, z).
        // v keeps counting along the whole frond (a child goes on from where its parent ended).
        static void Branch(MeshBuffer b, System.Random rng, int seed, int cell, Vector2 p, float dir, float w, float len, int depth, float dist)
        {
            float step = len / BranchSteps;
            var s0 = new int[BranchSteps + 1]; var m = new int[BranchSteps + 1]; var s1 = new int[BranchSteps + 1];
            var edgeA = new float[BranchSteps + 1]; var edgeC = new float[BranchSteps + 1];
            var centre = new Vector2[BranchSteps + 1]; var midY = new float[BranchSteps + 1]; var sideAt = new Vector2[BranchSteps + 1];
            for (int k = 0; k <= BranchSteps; k++)
            {
                if (k > 0)
                {
                    dir += PebbleKernel.Lerp(-20f, 20f, rng) * Deg;
                    p += new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * step;
                }
                var side = new Vector2(-Mathf.Sin(dir), Mathf.Cos(dir));
                Vector2 pa = p + side * (0.5f * w), pc = p - side * (0.5f * w);
                float ya = EdgeHeight(pa, seed), yc = EdgeHeight(pc, seed), ym = 0.5f * (ya + yc) + MidribRise;
                float v = Mathf.PingPong((dist + k * step) / 0.06f, 1f);
                s0[k] = b.Add(new Vector3(pa.x, ya, pa.y), Vector3.up, WrackCells.Uv(cell, 0f, v));
                m[k] = b.Add(new Vector3(p.x, ym, p.y), Vector3.up, WrackCells.Uv(cell, 0.5f, v));
                s1[k] = b.Add(new Vector3(pc.x, yc, pc.y), Vector3.up, WrackCells.Uv(cell, 1f, v));
                centre[k] = p; midY[k] = ym; sideAt[k] = side; edgeA[k] = ya; edgeC[k] = yc;
            }
            for (int k = 0; k < BranchSteps; k++)
            {
                Quad(b, s0[k], s0[k + 1], m[k], m[k + 1]);
                Quad(b, m[k], m[k + 1], s1[k], s1[k + 1]);
            }

            if (depth >= 2 && rng.NextDouble() < 0.35)   // a pair of bladders at the branch's middle
            {
                int mid = BranchSteps / 2;
                float vm = Mathf.PingPong((dist + mid * step) / 0.06f, 1f);
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    var c = centre[mid] + sideAt[mid] * (sgn * 0.25f * w);
                    // The strap's surface a quarter width off the midrib: halfway to that side's edge (pa is on +side).
                    float surface = 0.5f * (midY[mid] + (sgn > 0 ? edgeA[mid] : edgeC[mid]));
                    Dome(b, new Vector3(c.x, surface - 0.0007f, c.y), cell, vm);
                }
            }

            if (depth == FrondDepth)
            {
                // The rounded tip: one vertex ahead of the last cross-section, raised a little.
                var fwd = new Vector2(Mathf.Cos(dir), Mathf.Sin(dir));
                var tp = centre[BranchSteps] + fwd * (0.5f * w);
                float vt = Mathf.PingPong((dist + len + 0.5f * w) / 0.06f, 1f);
                int tip = b.Add(new Vector3(tp.x, midY[BranchSteps] + PebbleKernel.Lerp(0f, 0.008f, rng), tp.y), Vector3.up, WrackCells.Uv(cell, 0.5f, vt));
                TriUp(b, s0[BranchSteps], tip, m[BranchSteps]);
                TriUp(b, m[BranchSteps], tip, s1[BranchSteps]);
                return;
            }
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                float turn = sgn * PebbleKernel.Lerp(22f, 42f, rng) * Deg;
                Branch(b, rng, seed, cell, centre[BranchSteps], dir + turn, w * 0.85f, len * 0.75f, depth + 1, dist + len);
            }
        }

        // A 6-sided cone-like bump: radius 0.0035, height 0.003.
        static void Dome(MeshBuffer b, Vector3 baseCentre, int cell, float v)
        {
            const int sides = 6; const float r = 0.0035f, h = 0.003f;
            int apex = b.Add(baseCentre + new Vector3(0f, h, 0f), Vector3.up, WrackCells.Uv(cell, 0.5f, v));
            var ring = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides;
                ring[i] = b.Add(baseCentre + new Vector3(r * Mathf.Cos(a), 0f, r * Mathf.Sin(a)), Vector3.up,
                    WrackCells.Uv(cell, 0.5f + 0.2f * Mathf.Cos(a), Mathf.Clamp01(v + 0.1f * Mathf.Sin(a))));
            }
            for (int i = 0; i < sides; i++) TriUp(b, apex, ring[i], ring[(i + 1) % sides]);
        }

        // The frond's longest extent along +x: the angle (every 5 degrees) that makes x widest.
        static void RotateLongestAlongX(MeshBuffer b, int v0)
        {
            float best = -1f, bestA = 0f;
            for (int d = 0; d < 180; d += 5)
            {
                float a = d * Deg, c = Mathf.Cos(a), s = Mathf.Sin(a), lo = float.MaxValue, hi = -float.MaxValue;
                for (int i = v0; i < b.Vertices.Count; i++)
                {
                    var p = b.Vertices[i];
                    float x = p.x * c - p.z * s;
                    lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                }
                if (hi - lo > best) { best = hi - lo; bestA = a; }
            }
            float ca = Mathf.Cos(bestA), sa = Mathf.Sin(bestA);
            for (int i = v0; i < b.Vertices.Count; i++)
            {
                var p = b.Vertices[i];
                b.Vertices[i] = new Vector3(p.x * ca - p.z * sa, p.y, p.x * sa + p.z * ca);
            }
        }

        // ---- driftwood ------------------------------------------------------------------------------------------

        static void Driftwood(MeshBuffer b, float length, System.Random rng, int cell)
        {
            const int sides = StickSides, rings = StickRings;
            float R = PebbleKernel.Lerp(0.008f, 0.018f, rng);
            float bow = PebbleKernel.Lerp(-0.06f, 0.06f, rng) * length;
            float r0 = 0.7f * R;   // the end rings' radius: the caps add this much beyond them, so the stick is `length` in all
            float x0 = -0.5f * length + r0, span = Mathf.Max(0f, length - 2f * r0);   // a stick under about 0.025 m would turn inside out with a negative span
            // Rows: pole, cap ring, 10 rings, cap ring, pole.
            int rows = rings + 4;
            var rx = new float[rows]; var rr = new float[rows]; var rz = new float[rows];
            const float k45 = 0.70710678f;
            rx[0] = x0 - r0; rr[0] = 0f;
            rx[1] = x0 - k45 * r0; rr[1] = k45 * r0;
            for (int j = 0; j < rings; j++)
            {
                float t = (float)j / (rings - 1);
                float sn = Mathf.Sin(Mathf.PI * t);
                rx[j + 2] = x0 + t * span; rr[j + 2] = R * (0.7f + 0.3f * sn); rz[j + 2] = bow * sn;
            }
            rx[rows - 2] = x0 + span + k45 * r0; rr[rows - 2] = k45 * r0;
            rx[rows - 1] = x0 + span + r0; rr[rows - 1] = 0f;
            var pos = new Vector3[(sides + 1) * rows]; var uv = new Vector2[pos.Length];
            for (int r = 0; r < rows; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float phi = 2f * Mathf.PI * (i % sides) / sides;   // the seam column repeats the first exactly
                    pos[r * (sides + 1) + i] = new Vector3(rx[r], rr[r] * Mathf.Sin(phi), rz[r] + rr[r] * Mathf.Cos(phi));
                    uv[r * (sides + 1) + i] = WrackCells.Uv(cell, (float)i / sides, (float)r / (rows - 1));
                }
            Grid(b, pos, uv, sides + 1, rows);
        }

        // ---- shared ---------------------------------------------------------------------------------------------

        // One grid, cols x rows, wound like ShellPod's: (i, r) (i, r + 1) (i + 1, r). With phi turning y toward -z at the
        // crest and r running along +x this faces outward. Rows 0 and rows - 1 are poles.
        static void Grid(MeshBuffer b, Vector3[] pos, Vector2[] uv, int cols, int rows)
        {
            int start = b.Vertices.Count;
            for (int i = 0; i < pos.Length; i++) b.Add(pos[i], Vector3.up, uv[i]);
            for (int r = 0; r < rows - 1; r++)
                for (int i = 0; i < cols - 1; i++)
                {
                    int a0 = start + r * cols + i, a1 = a0 + 1, b0 = a0 + cols, b1 = b0 + 1;
                    if (r != 0) b.Triangle(a0, b0, a1);
                    if (r != rows - 2) b.Triangle(a1, b0, b1);
                }
        }

        // A flat quad (p0, p1 along; q0, q1 along on the other side), both triangles facing up.
        static void Quad(MeshBuffer b, int p0, int p1, int q0, int q1)
        {
            TriUp(b, p0, p1, q0);
            TriUp(b, q0, p1, q1);
        }

        // A triangle facing +y: wound the other way if the given order faces down. A sliver is dropped.
        static void TriUp(MeshBuffer b, int a, int c, int d)
        {
            Vector3 pa = b.Vertices[a], pc = b.Vertices[c], pd = b.Vertices[d];
            var n = Vector3.Cross(pc - pa, pd - pa);
            if (n.sqrMagnitude < 1e-16f) return;
            if (n.y >= 0f) b.Triangle(a, c, d); else b.Triangle(a, d, c);
        }

        // Centres what this piece added on its bounds in xz, lays it on y = 0, and smooths its normals (area-weighted, over
        // vertices at the same position, so a seam or a pole is smooth). Touches only what the piece added.
        static void Finish(MeshBuffer b, int v0, int t0)
        {
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue), max = -min;
            for (int i = v0; i < b.Vertices.Count; i++) { min = Vector3.Min(min, b.Vertices[i]); max = Vector3.Max(max, b.Vertices[i]); }
            var shift = new Vector3(-0.5f * (min.x + max.x), -min.y, -0.5f * (min.z + max.z));
            for (int i = v0; i < b.Vertices.Count; i++) b.Vertices[i] += shift;

            var sums = new Dictionary<(int, int, int), Vector3>();
            for (int t = t0; t < b.Triangles.Count; t += 3)
            {
                int ia = b.Triangles[t], ib = b.Triangles[t + 1], ic = b.Triangles[t + 2];
                var n = Vector3.Cross(b.Vertices[ib] - b.Vertices[ia], b.Vertices[ic] - b.Vertices[ia]);   // twice the area, along the normal
                Accumulate(sums, b.Vertices[ia], n);
                Accumulate(sums, b.Vertices[ib], n);
                Accumulate(sums, b.Vertices[ic], n);
            }
            for (int i = v0; i < b.Vertices.Count; i++)
            {
                sums.TryGetValue(Key(b.Vertices[i]), out var s);
                // Not Vector3.normalized: it returns zero under 1e-5, and a millimetre-scale piece's areas are smaller than that.
                float len2 = s.sqrMagnitude;
                b.Normals[i] = len2 > 1e-30f ? s / Mathf.Sqrt(len2) : Vector3.up;
            }
        }

        static void Accumulate(Dictionary<(int, int, int), Vector3> sums, Vector3 at, Vector3 n)
        {
            var key = Key(at);
            sums.TryGetValue(key, out var s);
            sums[key] = s + n;
        }

        // +0f turns a negative zero into a zero: the same point must give the same key.
        static (int, int, int) Key(Vector3 p) => (System.BitConverter.SingleToInt32Bits(p.x + 0f), System.BitConverter.SingleToInt32Bits(p.y + 0f), System.BitConverter.SingleToInt32Bits(p.z + 0f));
    }
}
