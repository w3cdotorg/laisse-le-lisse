using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Per-beach tables of the small lives (plan 23): how likely and how many. Pure data, never saved.</summary>
    public static class LifeTables
    {
        /// <summary>Chance that sandhoppers jump on this beach's tide.</summary>
        public static float HopChance(Beach b)
        {
            switch (b)
            {
                case Beach.CriqueAuMole: return 0.55f;
                case Beach.GrandePlage: return 0.4f;
                case Beach.MerDeLait: return 0.65f;
                default: return 0.25f;
            }
        }

        /// <summary>How many sandhoppers, inclusive.</summary>
        public static Vector2Int HopCount(Beach b)
        {
            switch (b)
            {
                case Beach.CriqueAuMole: return new Vector2Int(5, 10);
                case Beach.GrandePlage: return new Vector2Int(4, 8);
                case Beach.MerDeLait: return new Vector2Int(5, 10);
                default: return new Vector2Int(3, 6);
            }
        }

        /// <summary>Chance that a flock of sanderlings runs the swash.</summary>
        public static float FlockChance(Beach b)
        {
            switch (b)
            {
                case Beach.GreveDuSoir: return 0.5f;
                case Beach.GrandePlage: return 1f;
                default: return 0f;
            }
        }

        /// <summary>How many in the flock, inclusive; (0, 0) where there is none.</summary>
        public static Vector2Int FlockSize(Beach b)
        {
            switch (b)
            {
                case Beach.GreveDuSoir: return new Vector2Int(3, 6);
                case Beach.GrandePlage: return new Vector2Int(5, 9);
                default: return Vector2Int.zero;
            }
        }

        /// <summary>The flock leaves at this minute of la grève's evening clock.</summary>
        public const float FlockLeavesAtMinutes = 8f;

        /// <summary>A sail crosses the horizon on every beach but la mer de lait.</summary>
        public static bool HasSail(Beach b) => b != Beach.MerDeLait;

        /// <summary>The latest minute (la grève's evening clock) at which a sail may set out.</summary>
        public const float SailLastStartMinutes = 20f;

        /// <summary>Per coiled shell; at most one hermit per tide.</summary>
        public const float HermitChance = 0.2f;
    }
}
