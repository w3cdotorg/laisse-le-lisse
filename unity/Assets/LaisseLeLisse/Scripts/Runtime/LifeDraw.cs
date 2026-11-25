using System.Collections.Generic;

namespace LaisseLeLisse
{
    /// <summary>
    /// What the small lives of a tide are (plan 23), drawn from streams of their own: the layout's, the wrack's and the
    /// cairn's are never touched, so a tide lays what it laid before. Pure.
    /// </summary>
    public static class LifeDraw
    {
        public readonly struct Plan
        {
            public readonly Beach Beach;
            public readonly int LaunchSeed, FlockSize, HopperSeed, SailSeed, FlockSeed;
            public readonly bool SailUnderWay;
            public Plan(Beach beach, int launchSeed, int flockSize, bool sailUnderWay, int hopperSeed, int sailSeed, int flockSeed)
            {
                Beach = beach; LaunchSeed = launchSeed; FlockSize = flockSize; SailUnderWay = sailUnderWay;
                HopperSeed = hopperSeed; SailSeed = sailSeed; FlockSeed = flockSeed;
            }
        }

        public static Plan For(Beach beach, int launchSeed)
        {
            var rng = new System.Random(unchecked(launchSeed ^ 0x2B7E1516 ^ ((int)beach * (int)0x9E3779B1)));
            bool flock = rng.NextDouble() < LifeTables.FlockChance(beach);
            var size = LifeTables.FlockSize(beach);
            int n = rng.Next(size.x, size.y + 1);   // always drawn, so the draws after it do not move
            bool sail = rng.NextDouble() < 0.5 && LifeTables.HasSail(beach);
            int hopper = rng.Next(), sailSeed = rng.Next(), flockSeed = rng.Next();
            return new Plan(beach, launchSeed, flock ? n : 0, sail, hopper, sailSeed, flockSeed);
        }

        /// <summary>The first coiled entry whose draw is under <see cref="LifeTables.HermitChance"/>, else -1. One draw per entry, coiled or not.</summary>
        public static int HermitIndex(Beach beach, int launchSeed, IReadOnlyList<bool> coiled)
        {
            var rng = new System.Random(unchecked(launchSeed ^ 0x28AED2A6 ^ ((int)beach * (int)0x9E3779B1)));
            int found = -1;
            for (int i = 0; i < coiled.Count; i++)
            {
                double u = rng.NextDouble();
                if (found < 0 && coiled[i] && u < LifeTables.HermitChance) found = i;
            }
            return found;
        }
    }
}
