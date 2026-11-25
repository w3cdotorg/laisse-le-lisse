using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Seeded 3D gradient (Perlin-style) noise in [-1, 1]. Pure C#, no static mutable state,
    /// safe to call from any thread. Every shipped pebble generator version depends on this
    /// function staying bit-for-bit identical: never change it, add a Noise3V2 instead.
    /// </summary>
    public static class Noise3
    {
        public static float Gradient(Vector3 p, int seed)
        {
            int x0 = FloorToInt(p.x), y0 = FloorToInt(p.y), z0 = FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);

            float n000 = Dot(Hash(x0, y0, z0, seed), fx, fy, fz);
            float n100 = Dot(Hash(x0 + 1, y0, z0, seed), fx - 1f, fy, fz);
            float n010 = Dot(Hash(x0, y0 + 1, z0, seed), fx, fy - 1f, fz);
            float n110 = Dot(Hash(x0 + 1, y0 + 1, z0, seed), fx - 1f, fy - 1f, fz);
            float n001 = Dot(Hash(x0, y0, z0 + 1, seed), fx, fy, fz - 1f);
            float n101 = Dot(Hash(x0 + 1, y0, z0 + 1, seed), fx - 1f, fy, fz - 1f);
            float n011 = Dot(Hash(x0, y0 + 1, z0 + 1, seed), fx, fy - 1f, fz - 1f);
            float n111 = Dot(Hash(x0 + 1, y0 + 1, z0 + 1, seed), fx - 1f, fy - 1f, fz - 1f);

            float x00 = Lerp(n000, n100, u), x10 = Lerp(n010, n110, u);
            float x01 = Lerp(n001, n101, u), x11 = Lerp(n011, n111, u);
            float y0v = Lerp(x00, x10, v), y1v = Lerp(x01, x11, v);
            float n = Lerp(y0v, y1v, w);
            // 3D Perlin with the 12 edge gradients stays within about +/-0.87; rescale and clamp.
            n *= 1.15f;
            return n < -1f ? -1f : (n > 1f ? 1f : n);
        }

        public static float Fbm(Vector3 p, int seed, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0f, amp = 1f, total = 0f, freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Gradient(p * freq, seed + i * 1013);
                total += amp;
                amp *= gain;
                freq *= lacunarity;
            }
            return total > 0f ? sum / total : 0f;
        }

        static int FloorToInt(float f) { int i = (int)f; return f < i ? i - 1 : i; }
        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        static int Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 0x8DA6B343u ^ (uint)y * 0xD8163841u ^ (uint)z * 0xCB1AB31Fu ^ (uint)seed * 0x9E3779B9u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (int)(h & 15u);
            }
        }

        // Perlin's 12 edge gradients, folded over 16 cases.
        static float Dot(int h, float x, float y, float z)
        {
            switch (h)
            {
                case 0: return x + y; case 1: return -x + y; case 2: return x - y; case 3: return -x - y;
                case 4: return x + z; case 5: return -x + z; case 6: return x - z; case 7: return -x - z;
                case 8: return y + z; case 9: return -y + z; case 10: return y - z; case 11: return -y - z;
                case 12: return x + y; case 13: return -y + z; case 14: return -x + y; default: return -y - z;
            }
        }
    }
}
