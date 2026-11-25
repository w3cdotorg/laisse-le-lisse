using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// From where a point is on a pebble to where it is in the pebble's texture. The wet mask is painted in texture
    /// directions (the UV sphere of <see cref="PebbleKernel.UvOf"/>), but a contact is a position direction, and
    /// the two differ: V2/V3 mirror half their shapes in x without mirroring the UVs, V1 stretches its sphere
    /// (2026-11-06: on a mirrored pebble the lick wetted the hidden side). The answer is what a finger coming from outside
    /// along the direction meets first (plan 15, see <c>Nearest</c>): the wall that faces it, then the vertex nearest the
    /// line, whatever the generator version. The old rule, the nearest vertex by angle, is the fallback for a mesh with
    /// no usable normals or no vertex facing the finger. Pure: built from the mesh once per shown pebble.
    /// </summary>
    public sealed class SurfaceMap
    {
        readonly Vector3[] positions;   // unit direction of each vertex position
        readonly Vector3[] textures;    // unit direction of each vertex's UV on the texture sphere
        readonly Vector3[] points;      // each vertex position (pebble-local)
        readonly Vector3[] normals;     // each vertex normal
        readonly float tolerance, depthTolerance;       // how far off the finger's line a vertex may be and still compete (plan 15)

        /// <summary>A vertex counts as met by a finger only if its normal faces the finger by more than this (cosine).</summary>
        const float FacingMin = 0.2f;
        /// <summary>Lateral slack, as a fraction of the largest dimension of the mesh.</summary>
        const float ToleranceOfExtent = 0.1f;
        /// <summary>The wall met first, not the one behind it: depth slack, as a fraction of the largest dimension.</summary>
        const float DepthToleranceOfExtent = 0.15f;

        public SurfaceMap(Mesh mesh)
        {
            var vs = mesh.vertices; var uvs = mesh.uv;
            points = vs;
            var ns = mesh.normals;
            normals = ns.Length == vs.Length ? ns : null;   // no normals (or a bad count): every query takes the old rule
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < vs.Length; i++) { min = Vector3.Min(min, vs[i]); max = Vector3.Max(max, vs[i]); }
            var size = max - min;
            float extent = vs.Length > 0 ? Mathf.Max(size.x, Mathf.Max(size.y, size.z)) : 0f;
            tolerance = ToleranceOfExtent * extent;
            depthTolerance = DepthToleranceOfExtent * extent;
            positions = new Vector3[vs.Length];
            textures = new Vector3[vs.Length];
            for (int i = 0; i < vs.Length; i++)
            {
                positions[i] = vs[i].normalized;
                textures[i] = DirectionOf(uvs[i]);
            }
        }

        /// <summary>The inverse of <see cref="PebbleKernel.UvOf"/>.</summary>
        public static Vector3 DirectionOf(Vector2 uv)
        {
            float lat = (uv.y - 0.5f) * Mathf.PI, lon = (uv.x - 0.5f) * 2f * Mathf.PI;
            float r = Mathf.Cos(lat);
            return new Vector3(r * Mathf.Cos(lon), Mathf.Sin(lat), r * Mathf.Sin(lon));
        }

        /// <summary>The point (pebble-local) a finger coming from outside along localDir meets first (plan 10, 15).</summary>
        public Vector3 LocalPointToward(Vector3 localDir) => LocalPointToward(localDir, Vector3.zero);

        /// <summary>
        /// The same rule, the line along localDir passing through localOffset instead of the centre (plan 15: a thumb holds
        /// a shell low on its face). The one-argument overload is this with a zero offset. (Both follow the plan 15 rule, which replaced the old nearest-by-angle one.)
        /// </summary>
        public Vector3 LocalPointToward(Vector3 localDir, Vector3 localOffset) => points.Length > 0 ? points[Nearest(localDir, localOffset)] : Vector3.zero;

        /// <summary>
        /// What a finger or a tongue coming from outside along localDir (seen from the centre) meets first: among the
        /// vertices whose normal faces it, those nearest to the line through the centre along the direction (within a
        /// tolerance of the nearest), the wall met first (the outermost along that line, with a depth slack), and on that
        /// wall the vertex nearest the line. On a convex pebble that agrees with the vertex nearest by angle to about one vertex; on a thin shell it
        /// picks one face of it instead of hopping between the two. No vertex facing the
        /// direction (a degenerate mesh): nearest by angle.
        /// </summary>
        int Nearest(Vector3 localDir, Vector3 offset)
        {
            var d = localDir.normalized;
            if (normals == null) return NearestByAngle(d);
            float lateralMinSq = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                if (Vector3.Dot(normals[i], d) <= FacingMin) continue;
                var rel = points[i] - offset;
                float lateralSq = (rel - Vector3.Dot(rel, d) * d).sqrMagnitude;
                if (lateralSq < lateralMinSq) lateralMinSq = lateralSq;
            }
            if (float.IsPositiveInfinity(lateralMinSq)) return NearestByAngle(d);
            float near = Mathf.Sqrt(lateralMinSq) + tolerance, nearSq = near * near;
            // the wall met first: the greatest depth among the vertices near the line
            float depthMax = float.NegativeInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                if (Vector3.Dot(normals[i], d) <= FacingMin) continue;
                var rel = points[i] - offset;
                float along = Vector3.Dot(rel, d);
                if ((rel - along * d).sqrMagnitude <= nearSq && along > depthMax) depthMax = along;
            }
            // on that wall, the vertex nearest the line (the lowest index on a tie)
            int best = -1; float bestSq = float.PositiveInfinity;
            for (int i = 0; i < points.Length; i++)
            {
                if (Vector3.Dot(normals[i], d) <= FacingMin) continue;
                var rel = points[i] - offset;
                float along = Vector3.Dot(rel, d);
                float lateralSq = (rel - along * d).sqrMagnitude;
                if (lateralSq <= nearSq && along >= depthMax - depthTolerance && lateralSq < bestSq) { bestSq = lateralSq; best = i; }
            }
            return best;
        }

        /// <summary>
        /// The whole face that looks toward localDir, in one pass over the vertices (plan 27: a tongue reads it every frame of a
        /// lick, and point by point it cost three passes a reading). Heights are along localUp, which need not be square to the
        /// direction: a point of the face is localUp * height + localDir * depth. Bin i of depths/met is the height
        /// (i - (n - 1) / 2) * step, half a step either way; it keeps the greatest depth among the vertices that face the direction
        /// within halfWidth of the plane of the two axes (the wall met first, its bumps before its pits). Bins left empty between
        /// two met ones take the line between them. foot and head: the lowest and the highest such vertex. False when nothing faces.
        /// </summary>
        public bool Profile(Vector3 localDir, Vector3 localUp, float step, float halfWidth, System.Span<float> depths, System.Span<bool> met, out float foot, out float head)
        {
            foot = float.NaN; head = float.NaN;
            int n = Mathf.Min(depths.Length, met.Length);
            for (int i = 0; i < n; i++) { met[i] = false; depths[i] = 0f; }
            if (n == 0 || step <= 0f || localDir.sqrMagnitude < 1e-12f || localUp.sqrMagnitude < 1e-12f) return false;
            Vector3 d = localDir.normalized, u = localUp.normalized;
            float c = Vector3.Dot(u, d), k = 1f - c * c;
            if (k < 1e-4f) return false;
            Vector3 side = Vector3.Cross(u, d).normalized;
            float mid = (n - 1) * 0.5f, lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            int first = -1, last = -1;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float along = Vector3.Dot(p, d);
                if (normals != null ? Vector3.Dot(normals[i], d) <= FacingMin : along <= 0f) continue;
                if (Mathf.Abs(Vector3.Dot(p, side)) > halfWidth) continue;
                float up = Vector3.Dot(p, u);
                float height = (up - c * along) / k, depth = (along - c * up) / k;
                if (height < lo) lo = height;
                if (height > hi) hi = height;
                int bin = Mathf.RoundToInt(height / step + mid);
                if (bin < 0 || bin >= n) continue;
                if (!met[bin] || depth > depths[bin]) { depths[bin] = depth; met[bin] = true; }
                if (first < 0 || bin < first) first = bin;
                if (bin > last) last = bin;
            }
            if (float.IsPositiveInfinity(lo)) return false;
            foot = lo; head = hi;
            int before = first;
            for (int i = first + 1; i <= last; i++)
            {
                if (!met[i]) continue;
                for (int j = before + 1; j < i; j++) { depths[j] = Mathf.Lerp(depths[before], depths[i], (j - before) / (float)(i - before)); met[j] = true; }
                before = i;
            }
            return first >= 0;
        }

        int NearestByAngle(Vector3 d)
        {
            int best = 0; float bestDot = float.NegativeInfinity;
            for (int i = 0; i < positions.Length; i++)
            {
                float c = Vector3.Dot(positions[i], d);
                if (c > bestDot) { bestDot = c; best = i; }
            }
            return best;
        }

        /// <summary>The texture direction of the surface point a finger meets along localDir (see <see cref="Nearest"/>).</summary>
        public Vector3 TextureDirection(Vector3 localDir) => positions.Length > 0 ? textures[Nearest(localDir, Vector3.zero)] : localDir.normalized;
    }
}
