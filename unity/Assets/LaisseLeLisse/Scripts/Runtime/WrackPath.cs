using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    public enum WrackKind { Frond = 0, Driftwood = 1 }   // the decoration: the weed and the big sticks; the small things are DriftSpots

    /// <summary>The strand's numbers for a beach (first guesses).</summary>
    public readonly struct WrackSettings
    {
        public readonly float BaseZ, HalfWidth, FrondsPerMetre;
        public readonly int MaxDriftwood, MaxDrift;   // sticks in the decoration; pickable drift things beside the strand

        internal WrackSettings(float baseZ, float halfWidth, float frondsPerMetre, int maxDriftwood, int maxDrift)
        {
            BaseZ = baseZ; HalfWidth = halfWidth; FrondsPerMetre = frondsPerMetre;
            MaxDriftwood = maxDriftwood; MaxDrift = maxDrift;
        }

        public static WrackSettings For(Beach beach)
        {
            switch (beach)
            {
                case Beach.GreveDuSoir: return new WrackSettings(1.45f, 0.08f, 30f, 2, 4);
                case Beach.CriqueAuMole: return new WrackSettings(1.45f, 0.11f, 46f, 1, 4);
                case Beach.GrandePlage: return new WrackSettings(1.50f, 0.06f, 16f, 1, 3);
                case Beach.MerDeLait: return new WrackSettings(1.50f, 0.06f, 16f, 1, 3);
                default: throw new System.ArgumentOutOfRangeException(nameof(beach), beach, "no wrack settings");
            }
        }
    }

    /// <summary>The centre line z(x) of a tide's strand. Pure.</summary>
    public readonly struct WrackPath
    {
        public const float MinX = -2.6f, MaxX = 2.6f;

        readonly float _baseZ, _a1, _k1, _p1, _a2, _k2, _p2, _bow, _d1, _d2;

        public float HalfWidth { get; }

        WrackPath(WrackSettings s, float a1, float k1, float p1, float a2, float k2, float p2, float bow, float d1, float d2)
        {
            _baseZ = s.BaseZ; HalfWidth = s.HalfWidth;
            _a1 = a1; _k1 = k1; _p1 = p1; _a2 = a2; _k2 = k2; _p2 = p2; _bow = bow; _d1 = d1; _d2 = d2;
        }

        public static WrackPath For(Beach beach, int seed)
        {
            var s = WrackSettings.For(beach);
            var rng = new System.Random(seed ^ 0x3C6EF372);
            const float twoPi = 2f * Mathf.PI;
            float a1 = PebbleKernel.Lerp(0.07f, 0.13f, rng);
            float k1 = PebbleKernel.Lerp(1.6f, 2.4f, rng);
            float p1 = PebbleKernel.Lerp(0f, twoPi, rng);
            float a2 = PebbleKernel.Lerp(0.02f, 0.05f, rng);
            float k2 = PebbleKernel.Lerp(4.5f, 6.5f, rng);
            float p2 = PebbleKernel.Lerp(0f, twoPi, rng);
            float bow = PebbleKernel.Lerp(-0.03f, 0.05f, rng);
            float d1 = PebbleKernel.Lerp(0f, twoPi, rng);
            float d2 = PebbleKernel.Lerp(0f, twoPi, rng);
            return new WrackPath(s, a1, k1, p1, a2, k2, p2, bow, d1, d2);
        }

        /// <summary>Metres from the eye's foot, out to sea.</summary>
        public float Z(float x) => _baseZ + _a1 * Mathf.Sin(_k1 * x + _p1) + _a2 * Mathf.Sin(_k2 * x + _p2) + _bow * x * x;

        /// <summary>0..1: the strand thins and thickens along its length.</summary>
        public float Density(float x) => Mathf.Clamp01(0.65f + 0.35f * Mathf.Sin(2.3f * x + _d1) + 0.25f * Mathf.Sin(5.1f * x + _d2));
    }

    public readonly struct WrackPiece
    {
        public readonly WrackKind Kind;
        public readonly Vector3 Position;   // on the sand: y = SandRelief.Height(x, z)
        public readonly float Yaw;          // degrees about +y
        public readonly float Length;       // metres, the piece's longest side
        public readonly int Seed;           // for its shape
        public readonly int Variant;        // which colour of its kind (atlas cell)

        internal WrackPiece(WrackKind kind, Vector3 position, float yaw, float length, int seed, int variant)
        {
            Kind = kind; Position = position; Yaw = yaw; Length = length; Seed = seed; Variant = variant;
        }
    }

    /// <summary>Where a tide's pickable drift thing lies: the composer says, a later step lays the found thing.</summary>
    public readonly struct DriftSpot
    {
        public readonly FoundKey Key;
        public readonly DriftSpecies Species;
        public readonly Vector3 Position;   // on the sand: y = SandRelief.Height(x, z)
        public readonly float Yaw, Length;  // degrees about +y; metres, the generator's own length for this key

        internal DriftSpot(FoundKey key, DriftSpecies species, Vector3 position, float yaw, float length)
        {
            Key = key; Species = species; Position = position; Yaw = yaw; Length = length;
        }
    }

    /// <summary>Everything a tide's strand holds: its path, the decoration, and the spots of its drift things.</summary>
    public sealed class WrackTide
    {
        public WrackPath Path;
        public List<WrackPiece> Pieces;
        public List<DriftSpot> Drift;
        /// <summary>What the drift draw asked for and what it took to lay it, for tests: spots asked (the m draw), spots that needed more than one try or were given up.</summary>
        internal int DriftAsked, DriftRetried;
    }
}
