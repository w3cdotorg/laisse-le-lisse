using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The bake of a stone that hides something: the stone's own bake, untouched (Albedo, Normal, Mask), plus
    /// <c>Inner</c> (the stone with what it hides painted in) and <c>Relief</c> (0: nothing hidden here; 1..255: how early
    /// polishing shows it, the middle of a feature first). The wet albedo hints at the hidden colour a little.
    /// Pure, any thread, creates no UnityEngine.Object. First values (plan 21, 2026-11-18).
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public static class RevealTextures
    {
        // Noise offsets from 31 up (0 to 7 are the stone's, 11 to 18 the shells').
        const int RingWobbleOffset = 31, RingWidthOffset = 32;

        /// <summary>How much a lick shows of what is hidden (the wet albedo goes this far toward the hidden colour).</summary>
        public const float WetHint = 0.45f;

        // Garnets: dark red grains, a facet lighter on one side. Fossil: a coil of calcite, three whorls, with septa.
        const int GarnetSeedMix = 0x47524E54;
        const float GarnetRadiusMin = 0.6f, GarnetRadiusMax = 1.3f, GarnetEdgeStart = 0.8f, GarnetEdgeStrength = 0.4f, GarnetFacetLight = 0.25f;
        static readonly Color GarnetDark = new Color(0x7A / 255f, 0x12 / 255f, 0x20 / 255f, 1f), GarnetLight = new Color(0xB0 / 255f, 0x2A / 255f, 0x34 / 255f, 1f);   // by eye, 2026-11-18: a shade lighter, they were nearly black at dusk
        const float FossilWhorls = 3f, FossilCoreShare = 1f / 9f, FossilLineHalf = 0.11f, FossilSeptaPerTurn = 11f, FossilSeptaShift = 0.35f, FossilSeptaWidth = 0.16f;
        const float FossilLineAmount = 0.9f, FossilFillAmount = 0.12f;   // by eye, 2026-11-18: with more filling the coil read as a pale disc
        const float FossilLineStrength = 1f, FossilSeptaStrength = 0.6f, FossilFillStrength = 0.3f;
        static readonly Color Calcite = new Color(0xD9 / 255f, 0xD0 / 255f, 0xBC / 255f, 1f);

        const float RingWobbleAmount = 0.06f, RingEdgeStart = 0.75f, RingEdgeStrength = 0.3f;
        static readonly Color QuartzWhite = new Color(0xED / 255f, 0xEA / 255f, 0xE2 / 255f, 1f);   // sRGB

        // The hole: alpha is 0 at a pole and grows to 255 at the mouth's edge (which wanders a little with noise), and stays 255
        // beyond it; the cutoff of the material (RevealRecipe.HoleCutoff) clips what is under it, so the hole opens from its middle.
        const int HoleEdgeOffset = 33;
        const float HoleEdgeWander = 0.06f, HolePlugReach = 1.1f, HolePlugAmount = 0.6f, HoleLipReach = 1.5f, HoleLipDark = 0.35f, HoleLipOutsideStrength = 0.2f;
        static readonly Color PackedSand = new Color(0x6E / 255f, 0x62 / 255f, 0x53 / 255f, 1f);   // sRGB

        public static FoundTextureData Bake(RevealLook look, int seed, int size)
        {
            var d = PebbleTextures.Bake(look.Stone, seed, size);
            int n = size * size;
            var inner = new Color32[n];
            System.Array.Copy(d.Albedo, inner, n);
            var relief = new byte[n];
            if (look.Kind == PebbleReveal.Hole)
            {
                d.Inner = inner;
                d.Relief = relief;
                BakeHole(look, d, seed, size);
                return d;
            }
            var grains = look.Kind == PebbleReveal.Garnets ? Scatter(look, seed) : null;
            var tangent = look.Kind == PebbleReveal.Fossil ? Tangent.At(look.Centre) : default;
            d.Inner = inner;
            d.Relief = relief;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    var dir = DirectionOfTexel(x, y, size);
                    float amount, strength;
                    Color colour;
                    if (!Paint(look, dir, seed, grains, tangent, out amount, out strength, out colour) || amount <= 0f) continue;

                    Color albedo = d.Albedo[i];
                    var mixed = Color.Lerp(albedo, colour, amount);
                    mixed.a = 1f;
                    inner[i] = mixed;
                    relief[i] = (byte)(1 + Mathf.RoundToInt(254f * Mathf.Clamp01(strength)));

                    Color wet = d.WetAlbedo[i];
                    var hinted = Color.Lerp(wet, Wetted(colour, look.Stone), amount * WetHint);
                    hinted.a = 1f;
                    d.WetAlbedo[i] = hinted;
                }
            }
            return d;
        }

        /// <summary>
        /// The hole, the one reveal that writes the stone's own albedo too (the plug and the alpha). Alpha of Albedo, Inner and
        /// WetAlbedo at a texel is <c>round(255 * clamp01(theta / edge))</c>, theta the angle from the pole of its side, the edge
        /// the mouth's angle at the texel's azimuth (the side's profile, PebblePierce.MouthProfile) wandering by 6 % with noise; 255 beyond it. At rest a plug shows (the albedo moves toward packed
        /// wet sand up to 0.6 at the middle, out to 1.1 times the edge). The revealed layer is the stone darkened by 0.35 from the
        /// middle out to 1.5 times the edge (the worn lip), its relief strength 1 up to the edge and 0.2 at 1.5 times it.
        /// </summary>
        static void BakeHole(RevealLook look, FoundTextureData d, int seed, int size)
        {
            var wetSand = Wetted(PackedSand, look.Stone);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    var dir = DirectionOfTexel(x, y, size);
                    var mouth = dir.y >= 0f ? look.TopMouth : look.BottomMouth;
                    float edgeDeg = mouth != null ? PebblePierce.MouthAt(mouth, Mathf.Atan2(dir.z, dir.x)) : dir.y >= 0f ? look.TopDeg : look.BottomDeg;
                    float theta = Mathf.Acos(Mathf.Clamp(Mathf.Abs(dir.y), 0f, 1f)) * Mathf.Rad2Deg;
                    // The edge wanders by at most 6 %, the lip reaches 1.5 times it: nothing beyond 1.5 * 1.06 times is worth sampling.
                    if (edgeDeg <= 0f || theta > edgeDeg * HoleLipReach * (1f + HoleEdgeWander)) continue;
                    float wander = Mathf.Clamp(Noise3.Fbm(dir * 6f, seed + HoleEdgeOffset, 2), -1f, 1f);
                    float edge = edgeDeg * (1f + HoleEdgeWander * wander);
                    float ratio = theta / edge;
                    byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(ratio));

                    Color stone = d.Albedo[i];
                    float plug = ratio < HolePlugReach ? HolePlugAmount * (1f - PebbleTextures.SmoothStep(0f, 1f, ratio / HolePlugReach)) : 0f;
                    var albedo = Color.Lerp(stone, PackedSand, plug);
                    var albedo32 = (Color32)albedo; albedo32.a = alpha;
                    d.Albedo[i] = albedo32;

                    var wet = Color.Lerp(d.WetAlbedo[i], wetSand, plug * WetHint);
                    if (ratio <= HoleLipReach) wet = Color.Lerp(wet, Color.black, HoleLipDark * WetHint);
                    var wet32 = (Color32)wet; wet32.a = alpha;
                    d.WetAlbedo[i] = wet32;

                    var inner = (Color32)stone; inner.a = alpha;
                    if (ratio <= HoleLipReach)
                    {
                        inner = (Color32)Color.Lerp(stone, Color.black, HoleLipDark); inner.a = alpha;
                        float strength = ratio <= 1f ? 1f : Mathf.Lerp(1f, HoleLipOutsideStrength, (ratio - 1f) / (HoleLipReach - 1f));
                        d.Relief[i] = (byte)(1 + Mathf.RoundToInt(254f * Mathf.Clamp01(strength)));
                    }
                    d.Inner[i] = inner;
                }
            }
        }

        /// <summary>The unit direction of a texel: the inverse of <see cref="PebbleKernel.UvOf"/>, the same one the stone's bake samples.</summary>
        internal static Vector3 DirectionOfTexel(int x, int y, int size) =>
            SurfaceMap.DirectionOf(new Vector2((x + 0.5f) / size, (y + 0.5f) / size));

        /// <summary>The colour a wet stone shows for this dry one: the stone's own value and saturation change (the stone's bake, for WetAlbedo).</summary>
        internal static Color Wetted(Color srgb, PebbleLook stone)
        {
            Color.RGBToHSV(srgb, out float h, out float s, out float v);
            var w = Color.HSVToRGB(h, Mathf.Clamp01(s * stone.WetSaturation), Mathf.Clamp01(v * stone.WetValue));
            w.a = 1f;
            return w;
        }

        /// <summary>What the reveal paints at a direction: how much (0..1), how early it shows (0..1), and in what sRGB colour. False: nothing.</summary>
        static bool Paint(RevealLook look, Vector3 dir, int seed, Grain[] grains, Tangent tangent, out float amount, out float strength, out Color colour)
        {
            amount = 0f; strength = 0f; colour = Color.white;
            switch (look.Kind)
            {
                case PebbleReveal.QuartzRing: return PaintRing(look, dir, seed, out amount, out strength, out colour);
                case PebbleReveal.Garnets: return PaintGarnets(look, dir, grains, out amount, out strength, out colour);
                case PebbleReveal.Fossil: return PaintFossil(look, dir, tangent, out amount, out strength, out colour);
                default: return false;   // the hole: task 3
            }
        }

        static bool PaintRing(RevealLook look, Vector3 dir, int seed, out float amount, out float strength, out Color colour)
        {
            amount = 0f; strength = 0f; colour = QuartzWhite;
            float dot = Vector3.Dot(dir, look.Axis);
            // The noise stays within -1..1: nothing beyond the widest the ring can be is worth sampling.
            if (Mathf.Abs(dot - look.Offset) > RingWobbleAmount * look.Wobble + look.HalfWidth * 1.3f) return false;
            float wobble = RingWobbleAmount * look.Wobble * Noise3.Fbm(dir * 3f, seed + RingWobbleOffset, 2);
            float distance = Mathf.Abs(dot - look.Offset + wobble);
            float width = look.HalfWidth * (0.7f + 0.6f * Noise3.Fbm(dir * 7f, seed + RingWidthOffset, 2));
            if (width <= 0f || distance >= width) return false;
            amount = 1f - PebbleTextures.SmoothStep(width * RingEdgeStart, width, distance);   // a soft edge, a quarter of the width
            strength = Mathf.Lerp(1f, RingEdgeStrength, distance / width);                      // the middle of the ring first
            return true;
        }

        struct Grain { public Vector3 Direction, Facet; public float Radius, Tint; }

        /// <summary>The grains of a bake: unit directions from a stream of their own (the bake's seed), each a little different in size and tint.</summary>
        static Grain[] Scatter(RevealLook look, int seed)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(seed ^ GarnetSeedMix));
            var grains = new Grain[Mathf.Max(0, look.Count)];
            for (int i = 0; i < grains.Length; i++)
            {
                float z = PebbleKernel.Lerp(-1f, 1f, rng), phi = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng);
                float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
                grains[i].Direction = new Vector3(ring * Mathf.Cos(phi), z, ring * Mathf.Sin(phi));
                grains[i].Radius = look.GrainRadius * PebbleKernel.Lerp(GarnetRadiusMin, GarnetRadiusMax, rng);
                grains[i].Tint = (float)rng.NextDouble();
                float fz = PebbleKernel.Lerp(-1f, 1f, rng), fphi = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng), fr = Mathf.Sqrt(Mathf.Max(0f, 1f - fz * fz));
                grains[i].Facet = new Vector3(fr * Mathf.Cos(fphi), fz, fr * Mathf.Sin(fphi));
            }
            return grains;
        }

        static bool PaintGarnets(RevealLook look, Vector3 dir, Grain[] grains, out float amount, out float strength, out Color colour)
        {
            amount = 0f; strength = 0f; colour = GarnetDark;
            int best = -1; float bestRatio = 1f;
            for (int i = 0; i < grains.Length; i++)
            {
                float dot = Vector3.Dot(dir, grains[i].Direction);
                if (dot < Mathf.Cos(Mathf.Min(grains[i].Radius, 1.5f))) continue;
                float ratio = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) / grains[i].Radius;
                if (ratio < bestRatio) { bestRatio = ratio; best = i; }
            }
            if (best < 0) return false;
            var g = grains[best];
            float facet = Mathf.Clamp(Vector3.Dot(dir - g.Direction, g.Facet) / g.Radius, -1f, 1f);   // -1..1 across the grain
            colour = Color.Lerp(Color.Lerp(GarnetDark, GarnetLight, g.Tint), Color.white, GarnetFacetLight * Mathf.Max(0f, facet));
            colour.a = 1f;
            amount = 1f - PebbleTextures.SmoothStep(GarnetEdgeStart, 1f, bestRatio);   // a soft edge, a fifth of the radius
            strength = Mathf.Lerp(1f, GarnetEdgeStrength, bestRatio);
            return amount > 0f;
        }

        /// <summary>A tangent plane at a unit direction: two unit vectors across from it.</summary>
        internal struct Tangent
        {
            public Vector3 E1, E2;
            public static Tangent At(Vector3 centre)
            {
                var e1 = Vector3.Cross(centre, Mathf.Abs(centre.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                return new Tangent { E1 = e1, E2 = Vector3.Cross(centre, e1) };
            }
        }

        internal static bool PaintFossil(RevealLook look, Vector3 dir, Tangent tangent, out float amount, out float strength, out Color colour)
        {
            amount = 0f; strength = 0f; colour = Calcite;
            float dot = Vector3.Dot(dir, look.Centre);
            float r = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f));
            if (r > look.Radius) return false;
            float r0 = look.Radius * FossilCoreShare;
            if (r < r0) { amount = FossilLineAmount; strength = FossilLineStrength; return true; }   // the filled dot at the coil's heart
            Vector3 across = dir - look.Centre * dot;
            float phi = Mathf.Atan2(Vector3.Dot(across, tangent.E2), Vector3.Dot(across, tangent.E1));
            if (look.Mirror) phi = -phi;
            phi += look.Turn;
            float growth = Mathf.Pow(look.Radius / r0, 1f / FossilWhorls);
            float w = Mathf.Log(r / r0) / Mathf.Log(growth) - phi / (2f * Mathf.PI);
            // L - p, with L the whorl count out to this radius and p the fraction of a turn of the angle: the coil's lines are at whole values of it, and
            // counting it from phi / 2 pi's whole part keeps it the same wherever atan2 cuts. A shell ends at its last whorl: nothing beyond that line.
            float turnsOfPhi = phi / (2f * Mathf.PI);
            float f = w + Mathf.Floor(turnsOfPhi);
            if (f > FossilWhorls - 1f + FossilLineHalf) { amount = 0f; strength = 0f; return false; }
            float nearest = Mathf.Abs(w - Mathf.Round(w));
            if (nearest < FossilLineHalf) { amount = FossilLineAmount; strength = FossilLineStrength; return true; }
            // The last whorl ends at the ray where p wraps (twice as far out just before it as just after): the lip of the mouth closes it with a line
            // as wide as a septum, with a septum's amount and strength.
            float p = turnsOfPhi - Mathf.Floor(turnsOfPhi);
            if (f >= 1f && p > 1f - FossilSeptaWidth / (FossilSeptaPerTurn + FossilSeptaShift)) { amount = FossilLineAmount; strength = FossilSeptaStrength; return true; }
            // atan2 cuts the plane along one ray, where phi jumps by 2 pi and floor(w) by 1: counted in turns, the two cancel, so the septa run on across the cut.
            float turns = phi / (2f * Mathf.PI) + Mathf.Floor(w);
            float s = turns * (FossilSeptaPerTurn + FossilSeptaShift);   // across a coil's line s jumps by 11.35: the 0.35 offset between whorls
            if (s - Mathf.Floor(s) < FossilSeptaWidth) { amount = FossilLineAmount; strength = FossilSeptaStrength; return true; }
            amount = FossilFillAmount; strength = FossilFillStrength;   // the whorls' filling
            return true;
        }
    }
}
