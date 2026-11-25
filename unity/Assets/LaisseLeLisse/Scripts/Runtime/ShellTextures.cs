using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Deterministic texture bake for a shell look, pure (any thread). The texel loop is the stone bake's: v from the row,
    /// latitude = (v - 0.5) pi, longitude = (u - 0.5) 2 pi, noise on the unit direction so the seam is continuous.
    /// A cap's apex is at latitude +90 degrees (its outside is the upper half, its inside the lower half); a coil runs from
    /// -80 to +80 degrees along its outside and its mouth is above 80 degrees.
    /// The noise seed offsets below are part of generator 100's frozen contract.
    /// </summary>
    public static class ShellTextures
    {
        const int SeedTone = 3;       // same tone noise as the stone bake
        const int SeedRibs = 11;      // ribs wander
        const int SeedRings = 12;     // growth lines wander
        const int SeedFine = 13;      // fine grain of the relief
        const int SeedBands = 14;     // bands break up
        const int SeedSmooth = 15;    // chalk smoothness
        const int SeedInside = 16;    // the inside's faint relief
        const int SeedNacre = 17;     // thin-film drift
        const int SeedMottle = 18;    // mottling (optional)

        const float MouthLat = 80f * Mathf.Deg2Rad;
        static readonly Color HoleColor = PebbleKernel.FromHex("1A1614");   // computed once: a Color is immutable, so safe on workers

        public static FoundTextureData Bake(ShellLook look, int seed, int size)
        {
            var p = look.Palette;
            bool cap = p.Form == ShellForm.Cap;
            bool pod = p.Form == ShellForm.Pod;   // read pole to pole, no inside
            int holes = cap ? p.Holes : 0;
            var holeAlong = new float[holes];
            var holeRadius = new float[holes];
            for (int k = 0; k < holes; k++)
            {
                holeAlong[k] = 0.93f * Mathf.Pow(0.86f, k);
                holeRadius[k] = 0.035f * Mathf.Pow(0.86f, k);
            }
            int n = size * size;
            var relief = new float[n];
            var reliefBytes = new byte[n];
            var albedo = new Color32[n];
            var wet = new Color32[n];
            var inner = new Color32[n];
            var mask = new Color32[n];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float lat = (v - 0.5f) * Mathf.PI;
                float cosPhi = Mathf.Cos(lat), sinPhi = Mathf.Sin(lat);
                bool inside = pod ? false : cap ? lat < 0f : lat > MouthLat;
                float along = pod ? Mathf.Clamp01(lat / Mathf.PI + 0.5f)
                                  : cap ? 1f - Mathf.Abs(lat) / (Mathf.PI / 2f) : Mathf.Clamp01((lat + MouthLat) / (2f * MouthLat));
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float around = (u - 0.5f) * 2f * Mathf.PI;
                    var d = new Vector3(cosPhi * Mathf.Cos(around), sinPhi, cosPhi * Mathf.Sin(around));
                    int i = y * size + x;

                    // An ormer's painted holes: the nearest one by distance over radius (q < 1 is the hole, below 1.8 its rim).
                    float q = float.MaxValue;
                    for (int k = 0; k < holes; k++)
                    {
                        float dAround = WrapDelta(around, p.HoleAngle) * holeAlong[k] * 0.6f;
                        float dAlong = along - holeAlong[k];
                        q = Mathf.Min(q, Mathf.Sqrt(dAround * dAround + dAlong * dAlong) / holeRadius[k]);
                    }
                    bool hole = q < 1f;

                    // A cowrie's mouth underneath.
                    float lips = 0f, core = 0f;
                    if (pod && p.Slit)
                    {
                        float dA = Mathf.Abs(WrapDelta(around, Mathf.PI / 2f));
                        lips = PebbleTextures.SmoothStep(0.22f, 0.08f, dA) * PebbleTextures.SmoothStep(0.08f, 0.2f, along) * PebbleTextures.SmoothStep(0.92f, 0.8f, along);
                        core = PebbleTextures.SmoothStep(0.05f, 0.02f, dA) * lips;
                    }

                    float tone = 1f + 0.08f * Noise3.Fbm(d * 2f, seed + SeedTone, 2);

                    float rel;
                    if (inside) rel = 0.2f + 0.03f * Noise3.Fbm(d * 20f, seed + SeedInside, 2);
                    else
                    {
                        float rib = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(p.Ribs * around + look.RibJitter * Noise3.Fbm(d * 4f, seed + SeedRibs, 2)), 3f);
                        if (cap) rib *= PebbleTextures.SmoothStep(0.05f, 0.35f, along);   // the ribs fade at the apex
                        float ring = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * p.Rings * along + 3f * Noise3.Fbm(d * 3f, seed + SeedRings, 2));
                        rel = Mathf.Clamp01(0.22f + 0.6f * p.RibStrength * rib + p.RingRelief * p.RingStrength * ring + 0.08f * Noise3.Fbm(d * 40f, seed + SeedFine, 2));
                        if (core > 0f) rel *= 1f - 0.8f * core;
                    }
                    if (holes > 0)
                    {
                        if (hole) rel = 0f;
                        else if (q < 1.8f && !inside) rel = Mathf.Clamp01(rel + 0.35f * PebbleTextures.SmoothStep(1.8f, 1f, q));
                    }
                    relief[i] = rel;
                    reliefBytes[i] = (byte)Mathf.RoundToInt(255f * rel);

                    // The inner colour, everywhere: the scar (cap) or the mouth's edge (coil), then the thin film.
                    Color ic = look.Inner * tone;
                    float edge = cap ? (p.InnerEdgeAtRim ? PebbleTextures.SmoothStep(0.7f, 1f, along) : PebbleTextures.SmoothStep(0.45f, 0.15f, along)) : PebbleTextures.SmoothStep(0.75f, 1f, along);
                    ic = Color.Lerp(ic, look.Inner2, edge);
                    if (p.Nacre > 0f)
                    {
                        float k = 1.5f * along + 0.6f * Noise3.Fbm(d * 2f, seed + SeedNacre, 2);
                        var film = new Color(0.75f + 0.25f * Mathf.Cos(2f * Mathf.PI * k),
                                             0.75f + 0.25f * Mathf.Cos(2f * Mathf.PI * (k + 0.33f)),
                                             0.75f + 0.25f * Mathf.Cos(2f * Mathf.PI * (k + 0.67f)), 1f);
                        ic = Color.Lerp(ic, film, p.Nacre);
                    }
                    ic = Clamp(ic);
                    if (hole) ic = HoleColor;
                    inner[i] = ic.gamma;

                    Color c;
                    float smooth;
                    if (inside) { c = ic; smooth = p.InnerSmooth; }
                    else
                    {
                        // Bands: stripes along the ribs or the growth lines, broken up by noise (stripe 0.7, noise 0.3).
                        float stripe = p.BandsAround ? Mathf.Sin(p.Ribs * 0.5f * around + look.BandPhase)
                                                     : Mathf.Sin(2f * Mathf.PI * p.Rings * 0.5f * along + look.BandPhase);
                        float band = PebbleTextures.SmoothStep(0.1f, 0.5f, 0.7f * stripe + 0.3f * Noise3.Fbm(d * 6f, seed + SeedBands, 2));
                        c = look.Outer * tone;
                        c = Color.Lerp(c, look.Band, p.BandStrength * band);
                        if (p.Mottle > 0f)
                            c = Color.Lerp(c, look.Mottle * tone, p.Mottle * PebbleTextures.SmoothStep(-0.1f, 0.35f, Noise3.Fbm(d * 3f, seed + SeedMottle, 3)));
                        if (pod && p.Spots > 0)
                        {
                            float dAround = WrapDelta(around, -Mathf.PI / 2f) * 0.5f;
                            for (int k = 0; k < p.Spots; k++)
                            {
                                float dAlong = along - (k + 1f) / (p.Spots + 1f);
                                c = Color.Lerp(c, look.Band, 0.85f * PebbleTextures.SmoothStep(0.07f, 0.042f, Mathf.Sqrt(dAround * dAround + dAlong * dAlong)));
                            }
                        }
                        if (pod && p.Slit)
                        {
                            c = Color.Lerp(c, look.Inner2, lips);
                            c = Color.Lerp(c, look.Band, core);
                        }
                        c = Color.Lerp(c, Color.white, 0.2f * rel * rel);   // crests go paler
                        c = Clamp(c);
                        smooth = Mathf.Lerp(p.ChalkSmoothMin, p.ChalkSmoothMax, Mathf.Clamp01(Noise3.Fbm(d * 8f, seed + SeedSmooth, 2) * 0.5f + 0.5f));
                    }
                    if (hole) { c = HoleColor; smooth = 0.3f; }
                    Color srgb = c.gamma;
                    albedo[i] = srgb;

                    Color.RGBToHSV(srgb, out float hh, out float ss, out float vv);
                    var w = Color.HSVToRGB(hh, Mathf.Clamp01(ss * p.WetSaturation), Mathf.Clamp01(vv * p.WetValue));
                    w.a = 1f;
                    wet[i] = w;

                    mask[i] = new Color(0f, Mathf.Clamp01(0.8f + 0.2f * rel), 0f, Mathf.Clamp01(smooth));
                }
            }

            return new FoundTextureData
            {
                Size = size, Albedo = albedo, WetAlbedo = wet, Inner = inner, Mask = mask, Relief = reliefBytes,
                Normal = PebbleTextures.NormalsFromHeight(relief, size, size * 0.012f),
            };
        }

        /// <summary>The smallest signed angle from b to a, in (-PI, PI].</summary>
        static float WrapDelta(float a, float b)
        {
            float d = a - b;
            while (d > Mathf.PI) d -= 2f * Mathf.PI;
            while (d <= -Mathf.PI) d += 2f * Mathf.PI;
            return d;
        }

        static Color Clamp(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }
}
