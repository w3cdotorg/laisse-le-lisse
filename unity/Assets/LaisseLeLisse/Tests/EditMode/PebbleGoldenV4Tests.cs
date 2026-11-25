using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>
    /// Characterisation of generator 4 (frozen by eye, 2026-11-18, plan 21). A stone that hides nothing is a version 3 stone: its hash is
    /// version 3's own, by the same function (<see cref="PebbleGoldenTests"/>), compared with the constants there. One key per reveal
    /// (the first seed from 1 that draws it on the beach named, found by scanning) is pinned by one SHA-256 over the shape's plain arrays
    /// (the hole's tube included), every field of the reveal look and of the stone's look under it, and the 64 px bake with its Inner and
    /// Relief. Every hash is computed twice, the stone built and baked on the main thread and on a worker, and the two must be equal.
    /// If a hash moves, the stones players have kept would change: fix the code, never the hash. A new look is a new generator version.
    /// </summary>
    public class PebbleGoldenV4Tests
    {
        const int BakeSize = 64;

        // First seed from 1 that draws each reveal, on the beach the plan names for it (scan of 2026-11-19, PebbleGeneratorV4.Build).
        static readonly (int seed, Beach beach, PebbleReveal reveal, PebbleFamily family, string hash)[] Reveals =
        {
            (11, Beach.GreveDuSoir, PebbleReveal.QuartzRing, PebbleFamily.GraniteGris, "50d2b9d2c67916e289bd4a559d2517f01a6a37f56fe7408f5871e3643399afc5"),
            (47, Beach.CriqueAuMole, PebbleReveal.Garnets, PebbleFamily.Schiste, "4d68e98ac2393a0a292c8231bc413194bf83593a8083e7bd3ab4e8fe03445bbf"),
            (11, Beach.GrandePlage, PebbleReveal.Fossil, PebbleFamily.Silex, "b8335d44f8448d09de4e7e436176fe965f012f13377da4a435b50cc319bd4fd5"),
            (376, Beach.GrandePlage, PebbleReveal.Hole, PebbleFamily.Silex, "a41a5ef976364c32f821819236c758f5a395047a62b03d556e0eb31d5a21bb80"),
        };

        static PebbleGeneratorV4 Generator()
        {
            var gen = new PebbleGeneratorV4();
            gen.Prepare();   // the one main-thread step: the shape library
            return gen;
        }

        [Test]
        public void V4_WhereTheKeyHidesNothing_IsVersion3sOwnHash()
        {
            var gen = Generator();
            var mismatches = new StringBuilder();
            foreach (var (seed, beach, mustPreferFlat, v3Hash) in PebbleGoldenTests.Golden)
            {
                var key = new FoundKey(seed, 4, beach);
                var model = gen.Build(key);
                Assert.That(model.Look, Is.InstanceOf<PebbleLook>(), $"{key}: this golden key hides something under generator 4, pin it as a reveal key instead");
                string onMain = PebbleGoldenTests.HashOf(model, model.Look.Bake(seed, BakeSize), key, mustPreferFlat);
                var (workerModel, workerTexture) = Task.Run(() => { var m = gen.Build(key); return (m, m.Look.Bake(seed, BakeSize)); }).Result;
                string onWorker = PebbleGoldenTests.HashOf(workerModel, workerTexture, key, mustPreferFlat);
                if (onMain != v3Hash) mismatches.AppendLine($"({seed}, {beach}): version 3's is '{v3Hash}', version 4 gave '{onMain}'");
                if (onWorker != onMain) mismatches.AppendLine($"({seed}, {beach}): main thread '{onMain}', worker '{onWorker}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty);
        }

        [Test]
        public void V4_EachRevealIsByteStable_OnTheMainThreadAndOnAWorker()
        {
            var gen = Generator();
            var mismatches = new StringBuilder();
            var actual = new List<string>();
            foreach (var (seed, beach, reveal, family, expected) in Reveals)
            {
                var key = new FoundKey(seed, 4, beach);
                var model = gen.Build(key);
                var look = model.Look as RevealLook;
                Assert.That(look, Is.Not.Null, $"{key} no longer hides anything");
                Assert.That(look.Kind, Is.EqualTo(reveal), $"{key} hides another reveal");
                Assert.That(look.TopMouth == null && look.BottomMouth == null, Is.EqualTo(reveal != PebbleReveal.Hole), $"{key}: only the hole has mouth profiles");
                Assert.That(look.Stone.Family, Is.EqualTo(family), $"{key} is another family");
                Assert.That(gen.RevealOf(key), Is.EqualTo(reveal));
                string onMain = HashOf(model, look.Bake(seed, BakeSize));
                var (workerModel, workerTexture) = Task.Run(() => { var m = gen.Build(key); return (m, m.Look.Bake(seed, BakeSize)); }).Result;
                string onWorker = HashOf(workerModel, workerTexture);
                actual.Add($"({seed}, {beach}) {reveal} {onMain}");
                if (onWorker != onMain) mismatches.AppendLine($"({seed}, {beach}) {reveal}: main thread '{onMain}', worker '{onWorker}'");
                if (onMain != expected) mismatches.AppendLine($"({seed}, {beach}) {reveal}: expected '{expected}', got '{onMain}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, string.Join("\n", actual));
        }

        [Test]
        public void V4_RevealsAreDrawnTwiceTheSame()
        {
            // The stream is the key's own: building a key again, in any order, gives the same reveal.
            var gen = Generator();
            foreach (var r in Reveals) Assert.That(gen.RevealOf(new FoundKey(r.seed, 4, r.beach)), Is.EqualTo(r.reveal));
            foreach (var r in Reveals) Assert.That(gen.RevealOf(new FoundKey(r.seed, 4, r.beach)), Is.EqualTo(r.reveal), "the second time round");
        }

        [Test]
        public void V4_TheDrawTable_AndTheConstants_ArePinned()
        {
            Assert.That(RevealDraw.Chance, Is.EqualTo(0.08f));
            Assert.That(RevealDraw.HoleMaxThickness, Is.EqualTo(0.030f));
            Assert.That(RevealDraw.HoleMaxMouthDegrees, Is.EqualTo(40f));
            // QuartzRing, Garnets, Fossil, Hole.
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.Quartz), Is.EqualTo(new[] { 0f, 0f, 0f, 0f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.Quartzite), Is.EqualTo(new[] { 1f, 0f, 0f, 0f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.GraniteGris), Is.EqualTo(new[] { 1f, 0f, 0f, 0f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.GraniteRose), Is.EqualTo(new[] { 1f, 0f, 0f, 0f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.Dolerite), Is.EqualTo(new[] { 1f, 0f, 0f, 0f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.Gres), Is.EqualTo(new[] { 0.40f, 0f, 0.35f, 0.25f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.Schiste), Is.EqualTo(new[] { 0.20f, 0.50f, 0.15f, 0.15f }));
            Assert.That(RevealDraw.WeightsFor(PebbleFamily.Silex), Is.EqualTo(new[] { 0f, 0f, 0.50f, 0.50f }));
            Assert.That(System.Enum.GetValues(typeof(PebbleFamily)).Length, Is.EqualTo(8), "a new family is a new generator version: its row is not in this table");
            Assert.That((int)PebbleReveal.None, Is.EqualTo(0)); Assert.That((int)PebbleReveal.QuartzRing, Is.EqualTo(1));
            Assert.That((int)PebbleReveal.Garnets, Is.EqualTo(2)); Assert.That((int)PebbleReveal.Fossil, Is.EqualTo(3)); Assert.That((int)PebbleReveal.Hole, Is.EqualTo(4));
            // What a stone too thick (or too wide-mouthed) for a hole hides instead: the family's heaviest other reveal.
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Gres), Is.EqualTo(PebbleReveal.QuartzRing));
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Schiste), Is.EqualTo(PebbleReveal.Garnets));
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Silex), Is.EqualTo(PebbleReveal.Fossil));
            Assert.That(RevealDraw.InsteadOfAHole(PebbleFamily.Quartz), Is.EqualTo(PebbleReveal.None));
            // The stream's own seed mix.
            Assert.That(RevealDraw.Stream(7).NextDouble(), Is.EqualTo(new System.Random(PebbleKernel.MixSeed(7 ^ 0x52455645)).NextDouble()));

            Assert.That(RevealRecipe.RevealStart, Is.EqualTo(0.30f)); Assert.That(RevealRecipe.RevealEnd, Is.EqualTo(0.80f)); Assert.That(RevealRecipe.RevealSoftness, Is.EqualTo(0.08f));
            Assert.That(RevealRecipe.InnerSmoothMin, Is.EqualTo(0.70f)); Assert.That(RevealRecipe.InnerSmoothMax, Is.EqualTo(0.92f)); Assert.That(RevealRecipe.InnerNormalScale, Is.EqualTo(0.25f));
            Assert.That(RevealRecipe.HoleStart, Is.EqualTo(0.45f)); Assert.That(RevealRecipe.HoleEnd, Is.EqualTo(0.90f));
            Assert.That(RevealTextures.WetHint, Is.EqualTo(0.45f));
            Assert.That(PebblePierce.Segments, Is.EqualTo(24)); Assert.That(PebblePierce.MouthAzimuths, Is.EqualTo(32)); Assert.That(PebblePierce.TubeScale, Is.EqualTo(1.20f)); Assert.That(PebblePierce.TubeInset, Is.EqualTo(0.0004f));
            // The numbers of the layers: a few points of the two curves, spelled out.
            Assert.That(RevealRecipe.Shown(1f, 0.30f), Is.EqualTo(0.5f).Within(1e-6f), "a strong feature is half shown at RevealStart");
            Assert.That(RevealRecipe.Shown(0f, 0.80f), Is.EqualTo(0.5f).Within(1e-6f), "a faint one at RevealEnd");
            // The interior of the curves: Hermite smoothsteps (a linear ramp or another ease would pass the endpoints and midpoints above).
            Assert.That(RevealRecipe.Shown(1f, 0.22f), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(RevealRecipe.Shown(1f, 0.26f), Is.EqualTo(0.15625f).Within(1e-5f));
            Assert.That(RevealRecipe.Shown(1f, 0.34f), Is.EqualTo(0.84375f).Within(1e-5f));
            Assert.That(RevealRecipe.Shown(1f, 0.38f), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(RevealRecipe.Shown(0.5f, 0.55f), Is.EqualTo(0.5f).Within(1e-5f), "a half-strength feature: its edge halfway between the two");
            Assert.That(RevealRecipe.Shown(0.5f, 0.51f), Is.EqualTo(0.15625f).Within(1e-5f));
            Assert.That(RevealRecipe.Shown(0f, 0.74f), Is.EqualTo(0.04296875f).Within(1e-5f));
            Assert.That(RevealRecipe.Shown(0f, 0.86f), Is.EqualTo(0.95703125f).Within(1e-5f));
            Assert.That(RevealRecipe.HoleCutoff(0.60f), Is.EqualTo(0.995f * (1f / 3f - 2f / 27f)).Within(1e-5f));
            Assert.That(RevealRecipe.HoleCutoff(0.675f), Is.EqualTo(0.4975f).Within(1e-5f));
            Assert.That(RevealRecipe.HoleCutoff(0.80f), Is.EqualTo(0.995f * (7f / 9f * 7f / 9f * (3f - 14f / 9f))).Within(1e-5f));
            Assert.That(RevealRecipe.HoleCutoff(0.45f), Is.EqualTo(0f)); Assert.That(RevealRecipe.HoleCutoff(0.90f), Is.EqualTo(0.995f).Within(1e-6f));
        }

        [Test]
        public void V4_TheReliefTable_AndTheLayerMask_ArePinned()
        {
            var table = new byte[256];
            RevealRecipe.ReliefTable(0.5f, table);
            Assert.That($"{table[0]},{table[1]},{table[64]},{table[128]},{table[192]},{table[255]}", Is.EqualTo("0,0,0,24,255,255"), "the table at smoothness 0.5 (relief byte 0 is nothing hidden)");

            var gen = Generator();
            var ring = Reveals[0];
            var key = new FoundKey(ring.seed, 4, ring.beach);
            var model = gen.Build(key);
            var baked = model.Look.Bake(key.Seed, BakeSize);
            string onMain = MaskHash(baked);
            string onWorker = Task.Run(() => MaskHash(gen.Build(key).Look.Bake(key.Seed, BakeSize))).Result;
            Assert.That(onWorker, Is.EqualTo(onMain), "main thread and worker");
            Assert.That(onMain, Is.EqualTo("9275b49a57cf7c14a6a332fa9768ec346fa37ea63f9fe98f8dee30a2ed8ca207"), "RevealRecipe.WriteLayerMask for the ring key at smoothness 0.5, 64 px, left half of the wet mask licked");
        }

        /// <summary>What WriteLayerMask writes (R: the reveal, G: the wet share) for a wet mask licked on its left half.</summary>
        static string MaskHash(FoundTextureData baked)
        {
            var wet = new byte[BakeSize * BakeSize];
            for (int y = 0; y < BakeSize; y++) for (int x = 0; x < BakeSize / 2; x++) wet[y * BakeSize + x] = 255;
            var dst = new byte[wet.Length * 2];
            RevealRecipe.Instance.WriteLayerMask(dst, wet, BakeSize, baked, 0.5f);
            var bytes = new List<byte>(dst);
            return ShellGoldenHash.Sha256Hex(bytes);
        }

        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
        const int CensusSeeds = 400;

        /// <summary>What a tide's stones hide: one character per seed 1..n (0 nothing, 1 ring, 2 garnets, 3 fossil, 4 hole), through the generator's own gating.</summary>
        static string Census(Beach beach, int n)
        {
            var gen = Generator();
            var sb = new StringBuilder();
            for (int seed = 1; seed <= n; seed++) sb.Append((int)gen.RevealOf(new FoundKey(seed, 4, beach)));
            return sb.ToString();
        }

        [Test]
        public void V4_WhatEachBeachsStonesHide_IsPinned()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var actual = new StringBuilder();
            var mismatches = new StringBuilder();
            var onMain = new string[Beaches.Length];
            for (int b = 0; b < Beaches.Length; b++) onMain[b] = Census(Beaches[b], CensusSeeds);
            long mainMs = sw.ElapsedMilliseconds;
            var workers = new Task<string>[Beaches.Length];
            for (int b = 0; b < Beaches.Length; b++) { var beach = Beaches[b]; workers[b] = Task.Run(() => Census(beach, CensusSeeds)); }
            for (int b = 0; b < Beaches.Length; b++)
            {
                var counts = new int[5];
                foreach (char c in onMain[b]) counts[c - '0']++;
                string line = $"{counts[0]}/{counts[1]}/{counts[2]}/{counts[3]}/{counts[4]} {ShellGoldenHash.Sha256OfText(onMain[b])}";
                actual.AppendLine($"{Beaches[b]} {line}");
                if (workers[b].Result != onMain[b]) mismatches.AppendLine($"{Beaches[b]}: main thread and worker differ");
                if (line != ExpectedCensus[b]) mismatches.AppendLine($"{Beaches[b]}: expected '{ExpectedCensus[b]}', got '{line}'");
            }
            Assert.That(mismatches.ToString(), Is.Empty, actual + $"main thread {mainMs} ms, with the workers {sw.ElapsedMilliseconds} ms");
        }

        // none/ring/garnets/fossil/hole counts of seeds 1..400, and the SHA-256 of the string of kinds, per beach (la grève, la crique, la grande plage, la mer de lait).
        static readonly string[] ExpectedCensus = {
            "379/17/2/2/0 87c5773b5f50e1fc52804c3b63677f6f73a381a2395af69f5b405ea5dfb5b3dd",
            "375/17/4/1/3 a3c8df6c0e50e2c38b9902151d6c7461909e7ff3354267ee246b74fb4786afd5",
            "372/20/0/7/1 c00da0f5c5d0e69c236c1884a5d44b9dc724fd48df22958f16b2f68607f9d320",
            "380/18/2/0/0 88916164caf78f3aff164a05419279400d7c342fefd91ff42cff449237a2da0f",
        };

        // ---- the hash ----

        /// <summary>The shape's plain arrays (the hole's tube among them), every field of the look and of the stone's, and the bake with its Inner and Relief.</summary>
        static string HashOf(FoundModel model, FoundTextureData texture)
        {
            var shape = model.Shape;
            var bytes = new List<byte>();
            ShellGoldenHash.AppendShape(bytes, shape);
            AppendOptional(bytes, shape.SmoothDeltaVertices);
            AppendOptional(bytes, shape.SmoothDeltaNormals);
            var look = (RevealLook)model.Look;
            PebbleGoldenTests.AppendLook(bytes, look.Stone);
            ShellGoldenHash.Append(bytes, (int)look.Kind);
            ShellGoldenHash.Append(bytes, look.MeanRadius);
            Append(bytes, look.Axis); ShellGoldenHash.Append(bytes, look.Offset); ShellGoldenHash.Append(bytes, look.HalfWidth); ShellGoldenHash.Append(bytes, look.Wobble);
            ShellGoldenHash.Append(bytes, look.Count); ShellGoldenHash.Append(bytes, look.GrainRadius);
            Append(bytes, look.Centre); ShellGoldenHash.Append(bytes, look.Radius); ShellGoldenHash.Append(bytes, look.Turn); bytes.Add(look.Mirror ? (byte)1 : (byte)0);
            ShellGoldenHash.Append(bytes, look.HoleRadius); ShellGoldenHash.Append(bytes, look.TopDeg); ShellGoldenHash.Append(bytes, look.BottomDeg);
            if (look.TopMouth != null) foreach (float degrees in look.TopMouth) ShellGoldenHash.Append(bytes, degrees);   // the hole's mouth profiles; the other reveals have none and append nothing
            if (look.BottomMouth != null) foreach (float degrees in look.BottomMouth) ShellGoldenHash.Append(bytes, degrees);
            Assert.That(texture.Inner, Is.Not.Null, "a revealing stone's bake has an Inner");
            Assert.That(texture.Relief, Is.Not.Null, "and a Relief");
            ShellGoldenHash.Append(bytes, texture.Size);
            ShellGoldenHash.Append(bytes, texture.Albedo);
            ShellGoldenHash.Append(bytes, texture.WetAlbedo);
            ShellGoldenHash.Append(bytes, texture.Normal);
            ShellGoldenHash.Append(bytes, texture.Mask);
            ShellGoldenHash.Append(bytes, texture.Inner);
            bytes.AddRange(texture.Relief);
            return ShellGoldenHash.Sha256Hex(bytes);
        }

        static void AppendOptional(List<byte> bytes, Vector3[] values)
        {
            if (values == null) { bytes.Add(0); return; }
            bytes.Add(1);
            ShellGoldenHash.Append(bytes, values);
        }

        static void Append(List<byte> bytes, Vector3 v) { ShellGoldenHash.Append(bytes, v.x); ShellGoldenHash.Append(bytes, v.y); ShellGoldenHash.Append(bytes, v.z); }
    }
}
