using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LaisseLeLisse
{
    /// <summary>
    /// The stars as one mesh of quads, in equatorial directions; the shader spreads the corners and sizes the points.
    /// Per vertex: position = direction, colour = tint, uv0 = corner, uv1 = (magnitude, planet flag), uv2 = (phase, 0).
    /// </summary>
    public static class StarMesh
    {
        /// <summary>The evening star as the dome draws it (by eye, 2026-11-24: at Venus' own -4 the far blur of the sitting frame made it a lamp).</summary>
        public const float PlanetMagnitude = -2.5f;
        public static readonly Color PlanetTint = new Color(1f, 0.97f, 0.9f, 1f);

        static readonly Vector2[] Corners = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };

        /// <summary>How many of the catalogue's stars are at most `faintest` (it is sorted, brightest first).</summary>
        public static int CountUpTo(StarCatalog c, float faintest)
        {
            if (c == null) return 0;
            int lo = 0, hi = c.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) >> 1;
                if (c.Magnitude[mid] <= faintest) lo = mid + 1; else hi = mid;
            }
            return lo;
        }

        /// <summary>One quad per star no fainter than `faintest`, in catalogue order, then one for the planet.</summary>
        public static Mesh Build(StarCatalog c, float faintest, Vector3 planetEquatorial)
        {
            var n = CountUpTo(c, faintest);
            var quads = n + 1;
            var pos = new Vector3[quads * 4]; var col = new Color[quads * 4];
            var uv = new Vector2[quads * 4]; var uv1 = new Vector2[quads * 4]; var uv2 = new Vector2[quads * 4];
            var tri = new int[quads * 6];
            for (var q = 0; q < quads; q++)
            {
                var planet = q == n;
                var d = planet ? planetEquatorial : c.Direction[q];
                var tint = planet ? PlanetTint : StarLook.Tint(c.ColorIndex[q]);
                var mag = new Vector2(planet ? PlanetMagnitude : c.Magnitude[q], planet ? 1f : 0f);
                var phase = new Vector2(planet ? 0.5f : Frac(q * 0.61803398875f), 0f);
                for (var k = 0; k < 4; k++)
                {
                    var v = q * 4 + k;
                    pos[v] = d; col[v] = tint; uv[v] = Corners[k]; uv1[v] = mag; uv2[v] = phase;
                }
                var t = q * 6; var b = q * 4;
                tri[t] = b; tri[t + 1] = b + 1; tri[t + 2] = b + 2; tri[t + 3] = b; tri[t + 4] = b + 2; tri[t + 5] = b + 3;
            }
            var mesh = new Mesh { name = "Stars", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = pos; mesh.colors = col; mesh.uv = uv; mesh.uv2 = uv1; mesh.uv3 = uv2;
            mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            return mesh;
        }

        static float Frac(float x) => x - Mathf.Floor(x);
    }
}
