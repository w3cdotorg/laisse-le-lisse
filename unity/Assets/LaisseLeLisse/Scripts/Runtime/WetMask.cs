using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Where the tongue has passed. One "wet until" time per texel in the pebble's UV space;
    /// the weight ramps from 1 down to 0 over DryingSeconds (spec §3.4: dries in a minute or so).
    /// U wraps around the pebble, V is clamped at the poles.
    /// </summary>
    public sealed class WetMask
    {
        public readonly int Size;
        public readonly float DryingSeconds;

        readonly float[] wetUntil;
        float maxUntil = float.NegativeInfinity;

        public WetMask(int size, float dryingSeconds = 75f)
        {
            Size = size;
            DryingSeconds = dryingSeconds;
            wetUntil = new float[size * size];
            for (int i = 0; i < wetUntil.Length; i++) wetUntil[i] = float.NegativeInfinity;
        }

        /// <summary>
        /// Wet a cap of the pebble around a direction (pebble-local, normalised): every texel whose own
        /// direction lies within radiusRadians, with a soft edge. Unlike Paint's UV disc, the wetted
        /// surface is the same at a UV pole and at the equator (2026-11-06: a lick landing near a pole
        /// left no visible mark).
        /// </summary>
        public void PaintDirection(Vector3 dir, float radiusRadians, float now)
        {
            dir = dir.normalized;
            EnsureTables();
            float cosOuter = Mathf.Cos(radiusRadians), cosInner = Mathf.Cos(radiusRadians * 0.6f);
            float dirLat = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f));
            int yMin = Mathf.Max(0, Mathf.FloorToInt(((dirLat - radiusRadians) / Mathf.PI + 0.5f) * Size) - 1);
            int yMax = Mathf.Min(Size - 1, Mathf.CeilToInt(((dirLat + radiusRadians) / Mathf.PI + 0.5f) * Size) + 1);
            for (int y = yMin; y <= yMax; y++)   // rows outside the cap's latitude band cannot be inside it
            {
                float ny = sinLat[y], r = cosLat[y];
                for (int x = 0; x < Size; x++)
                {
                    float nx = r * cosLon[x], nz = r * sinLon[x];
                    float c = nx * dir.x + ny * dir.y + nz * dir.z;
                    if (c <= cosOuter) continue;
                    float a = c >= cosInner ? 1f : (c - cosOuter) / (cosInner - cosOuter);
                    float until = now + DryingSeconds * a;
                    int i = y * Size + x;
                    if (until > wetUntil[i]) wetUntil[i] = until;
                    if (until > maxUntil) maxUntil = until;
                }
            }
        }

        float[] sinLat, cosLat, cosLon, sinLon;   // the texel directions, once per mask (UvOf: v = asin(n.y)/pi + 0.5, u = atan2(n.z, n.x)/2pi + 0.5)

        void EnsureTables()
        {
            if (sinLat != null) return;
            sinLat = new float[Size]; cosLat = new float[Size]; cosLon = new float[Size]; sinLon = new float[Size];
            for (int i = 0; i < Size; i++)
            {
                float lat = ((i + 0.5f) / Size - 0.5f) * Mathf.PI;
                sinLat[i] = Mathf.Sin(lat); cosLat[i] = Mathf.Cos(lat);
                float lon = ((i + 0.5f) / Size - 0.5f) * 2f * Mathf.PI;
                cosLon[i] = Mathf.Cos(lon); sinLon[i] = Mathf.Sin(lon);
            }
        }

        public void Paint(Vector2 uv, float radiusUv, float now)
        {
            float core = radiusUv * 0.6f;
            int yMin = Mathf.Max(0, Mathf.FloorToInt((uv.y - radiusUv) * Size) - 1);
            int yMax = Mathf.Min(Size - 1, Mathf.CeilToInt((uv.y + radiusUv) * Size) + 1);
            int xMin = Mathf.FloorToInt((uv.x - radiusUv) * Size) - 1;
            int xMax = Mathf.CeilToInt((uv.x + radiusUv) * Size) + 1;
            if (xMax - xMin >= Size) { xMin = 0; xMax = Size - 1; }
            for (int y = yMin; y <= yMax; y++)
            {
                float dv = (y + 0.5f) / Size - uv.y;
                for (int xi = xMin; xi <= xMax; xi++)
                {
                    int x = ((xi % Size) + Size) % Size;
                    float du = Mathf.Abs((x + 0.5f) / Size - uv.x);
                    du = Mathf.Min(du, 1f - du);
                    float dist = Mathf.Sqrt(du * du + dv * dv);
                    float a = 1f - SmoothStep(core, radiusUv, dist);
                    if (a <= 0f) continue;
                    float until = now + DryingSeconds * a;
                    int i = y * Size + x;
                    if (until > wetUntil[i]) wetUntil[i] = until;
                    if (until > maxUntil) maxUntil = until;
                }
            }
        }

        public float Weight(int x, int y, float now) => Mathf.Clamp01((wetUntil[y * Size + x] - now) / DryingSeconds);

        public bool AnyWet(float now) => maxUntil > now;

        public void WriteR8(float now, byte[] dst)
        {
            for (int i = 0; i < wetUntil.Length; i++)
            {
                float w = (wetUntil[i] - now) / DryingSeconds;
                dst[i] = w <= 0f ? (byte)0 : (w >= 1f ? (byte)255 : (byte)Mathf.RoundToInt(w * 255f));
            }
        }

        static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
