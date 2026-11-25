using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The numbers that make a coiled shell (Raup's model): a periwinkle, a top shell, a whelk.</summary>
    public struct CoilParams
    {
        public float Height;         // metres, along the coiling axis, apex to base
        public float Turns;          // whorls
        public float Expansion;      // W: how much a whorl grows in one turn
        public float Translation;    // T: how far the tube's centre moves down the axis, in units of its distance from it
        public float ApertureRatio;  // tube radius / distance of its centre from the axis
        public float Squash;         // tube height / tube width
    }

    /// <summary>
    /// A tube swept along a logarithmic spiral. One grid, TubeSteps + 1 columns (the last repeats the first: the UV seam)
    /// by rows: the apex (a pole row: the first ring's centre, once per column), one row per spiral step from half a turn
    /// to the last whorl, then MouthRings rings that step back into the tube and shrink to a point (the other pole row):
    /// a hollow. Normals point out of the tube and, for the mouth, into the hollow. The texture sphere is a band map:
    /// latitude runs from the apex (-90) to the mouth (+90) along the tube, longitude goes round the tube.
    /// Pure: the same (params, seed) always gives the same arrays; the seed is not used yet (a later version may jitter).
    /// </summary>
    public static class ShellCoil
    {
        public const int StepsPerTurn = 28, TubeSteps = 14, MouthRings = 3;

        public static FoundShape Build(CoilParams p, int seed)
        {
            BuildRaw(p, out var v, out var normals, out var uv, out var triangles);
            var shape = ShellKernel.Finish("Shell_Coil", v, normals, uv, triangles);
            shape.ShowsItsTop = true;
            return shape;
        }

        /// <summary>The arrays as <see cref="Build"/> hands them to <see cref="ShellKernel.Finish"/>: scaled and turned, not yet centred (the axis is the x axis).</summary>
        internal static void BuildRaw(CoilParams p, out Vector3[] v, out Vector3[] normals, out Vector2[] uv, out int[] triangles)
        {
            if (!(p.Turns >= 1f)) throw new System.ArgumentException("A coil needs at least one whorl after the half turn it skips (Turns >= 1), got " + p.Turns, "Turns");
            float psi0 = Mathf.PI, psiEnd = 2f * Mathf.PI * p.Turns, dPsi = 2f * Mathf.PI / StepsPerTurn;
            // whole steps that fit; a last step shorter than 5 % of a full one is merged into the one before (the last ring
            // sits at psiEnd, the ring that would have been 1 % short of it is dropped): no sliver triangles
            float q = (psiEnd - psi0) / dPsi;
            int whole = Mathf.FloorToInt(q + 1e-4f);
            int steps = q - whole < 0.05f ? whole : whole + 1;
            int rings = steps + 1;                       // tube rings, the last exactly at psiEnd
            int cols = TubeSteps + 1, rows = 1 + rings + MouthRings;
            v = new Vector3[cols * rows];
            uv = new Vector2[cols * rows];

            // the centre line first, for its arc length
            var centre = new Vector3[rings];
            var radius = new float[rings];
            var arc = new float[rings];
            for (int s = 0; s < rings; s++)
            {
                float psi = s == steps ? psiEnd : psi0 + s * dPsi;
                Centre(p, psi, out centre[s], out radius[s]);
                arc[s] = s == 0 ? 0f : arc[s - 1] + (centre[s] - centre[s - 1]).magnitude;
            }
            float latLow = -80f * Mathf.Deg2Rad, latHigh = 80f * Mathf.Deg2Rad;

            // row 0: the apex, the first ring's centre once per column
            for (int k = 0; k < cols; k++)
            {
                v[k] = centre[0];
                uv[k] = new Vector2((float)k / TubeSteps, 0f);
            }
            for (int s = 0; s < rings; s++)
            {
                float psi = s == steps ? psiEnd : psi0 + s * dPsi;
                float lat = Mathf.Lerp(latLow, latHigh, arc[s] / arc[rings - 1]);
                for (int k = 0; k < cols; k++)
                {
                    int row = 1 + s;
                    v[row * cols + k] = Ring(p, psi, centre[s], radius[s], k);
                    uv[row * cols + k] = new Vector2((float)k / TubeSteps, lat / Mathf.PI + 0.5f);
                }
            }
            // the mouth: back along the spiral's tangent, shrinking to a point
            Vector3 tangent = Tangent(p, psiEnd);
            Vector3 cEnd = centre[rings - 1]; float rEnd = radius[rings - 1];
            for (int m = 1; m <= MouthRings; m++)
            {
                float f = (float)m / MouthRings;
                Vector3 c = cEnd - tangent * (0.35f * rEnd * f);
                float lat = Mathf.Lerp(latHigh, 0.5f * Mathf.PI, f);
                int row = rings + m;
                for (int k = 0; k < cols; k++)
                {
                    v[row * cols + k] = Ring(p, psiEnd, c, rEnd * (1f - f), k);
                    uv[row * cols + k] = new Vector2((float)k / TubeSteps, lat / Mathf.PI + 0.5f);
                }
            }

            // Winding as the cap's: (a0, a1, b0) and (a1, b1, b0) with a1 = next phi, b = next ring, which is out of the tube
            // (and, past the last ring, into the hollow). The triangle that would collapse on a pole is not emitted.
            var tris = new System.Collections.Generic.List<int>(6 * TubeSteps * (rows - 1));
            for (int r = 0; r < rows - 1; r++)
            {
                for (int i = 0; i < TubeSteps; i++)
                {
                    int a0 = r * cols + i, a1 = a0 + 1, b0 = a0 + cols, b1 = b0 + 1;
                    if (r != 0) { tris.Add(a0); tris.Add(a1); tris.Add(b0); }
                    if (r != rows - 2) { tris.Add(a1); tris.Add(b1); tris.Add(b0); }
                }
            }
            triangles = tris.ToArray();
            // normals on the raw geometry (better conditioned at the tip), then scale and turn
            normals = ShellKernel.GridNormals(v, triangles, cols, rows);

            // scale: the extent along the axis (y) is Height
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < v.Length; i++) { lo = Mathf.Min(lo, v[i].y); hi = Mathf.Max(hi, v[i].y); }
            float scale = p.Height / (hi - lo);
            // turn the axis onto x, apex (high y) toward +x: a quarter turn about z (x' = y, y' = -x); then roll about x so the
            // last tube ring's centre is as low as it can be (z = 0, y < 0)
            Vector3 mouth = cEnd;
            float beta = Mathf.Atan2(mouth.z, -mouth.x);          // the mouth centre's (y', z') after the quarter turn
            float roll = Mathf.PI - beta, cr = Mathf.Cos(roll), sr = Mathf.Sin(roll);
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = Turn(v[i] * scale, cr, sr);
                normals[i] = Turn(normals[i], cr, sr);
            }
        }

        static Vector3 Turn(Vector3 q, float cr, float sr)
        {
            float y = -q.x, z = q.z;                                // quarter turn about z
            return new Vector3(q.y, y * cr - z * sr, y * sr + z * cr);   // roll about x
        }

        static void Centre(CoilParams p, float psi, out Vector3 c, out float r)
        {
            float scale = Mathf.Pow(p.Expansion, psi / (2f * Mathf.PI) - p.Turns);
            c = new Vector3(scale * Mathf.Cos(psi), -p.Translation * scale, scale * Mathf.Sin(psi));
            r = p.ApertureRatio * scale;
        }

        static Vector3 Tangent(CoilParams p, float psi)
        {
            float d = Mathf.Pow(p.Expansion, psi / (2f * Mathf.PI) - p.Turns);
            float dd = d * Mathf.Log(p.Expansion) / (2f * Mathf.PI);
            Vector3 t = new Vector3(dd * Mathf.Cos(psi) - d * Mathf.Sin(psi), -p.Translation * dd, dd * Mathf.Sin(psi) + d * Mathf.Cos(psi));
            return t.normalized;
        }

        /// <summary>The k-th point round a ring: radially (cos phi) and along the axis (sin phi, squashed).</summary>
        static Vector3 Ring(CoilParams p, float psi, Vector3 c, float r, int k)
        {
            float phi = 2f * Mathf.PI * k / TubeSteps;
            float radial = r * Mathf.Cos(phi);
            return new Vector3(c.x + radial * Mathf.Cos(psi), c.y + p.Squash * r * Mathf.Sin(phi), c.z + radial * Mathf.Sin(psi));
        }
    }
}
