using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A cairn, one tide in four (plan 22): whether a small pile of flat stones stands on this tide's beach, and the draws that
    /// say which stones, where and how they are turned. Pure, and drawn from its own random stream: the layout's streams are not touched.
    /// </summary>
    public static class CairnDraw
    {
        /// <summary>
        /// The chance of the DRAW (<see cref="Stands"/>), not the rate at which a cairn stands. Set so that a cairn stands on one tide in four given how
        /// often one can: measured 2026-11-19 in the Editor on 300 forced launch seeds per beach, with the open scene's real camera frame and the real bag
        /// rule (the satchel's footprint and shadow), a cairn making room for itself (at most 3 things given up): GreveDuSoir 0.993, CriqueAuMole 0.997,
        /// GrandePlage 0.980, MerDeLait 0.970, mean 0.985; 0.25 / 0.985 = 0.2538, rounded to 0.25.
        /// </summary>
        public const float Chance = 0.25f;
        public const int MinStones = 3, MaxStones = 5, Candidates = 32, SpotDraws = 64;
        /// <summary>
        /// Height over the smaller of width and depth: a stone this flat can be stacked. The brief said 0.5, but the pebble library's flattest
        /// shape is 0.524 (measured over 1440 candidates, 2026-11-19): at 0.5 no cairn would ever stand. At 0.6 about one candidate in seven
        /// qualifies and 55 tides in 60 have the three a cairn needs.
        /// </summary>
        public const float MaxFlatness = 0.6f;
        /// <summary>Metres: the four points this far from a spot along x and z must not be forbidden either (the pile's own width must not reach the bag).</summary>
        public const float BagMargin = 0.08f;
        /// <summary>The most things a spot may give up to make room for the cairn.</summary>
        public const int MaxGivenUp = 3;
        public const float Clearance = 0.12f, MinZ = 0.85f, MaxZ = 1.25f;
        /// <summary>Of the seat's half-axes: how far from the centre of the stone under it a stone may be put.</summary>
        public const float MaxOffset = 0.5f;

        public readonly struct Plan
        {
            public readonly Beach Beach;
            public readonly int LaunchSeed, Count;
            /// <summary>Candidates distinct seeds.</summary>
            public readonly int[] CandidateSeeds;
            /// <summary>SpotDraws unit pairs: x across the field, z between MinZ and MaxZ.</summary>
            public readonly Vector2[] Spots;
            /// <summary>MaxStones yaws, degrees.</summary>
            public readonly float[] Yaws;
            /// <summary>MaxStones offsets, each inside the unit disc.</summary>
            public readonly Vector2[] Offsets;

            public Plan(Beach beach, int launchSeed, int count, int[] candidateSeeds, Vector2[] spots, float[] yaws, Vector2[] offsets)
            {
                Beach = beach; LaunchSeed = launchSeed; Count = count; CandidateSeeds = candidateSeeds; Spots = spots; Yaws = yaws; Offsets = offsets;
            }

            /// <summary>The same tide's plan (what a staged cairn is matched by).</summary>
            public bool Same(Plan other)
            {
                if (Beach != other.Beach || LaunchSeed != other.LaunchSeed || Count != other.Count) return false;
                if (CandidateSeeds == null || other.CandidateSeeds == null || CandidateSeeds.Length != other.CandidateSeeds.Length) return false;
                for (int i = 0; i < CandidateSeeds.Length; i++) if (CandidateSeeds[i] != other.CandidateSeeds[i]) return false;
                return true;
            }
        }

        static System.Random Stream(Beach beach, int launchSeed) =>
            new System.Random(unchecked(launchSeed ^ 0x43A1B2C7 ^ ((int)beach * (int)0x9E3779B1)));

        /// <summary>Whether a cairn stands on this tide: the first draw of the stream.</summary>
        public static bool Stands(Beach beach, int launchSeed) => Stream(beach, launchSeed).NextDouble() < Chance;

        /// <summary>The plan of the tide's cairn; null when none stands this tide, unless forced (the same draws then).</summary>
        public static Plan? For(Beach beach, int launchSeed, bool force = false)
        {
            var rng = Stream(beach, launchSeed);
            bool stands = rng.NextDouble() < Chance;
            if (!stands && !force) return null;

            double c = rng.NextDouble();
            int count = c < 0.4 ? 3 : c < 0.8 ? 4 : 5;

            var seeds = new int[Candidates];
            var seen = new HashSet<int>();
            for (int i = 0; i < Candidates;)
            {
                int s = rng.Next(1, int.MaxValue);
                if (seen.Add(s)) seeds[i++] = s;
            }
            var spots = new Vector2[SpotDraws];
            for (int i = 0; i < SpotDraws; i++) spots[i] = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
            var yaws = new float[MaxStones];
            for (int i = 0; i < MaxStones; i++) yaws[i] = (float)(rng.NextDouble() * 360.0);
            var offsets = new Vector2[MaxStones];
            for (int i = 0; i < MaxStones; i++)
            {
                float r = Mathf.Sqrt((float)rng.NextDouble()), a = (float)(rng.NextDouble() * 2.0 * System.Math.PI);
                offsets[i] = new Vector2(r * Mathf.Cos(a), r * Mathf.Sin(a));
            }
            return new Plan(beach, launchSeed, count, seeds, spots, yaws, offsets);
        }

        /// <summary>
        /// The indices of the stones of the pile, widest footprint first: only stones whose height is at most MaxFlatness of the smaller of
        /// their width and depth; fewer than MinStones such stones is no cairn (empty); never more than <paramref name="count"/>.
        /// </summary>
        public static int[] Choose(IReadOnlyList<Vector3> candidateSizes, int count)
        {
            var flat = new List<int>();
            if (candidateSizes != null)
                for (int i = 0; i < candidateSizes.Count; i++)
                {
                    var s = candidateSizes[i];
                    float smaller = Mathf.Min(s.x, s.z);
                    if (smaller > 0f && s.y > 0f && s.y / smaller <= MaxFlatness) flat.Add(i);
                }
            if (flat.Count < MinStones) return new int[0];
            flat.Sort((a, b) =>
            {
                float fa = candidateSizes[a].x * candidateSizes[a].z, fb = candidateSizes[b].x * candidateSizes[b].z;
                int c = fb.CompareTo(fa);
                return c != 0 ? c : a.CompareTo(b);
            });
            if (flat.Count > count) flat.RemoveRange(count, flat.Count - count);
            return flat.ToArray();
        }
    }
}
