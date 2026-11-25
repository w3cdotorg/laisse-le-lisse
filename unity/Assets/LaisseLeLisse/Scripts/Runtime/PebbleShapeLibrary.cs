using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Real pebble shapes as radius tables: for each scanned pebble, the distance from its centroid
    /// to its surface in every icosphere direction (Icosphere.Build(4), 2562 directions), normalised
    /// so the largest radius is 1. Built once in the Editor from the scans, loaded from Resources.
    /// Serves generator V3: a rebuilt asset with different values changes every pebble kept under V3.
    /// </summary>
    public sealed class PebbleShapeLibrary : ScriptableObject
    {
        public const string ResourceName = "PebbleShapes";
        public const int Subdivisions = 4;

        [Serializable]
        public sealed class Shape
        {
            public string Name;
            public float[] Radii;
        }

        public List<Shape> Shapes = new List<Shape>();

        static PebbleShapeLibrary loaded;
        public static PebbleShapeLibrary Load()
        {
            if (loaded == null) loaded = Resources.Load<PebbleShapeLibrary>(ResourceName);
            return loaded;
        }

        /// <summary>
        /// Rays from the vertex centroid along each direction; the farthest hit wins (a scan that is
        /// not star-shaped still gives its outer surface); directions that miss (holes in a low-poly
        /// scan) take the mean of their six nearest hit directions. Result scaled so max = 1.
        /// </summary>
        public static float[] SampleRadii(Vector3[] vertices, int[] triangles, Vector3[] directions)
        {
            var centroid = Vector3.zero;
            foreach (var v in vertices) centroid += v;
            centroid /= Mathf.Max(1, vertices.Length);

            int n = directions.Length;
            var radii = new float[n];
            var hit = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var d = directions[i].normalized;
                float best = -1f;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    if (RayTriangle(centroid, d, vertices[triangles[t]], vertices[triangles[t + 1]], vertices[triangles[t + 2]], out float dist) && dist > best)
                        best = dist;
                }
                hit[i] = best > 0f;
                radii[i] = hit[i] ? best : 0f;
            }

            for (int i = 0; i < n; i++)
            {
                if (hit[i]) continue;
                var nearest = new List<(float dot, float r)>();
                for (int j = 0; j < n; j++)
                {
                    if (!hit[j]) continue;
                    nearest.Add((Vector3.Dot(directions[i], directions[j]), radii[j]));
                }
                if (nearest.Count == 0) { radii[i] = 1f; continue; }
                nearest.Sort((a, b) => b.dot.CompareTo(a.dot));
                int k = Mathf.Min(6, nearest.Count);
                float sum = 0f;
                for (int j = 0; j < k; j++) sum += nearest[j].r;
                radii[i] = sum / k;
            }

            float max = 0f;
            foreach (var r in radii) if (r > max) max = r;
            if (max > 0f) for (int i = 0; i < n; i++) radii[i] /= max;
            return radii;
        }

        // Möller-Trumbore, both faces, hits in front of the origin only.
        static bool RayTriangle(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a;
            Vector3 p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float inv = 1f / det;
            Vector3 s = o - a;
            float u = Vector3.Dot(s, p) * inv;
            if (u < -1e-5f || u > 1f + 1e-5f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) * inv;
            if (v < -1e-5f || u + v > 1f + 1e-5f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 1e-7f;
        }
    }
}
