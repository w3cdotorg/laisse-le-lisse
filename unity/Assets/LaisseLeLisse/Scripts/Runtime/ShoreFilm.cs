using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The thin sheet of the swash over the band where the waves run up (plan 8). The uprush is continuous from the sea:
    /// per column, the landward-most texel where the water tops the sand is the front, and everything between it and the
    /// sea is covered, so a run-up bump separated from the sea by a dry strip (plane water on a slope, plan 6b) reads as
    /// one sheet. Per texel: when it was last covered, the water depth and its distance to the front then. Opacity is the
    /// sheet's presence (1 while covered, fading over <see cref="BackwashSeconds"/> as it drains) faded out in water deeper
    /// than <see cref="DepthFadeMetres"/> (the HDRP sea renders there); foam laces the front over <see cref="FoamMetres"/>.
    /// Rows run landward (MinZ) to seaward (MaxZ). Pure, like <see cref="ShoreWetness"/>.
    /// </summary>
    public sealed class ShoreFilm
    {
        public const float BackwashSeconds = 1.2f;
        public const float FoamMetres = 0.25f;
        public const float DepthFadeMetres = 0.05f;
        /// <summary>Metres of water margin over which the front goes from bare to covered: a grid row is 2 mm of height on the 3 % slope, so a hard front drew stairs (2026-11-06).</summary>
        public const float FeatherMetres = 0.015f;
        /// <summary>
        /// Opacity of the clear sheet and of the foam. The material scales its specular by the opacity (preserve-specular
        /// off): a full mirror over the swash reflected the bright sky while HDRP's rippled shallow sea stayed dark, so the
        /// sea's own run-up read as dark pools in a bright sheet (2026-11-06, sitting captures). A faint sheen and a soft
        /// lace keep the band one body of water with the sea.
        /// </summary>
        public const float SheetAlpha = 0.25f, FoamAlpha = 0.55f;
        /// <summary>How long a plankton flash lasts (plan 20): it dies exactly at this age, so nothing lingers at a few percent.</summary>
        public const float GlowSeconds = 1.6f;

        public readonly int Width, Height;
        public readonly float HalfWidth, MinZ, MaxZ;

        readonly float[] sand, coveredAt, level, depth, fromFront, lace, column, rowSeen;
        // The memory of arrivals (plan 20), separate from the sheet's own state: when the front last reached each texel.
        readonly float[] reachedAt;
        float lastUpdate = float.NegativeInfinity;
        int quietCalls;
        bool quiet;
        /// <summary>When true, <see cref="Cover"/> remembers where the front arrives. Off, nothing is remembered and the sheet is what it always was.</summary>
        public bool TrackArrivals;
        float lastWrite = float.NegativeInfinity;
        /// <summary>A row written visible this recently still counts: with alternating columns, half of it was written one readback ago.</summary>
        const float RowMemorySeconds = 0.1f;

        public ShoreFilm(int width, int height, float halfWidth, float minZ, float maxZ, Func<float, float, float> sandHeightAt)
        {
            Width = width; Height = height; HalfWidth = halfWidth; MinZ = minZ; MaxZ = maxZ;
            int n = width * height;
            sand = new float[n]; coveredAt = new float[n]; level = new float[n]; depth = new float[n]; fromFront = new float[n]; lace = new float[n];
            column = new float[height];
            reachedAt = new float[n];
            for (int i = 0; i < n; i++) reachedAt[i] = float.NegativeInfinity;
            rowSeen = new float[height];
            for (int r = 0; r < height; r++) rowSeen[r] = float.NegativeInfinity;
            for (int i = 0; i < n; i++) coveredAt[i] = float.NegativeInfinity;
            for (int r = 0; r < height; r++)
                for (int c = 0; c < width; c++)
                {
                    int i = r * width + c;
                    sand[i] = sandHeightAt(X(c), Z(r));
                    // A fixed lace the front sweeps across: bubbles and holes of ~15 cm, never fully dark.
                    float lv = Noise3.Fbm(new Vector3(X(c) / 0.15f, 0.3f, Z(r) / 0.15f), 71, 2);
                    lace[i] = Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, lv * 1.5f + 0.5f));
                }
        }

        public float X(int c) => ((c + 0.5f) / Width * 2f - 1f) * HalfWidth;
        public float Z(int r) => MinZ + (r + 0.5f) / Height * (MaxZ - MinZ);

        /// <summary>
        /// One look at the water (world height at x, z, plus the beach's allowance), at time <paramref name="now"/>, for the
        /// columns c with c % stride == phase: the view takes half the columns per readback (the whole film cost ~3 ms of
        /// main thread and the build dropped frames, 2026-11-06).
        /// </summary>
        public void Update(Func<float, float, float> waterAt, float allowance, float now, int phase = 0, int stride = 1)
        {
            // After a pause (a first frame, the app hidden) the whole front band is "new": nothing arrives then. With alternating
            // columns the other half is looked at on the next call, so the silence lasts one call per phase.
            if (now - lastUpdate > BackwashSeconds) quietCalls = Mathf.Max(1, stride);
            lastUpdate = now;
            quiet = quietCalls > 0;
            if (quiet) quietCalls--;
            for (int c = phase; c < Width; c += stride)
            {
                float x = X(c);
                int front = -1;
                for (int r = 0; r < Height; r++)
                {
                    column[r] = waterAt(x, Z(r)) + allowance - sand[r * Width + c];
                    if (front < 0 && column[r] > 0f) front = r;
                }
                if (front < 0) continue;
                // The front between rows, where the margin crosses zero: foam and feather follow it, not the grid.
                float frontZ = Z(front);
                if (front > 0 && column[front - 1] < 0f)
                    frontZ = Mathf.Lerp(Z(front - 1), Z(front), -column[front - 1] / (column[front] - column[front - 1]));
                float deepest = 0f;   // the film fades with the deepest water met from the front seaward: once faded it stays so (plan 8b, light rims around deep crests)
                for (int r = 0; r < Height; r++)
                {
                    int i = r * Width + c;
                    float m = column[r];
                    if (r < front)
                    {
                        if (m <= -FeatherMetres) continue;   // landward and dry
                        Cover(i, now, 1f + m / FeatherMetres, 0f, frontZ - Z(r));   // the feathered edge just above the front
                    }
                    else
                    {
                        deepest = Mathf.Max(deepest, m);
                        Cover(i, now, 1f, deepest, Z(r) - frontZ);   // under the sheet, the strip to the sea included
                    }
                }
            }
        }

        void Cover(int i, float now, float lv, float d, float distanceToFront)
        {
            // A fainter pass never replaces a sheet still more present: a slow drain walking a texel down the feather would
            // otherwise re-cover it fainter at each update, and the backwash would never linger (review of plan 8).
            float presence = Presence(i, now);
            if (lv < presence) return;
            // Only the front arrives: a texel in the front's zone (the 25 cm behind it, or the half of the feather nearest it: on a 3 %
            // slope the feather is 50 cm wide and a texel is covered, faintly, long before the front is on it) that was not there
            // before: no presence left, or last covered further out in the feather. A bridged dry strip, far behind the front, does not light.
            if (TrackArrivals && !quiet && lv >= 0.5f && Mathf.Abs(distanceToFront) <= FoamMetres && (presence <= 0f || level[i] < 0.5f)) reachedAt[i] = now;
            coveredAt[i] = now; level[i] = Mathf.Clamp01(lv); depth[i] = d; fromFront[i] = Mathf.Abs(distanceToFront);
        }

        float Presence(int i, float now)
        {
            float age = now - coveredAt[i];
            if (age < 0f || float.IsNegativeInfinity(coveredAt[i])) return 0f;
            return level[i] * Mathf.Clamp01(1f - age / BackwashSeconds);
        }

        public float Opacity(int c, int r, float now)
        {
            int i = r * Width + c;
            float deepFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DepthFadeMetres * 0.5f, DepthFadeMetres, depth[i]));
            return Presence(i, now) * deepFade;
        }

        /// <summary>0..1: how much plankton light the texel gives at <paramref name="now"/>, from the moment the front reached it; 0 before, after <see cref="GlowSeconds"/>, and where it never was reached.</summary>
        public float Glow(int c, int r, float now) => GlowAt(r * Width + c, now);

        float GlowAt(int i, float now)
        {
            float age = now - reachedAt[i];
            if (age < 0f || age >= GlowSeconds) return 0f;
            return lace[i] * Mathf.Exp(-age / (GlowSeconds / 3f)) * (1f - age / GlowSeconds);
        }

        /// <summary>
        /// RGBA32 for the emissive picture: RGB = colour times the glow, A = 255. Columns phase, phase + stride, ...; the others
        /// are left as they are. A row where anything glows counts as seen, so that the view still draws it once its sheet is gone.
        /// </summary>
        public void WriteGlow(float now, byte[] dst, Color32 colour, int phase = 0, int stride = 1)
        {
            if (now > lastWrite) lastWrite = now;
            const float Visible = 1f / 255f;
            for (int r = 0; r < Height; r++)
                for (int c = phase; c < Width; c += stride)
                {
                    int i = r * Width + c, k = i * 4;
                    float age = now - reachedAt[i];
                    dst[k + 3] = 255;
                    if (age < 0f || age >= GlowSeconds) { dst[k] = dst[k + 1] = dst[k + 2] = 0; continue; }
                    float g = GlowAt(i, now);
                    if (g <= Visible) { dst[k] = dst[k + 1] = dst[k + 2] = 0; continue; }
                    rowSeen[r] = now;
                    dst[k] = (byte)Mathf.RoundToInt(colour.r * g); dst[k + 1] = (byte)Mathf.RoundToInt(colour.g * g); dst[k + 2] = (byte)Mathf.RoundToInt(colour.b * g);
                }
        }

        public float Foam(int c, int r, float now)
        {
            int i = r * Width + c;
            return Presence(i, now) * Mathf.Clamp01(1f - fromFront[i] / FoamMetres);
        }

        /// <summary>
        /// RGBA32: the sheet's tint with foam over it, opacity in A. The tint is the wet sand's own colour: the sheet adds
        /// gloss and foam, never a darker body. A darker sheet (and, briefly, one thickening to the sea's colour) drew
        /// pools of its own, cut off from the sea by HDRP's clear shallow water (2026-11-06, sitting captures).
        /// </summary>
        /// <summary>The rows the sheet was last written visible in (false when none): the view draws only those.</summary>
        public bool VisibleRows(out int first, out int last)
        {
            first = -1; last = -1;
            for (int r = 0; r < Height; r++)
            {
                if (rowSeen[r] < lastWrite - RowMemorySeconds) continue;
                if (first < 0) first = r;
                last = r;
            }
            return first >= 0;
        }

        public void WriteRgba(float now, byte[] dst, Color32 water, Color32 foam, int phase = 0, int stride = 1)
        {
            lastWrite = now;
            for (int r = 0; r < Height; r++)
                for (int c = phase; c < Width; c += stride)
                {
                    int i = r * Width + c, k = i * 4;
                    float o = Opacity(c, r, now);
                    if (o <= 0f) { dst[k] = dst[k + 1] = dst[k + 2] = dst[k + 3] = 0; continue; }
                    rowSeen[r] = now;
                    float f = Foam(c, r, now) * lace[i];
                    var col = Color32.Lerp(water, foam, f);
                    dst[k] = col.r; dst[k + 1] = col.g; dst[k + 2] = col.b;
                    dst[k + 3] = (byte)Mathf.RoundToInt(255f * o * Mathf.Lerp(SheetAlpha, FoamAlpha, f));
                }
        }
    }
}
