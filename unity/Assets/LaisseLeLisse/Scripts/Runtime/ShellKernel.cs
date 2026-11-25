using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Helpers shared by the shell builders (plan 15): a shell is a grid of columns around an axis and rows from one
    /// pole to another, built as plain arrays. Pure, no Unity object: runs on a worker.
    /// </summary>
    internal static class ShellKernel
    {
        /// <summary>The unit texture direction for a latitude and a longitude (radians): the inverse of the equirect UV.</summary>
        internal static Vector3 TextureDirection(float lat, float lon)
        {
            float r = Mathf.Cos(lat);
            return new Vector3(r * Mathf.Cos(lon), Mathf.Sin(lat), r * Mathf.Sin(lon));
        }

        /// <summary>
        /// Area-weighted normals of a grid (vertex = row * columns + column) whose last column repeats the first (the UV
        /// seam) and whose first or last row may be one point repeated (a pole): welded for the sum, copied to the
        /// duplicates. Same sign convention as <see cref="PebbleKernel.ComputeNormals"/> (cross of the first two edges).
        /// </summary>
        internal static Vector3[] GridNormals(Vector3[] v, int[] tris, int columns, int rows)
        {
            var n = new Vector3[v.Length];
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                Vector3 face = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                n[a] += face; n[b] += face; n[c] += face;
            }
            for (int r = 0; r < rows; r++)
            {
                int row = r * columns;
                if ((r == 0 || r == rows - 1) && IsPole(v, row, columns))
                {
                    Vector3 sum = Vector3.zero;
                    for (int i = 0; i < columns; i++) sum += n[row + i];
                    for (int i = 0; i < columns; i++) n[row + i] = sum;
                }
                else
                {
                    Vector3 seam = n[row] + n[row + columns - 1];
                    n[row] = seam; n[row + columns - 1] = seam;
                }
            }
            for (int i = 0; i < n.Length; i++)
            {
                float m = n[i].magnitude;
                n[i] = m > 0f ? n[i] / m : Vector3.up;
            }
            return n;
        }

        static bool IsPole(Vector3[] v, int row, int columns)
        {
            for (int i = 1; i < columns; i++) if (v[row + i] != v[row]) return false;
            return true;
        }

        /// <summary>
        /// Centres the vertices on their bounding box (the hand holds a thing by its middle), sets Size to the box and
        /// RestOffset to the distance from the origin down to the lowest vertex, and returns the shape. No blend shape.
        /// </summary>
        internal static FoundShape Finish(string name, Vector3[] v, Vector3[] n, Vector2[] uv, int[] tris)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < v.Length; i++) { min = Vector3.Min(min, v[i]); max = Vector3.Max(max, v[i]); }
            Vector3 centre = 0.5f * (min + max);
            for (int i = 0; i < v.Length; i++) v[i] -= centre;
            Vector3 size = max - min;
            return new FoundShape
            {
                Name = name,
                Vertices = v, Normals = n, Uv = uv, Triangles = tris,
                Size = size,
                RestOffset = 0.5f * size.y,   // origin.y - lowest y, the box being centred
            };
        }
    }
}
