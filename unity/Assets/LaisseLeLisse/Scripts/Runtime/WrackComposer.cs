using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>What lies on a tide's wrack line: a few sticks, the spots of its drift things, then the fronds of seaweed. Pure and seeded, with two streams: a rare piece that retries must not move the weed.</summary>
    public static class WrackComposer
    {
        public const float SolidMargin = 0.03f;
        const int Tries = 12;

        /// <summary>The strand of a tide, the same for the same (beach, seed, forbidden answers). `forbidden` may be null.</summary>
        public static WrackTide Compose(Beach beach, int seed, System.Func<Vector3, bool> forbidden) =>
            Compose(beach, seed, forbidden, WrackSettings.For(beach));

        internal static WrackTide Compose(Beach beach, int seed, System.Func<Vector3, bool> forbidden, WrackSettings s)
        {
            var path = WrackPath.For(beach, seed);
            var rng = new System.Random(seed ^ 0x1B873593);
            var pieces = new List<WrackPiece>();
            var drift = new List<DriftSpot>();

            // The rare stream: the sticks first (as they always were), then the drift spots. Every draw of a try is taken before it is judged.
            LaySticks(pieces, s.MaxDriftwood, 0.15f, 0.35f, path, s, rng, forbidden);
            LayDrift(drift, pieces, beach, s, path, rng, forbidden, out int driftAsked, out int driftRetried);

            // The weed does not cover or cut through a drift thing (a feather's vane is as high as a frond's strap): a frond whose centre or end
            // lies within half the thing's length plus 2 cm of its centre is dropped. The frond draws are all taken before it is judged.
            pieces.AddRange(Fronds(path, s, seed, (x, z, yaw, length) => Forbids(forbidden, x, z, yaw, length) || NearDrift(drift, x, z, yaw, length)));
            return new WrackTide { Path = path, Pieces = pieces, Drift = drift, DriftAsked = driftAsked, DriftRetried = driftRetried };
        }

        /// <summary>
        /// The tide's fronds: one step per 1/FrondsPerMetre, all draws taken laid or not so a rule that drops a frond changes nothing
        /// elsewhere. `dropped` (x, z, yaw, length; may be null) says a frond is not laid. No frond density, no weed (and no 1/0 step).
        /// </summary>
        internal static List<WrackPiece> Fronds(WrackPath path, WrackSettings s, int seed, System.Func<float, float, float, float, bool> dropped)
        {
            var frondRng = new System.Random(seed ^ 0x5851F42D);
            var fronds = new List<WrackPiece>();
            float step = s.FrondsPerMetre > 0f ? 1f / s.FrondsPerMetre : 0f;
            for (int i = 0; step > 0f; i++)
            {
                float stepX = WrackPath.MinX + i * step;
                if (stepX > WrackPath.MaxX) break;
                float u = (float)frondRng.NextDouble();
                float x = stepX + PebbleKernel.Lerp(-0.5f, 0.5f, frondRng) * step;
                float g = (PebbleKernel.Lerp(-1f, 1f, frondRng) + PebbleKernel.Lerp(-1f, 1f, frondRng) + PebbleKernel.Lerp(-1f, 1f, frondRng)) / 3f;
                float yaw = PebbleKernel.Lerp(0f, 360f, frondRng);
                float length = PebbleKernel.Lerp(0.10f, 0.22f, frondRng);
                int variant = frondRng.Next(0, 3);
                int pieceSeed = frondRng.Next();
                if (u >= path.Density(stepX)) continue;
                float z = path.Z(x) + s.HalfWidth * g;
                var pos = OnSand(x, z);
                if (dropped != null && dropped(x, z, yaw, length)) continue;   // judged like a rare piece: centre and both ends
                fronds.Add(new WrackPiece(WrackKind.Frond, pos, yaw, length, pieceSeed, variant));
            }
            return fronds;
        }

        /// <summary>True when a frond's centre or either end is within half a drift thing's length plus 2 cm of its centre (xz).</summary>
        internal static bool NearDrift(List<DriftSpot> drift, float x, float z, float yaw, float length)
        {
            float ya = yaw * Mathf.Deg2Rad;
            float hx = 0.5f * length * Mathf.Cos(ya), hz = -0.5f * length * Mathf.Sin(ya);
            for (int i = 0; i < drift.Count; i++)
            {
                var c = drift[i].Position;
                float r = 0.5f * drift[i].Length + 0.02f;
                if (Within(c, x, z, r) || Within(c, x + hx, z + hz, r) || Within(c, x - hx, z - hz, r)) return true;
            }
            return false;
        }

        static bool Within(Vector3 c, float x, float z, float r)
        {
            float dx = x - c.x, dz = z - c.z;
            return dx * dx + dz * dz < r * r;
        }

        // Tangent angle runs from +x toward +z; Unity's yaw turns +x toward -z, hence the minus. A piece lying along the strand is within 35 degrees of it.
        static float AlongStrandYaw(WrackPath path, float x, System.Random rng)
        {
            float tangent = Mathf.Atan2(path.Z(x + 0.01f) - path.Z(x - 0.01f), 0.02f) * Mathf.Rad2Deg;
            return -tangent + PebbleKernel.Lerp(-35f, 35f, rng);
        }

        static void LaySticks(List<WrackPiece> pieces, int max, float minLen, float maxLen,
            WrackPath path, WrackSettings s, System.Random rng, System.Func<Vector3, bool> forbidden)
        {
            const WrackKind kind = WrackKind.Driftwood;
            int n = rng.Next(0, max + 1);
            for (int k = 0; k < n; k++)
            {
                for (int attempt = 0; attempt < Tries; attempt++)
                {
                    float x = PebbleKernel.Lerp(-1.5f, 1.5f, rng);
                    float z = path.Z(x) + PebbleKernel.Lerp(-s.HalfWidth, s.HalfWidth, rng);
                    float yaw = AlongStrandYaw(path, x, rng);
                    float length = PebbleKernel.Lerp(minLen, maxLen, rng);
                    int pieceSeed = rng.Next();
                    var pos = OnSand(x, z);
                    if (Forbids(forbidden, x, z, yaw, length)) continue;
                    bool apart = true;
                    for (int i = 0; i < pieces.Count && apart; i++)
                    {
                        var o = pieces[i];
                        float dx = pos.x - o.Position.x, dz = pos.z - o.Position.z;
                        float need = 0.5f * (length + o.Length) + 0.02f;
                        if (dx * dx + dz * dz < need * need) apart = false;
                    }
                    if (!apart) continue;
                    pieces.Add(new WrackPiece(kind, pos, yaw, length, pieceSeed, 0));
                    break;
                }
            }
        }

        // The tide's drift things, on the strand's near edge (the shells' side): a feather and a piece of driftwood lie along the strand, the rest any way.
        static void LayDrift(List<DriftSpot> drift, List<WrackPiece> sticks, Beach beach, WrackSettings s, WrackPath path,
            System.Random rng, System.Func<Vector3, bool> forbidden, out int asked, out int retried)
        {
            int m = rng.Next(0, s.MaxDrift + 1);
            asked = m; retried = 0;
            for (int k = 0; k < m; k++)
            {
                int thingSeed = rng.Next(1, int.MaxValue);
                var key = new FoundKey(thingSeed, FoundGenerators.CurrentDrift, beach);
                var species = DriftGeneratorV300.SpeciesFor(key);
                float length = DriftGeneratorV300.LengthFor(key);
                bool along = species == DriftSpecies.Feather || species == DriftSpecies.Driftwood;
                bool laid = false;
                for (int attempt = 0; attempt < Tries; attempt++)
                {
                    float x = PebbleKernel.Lerp(-0.95f, 0.95f, rng);
                    float z = path.Z(x) - path.HalfWidth - PebbleKernel.Lerp(0f, 0.08f, rng);
                    float yaw = along ? AlongStrandYaw(path, x, rng) : PebbleKernel.Lerp(0f, 360f, rng);
                    var pos = OnSand(x, z);
                    if (Forbids(forbidden, x, z, yaw, length)) continue;
                    bool apart = true;
                    for (int i = 0; i < sticks.Count && apart; i++) apart = Apart(pos, length, sticks[i].Position, sticks[i].Length);
                    for (int i = 0; i < drift.Count && apart; i++) apart = Apart(pos, length, drift[i].Position, drift[i].Length);
                    if (!apart) continue;
                    drift.Add(new DriftSpot(key, species, pos, yaw, length));
                    laid = true;
                    if (attempt > 0) retried++;
                    break;
                }
                if (!laid) retried++;   // given up after every try
            }
        }

        static bool Apart(Vector3 a, float lengthA, Vector3 b, float lengthB)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            float need = 0.5f * (lengthA + lengthB) + 0.02f;
            return dx * dx + dz * dz >= need * need;
        }

        /// <summary>True when the piece's centre or either end (half its length along its yaw) is forbidden: a stick or a frond must not overhang a forbidden spot.</summary>
        static bool Forbids(System.Func<Vector3, bool> forbidden, float x, float z, float yaw, float length)
        {
            if (forbidden == null) return false;
            // Unity's yaw sends +x to (cos, -sin) in xz.
            float ya = yaw * Mathf.Deg2Rad;
            float hx = 0.5f * length * Mathf.Cos(ya), hz = -0.5f * length * Mathf.Sin(ya);
            return forbidden(OnSand(x, z)) || forbidden(OnSand(x + hx, z + hz)) || forbidden(OnSand(x - hx, z - hz));
        }

        static Vector3 OnSand(float x, float z) => new Vector3(x, SandRelief.Height(x, z), z);

        /// <summary>True when `point` (xz) is within SolidMargin of a solid piece (a stick of driftwood): a found thing must not lie there.</summary>
        public static bool Blocks(IReadOnlyList<WrackPiece> pieces, Vector3 point)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i];
                float dist, radius;
                switch (p.Kind)
                {
                    case WrackKind.Driftwood:
                    {
                        float a = p.Yaw * Mathf.Deg2Rad;
                        // The stick's length lies along local +x; Unity's yaw sends +x to (cos, -sin) in xz.
                        float ax = Mathf.Cos(a), az = -Mathf.Sin(a);
                        float rx = point.x - p.Position.x, rz = point.z - p.Position.z;
                        float t = Mathf.Clamp(rx * ax + rz * az, -0.5f * p.Length, 0.5f * p.Length);
                        float ex = rx - t * ax, ez = rz - t * az;
                        dist = Mathf.Sqrt(ex * ex + ez * ez);
                        radius = 0.02f + 0.03f * p.Length;   // the stick's thickness plus its bow (up to 0.06 of its length, which Finish splits either side of the segment)
                        break;
                    }
                    default: continue;
                }
                if (dist - radius < SolidMargin) return true;
            }
            return false;
        }
    }
}
