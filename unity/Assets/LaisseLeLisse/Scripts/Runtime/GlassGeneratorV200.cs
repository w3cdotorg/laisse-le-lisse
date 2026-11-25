using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Sea glass generator, version 200: a tumbled shard in one of four colours. One <c>System.Random(MixSeed(seed))</c>,
    /// drawn in this order: colour (<see cref="GlassColours.Pick"/>), longest 0.018..0.045 m, aspect 0.55..0.95, corners 3..5,
    /// cornerRound 0.25..0.6, thickness 0.003..0.007 m (capped at 0.3 of the width after the draws), curved (70 %), curveRadius 0.030..0.045 m (drawn even when flat),
    /// frost 0.7..1, outlineSeed (<c>rng.Next()</c>). The beach does not change a shard. Holds no state, creates no Unity
    /// object: pure, any thread.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version. (GlassGoldenTests pins it.)
    /// </summary>
    public sealed class GlassGeneratorV200 : IFoundGenerator
    {
        /// <summary>The wall is at most this fraction of the shard's width (first value, plan 21 fix round 1).</summary>
        public const float MaxThicknessOfWidth = 0.3f;

        public int Version => 200;
        public FoundKind Kind => FoundKind.Glass;

        public void Prepare() { }

        public FoundModel Build(FoundKey key) => Build(key, null);

        /// <summary>Workbench only: the colour forced, every other draw the key's own (the colour draw is taken and ignored).</summary>
        public FoundModel BuildColour(FoundKey key, GlassColour colour) => Build(key, colour);

        static FoundModel Build(FoundKey key, GlassColour? forced)
        {
            var rng = new System.Random(PebbleKernel.MixSeed(key.Seed));
            var colour = GlassColours.Pick(rng.NextDouble());
            if (forced.HasValue) colour = forced.Value;
            float longest = PebbleKernel.Lerp(0.018f, 0.045f, rng);
            float aspect = PebbleKernel.Lerp(0.55f, 0.95f, rng);
            int corners = 3 + rng.Next(3);
            float cornerRound = PebbleKernel.Lerp(0.25f, 0.6f, rng);
            float thickness = PebbleKernel.Lerp(0.003f, 0.007f, rng);
            bool curved = rng.NextDouble() < 0.7;
            float curveRadius = PebbleKernel.Lerp(0.030f, 0.045f, rng);
            float frost = PebbleKernel.Lerp(0.7f, 1f, rng);
            int outlineSeed = rng.Next();
            thickness = Mathf.Min(thickness, MaxThicknessOfWidth * longest * aspect);   // a shard is thin: the draws above are taken, then the wall is capped

            var look = new GlassLook { Colour = colour, Tint = GlassColours.Tint(colour), Frost = frost, Thickness = thickness };
            var shape = GlassShard.Build("Glass_Shard", longest, aspect, corners, cornerRound, thickness, curved ? curveRadius : 0f, outlineSeed);
            return new FoundModel { Shape = shape, Look = look };
        }
    }
}
