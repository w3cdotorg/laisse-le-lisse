using System.Collections.Generic;

namespace LaisseLeLisse
{
    /// <summary>What a beach's tide leaves: generator versions and how often. Weights sum to 1 per beach; pebbles, shells and a little sea glass.</summary>
    public static class SpawnTable
    {
        const int P = FoundGenerators.CurrentPebble, S = FoundGenerators.CurrentShell, G = FoundGenerators.CurrentGlass;
        // By eye, 2026-11-10: one thing in five was a shell, one in three in the crique (now 0.17 and 0.26, the rest glass) (the môle keeps them in its lee).
        // Plan 21 (first values, a guess): the glass is carved from the shells' share, last, so every pick below its boundary is what it was.
        // A little more in the crique (a jetty, a harbour).
        static readonly (int version, float weight)[] GreveDuSoir = { (P, 0.80f), (S, 0.17f), (G, 0.03f) };
        static readonly (int version, float weight)[] CriqueAuMole = { (P, 0.70f), (S, 0.26f), (G, 0.04f) };
        static readonly (int version, float weight)[] GrandePlage = { (P, 0.80f), (S, 0.17f), (G, 0.03f) };
        static readonly (int version, float weight)[] MerDeLait = { (P, 0.80f), (S, 0.17f), (G, 0.03f) };

        public static IReadOnlyList<(int version, float weight)> For(Beach beach)
        {
            switch (beach)
            {
                case Beach.GreveDuSoir: return GreveDuSoir;
                case Beach.CriqueAuMole: return CriqueAuMole;
                case Beach.GrandePlage: return GrandePlage;
                case Beach.MerDeLait: return MerDeLait;
                default: throw new System.ArgumentOutOfRangeException(nameof(beach), beach, "no spawn table");
            }
        }

        /// <summary>The version a unit random in [0, 1) picks: walks the cumulative weights, the last entry absorbs rounding.</summary>
        public static int Pick(Beach beach, double unitRandom) => Pick(For(beach), unitRandom);

        internal static int Pick(IReadOnlyList<(int version, float weight)> table, double unitRandom)
        {
            double acc = 0.0;
            for (int i = 0; i < table.Count - 1; i++)
            {
                acc += table[i].weight;
                if (unitRandom < acc) return table[i].version;
            }
            return table[table.Count - 1].version;
        }
    }
}
