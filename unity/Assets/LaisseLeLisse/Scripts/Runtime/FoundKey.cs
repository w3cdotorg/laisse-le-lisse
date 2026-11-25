using System;

namespace LaisseLeLisse
{
    public enum Beach { GreveDuSoir, CriqueAuMole, GrandePlage, MerDeLait }

    /// <summary>Identity of a pebble: enough to rebuild it identically forever.</summary>
    public readonly struct FoundKey : IEquatable<FoundKey>
    {
        public readonly int Seed;
        public readonly int Version;
        public readonly Beach Beach;

        public FoundKey(int seed, int version, Beach beach)
        {
            Seed = seed;
            Version = version;
            Beach = beach;
        }

        public bool Equals(FoundKey other) => Seed == other.Seed && Version == other.Version && Beach == other.Beach;
        public override bool Equals(object obj) => obj is FoundKey other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Seed, Version, Beach);
        public override string ToString() => "v" + Version + ":" + Beach + ":" + Seed;
    }
}
