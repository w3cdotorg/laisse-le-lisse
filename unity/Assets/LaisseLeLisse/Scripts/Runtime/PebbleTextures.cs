using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Baked texel arrays, size x size, row-major from v = 0. Pure data, no Unity objects.</summary>
    public sealed class FoundTextureData
    {
        public int Size;
        public Color32[] Albedo;      // sRGB
        public Color32[] WetAlbedo;   // sRGB
        public Color32[] Normal;      // tangent space, linear
        public Color32[] Mask;        // HDRP mask map: R metallic, G AO, B detail, A smoothness, linear
        public Color32[] Inner;       // sRGB: what is under the surface as found (a shell's porcelain or nacre); null for a stone
        public byte[] Relief;         // Size x Size, 0..255: how high the surface stands (ribs high), what wears first; null for a stone
    }

    public sealed class FoundTextureSet
    {
        public Texture2D Albedo, WetAlbedo, Normal, Mask;
        /// <summary>Null when the data has none; made and destroyed with the others.</summary>
        public Texture2D Inner;

        /// <summary>Main thread: makes the textures of a bake (mipmaps, sRGB for the albedos).</summary>
        public static FoundTextureSet From(FoundTextureData data)
        {
            return new FoundTextureSet
            {
                Albedo = Make(data.Albedo, data.Size, false, "PebbleAlbedo"),
                WetAlbedo = Make(data.WetAlbedo, data.Size, false, "PebbleWetAlbedo"),
                Normal = Make(data.Normal, data.Size, true, "PebbleNormal"),
                Mask = Make(data.Mask, data.Size, true, "PebbleMask"),
                Inner = data.Inner != null ? Make(data.Inner, data.Size, false, "FoundInner") : null,
            };
        }

        static Texture2D Make(Color32[] pixels, int size, bool linear, string name)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, linear) { name = name, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        public void Destroy()
        {
            foreach (var t in new[] { Albedo, WetAlbedo, Normal, Mask, Inner })
            {
                if (t == null) continue;
                if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            }
            Albedo = WetAlbedo = Normal = Mask = Inner = null;
        }
    }

    /// <summary>
    /// Deterministic texture bake for a pebble look. Bake is pure C# and may run on a worker
    /// thread; FoundTextureSet.From must run on the main thread. Texel (x, y) maps to the spherical UV of
    /// PebbleKernel.UvOf and all noise is sampled on the unit direction, so the seam is continuous.
    /// Part of the frozen generator contract: changing the numbers changes every kept pebble.
    /// </summary>
    public static class PebbleTextures
    {
        /// <summary>
        /// Family patterns (plan 2c). Frozen with generator V3, the only generator. Albedo and mask are painted per
        /// pattern; the mask's alpha holds the absolute dry smoothness (the material remaps it
        /// upward as the pebble is polished); wet albedo darkens and saturates per family.
        /// </summary>
        public static FoundTextureData Bake(PebbleLook look, int seed, int size)
        {
            int n = size * size;
            var height = new float[n];
            var albedo = new Color32[n];
            var wet = new Color32[n];
            var mask = new Color32[n];
            var rng = new System.Random(PebbleKernel.MixSeed(seed));   // System.Random uses |seed|
            var o = new Vector3((float)(rng.NextDouble() * 100.0), (float)(rng.NextDouble() * 100.0), (float)(rng.NextDouble() * 100.0));
            float scale = Mathf.Max(0.1f, look.PatternScale), strength = look.PatternStrength;
            Vector3 axis = new Vector3(Mathf.Cos(o.x), Mathf.Sin(o.x) * 0.3f, Mathf.Sin(o.z)).normalized;
            Color mica = new Color(0.02f, 0.02f, 0.022f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float phi = (v - 0.5f) * Mathf.PI;
                float cosPhi = Mathf.Cos(phi), sinPhi = Mathf.Sin(phi);
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float theta = (u - 0.5f) * 2f * Mathf.PI;
                    var d = new Vector3(cosPhi * Mathf.Cos(theta), sinPhi, cosPhi * Mathf.Sin(theta));
                    int i = y * size + x;

                    float h = Noise3.Fbm(d * 9f, seed, 3) * look.Grain * 0.5f;
                    float tone = 1f + 0.08f * Noise3.Fbm(d * 2f, seed + 3, 2);
                    Color c = look.Base * tone;
                    float smooth = 0.5f;   // 0..1 within the family's dry range
                    float matte = 0f;      // absolute override toward matte (flint chalk cortex)
                    switch (look.Pattern)
                    {
                        case PebblePattern.Speckle:
                        {
                            float f1 = Noise3.Fbm(d * scale, seed + 4, 1);
                            float f2 = Noise3.Fbm(d * scale * 1.7f + o, seed + 5, 1);
                            float f3 = Noise3.Fbm(d * scale * 3f, seed + 6, 1);
                            if (f1 > 0.25f) c = look.Accent * tone;
                            else if (f2 > 0.3f) c = look.Accent2 * tone;
                            if (f3 > 0.55f * (2f - strength)) { c = mica; smooth = 0.95f; }
                            else smooth = 0.5f + 0.3f * h;
                            break;
                        }
                        case PebblePattern.Veins:
                        {
                            float vein = 1f - SmoothStep(0f, 0.035f * strength, Mathf.Abs(Noise3.Fbm(d * scale + o, seed + 4, 2)));
                            c = Color.Lerp(c, look.Accent, vein);
                            h += 0.3f * vein * look.Grain;
                            smooth = 0.5f + 0.3f * vein;
                            break;
                        }
                        case PebblePattern.Foliation:
                        {
                            float stripe = Mathf.Sin(Vector3.Dot(d, axis) * scale + 2f * Noise3.Fbm(d * 3f, seed + 4, 2));
                            c = look.Base * tone * (1f + 0.06f * stripe);
                            smooth = 0.5f + 0.4f * stripe;
                            if (Noise3.Fbm(d * 70f, seed + 6, 1) > 0.6f) { c = look.Accent; smooth = 0.95f; }
                            break;
                        }
                        case PebblePattern.Waxy:
                        {
                            float blotch = SmoothStep(-0.2f, 0.4f, Noise3.Fbm(d * scale + o, seed + 4, 2));
                            c = Color.Lerp(c, look.Accent * tone, blotch);
                            smooth = 0.75f;
                            float chalk = SmoothStep(0.42f, 0.56f, Noise3.Fbm(d * 1.2f, seed + 7, 1));   // a small, soft-edged chalk cortex
                            if (chalk > 0f) { c = Color.Lerp(c, look.Accent2 * tone, chalk); matte = chalk; h *= 1f + chalk; }
                            break;
                        }
                        default:
                        {
                            float s = 0.08f * look.Speckle * Noise3.Fbm(d * 60f, seed + 1, 1);
                            c = new Color(c.r + s, c.g + s, c.b + s, 1f);
                            smooth = 0.5f + 0.25f * h;
                            break;
                        }
                    }
                    c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                    height[i] = h;
                    Color srgb = c.gamma;
                    albedo[i] = srgb;

                    Color.RGBToHSV(srgb, out float hh, out float ss, out float vv);
                    var w = Color.HSVToRGB(hh, Mathf.Clamp01(ss * look.WetSaturation), Mathf.Clamp01(vv * look.WetValue));
                    w.a = 1f;
                    wet[i] = w;

                    float dry = Mathf.Lerp(look.DrySmoothMin, look.DrySmoothMax, Mathf.Clamp01(smooth));
                    if (smooth >= 0.95f) dry = Mathf.Max(dry, 0.9f);   // mica and gold flecks glint whatever the family
                    dry = Mathf.Lerp(dry, 0.2f, matte);                  // the flint's chalk cortex is matte whatever the family
                    mask[i] = new Color(0f, Mathf.Clamp01(0.85f + 0.15f * h), 0f, Mathf.Clamp01(dry));
                }
            }

            return new FoundTextureData { Size = size, Albedo = albedo, WetAlbedo = wet, Normal = NormalsFromHeight(height, size, size * 0.004f), Mask = mask };
        }

        internal static Color32[] NormalsFromHeight(float[] height, int size, float k)
        {
            var normal = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int yUp = Mathf.Min(y + 1, size - 1), yDown = Mathf.Max(y - 1, 0);
                for (int x = 0; x < size; x++)
                {
                    int xR = (x + 1) % size, xL = (x - 1 + size) % size;
                    float dhdx = (height[y * size + xR] - height[y * size + xL]) * k;
                    float dhdy = (height[yUp * size + x] - height[yDown * size + x]) * k;
                    var nrm = new Vector3(-dhdx, -dhdy, 1f).normalized;
                    normal[y * size + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                }
            }
            return normal;
        }

        internal static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
