using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What a thing is. The kind is the hundreds digit of its generator version (pebbles 0-99, shells 100-199,
    /// sea glass 200-299, drift 300-399), so the save file needs no field for it and an older build, which does not know
    /// the version, keeps the record and does not show it.
    /// </summary>
    public enum FoundKind { Pebble = 0, Shell = 1, Glass = 2, Drift = 3 }

    public interface IFoundGenerator
    {
        int Version { get; }
        FoundKind Kind { get; }
        /// <summary>Main thread, idempotent: loads what Resources hold.</summary>
        void Prepare();
        /// <summary>Once prepared: pure, any thread, creates no UnityEngine.Object.</summary>
        FoundModel Build(FoundKey key);
    }

    /// <summary>A built thing: its shape (plain arrays, UV0 and, when the shape has one, a "Smooth" blend shape) plus its look.</summary>
    public sealed class FoundModel
    {
        public FoundShape Shape;
        public FoundLook Look;
    }

    /// <summary>
    /// A generator version stays here, frozen, as long as a kept pebble can carry it, so a kept pebble
    /// always rebuilds with the version it was kept under (spec §5). V1 and V2 never left this machine
    /// and were removed on 2026-11-10 (git tags pebbles-v1 and pebbles-v2 keep them).
    /// </summary>
    public static class FoundGenerators
    {
        public const int CurrentPebble = 4;
        public const int CurrentShell = 101;
        public const int CurrentGlass = 200;
        public const int CurrentDrift = 300;

        static readonly Dictionary<int, IFoundGenerator> Versions = new Dictionary<int, IFoundGenerator>
        {
            { 3, new PebbleGeneratorV3() },   // frozen: stones kept under it rebuild as they were
            { 4, new PebbleGeneratorV4() },
            { 100, new ShellGeneratorV100() },   // frozen: shells kept under it rebuild as they were
            { 101, new ShellGeneratorV101() },
            { 200, new GlassGeneratorV200() },
            { 300, new DriftGeneratorV300() },
        };

        public static IFoundGenerator Get(int version)
        {
            if (TryGet(version, out var g)) return g;
            throw new ArgumentOutOfRangeException(nameof(version), version, "unknown generator version");
        }

        public static bool TryGet(int version, out IFoundGenerator generator) => Versions.TryGetValue(version, out generator);

        /// <summary>Main thread: every generator loads what it needs, so a worker can then Build.</summary>
        public static void PrepareAll()
        {
            foreach (var g in Versions.Values) g.Prepare();
        }

        internal static void Register(IFoundGenerator generator)
        {
            if (generator.Version / 100 != (int)generator.Kind)
                throw new ArgumentException("version " + generator.Version + " is outside the range of kind " + generator.Kind, nameof(generator));
            if (Versions.ContainsKey(generator.Version))
                throw new ArgumentException("generator version " + generator.Version + " is already registered", nameof(generator));
            Versions.Add(generator.Version, generator);
        }

        internal static bool Unregister(int version) => Versions.Remove(version);
    }
}
