using System;

namespace LaisseLeLisse
{
    /// <summary>What a stone may hide, that polishing shows (generator 4). None: nothing.</summary>
    public enum PebbleReveal { None = 0, QuartzRing = 1, Garnets = 2, Fossil = 3, Hole = 4 }

    /// <summary>
    /// Which stones hide something, and what. Pure: the same inputs give the same answer on any thread.
    /// The numbers are first values (plan 21, 2026-11-18), to be moved by eye.
    /// FROZEN since plan 21: a changed value changes every kept stone or shard; a new look is a new generator version.
    /// </summary>
    public static class RevealDraw
    {
        /// <summary>Of the stones whose family can hide something (first value).</summary>
        public const float Chance = 0.08f;
        /// <summary>Metres: <c>FoundShape.Size.y</c>. A thicker stone is not worn through.</summary>
        public const float HoleMaxThickness = 0.030f;   // by eye and by count, 2026-11-18: at 22 mm (the thinnest tenth of the stones) one stone in 1 200 was pierced

        /// <summary>Degrees: a hole whose mouth, seen from the stone's middle, is wider than this on either side is not worn through.</summary>
        public const float HoleMaxMouthDegrees = 40f;

        const int Reveals = 4;   // QuartzRing, Garnets, Fossil, Hole

        /// <summary>Weights of QuartzRing, Garnets, Fossil, Hole for a family; all zero: this family hides nothing.</summary>
        public static float[] WeightsFor(PebbleFamily family)
        {
            switch (family)
            {
                case PebbleFamily.Quartzite:
                case PebbleFamily.GraniteGris:
                case PebbleFamily.GraniteRose:
                case PebbleFamily.Dolerite: return new[] { 1f, 0f, 0f, 0f };
                case PebbleFamily.Gres: return new[] { 0.40f, 0f, 0.35f, 0.25f };
                case PebbleFamily.Schiste: return new[] { 0.20f, 0.50f, 0.15f, 0.15f };
                case PebbleFamily.Silex: return new[] { 0f, 0f, 0.50f, 0.50f };
                default: return new[] { 0f, 0f, 0f, 0f };   // Quartz: nothing to find in clear quartz
            }
        }

        /// <summary>
        /// Pure. chance01 decides whether, which01 which. A Hole on a stone thicker than <see cref="HoleMaxThickness"/>
        /// becomes <see cref="InsteadOfAHole"/>. (The mouths' width is the generator's to check: it needs the shape.)
        /// </summary>
        public static PebbleReveal Pick(PebbleFamily family, float thickness, double chance01, double which01)
        {
            var w = WeightsFor(family);
            double total = 0.0;
            for (int i = 0; i < Reveals; i++) total += w[i];
            if (total <= 0.0) return PebbleReveal.None;
            if (chance01 >= Chance) return PebbleReveal.None;

            int pick = -1, lastWeighted = -1;
            double acc = 0.0, target = which01 * total;
            for (int i = 0; i < Reveals && pick < 0; i++)
            {
                if (w[i] <= 0f) continue;
                lastWeighted = i;
                acc += w[i];
                if (target < acc) pick = i;
            }
            if (pick < 0) pick = lastWeighted;   // rounding: the last one absorbs it

            if (pick == (int)PebbleReveal.Hole - 1 && thickness > HoleMaxThickness) return InsteadOfAHole(family);
            return (PebbleReveal)(pick + 1);
        }

        /// <summary>
        /// Pure. What a stone that was to be worn through hides instead, when it is too thick or its mouths are too wide
        /// (<see cref="HoleMaxThickness"/>, <see cref="HoleMaxMouthDegrees"/>): the family's heaviest other reveal, or None.
        /// </summary>
        public static PebbleReveal InsteadOfAHole(PebbleFamily family)
        {
            var w = WeightsFor(family);
            int other = -1;
            for (int i = 0; i < Reveals - 1; i++)
                if (w[i] > 0f && (other < 0 || w[i] > w[other])) other = i;
            return other < 0 ? PebbleReveal.None : (PebbleReveal)(other + 1);
        }

        /// <summary>The reveal's own stream: version 3's draws are not touched.</summary>
        public static Random Stream(int seed) => new Random(PebbleKernel.MixSeed(seed ^ 0x52455645));
    }
}
