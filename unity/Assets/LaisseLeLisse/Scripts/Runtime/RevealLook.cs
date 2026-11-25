using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A stone that hides something. It is a found look of its own, and holds the stone's look in <see cref="Stone"/>
    /// (the stone's look stays sealed): the bake paints the stone first, then the hidden layer on top of a copy.
    /// Plain data: Draw and Bake are pure and run on any thread.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public sealed class RevealLook : FoundLook
    {
        public PebbleLook Stone;
        public PebbleReveal Kind;
        /// <summary>Metres: mean distance of the shape's vertices from the origin (millimetres to angles).</summary>
        public float MeanRadius;

        // Ring: dot(direction, Axis) == Offset is its middle.
        public Vector3 Axis;
        public float Offset;
        /// <summary>Radians (the ring's half width, around its middle).</summary>
        public float HalfWidth;
        /// <summary>0..1: how much the middle of the ring wanders.</summary>
        public float Wobble;

        // Garnets (task 2).
        public int Count;
        public float GrainRadius;

        // Fossil (task 2).
        public Vector3 Centre;
        public float Radius, Turn;
        public bool Mirror;

        // Hole.
        /// <summary>Metres.</summary>
        public float HoleRadius;
        /// <summary>Degrees: half-angle of the mouth on the +y and the -y side, seen from the origin (<see cref="PebblePierce.MouthDegrees"/>). The bake cuts the alpha out to these.</summary>
        public float TopDeg, BottomDeg;
        /// <summary>Degrees: the mouth's half-angle round the y axis, <see cref="PebblePierce.MouthAzimuths"/> samples (<see cref="PebblePierce.MouthProfile"/>), on the +y and the -y side. Null for every reveal but the hole; TopDeg and BottomDeg are their largest values.</summary>
        public float[] TopMouth, BottomMouth;

        public override MaterialRecipe Recipe => RevealRecipe.Instance;
        public override FoundTextureData Bake(int seed, int size) => RevealTextures.Bake(this, seed, size);

        // First values (plan 21, 2026-11-18), to be moved by eye.
        const int GarnetCountMin = 16, GarnetCountMax = 44;   // by eye, 2026-11-18: at 14..40 and under 2 mm they were specks
        const float GarnetGrainMinMm = 1.2f, GarnetGrainMaxMm = 2.4f;
        const float FossilTiltMinDeg = 10f, FossilTiltMaxDeg = 40f, FossilRadiusMinMm = 9f, FossilRadiusMaxMm = 15f, FossilRadiusCap = 0.60f;   // by eye, 2026-11-18: at 4.5..8 mm the coil was a pale dot on a 70 mm stone
        const float HoleRadiusMinMm = 3.2f, HoleRadiusMaxMm = 5.0f;   // by eye, 2026-11-18
        const float RingYMax = 0.35f, RingOffsetMax = 0.25f, RingHalfWidthMinMm = 0.8f, RingHalfWidthMaxMm = 2.2f, RingWobbleMin = 0.3f, RingWobbleMax = 1f;

        /// <summary>
        /// Draws the reveal's numbers from rng, in a fixed order. Ring: yaw, y, Offset, half width in millimetres, Wobble.
        /// Garnets: Count, grain radius in millimetres. Fossil: which flat face (a coin), tilt from its pole, yaw, Radius in
        /// millimetres, Turn, Mirror (a coin). Hole: its radius in millimetres, then both mouths' angles are measured (no draw).
        /// A kind's draws never change another kind's: each kind has its own branch.
        /// </summary>
        public static RevealLook Draw(PebbleReveal kind, PebbleLook stone, FoundShape shape, System.Random rng)
        {
            var look = new RevealLook { Stone = stone, Kind = kind, MeanRadius = MeanRadiusOf(shape) };
            if (kind == PebbleReveal.QuartzRing)
            {
                float yaw = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng);
                float y = PebbleKernel.Lerp(-RingYMax, RingYMax, rng);   // the ring runs over both flat faces
                look.Axis = new Vector3(Mathf.Cos(yaw), y, Mathf.Sin(yaw)).normalized;
                look.Offset = PebbleKernel.Lerp(-RingOffsetMax, RingOffsetMax, rng);
                float halfMm = PebbleKernel.Lerp(RingHalfWidthMinMm, RingHalfWidthMaxMm, rng);
                look.HalfWidth = halfMm * 0.001f / Mathf.Max(0.001f, look.MeanRadius);
                look.Wobble = PebbleKernel.Lerp(RingWobbleMin, RingWobbleMax, rng);
            }
            else if (kind == PebbleReveal.Garnets)
            {
                look.Count = GarnetCountMin + (int)(rng.NextDouble() * (GarnetCountMax - GarnetCountMin + 1));
                float grainMm = PebbleKernel.Lerp(GarnetGrainMinMm, GarnetGrainMaxMm, rng);
                look.GrainRadius = grainMm * 0.001f / Mathf.Max(0.001f, look.MeanRadius);
            }
            else if (kind == PebbleReveal.Fossil)
            {
                float pole = rng.NextDouble() < 0.5 ? 1f : -1f;   // one of the two flat faces
                float tilt = PebbleKernel.Lerp(FossilTiltMinDeg, FossilTiltMaxDeg, rng) * Mathf.Deg2Rad;
                float yaw = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng);
                look.Centre = new Vector3(Mathf.Sin(tilt) * Mathf.Cos(yaw), pole * Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Sin(yaw));
                float radiusMm = PebbleKernel.Lerp(FossilRadiusMinMm, FossilRadiusMaxMm, rng);
                look.Radius = Mathf.Min(FossilRadiusCap, radiusMm * 0.001f / Mathf.Max(0.001f, look.MeanRadius));
                look.Turn = PebbleKernel.Lerp(0f, 2f * Mathf.PI, rng);
                look.Mirror = rng.NextDouble() < 0.5;
            }
            else if (kind == PebbleReveal.Hole)
            {
                look.HoleRadius = PebbleKernel.Lerp(HoleRadiusMinMm, HoleRadiusMaxMm, rng) * 0.001f;
                look.TopMouth = PebblePierce.MouthProfile(shape, look.HoleRadius, true);
                look.BottomMouth = PebblePierce.MouthProfile(shape, look.HoleRadius, false);
                look.TopDeg = Mathf.Max(look.TopMouth);
                look.BottomDeg = Mathf.Max(look.BottomMouth);
            }
            return look;
        }

        static float MeanRadiusOf(FoundShape shape)
        {
            var v = shape.Vertices;
            if (v == null || v.Length == 0) return 0.02f;
            double sum = 0.0;
            for (int i = 0; i < v.Length; i++) sum += v[i].magnitude;
            return (float)(sum / v.Length);
        }
    }
}
