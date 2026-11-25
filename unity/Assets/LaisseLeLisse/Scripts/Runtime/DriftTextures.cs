using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Deterministic texture bake for a drift look, pure (any thread). The texel loop is the shell bake's: latitude from
    /// the row, longitude from the column, noise on the unit direction so the seam is continuous. A thing is a flat
    /// plate read pole to pole: the upper half is its top face, the lower half its underside. On a face, rho is 0 at the
    /// middle and 1 at the rim, and (px, pz) are plane coordinates with the length along px.
    /// FROZEN with generator 300 (by eye, 2026-11-12): a changed expression, number or seed here changes every kept drift thing; a new look is a new generator version.
    /// </summary>
    public static class DriftTextures
    {
        const int SeedTone = 3;       // same tone noise as the stone bake
        const int SeedSmooth = 21;    // dry smoothness
        const int SeedGrain = 22;     // driftwood grain
        const int SeedKnots = 23;     // driftwood knots
        const int SeedSplits = 24;    // feather splits
        const int SeedMottle = 25;    // crab mottle
        const int SeedGranules = 26;  // crab granules
        const int SeedLeather = 27;   // purse leather

        public static FoundTextureData Bake(DriftLook look, int seed, int size)
        {
            var p = look.Palette;
            int n = size * size;
            var relief = new float[n];
            var reliefBytes = new byte[n];
            var albedo = new Color32[n];
            var wet = new Color32[n];
            var mask = new Color32[n];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float lat = (v - 0.5f) * Mathf.PI;
                float cosPhi = Mathf.Cos(lat), sinPhi = Mathf.Sin(lat);
                bool top = lat >= 0f;
                float rho = 1f - Mathf.Abs(lat) / (Mathf.PI / 2f);
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float around = (u - 0.5f) * 2f * Mathf.PI;
                    var d = new Vector3(cosPhi * Mathf.Cos(around), sinPhi, cosPhi * Mathf.Sin(around));
                    int i = y * size + x;
                    float px = rho * Mathf.Cos(around), pz = rho * Mathf.Sin(around);

                    float tone = 1f + 0.08f * Noise3.Fbm(d * 2f, seed + SeedTone, 2);
                    Color c = (top ? look.Top : look.Under) * tone;
                    float rel = 0.5f;

                    switch (p.Species)
                    {
                        case DriftSpecies.Driftwood:
                        {
                            // Grain along the length, the same on both faces; a few darker knots.
                            float g = Noise3.Fbm(new Vector3(px * 3f, pz * 40f, 0f), seed + SeedGrain, 2);
                            c = Color.Lerp(c, look.Accent, PebbleTextures.SmoothStep(0f, 0.5f, g) * 0.5f);
                            rel = 0.5f + 0.4f * g;
                            if (Noise3.Fbm(d * 5f, seed + SeedKnots, 2) > 0.45f) { c *= 0.7f; rel -= 0.2f; }
                            break;
                        }
                        case DriftSpecies.Cuttlebone:
                        {
                            if (top)
                            {
                                // Chalk with faint lines across the length, and a horny margin.
                                float s = Mathf.Sin(px * 70f + look.Phase);
                                c *= 0.96f + 0.04f * s;
                                rel = 0.5f + 0.1f * s;
                                if (rho > 0.85f) c = Color.Lerp(c, look.Accent, PebbleTextures.SmoothStep(0.85f, 0.95f, rho));
                            }
                            else rel = 0.5f + 0.25f * Mathf.Sin(px * 100f);   // finer ridges underneath
                            break;
                        }
                        case DriftSpecies.Feather:
                        {
                            float az = Mathf.Abs(pz);
                            float s = Mathf.Sin((px + 0.6f * az) * 90f);   // barbs slant back from the quill
                            c *= 0.92f + 0.08f * s;
                            rel = 0.45f + 0.3f * s;
                            if (az > 0.3f && Noise3.Fbm(new Vector3(px * 6f + look.Phase, pz * 3f, 0f), seed + SeedSplits, 2) > 0.35f)
                            {
                                c = Color.Lerp(c, look.Accent, 0.5f);   // the barbs have parted: the dark shows through
                                rel = 0.1f;
                            }
                            if (px > 0.6f) c = Color.Lerp(c, look.Accent, PebbleTextures.SmoothStep(0.6f, 1f, px) * 0.6f);   // a darker tip
                            if (az < 0.05f) { c = look.Under * tone; rel = 0.9f; }   // the quill
                            if (!top) c *= 1.08f;   // the underside is paler
                            break;
                        }
                        case DriftSpecies.CrabMoult:
                        {
                            if (top)
                            {
                                c = Color.Lerp(c, look.Accent * tone, PebbleTextures.SmoothStep(-0.1f, 0.4f, Noise3.Fbm(d * 5f, seed + SeedMottle, 2)));
                                rel = 0.5f + 0.25f * Noise3.Fbm(d * 30f, seed + SeedGranules, 2);   // small granules
                                if (rho > 0.8f) c = Color.Lerp(c, look.Under, 0.4f);                  // a paler rim
                                if (Mathf.Abs(Mathf.Abs(pz) - 0.25f) < 0.04f) rel -= 0.2f;            // two shallow grooves along the length
                            }
                            break;   // the underside: the under colour, smooth
                        }
                        case DriftSpecies.MermaidsPurse:
                        {
                            // Dark leather with faint ribs along the length and an amber heart.
                            c *= 0.8f + 0.3f * Noise3.Fbm(d * 8f, seed + SeedLeather, 2);
                            rel = 0.5f + 0.15f * Mathf.Sin(pz * 60f);
                            if (rho < 0.5f) c = Color.Lerp(c, look.Accent, PebbleTextures.SmoothStep(0.5f, 0f, rho) * 0.35f);
                            break;
                        }
                    }

                    c = Clamp(c);
                    rel = Mathf.Clamp01(rel);
                    relief[i] = rel;
                    reliefBytes[i] = (byte)Mathf.RoundToInt(255f * rel);
                    Color srgb = c.gamma;
                    albedo[i] = srgb;

                    Color.RGBToHSV(srgb, out float hh, out float ss, out float vv);
                    var w = Color.HSVToRGB(hh, Mathf.Clamp01(ss * p.WetSaturation), Mathf.Clamp01(vv * p.WetValue));
                    w.a = 1f;
                    wet[i] = w;

                    float smooth = Mathf.Lerp(p.DrySmoothMin, p.DrySmoothMax, Mathf.Clamp01(Noise3.Fbm(d * 8f, seed + SeedSmooth, 2) * 0.5f + 0.5f));
                    // The stone's mask: no metal, a little occlusion in the low places, the dry smoothness in alpha.
                    mask[i] = new Color(0f, Mathf.Clamp01(0.85f + 0.15f * rel), 0f, Mathf.Clamp01(smooth));
                }
            }

            return new FoundTextureData
            {
                Size = size, Albedo = albedo, WetAlbedo = wet, Mask = mask, Relief = reliefBytes,
                Normal = PebbleTextures.NormalsFromHeight(relief, size, size * 0.012f * p.Relief),
            };
        }

        static Color Clamp(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }
}
