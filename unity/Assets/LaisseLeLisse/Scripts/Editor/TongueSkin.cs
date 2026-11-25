using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>
    /// The skin of the tongue as three maps (colour, tangent-space normal, HDRP mask), made from arrays only. UV: u around the cross-section
    /// (0 = right edge, 0.25 = midline of the top, 0.5 = left edge, 0.75 = midline of the underside), v along (0 = root, 1 = tip).
    /// Same size and seed, same bytes. Taste values: by eye, 2026-11-24.
    /// </summary>
    public static class TongueSkin
    {
        /// <summary>A fungiform papilla: its centre in uv and its radius in metres.</summary>
        public struct Papilla { public Vector2 Uv; public float Radius; }

        public const float NormalGain = 6f;                                            // by eye, 2026-11-24
        const float L = TongueShape.Length;
        const float AcrossK = 4.4f;                                                    // metres across per unit of u: half of u spans 2.2 * halfWidth
        const float MinHalfWidth = 0.005f;
        const float SeamHalf = 0.015f;                                                 // the top/underside blend spans 0.03 of u
        const float PileCell = 0.0003f, PileColour = 0.04f, PileHeight = 0.00004f;
        const float DomeHeight = 0.00015f, VeinHeight = 0.0001f;
        const float RetryMetres = 0.0025f;
        const float PapillaMaxD = 0.10f, MinSpacing = 0.0012f, MinRadius = 0.0004f, MaxRadius = 0.0006f, DensityMax = 30f;

        static readonly Color Pink = new Color(0.80f, 0.43f, 0.46f), Red = new Color(0.76f, 0.28f, 0.31f), Coat = new Color(0.84f, 0.66f, 0.64f);
        static readonly Color Deep = new Color(0.70f, 0.27f, 0.34f), Vein = new Color(0.44f, 0.33f, 0.56f), PapillaColour = new Color(0.74f, 0.20f, 0.24f);

        static float Hw(float d) { return Mathf.Max(TongueShape.HalfWidthAt(d), MinHalfWidth); }

        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>1 on the top, 0 on the underside, smooth over 0.03 of u around u = 0.5 and around the wrap.</summary>
        public static float TopWeight(float u)
        {
            u -= Mathf.Floor(u);
            float s = u <= 0.5f ? Mathf.Min(u, 0.5f - u) : -Mathf.Min(u - 0.5f, 1f - u);
            return Smooth(-SeamHalf, SeamHalf, s);
        }

        /// <summary>The groove down the midline of the top: 0..1, from d = 0.018 (full at 0.036).</summary>
        static float Groove(float u, float d)
        {
            float a = Mathf.Min(1f, Mathf.Abs(u - 0.25f) / 0.25f);
            return Mathf.Exp(-a * a / (2f * 0.04f * 0.04f)) * Smooth(0.018f, 0.036f, d);
        }

        /// <summary>The two veins of the underside, 0..1: soft bands of half-width 0.0012 m that waver by 0.0015 m (mirrored), from d = 0.02.</summary>
        static float VeinWeight(float u, float d)
        {
            float k = AcrossK * Hw(d);
            float x = (u - 0.75f) * k, c = 0.0875f * k;
            float wav = 0.0015f * Mathf.Sin(2f * Mathf.PI * d / 0.03f);
            float wr = 1f - Smooth(0f, 0.0012f, Mathf.Abs(x - (c + wav)));
            float wl = 1f - Smooth(0f, 0.0012f, Mathf.Abs(x + (c + wav)));
            return Mathf.Max(wr, wl) * Smooth(0.02f, 0.03f, d);
        }

        static Color TopColor(float u, float d)
        {
            float a = Mathf.Min(1f, Mathf.Abs(u - 0.25f) / 0.25f);
            float redness = Mathf.Max(Smooth(0.55f, 1f, a), 1f - Smooth(0.004f, 0.022f, d));
            float coat = (1f - redness) * Smooth(0.02f, 0.06f, d) * (1f - a * a) * 0.55f;
            Color c = Color.Lerp(Color.Lerp(Pink, Coat, coat), Red, redness * 0.85f);
            float dark = 1f - 0.06f * Groove(u, d);
            return new Color(c.r * dark, c.g * dark, c.b * dark, 1f);
        }

        static Color UnderColor(float u, float d) { return Color.Lerp(Deep, Vein, 0.6f * VeinWeight(u, d)); }

        /// <summary>The smooth colour field (sRGB values as written), no papillae, no pile.</summary>
        public static Color ColorAt(float u, float v)
        {
            u -= Mathf.Floor(u);
            float d = (1f - Mathf.Clamp01(v)) * L, t = TopWeight(u);
            if (t >= 1f) return TopColor(u, d);
            if (t <= 0f) return UnderColor(u, d);
            return Color.Lerp(UnderColor(u, d), TopColor(u, d), t);
        }

        /// <summary>The smooth smoothness field: top 0.45 rising to 0.75 at the edges and the tip, underside 0.85.</summary>
        public static float SmoothnessAt(float u, float v)
        {
            u -= Mathf.Floor(u);
            float d = (1f - Mathf.Clamp01(v)) * L, t = TopWeight(u);
            float a = Mathf.Min(1f, Mathf.Abs(u - 0.25f) / 0.25f);
            float edge = Mathf.Max(Smooth(0.5f, 1f, a), 1f - Smooth(0.004f, 0.022f, d));
            return Mathf.Lerp(0.85f, Mathf.Lerp(0.45f, 0.75f, edge), t);
        }

        // ---- fungiform papillae ----

        /// <summary>Distance in metres on the surface between two uv points of the top (the along and across metrics at their mean v).</summary>
        public static float SurfaceMetres(Vector2 a, Vector2 b)
        {
            float hw = Hw((1f - (a.y + b.y) * 0.5f) * L);
            float dx = (a.x - b.x) * AcrossK * hw, dy = (a.y - b.y) * L;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Papillae per cm2 of surface at (u, v) of the top: 30 on the tip easing to 6, at least 20 on the edges, none past d = 0.10.</summary>
        static float Density(float u, float v)
        {
            float d = (1f - v) * L;
            if (d > PapillaMaxD) return 0f;
            float a = Mathf.Min(1f, Mathf.Abs(u - 0.25f) / 0.25f);
            float dens = 6f + 24f * (1f - Smooth(0.015f, 0.04f, d));
            if (a >= 0.7f) dens = Mathf.Max(dens, 20f);
            return dens;
        }

        /// <summary>Seeded rejection sampling to the density, with the minimum spacing kept by a grid of buckets (a candidate is retried up to 40 times).</summary>
        public static List<Papilla> Papillae(int seed)
        {
            var rng = new System.Random(seed);
            var list = new List<Papilla>();
            float vMin = 1f - PapillaMaxD / L;
            const int GU = 9, GV = 90;                                                 // bucket 0.0556 of u (>= 0.0012 m at the narrowest) and 0.0111 of v (>= 0.0012 m)
            var buckets = new List<int>[GU * GV];

            double total = 0;                                                          // the expected count: the density integrated over the surface
            const int NU = 200, NV = 200;
            for (int j = 0; j < NV; j++)
            {
                float v = vMin + (j + 0.5f) / NV * (1f - vMin);
                float dA = (0.5f / NU) * AcrossK * Hw((1f - v) * L) * ((1f - vMin) / NV * L);
                for (int i = 0; i < NU; i++) total += Density((i + 0.5f) / NU * 0.5f, v) * 1e4 * dA;
            }
            int target = Mathf.RoundToInt((float)total);

            for (int n = 0; n < target; n++)
            {
                Vector2 home = Vector2.zero;
                bool got = false;
                for (int guard = 0; guard < 100000 && !got; guard++)                   // density-weighted position: the area element is proportional to the half width
                {
                    float u = (float)(rng.NextDouble() * 0.5), v = vMin + (float)(rng.NextDouble() * (1f - vMin));
                    float w = Density(u, v) * Mathf.Min(Hw((1f - v) * L), 0.025f) / (DensityMax * 0.025f);
                    if (rng.NextDouble() < w) { home = new Vector2(u, v); got = true; }
                }
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    // A place too near another is tried again close by (within 2.5 mm), not anywhere: drawn anew over the whole
                    // tongue, the crowded tip's rejects landed in the middle (22.9 per cm2 against 8.7 for 30 and 6 asked, 2026-11-24).
                    Vector2 uv = home;
                    if (attempt > 0)
                    {
                        float hw = Mathf.Max(Hw((1f - home.y) * L), 0.005f);
                        uv.x += (float)(rng.NextDouble() * 2.0 - 1.0) * RetryMetres / (AcrossK * hw);
                        uv.y += (float)(rng.NextDouble() * 2.0 - 1.0) * RetryMetres / L;
                        if (uv.x < 0f || uv.x >= 0.5f || uv.y < vMin || uv.y >= 1f) continue;
                    }
                    float radius = MinRadius + (float)rng.NextDouble() * (MaxRadius - MinRadius);
                    if (!got) break;
                    int bu = Mathf.Min(GU - 1, (int)(uv.x / 0.5f * GU)), bv = Mathf.Min(GV - 1, (int)(uv.y * GV));
                    bool clear = true;
                    for (int dv = -1; dv <= 1 && clear; dv++)
                        for (int du = -1; du <= 1 && clear; du++)
                        {
                            int x = bu + du, y = bv + dv;
                            if (x < 0 || x >= GU || y < 0 || y >= GV) continue;
                            var cell = buckets[y * GU + x];
                            if (cell == null) continue;
                            for (int k = 0; k < cell.Count; k++)
                                if (SurfaceMetres(uv, list[cell[k]].Uv) < MinSpacing) { clear = false; break; }
                        }
                    if (!clear) continue;
                    int bi = bv * GU + bu;
                    if (buckets[bi] == null) buckets[bi] = new List<int>();
                    buckets[bi].Add(list.Count);
                    list.Add(new Papilla { Uv = uv, Radius = radius });
                    break;
                }
            }
            return list;
        }

        // ---- noise ----

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        /// <summary>Value noise, 0..1, one lattice cell per unit.</summary>
        static float ValueNoise(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
            float b = Mathf.Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        /// <summary>The pile, -1..1, with cells of 0.0003 m on the surface. u is taken continuous across the wrap (the top is around 0.25).</summary>
        static float Pile(float u, float v, float hw, int seed)
        {
            float uc = u > 0.75f ? u - 1f : u;
            return ValueNoise((uc - 0.25f) * AcrossK * hw / PileCell, v * L / PileCell, seed) * 2f - 1f;
        }

        static byte B(float x) { return (byte)Mathf.RoundToInt(Mathf.Clamp01(x) * 255f); }

        // ---- the maps ----

        public static void Generate(int size, int seed, out Color32[] color, out Color32[] normal, out Color32[] mask)
        {
            int n = size * size;
            color = new Color32[n]; normal = new Color32[n]; mask = new Color32[n];
            float pxAlong = L / size;
            var hwRow = new float[size];
            for (int y = 0; y < size; y++) hwRow[y] = Hw((1f - (y + 0.5f) / size) * L);

            // q = distance to the nearest papilla centre over its radius (1 = none)
            var papQ = new float[n];
            for (int i = 0; i < n; i++) papQ[i] = 1f;
            var papillae = Papillae(seed);
            for (int p = 0; p < papillae.Count; p++)
            {
                var pap = papillae[p];
                float hwP = Hw((1f - pap.Uv.y) * L);
                int halfX = Mathf.CeilToInt(1.3f * pap.Radius / (AcrossK * hwP / size)) + 1, halfY = Mathf.CeilToInt(1.3f * pap.Radius / pxAlong) + 1;
                int cx = Mathf.FloorToInt(pap.Uv.x * size), cy = Mathf.FloorToInt(pap.Uv.y * size);
                for (int dy = -halfY; dy <= halfY; dy++)
                {
                    int y = cy + dy;
                    if (y < 0 || y >= size) continue;
                    float v = (y + 0.5f) / size;
                    for (int dx = -halfX; dx <= halfX; dx++)
                    {
                        int xu = cx + dx;
                        float u = (xu + 0.5f) / size;
                        int x = ((xu % size) + size) % size;
                        float mx = (u - pap.Uv.x) * AcrossK * hwRow[y], my = (v - pap.Uv.y) * L;
                        float q = Mathf.Sqrt(mx * mx + my * my) / pap.Radius;
                        if (q < papQ[y * size + x]) papQ[y * size + x] = q;
                    }
                }
            }

            var height = new float[n];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size, d = (1f - v) * L;
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    float u = (x + 0.5f) / size, t = TopWeight(u), q = papQ[i];
                    float nz = t > 0f ? Pile(u, v, hwRow[y], seed) : 0f;
                    float wp = q < 1f ? 1f - q : 0f;

                    Color c = ColorAt(u, v);
                    if (wp > 0f) c = Color.Lerp(c, PapillaColour, 0.7f * wp * t);
                    float k = 1f + PileColour * nz * t;
                    color[i] = new Color32(B(c.r * k), B(c.g * k), B(c.b * k), 255);

                    float h = t * (PileHeight * nz + (q < 1f ? DomeHeight * (1f - q * q) : 0f));
                    if (t < 1f) h += VeinHeight * VeinWeight(u, d) * (1f - t);
                    height[i] = h;

                    float sm = SmoothnessAt(u, v);
                    if (wp > 0f) sm = Mathf.Lerp(sm, 0.70f, wp * t);
                    float ao = 1f - 0.15f * Groove(u, d) * t;
                    mask[i] = new Color32(0, B(ao), 0, B(sm));
                }
            }

            for (int y = 0; y < size; y++)
            {
                int y0 = Mathf.Max(y - 1, 0), y1 = Mathf.Min(y + 1, size - 1);
                float pxAcross = AcrossK * hwRow[y] / size;
                for (int x = 0; x < size; x++)
                {
                    int xl = (x - 1 + size) % size, xr = (x + 1) % size;
                    float gx = (height[y * size + xr] - height[y * size + xl]) / (2f * pxAcross) * NormalGain;
                    float gy = (height[y1 * size + x] - height[y0 * size + x]) / ((y1 - y0) * pxAlong) * NormalGain;
                    float inv = 1f / Mathf.Sqrt(gx * gx + gy * gy + 1f);
                    normal[y * size + x] = new Color32(B(-gx * inv * 0.5f + 0.5f), B(-gy * inv * 0.5f + 0.5f), B(inv * 0.5f + 0.5f), 255);
                }
            }
        }
    }
}
