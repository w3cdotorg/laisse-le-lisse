using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A hole worn right through a thin stone (plan 21): the tube that lines it. The stone's own vertices, normals, UVs
    /// and triangles are not touched; a tube along y through the origin is appended after them. The hole itself is cut
    /// by alpha in the bake (<see cref="RevealTextures"/>), as the stone is polished. Pure: any thread.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public static class PebblePierce
    {
        public const int Segments = 24;
        /// <summary>The tube is this much wider than the hole: its ends hide under the stone's skin.</summary>
        public const float TubeScale = 1.20f;   // plan 21 final pass: the cut follows the hole's radius round the stone (a mouth profile), widest reach 1.10 times the hole's; see PebblePierceTests.TheCut_NeverPassesTheTube
        /// <summary>Metres under the surface.</summary>
        public const float TubeInset = 0.0004f;

        /// <summary>How many vertical lines are dropped on the skin, round the circle, to find its lowest height at a radius.</summary>
        const int Azimuths = 32;

        /// <summary>
        /// Height of the surface (rough and smoothed, the lower of the two) at this horizontal distance from the y axis, on the +y
        /// side (top) or the -y side (a positive number of metres either way). The lowest round the circle, so a tube end set
        /// this deep is under the skin whichever way it is turned. 0 when the circle is off the stone.
        /// </summary>
        public static float SurfaceHeight(FoundShape stone, float horizontalRadius, bool top)
        {
            float height = HeightOf(stone.Vertices, stone.Triangles, horizontalRadius, top);
            if (stone.SmoothDeltaVertices != null && stone.SmoothDeltaVertices.Length == stone.Vertices.Length)
            {
                var smooth = new Vector3[stone.Vertices.Length];
                for (int i = 0; i < smooth.Length; i++) smooth[i] = stone.Vertices[i] + stone.SmoothDeltaVertices[i];
                height = Mathf.Min(height, HeightOf(smooth, stone.Triangles, horizontalRadius, top));
            }
            return height;
        }

        /// <summary>Samples of a mouth profile round the y axis.</summary>
        public const int MouthAzimuths = 32;

        /// <summary>
        /// The mouth of the hole on one side, azimuth by azimuth: for azimuth k (the angle 2 pi k / MouthAzimuths round y, measured as
        /// atan2(z, x), the u of <see cref="PebbleKernel.UvOf"/>), the angle in degrees, seen from the origin, between the pole of that
        /// side and the point of the SMOOTHED skin (the shape with its blend applied in full: a hole opens only on a polished stone)
        /// whose horizontal distance from the y axis is <paramref name="holeRadius"/>. 0 where the skin is not there.
        /// </summary>
        public static float[] MouthProfile(FoundShape stone, float holeRadius, bool top)
        {
            var skin = stone.Vertices;
            if (stone.SmoothDeltaVertices != null && stone.SmoothDeltaVertices.Length == stone.Vertices.Length)
            {
                skin = new Vector3[stone.Vertices.Length];
                for (int i = 0; i < skin.Length; i++) skin[i] = stone.Vertices[i] + stone.SmoothDeltaVertices[i];
            }
            var profile = new float[MouthAzimuths];
            for (int k = 0; k < MouthAzimuths; k++)
            {
                float a = 2f * Mathf.PI * k / MouthAzimuths;
                float hit = HitAt(skin, stone.Triangles, holeRadius * Mathf.Cos(a), holeRadius * Mathf.Sin(a), top);
                if (float.IsInfinity(hit)) continue;
                profile[k] = Mathf.Atan2(holeRadius, Mathf.Max(1e-5f, Mathf.Max(0f, top ? hit : -hit))) * Mathf.Rad2Deg;
            }
            return profile;
        }

        /// <summary>
        /// Whether a stone with these mouth profiles may be pierced: every azimuth of both has a mouth (above 0: the hole's circle does not leave the
        /// stone there) no wider than <paramref name="maxDegrees"/>.
        /// </summary>
        public static bool MouthsAreSound(float[] top, float[] bottom, float maxDegrees)
        {
            foreach (var profile in new[] { top, bottom })
            {
                if (profile == null || profile.Length == 0) return false;
                foreach (float degrees in profile) if (!(degrees > 0f) || degrees > maxDegrees) return false;
            }
            return true;
        }

        /// <summary>The largest angle of the mouth's profile on that side, in degrees.</summary>
        public static float MouthDegrees(FoundShape stone, float holeRadius, bool top)
        {
            float largest = 0f;
            foreach (float degrees in MouthProfile(stone, holeRadius, top)) largest = Mathf.Max(largest, degrees);
            return largest;
        }

        /// <summary>The profile read at an azimuth (radians, atan2(z, x)): linear between samples, wrapping.</summary>
        public static float MouthAt(float[] profile, float azimuth)
        {
            float f = azimuth / (2f * Mathf.PI) * profile.Length;
            f -= Mathf.Floor(f / profile.Length) * profile.Length;
            int k = Mathf.Min((int)f, profile.Length - 1);
            return Mathf.Lerp(profile[k], profile[(k + 1) % profile.Length], f - k);
        }

        /// <summary>
        /// The stone with a tube along y through its origin appended to its arrays: three rings (top end, middle, bottom end) of
        /// Segments + 1 columns, the last repeating the first one turn on in u. The stone's own vertices keep their indices; the
        /// blend-shape deltas of the tube are zero. The input is not changed.
        /// </summary>
        public static FoundShape Pierce(FoundShape stone, float holeRadius)
        {
            int n = stone.Vertices.Length, columns = Segments + 1, tubeVertices = 3 * columns;
            float radius = holeRadius * TubeScale;
            float yTop = SurfaceHeight(stone, radius, true) - TubeInset;
            float yBottom = -(SurfaceHeight(stone, radius, false) - TubeInset);
            var rings = new[] { yTop, 0.5f * (yTop + yBottom), yBottom };

            var vertices = new Vector3[n + tubeVertices]; var normals = new Vector3[n + tubeVertices]; var uv = new Vector2[n + tubeVertices];
            System.Array.Copy(stone.Vertices, vertices, n); System.Array.Copy(stone.Normals, normals, n); System.Array.Copy(stone.Uv, uv, n);
            for (int ring = 0; ring < 3; ring++)
            {
                float u0 = PebbleKernel.UvOf(new Vector3(radius, rings[ring], 0f)).x;   // column 0 sits at angle 0: u runs on from here
                float v = PebbleKernel.UvOf(new Vector3(radius, rings[ring], 0f)).y;
                for (int k = 0; k < columns; k++)
                {
                    float a = 2f * Mathf.PI * k / Segments;
                    int i = n + ring * columns + k;
                    vertices[i] = new Vector3(radius * Mathf.Cos(a), rings[ring], radius * Mathf.Sin(a));
                    normals[i] = new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a));   // toward the axis: the eye looks into the hole
                    uv[i] = new Vector2(u0 + (float)k / Segments, v);
                }
            }

            var triangles = new int[stone.Triangles.Length + 2 * 3 * 2 * Segments];
            System.Array.Copy(stone.Triangles, triangles, stone.Triangles.Length);
            int t = stone.Triangles.Length;
            for (int band = 0; band < 2; band++)
                for (int k = 0; k < Segments; k++)
                {
                    int a = n + band * columns + k, b = a + 1, c = a + columns, d = c + 1;   // a b on the upper ring, c d below
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;   // the inside faces the axis
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }

            Vector3[] deltaV = null, deltaN = null;
            if (stone.SmoothDeltaVertices != null)
            {
                deltaV = new Vector3[n + tubeVertices]; deltaN = new Vector3[n + tubeVertices];
                System.Array.Copy(stone.SmoothDeltaVertices, deltaV, n);
                if (stone.SmoothDeltaNormals != null) System.Array.Copy(stone.SmoothDeltaNormals, deltaN, n);
            }
            return new FoundShape
            {
                Name = stone.Name,
                Vertices = vertices, Normals = normals, Uv = uv, Triangles = triangles,
                SmoothDeltaVertices = deltaV, SmoothDeltaNormals = deltaN,
                Size = stone.Size, RestOffset = stone.RestOffset, ShowsItsTop = stone.ShowsItsTop,
            };
        }

        /// <summary>The height of the skin above (top: the highest triangle hit) or under (the lowest) the horizontal point; infinite when the point is off the stone.</summary>
        internal static float HitAt(Vector3[] v, int[] triangles, float px, float pz, bool top)
        {
            float hit = top ? float.NegativeInfinity : float.PositiveInfinity;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 p0 = v[triangles[t]], p1 = v[triangles[t + 1]], p2 = v[triangles[t + 2]];
                float d = (p1.z - p2.z) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.z - p2.z);
                if (Mathf.Abs(d) < 1e-12f) continue;   // a triangle seen edge-on from above
                float w0 = ((p1.z - p2.z) * (px - p2.x) + (p2.x - p1.x) * (pz - p2.z)) / d;
                float w1 = ((p2.z - p0.z) * (px - p2.x) + (p0.x - p2.x) * (pz - p2.z)) / d;
                float w2 = 1f - w0 - w1;
                const float slack = -1e-4f;   // on an edge counts for both triangles
                if (w0 < slack || w1 < slack || w2 < slack) continue;
                float y = w0 * p0.y + w1 * p1.y + w2 * p2.y;
                if (top ? y > hit : y < hit) hit = y;
            }
            return hit;
        }

        /// <summary>The lowest, round the circle of this radius, of the height of the skin (the highest triangle hit for the top, the lowest for the bottom).</summary>
        static float HeightOf(Vector3[] v, int[] triangles, float radius, bool top)
        {
            float lowest = float.PositiveInfinity;
            for (int k = 0; k < Azimuths; k++)
            {
                float a = 2f * Mathf.PI * k / Azimuths;
                float hit = HitAt(v, triangles, radius * Mathf.Cos(a), radius * Mathf.Sin(a), top);
                if (float.IsInfinity(hit)) continue;   // off the stone, this way
                lowest = Mathf.Min(lowest, Mathf.Max(0f, top ? hit : -hit));
            }
            return float.IsInfinity(lowest) ? 0f : lowest;
        }
    }
}
