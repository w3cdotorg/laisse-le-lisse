using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What every pebble generator version shares: seed mixing and draws, hex colours, the spherical UV layout,
    /// normals, the UV seam split, and the scanned-shape mesh (the shape of V2 and V3). Moved verbatim from V1 and V2:
    /// part of the frozen generator contract, so the same draws in the same order give the same bytes
    /// (pinned by PebbleGoldenTests).
    /// </summary>
    internal static class PebbleKernel
    {
        internal const float MinLongestCm = 0.031f, MaxLongestCm = 0.088f;   // longest axis (true extent) after the +/-1.2 % grain stays within 3-9 cm
        const float GrainAmplitude = 0.012f, GrainScale = 9f;

        static readonly object SphereLock = new object();
        static Vector3[] directions;
        static int[] triangles;
        static int[][] rings;

        /// <summary>Spherical UV of a unit direction in the pebble's local space (the texture layout of V1, V2 and V3).</summary>
        internal static Vector2 UvOf(Vector3 n) =>
            new Vector2(Mathf.Atan2(n.z, n.x) / (2f * Mathf.PI) + 0.5f, Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) / Mathf.PI + 0.5f);

        internal static Color FromHex(string hex)
        {
            byte r = System.Convert.ToByte(hex.Substring(0, 2), 16);
            byte g = System.Convert.ToByte(hex.Substring(2, 2), 16);
            byte b = System.Convert.ToByte(hex.Substring(4, 2), 16);
            return new Color(r / 255f, g / 255f, b / 255f, 1f).linear;
        }

        internal static Vector3[] ComputeNormals(Vector3[] v, int[] tris)
        {
            var n = new Vector3[v.Length];
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);   // area-weighted
                n[a] += face; n[b] += face; n[c] += face;
            }
            for (int i = 0; i < n.Length; i++)
            {
                // Vector3.normalized returns zero below 1e-5: face areas here are ~1e-6 m2, so divide explicitly.
                float m = n[i].magnitude;
                n[i] = m > 0f ? n[i] / m : v[i].normalized;
            }
            return n;
        }

        /// <summary>
        /// Shared icosphere vertices carry one u each, so triangles across the u = 0/1 meridian would
        /// squeeze the whole texture into a strip. Vertices of such triangles with u below 0.5 are
        /// duplicated with u + 1 (the texture wraps in u). The two pole vertices (u is undefined there)
        /// get one duplicate per triangle, with the mean u of the triangle's other two corners.
        /// </summary>
        internal static void SplitUvSeam(Vector3[] unit, int[] triangles, ref Vector3[] rough, ref Vector3[] smooth,
            ref Vector3[] roughN, ref Vector3[] smoothN, ref Vector2[] uv)
        {
            var lr = new System.Collections.Generic.List<Vector3>(rough);
            var ls = new System.Collections.Generic.List<Vector3>(smooth);
            var lrn = new System.Collections.Generic.List<Vector3>(roughN);
            var lsn = new System.Collections.Generic.List<Vector3>(smoothN);
            var luv = new System.Collections.Generic.List<Vector2>(uv);
            var shifted = new System.Collections.Generic.Dictionary<int, int>();
            var claimedPoles = new System.Collections.Generic.HashSet<int>();   // the first triangle keeps the original pole vertex, no orphans

            int Duplicate(int i, float u)
            {
                lr.Add(lr[i]); ls.Add(ls[i]); lrn.Add(lrn[i]); lsn.Add(lsn[i]);
                luv.Add(new Vector2(u, luv[i].y));
                return lr.Count - 1;
            }

            for (int t = 0; t < triangles.Length; t += 3)
            {
                int pole = -1;
                float minU = 2f, maxU = -1f;
                for (int k = 0; k < 3; k++)
                {
                    int i = triangles[t + k];
                    if (Mathf.Abs(unit[i].y) > 0.9999f) { pole = k; continue; }
                    float u = luv[i].x;
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                }
                if (maxU - minU > 0.5f)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        if (k == pole) continue;
                        int i = triangles[t + k];
                        if (luv[i].x >= 0.5f) continue;
                        if (!shifted.TryGetValue(i, out int dup)) { dup = Duplicate(i, luv[i].x + 1f); shifted[i] = dup; }
                        triangles[t + k] = dup;
                    }
                }
                if (pole >= 0)
                {
                    float sum = 0f;
                    for (int k = 0; k < 3; k++) if (k != pole) sum += luv[triangles[t + k]].x;
                    int p = triangles[t + pole];
                    if (claimedPoles.Add(p)) luv[p] = new Vector2(sum * 0.5f, luv[p].y);
                    else triangles[t + pole] = Duplicate(p, sum * 0.5f);
                }
            }

            rough = lr.ToArray(); smooth = ls.ToArray(); roughN = lrn.ToArray(); smoothN = lsn.ToArray(); uv = luv.ToArray();
        }

        internal static int MixSeed(int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B9u;
                h ^= h >> 16; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
                return (int)h;
            }
        }

        internal static float Lerp(float a, float b, System.Random rng) => a + (b - a) * (float)rng.NextDouble();
        internal static Vector3 Offset(System.Random rng) =>
            new Vector3((float)(rng.NextDouble() * 100.0), (float)(rng.NextDouble() * 100.0), (float)(rng.NextDouble() * 100.0));

        /// <summary>The V2 shape from its four draws: shared with V3, frozen with V2.</summary>
        internal static FoundShape BuildShape(PebbleShapeLibrary lib, int shapeIndex, bool mirror, float longest, Vector3 o, FoundKey key, ref bool fallbackReported)
        {
            EnsureSphere();
            int count = (object)lib != null ? lib.Shapes.Count : 0;   // not Unity's overloaded !=: this runs on a worker
            int n = directions.Length;
            var radii = new float[n];
            if (count > 0) System.Array.Copy(lib.Shapes[shapeIndex].Radii, radii, n);
            else
            {
                for (int i = 0; i < n; i++) radii[i] = 1f;
                if (!fallbackReported) { fallbackReported = true; Debug.LogError("Pebble shape library missing or empty (Resources/" + PebbleShapeLibrary.ResourceName + "): pebbles fall back to spheres."); }
            }

            var smoothRadii = LowPass(LowPass(radii));
            // The centroid is not the middle of a real pebble: scale by the actual extent, not by 2 x max radius.
            float scale = longest / Extent(radii);
            var rough = new Vector3[n];
            var smooth = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = directions[i];
                float grain = 1f + GrainAmplitude * Noise3.Fbm(d * GrainScale + o, key.Seed, 2);
                rough[i] = d * (radii[i] * grain * scale);
                smooth[i] = d * (smoothRadii[i] * scale);
                uv[i] = UvOf(d);
            }

            var tris = (int[])triangles.Clone();
            if (mirror)
            {
                for (int i = 0; i < n; i++) { rough[i].x = -rough[i].x; smooth[i].x = -smooth[i].x; }
                for (int t = 0; t < tris.Length; t += 3) { int tmp = tris[t + 1]; tris[t + 1] = tris[t + 2]; tris[t + 2] = tmp; }
            }

            var roughNormals = ComputeNormals(rough, tris);
            var smoothNormals = ComputeNormals(smooth, tris);
            SplitUvSeam(directions, tris, ref rough, ref smooth, ref roughNormals, ref smoothNormals, ref uv);
            int total = rough.Length;
            var deltaV = new Vector3[total];
            var deltaN = new Vector3[total];
            for (int i = 0; i < total; i++)
            {
                deltaV[i] = smooth[i] - rough[i];
                deltaN[i] = smoothNormals[i] - roughNormals[i];
            }

            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < total; i++) { min = Vector3.Min(min, rough[i]); max = Vector3.Max(max, rough[i]); }
            return new FoundShape
            {
                Name = "Pebble_" + key,
                Vertices = rough, Normals = roughNormals, Uv = uv, Triangles = tris,
                SmoothDeltaVertices = deltaV, SmoothDeltaNormals = deltaN,
                Size = max - min,
                RestOffset = 0.45f * (max - min).y,   // a pebble lies with 0.45 of its height above its spot (by eye, 2026-11-10)
            };
        }

        /// <summary>Thickness over width of a library shape (y extent over the larger of x and z), before any scaling.</summary>
        internal static float ThicknessRatio(float[] radii)
        {
            EnsureSphere();
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < radii.Length; i++)
            {
                Vector3 p = directions[i] * radii[i];
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            Vector3 e = max - min;
            return e.y / Mathf.Max(e.x, e.z);
        }

        /// <summary>Builds the shared icosphere and its rings once, under a lock: callable from any thread.</summary>
        static void EnsureSphere()
        {
            lock (SphereLock)
            {
                if (directions != null) return;
                BuildSphere();
            }
        }

        static void BuildSphere()
        {
            Icosphere.Build(PebbleShapeLibrary.Subdivisions, out var dirs, out var tris);
            var lists = new System.Collections.Generic.HashSet<int>[dirs.Length];
            for (int i = 0; i < lists.Length; i++) lists[i] = new System.Collections.Generic.HashSet<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                lists[a].Add(b); lists[a].Add(c); lists[b].Add(a); lists[b].Add(c); lists[c].Add(a); lists[c].Add(b);
            }
            var ringTable = new int[lists.Length][];
            for (int i = 0; i < lists.Length; i++)
            {
                var arr = new int[lists[i].Count];
                lists[i].CopyTo(arr);
                System.Array.Sort(arr);   // deterministic order
                ringTable[i] = arr;
            }
            triangles = tris; rings = ringTable;
            directions = dirs;   // last: the lock's release publishes all three
        }

        /// <summary>Longest axis-aligned extent of the radius field, in units of the normalised radius.</summary>
        static float Extent(float[] radii)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < radii.Length; i++)
            {
                Vector3 p = directions[i] * radii[i];
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            Vector3 e = max - min;
            return Mathf.Max(e.x, Mathf.Max(e.y, e.z));
        }

        /// <summary>Mean of a vertex and its ring: one pass rounds the bumps, two passes polish.</summary>
        static float[] LowPass(float[] r)
        {
            var o = new float[r.Length];
            for (int i = 0; i < r.Length; i++)
            {
                float sum = r[i];
                foreach (int j in rings[i]) sum += r[j];
                o[i] = sum / (rings[i].Length + 1);
            }
            return o;
        }
    }
}
