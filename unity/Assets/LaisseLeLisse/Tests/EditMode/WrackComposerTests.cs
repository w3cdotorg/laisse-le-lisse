using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class WrackComposerTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage };   // hashes pinned over these three: the night is not in them

        static WrackPiece Piece(WrackKind kind, float x, float z, float yaw, float length) =>
            new WrackPiece(kind, new Vector3(x, 0f, z), yaw, length, 0, 0);

        // Pinned on the code as it was before plan 16b's drift spots: the sticks and the fronds do not move.
        static string Hash(IEnumerable<WrackPiece> pieces)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in pieces)
                sb.Append(p.Kind).Append('|')
                  .Append(System.Math.Round(p.Position.x, 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(System.Math.Round(p.Position.y, 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(System.Math.Round(p.Position.z, 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(System.Math.Round(p.Yaw, 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(System.Math.Round(p.Length, 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                  .Append(p.Seed).Append('|').Append(p.Variant).Append(';');
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "");
        }

        static string HashOf(WrackKind kind)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var b in Beaches)
                for (int seed = 0; seed < 30; seed++)
                    sb.Append(Hash(kind == WrackKind.Frond
                        ? WrackComposer.Fronds(WrackPath.For(b, seed), WrackSettings.For(b), seed, null)   // the frond draws, with no rule (the drift spots' rule is tested below)
                        : WrackComposer.Compose(b, seed, null).Pieces.Where(p => p.Kind == kind))).Append(',');
            return sb.ToString();
        }

        [Test]
        public void Compose_SticksAreWhatTheyWere() =>
            Assert.AreEqual("BB203B6B73719D3B64AA5E4647E5D9C69D3A3DFA874AD2AC6726807FBFF903B9", Pinned(WrackKind.Driftwood));

        [Test]
        public void Compose_FrondsAreWhatTheyWere() =>
            Assert.AreEqual("A9AD52324228EBD28D299B333C91B29524CD22C82BC2D66100AC40436F6B0B65", Pinned(WrackKind.Frond));

        [Test]
        public void Fronds_StayClearOfTheDriftThings_AndSomeAreDroppedForIt()
        {
            int droppedForDrift = 0, drift = 0;
            foreach (var b in Beaches)
                for (int seed = 0; seed < 60; seed++)
                {
                    var tide = WrackComposer.Compose(b, seed, null);
                    drift += tide.Drift.Count;
                    foreach (var piece in tide.Pieces)
                    {
                        if (piece.Kind != WrackKind.Frond) continue;
                        float ya = piece.Yaw * Mathf.Deg2Rad;
                        float hx = 0.5f * piece.Length * Mathf.Cos(ya), hz = -0.5f * piece.Length * Mathf.Sin(ya);
                        foreach (var d in tide.Drift)
                        {
                            float r = 0.5f * d.Length + 0.02f;
                            foreach (var (px, pz) in new[] { (piece.Position.x, piece.Position.z), (piece.Position.x + hx, piece.Position.z + hz), (piece.Position.x - hx, piece.Position.z - hz) })
                                Assert.That(new Vector2(px - d.Position.x, pz - d.Position.z).magnitude, Is.GreaterThanOrEqualTo(r), $"{b} seed {seed}: a frond reaches a {d.Species}");
                        }
                    }
                    int all = WrackComposer.Fronds(tide.Path, WrackSettings.For(b), seed, null).Count;
                    int laid = tide.Pieces.Count(p => p.Kind == WrackKind.Frond);
                    Assert.That(laid, Is.LessThanOrEqualTo(all));
                    droppedForDrift += all - laid;
                }
            Assert.That(drift, Is.GreaterThan(0), "the premise: the seeds lay drift things");
            Assert.That(droppedForDrift, Is.GreaterThan(0), "no frond was dropped for a drift thing: the rule never acted");
        }

        static string Pinned(WrackKind kind)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(HashOf(kind)))).Replace("-", "");
        }

        [Test]
        public void Compose_IsDeterministic()
        {
            foreach (var b in Beaches)
                for (int seed = 11; seed < 31; seed++)
                {
                    var t1 = WrackComposer.Compose(b, seed, null);
                    var t2 = WrackComposer.Compose(b, seed, null);
                    var a = t1.Pieces; var c = t2.Pieces;
                    Assert.AreEqual(a.Count, c.Count);
                    for (int i = 0; i < a.Count; i++)
                    {
                        Assert.AreEqual(a[i].Kind, c[i].Kind);
                        Assert.AreEqual(a[i].Position, c[i].Position);
                        Assert.AreEqual(a[i].Yaw, c[i].Yaw);
                        Assert.AreEqual(a[i].Length, c[i].Length);
                        Assert.AreEqual(a[i].Seed, c[i].Seed);
                        Assert.AreEqual(a[i].Variant, c[i].Variant);
                    }
                    Assert.AreEqual(t1.Path.Z(0.3f), t2.Path.Z(0.3f));
                    Assert.AreEqual(t1.Drift.Count, t2.Drift.Count);
                    for (int i = 0; i < t1.Drift.Count; i++)
                    {
                        Assert.AreEqual(t1.Drift[i].Key, t2.Drift[i].Key);
                        Assert.AreEqual(t1.Drift[i].Species, t2.Drift[i].Species);
                        Assert.AreEqual(t1.Drift[i].Position, t2.Drift[i].Position);
                        Assert.AreEqual(t1.Drift[i].Yaw, t2.Drift[i].Yaw);
                        Assert.AreEqual(t1.Drift[i].Length, t2.Drift[i].Length);
                    }
                }
        }

        [Test]
        public void Compose_TheSameWhateverForbiddenSaysElsewhere()
        {
            // Rare pieces are retried and may move or drop near a forbidden disc; fronds draw the same laid or not.
            var centre = new Vector3(0.45f, 0f, 1.45f);
            System.Func<Vector3, bool> disc = p => (new Vector2(p.x, p.z) - new Vector2(centre.x, centre.z)).magnitude < 0.25f;
            foreach (var b in Beaches)
                for (int seed = 0; seed < 20; seed++)
                {
                    var cutTide = WrackComposer.Compose(b, seed, disc);
                    var cut = cutTide.Pieces;
                    foreach (var p in cut) Assert.IsFalse(disc(p.Position), $"{b} seed {seed} {p.Kind} in the disc");
                    var freeFronds = WrackComposer.Fronds(cutTide.Path, WrackSettings.For(b), seed, null);   // every frond, before any rule
                    var cutFronds = cut.Where(p => p.Kind == WrackKind.Frond).ToList();
                    // A frond is judged by its centre and its two ends, as the rare pieces are.
                    bool Cut(WrackPiece p)
                    {
                        var axis = Quaternion.Euler(0f, p.Yaw, 0f) * Vector3.right;
                        return disc(p.Position) || disc(p.Position + 0.5f * p.Length * axis) || disc(p.Position - 0.5f * p.Length * axis)
                            || WrackComposer.NearDrift(cutTide.Drift, p.Position.x, p.Position.z, p.Yaw, p.Length);   // and the weed keeps off this tide's own drift things
                    }
                    var expected = freeFronds.Where(p => !Cut(p)).ToList();
                    Assert.AreEqual(expected.Count, cutFronds.Count, $"{b} seed {seed}");
                    for (int i = 0; i < expected.Count; i++)
                    {
                        Assert.AreEqual(expected[i].Seed, cutFronds[i].Seed);
                        Assert.AreEqual(expected[i].Position, cutFronds[i].Position);
                        Assert.AreEqual(expected[i].Yaw, cutFronds[i].Yaw);
                        Assert.AreEqual(expected[i].Length, cutFronds[i].Length);
                        Assert.AreEqual(expected[i].Variant, cutFronds[i].Variant);
                    }
                }
        }

        [Test]
        public void Compose_FrondsFollowThePath()
        {
            foreach (var b in Beaches)
                for (int seed = 0; seed < 20; seed++)
                {
                    var path = WrackPath.For(b, seed);
                    foreach (var p in WrackComposer.Compose(b, seed, null).Pieces)
                    {
                        if (p.Kind != WrackKind.Frond) continue;
                        Assert.LessOrEqual(Mathf.Abs(p.Position.z - path.Z(p.Position.x)), path.HalfWidth + 1e-4f, $"{b} seed {seed}");
                    }
                }
        }

        [Test]
        public void Compose_DensityFollowsTheBeach()
        {
            var mean = new Dictionary<Beach, float>();
            foreach (var b in Beaches)
            {
                float sum = 0f;
                for (int seed = 0; seed < 20; seed++)
                    sum += WrackComposer.Compose(b, seed, null).Pieces.Count(p => p.Kind == WrackKind.Frond);
                mean[b] = sum / 20f;
                float expected = WrackSettings.For(b).FrondsPerMetre * (WrackPath.MaxX - WrackPath.MinX) * 0.65f;
                Assert.That(mean[b], Is.EqualTo(expected).Within(0.4f * expected), b.ToString());
            }
            Assert.Greater(mean[Beach.CriqueAuMole], mean[Beach.GreveDuSoir]);
            Assert.Greater(mean[Beach.GreveDuSoir], mean[Beach.GrandePlage]);
        }

        // The share of the shells' band that lies under the weed's core: points within half a frond's length of a frond's centre.
        static float CoveredShare(Beach b, int seed, bool edge)
        {
            var path = WrackPath.For(b, seed);
            var strand = edge ? BeachSession.StrandOf(path) : path.Z;
            var fronds = WrackComposer.Compose(b, seed, null).Pieces.Where(p => p.Kind == WrackKind.Frond).ToList();
            var rng = new System.Random(seed);
            int covered = 0;
            for (int i = 0; i < 400; i++)
            {
                float x = (float)rng.NextDouble() * 2f - 1f;   // x in +-1.0
                float z = strand(x) - (float)rng.NextDouble() * BeachLayout.StrandReach;
                foreach (var f in fronds)
                    if (new Vector2(f.Position.x - x, f.Position.z - z).magnitude < 0.5f * f.Length) { covered++; break; }
            }
            return covered / 400f;
        }

        [Test]
        public void TheShellsBand_LiesInFrontOfTheWeed_NotUnderIt()
        {
            foreach (var b in Beaches)
            {
                float edge = 0f, core = 0f;
                for (int seed = 0; seed < 20; seed++) { edge += CoveredShare(b, seed, true) / 20f; core += CoveredShare(b, seed, false) / 20f; }
                string said = $"{b}: band at the eye-side edge {edge:P1} under a frond, band at the centre line {core:P1}";
                Assert.Less(edge, 0.35f, said);
                Assert.Less(edge, core, said);
            }
        }

        [Test]
        public void Compose_Sticks_RespectTheirMaximum_AndKeepApart()
        {
            foreach (var b in Beaches)
            {
                var s = WrackSettings.For(b);
                for (int seed = 0; seed < 100; seed++)
                {
                    var rare = WrackComposer.Compose(b, seed, null).Pieces.Where(p => p.Kind != WrackKind.Frond).ToList();
                    Assert.AreEqual(rare.Count, rare.Count(p => p.Kind == WrackKind.Driftwood), "the strand holds only weed and sticks");
                    Assert.LessOrEqual(rare.Count, s.MaxDriftwood);
                    for (int i = 0; i < rare.Count; i++)
                        for (int j = i + 1; j < rare.Count; j++)
                        {
                            var d = new Vector2(rare[i].Position.x - rare[j].Position.x, rare[i].Position.z - rare[j].Position.z).magnitude;
                            Assert.GreaterOrEqual(d, 0.5f * (rare[i].Length + rare[j].Length) + 0.02f - 1e-5f, $"{b} seed {seed}");
                        }
                }
            }
        }

        [Test]
        public void Settings_KeepTheirValues_AndOneMaxDrift()
        {
            var g = WrackSettings.For(Beach.GreveDuSoir); var c = WrackSettings.For(Beach.CriqueAuMole); var p = WrackSettings.For(Beach.GrandePlage);
            Assert.AreEqual((1.45f, 0.08f, 30f, 2, 4), (g.BaseZ, g.HalfWidth, g.FrondsPerMetre, g.MaxDriftwood, g.MaxDrift));
            Assert.AreEqual((1.45f, 0.11f, 46f, 1, 4), (c.BaseZ, c.HalfWidth, c.FrondsPerMetre, c.MaxDriftwood, c.MaxDrift));
            Assert.AreEqual((1.50f, 0.06f, 16f, 1, 3), (p.BaseZ, p.HalfWidth, p.FrondsPerMetre, p.MaxDriftwood, p.MaxDrift));
        }

        [Test]
        public void Drift_AtMostMaxDrift_WithTheGeneratorsKeySpeciesAndLength()
        {
            foreach (var b in Beaches)
            {
                var s = WrackSettings.For(b);
                int total = 0;
                for (int seed = 0; seed < 100; seed++)
                {
                    var drift = WrackComposer.Compose(b, seed, null).Drift;
                    Assert.LessOrEqual(drift.Count, s.MaxDrift, $"{b} seed {seed}");
                    total += drift.Count;
                    foreach (var d in drift)
                    {
                        Assert.AreEqual(300, d.Key.Version);
                        Assert.AreEqual(FoundGenerators.CurrentDrift, d.Key.Version);
                        Assert.AreEqual(b, d.Key.Beach);
                        Assert.AreEqual(DriftGeneratorV300.SpeciesFor(d.Key), d.Species);
                        Assert.AreEqual(DriftGeneratorV300.LengthFor(d.Key), d.Length);
                        Assert.Greater(d.Key.Seed, 0);
                    }
                }
                Assert.Greater(total, 0, $"{b}: some drift is laid");
            }
        }

        [Test]
        public void Drift_LiesAtTheStrandsNearEdge_WithinTheMargins()
        {
            foreach (var b in Beaches)
                for (int seed = 0; seed < 100; seed++)
                {
                    var path = WrackPath.For(b, seed);
                    foreach (var d in WrackComposer.Compose(b, seed, null).Drift)
                    {
                        float x = d.Position.x, z = d.Position.z, zc = path.Z(x);
                        Assert.LessOrEqual(Mathf.Abs(x), 0.95f + 1e-5f, $"{b} seed {seed}");
                        Assert.LessOrEqual(z, zc - path.HalfWidth + 1e-4f, $"{b} seed {seed} z {z} centre {zc}");
                        Assert.GreaterOrEqual(z, zc - path.HalfWidth - 0.08f - 1e-4f, $"{b} seed {seed} z {z} centre {zc}");
                        Assert.AreEqual(SandRelief.Height(x, z), d.Position.y, 1e-5f);
                    }
                }
        }

        [Test]
        public void Drift_AFeatherAndADriftwoodLieAlongTheStrand()
        {
            var seen = new HashSet<DriftSpecies>();
            foreach (var b in Beaches)
                for (int seed = 0; seed < 300; seed++)
                {
                    var path = WrackPath.For(b, seed);
                    foreach (var d in WrackComposer.Compose(b, seed, null).Drift)
                    {
                        if (d.Species != DriftSpecies.Feather && d.Species != DriftSpecies.Driftwood) continue;
                        seen.Add(d.Species);
                        float x = d.Position.x;
                        float tangent = Mathf.Atan2(path.Z(x + 0.01f) - path.Z(x - 0.01f), 0.02f);
                        var along = new Vector3(Mathf.Cos(tangent), 0f, Mathf.Sin(tangent));
                        var axis = Quaternion.Euler(0f, d.Yaw, 0f) * Vector3.right;
                        float angle = Vector3.Angle(axis, along);
                        angle = Mathf.Min(angle, 180f - angle);
                        Assert.LessOrEqual(angle, 36f, $"{b} seed {seed} {d.Species}");
                    }
                }
            Assert.IsTrue(seen.Contains(DriftSpecies.Feather) && seen.Contains(DriftSpecies.Driftwood), "both were checked");
        }

        // The drift stream's draw order, frozen: key seed, species, position (1e-6), yaw and length of every spot, 30 seeds on each beach.
        const string DriftSpotsHash = "EFB48EE03D44ACA1AD7F62BBF9EBE51281DB2BB17BEF2016ACA63FD4B66D2A5E";

        [Test]
        public void Compose_DriftSpotsAreWhatTheyAre()
        {
            var sb = new System.Text.StringBuilder();
            string R(float f) => System.Math.Round(f, 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            foreach (var b in Beaches)
                for (int seed = 0; seed < 30; seed++)
                {
                    foreach (var d in WrackComposer.Compose(b, seed, null).Drift)
                        sb.Append(d.Key.Seed).Append('|').Append(d.Species).Append('|').Append(R(d.Position.x)).Append('|').Append(R(d.Position.y)).Append('|')
                          .Append(R(d.Position.z)).Append('|').Append(R(d.Yaw)).Append('|').Append(R(d.Length)).Append(';');
                    sb.Append(',');
                }
            string actual;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                actual = System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(sb.ToString()))).Replace("-", "");
            Assert.AreEqual(DriftSpotsHash, actual, "the drift stream's draw order moved (a kept thing's key is its seed): actual " + actual);
        }

        [Test]
        public void Drift_KeepsApart_FromSticksAndFromEachOther()
        {
            int retried = 0;
            foreach (var b in Beaches)
                for (int seed = 0; seed < 200; seed++)
                {
                    var tide = WrackComposer.Compose(b, seed, null);
                    retried += tide.DriftRetried;
                    var sticks = tide.Pieces.Where(p => p.Kind == WrackKind.Driftwood).ToList();
                    for (int i = 0; i < tide.Drift.Count; i++)
                    {
                        var d = tide.Drift[i];
                        foreach (var o in sticks)
                        {
                            float need = 0.5f * (d.Length + o.Length) + 0.02f;
                            Assert.GreaterOrEqual(new Vector2(d.Position.x - o.Position.x, d.Position.z - o.Position.z).magnitude, need - 1e-5f, $"{b} seed {seed} stick");
                        }
                        for (int j = i + 1; j < tide.Drift.Count; j++)
                        {
                            var o = tide.Drift[j];
                            float need = 0.5f * (d.Length + o.Length) + 0.02f;
                            Assert.GreaterOrEqual(new Vector2(d.Position.x - o.Position.x, d.Position.z - o.Position.z).magnitude, need - 1e-5f, $"{b} seed {seed} drift {i}/{j}");
                        }
                    }
                }
            Assert.That(retried, Is.GreaterThan(0), "the spacing rule never acted: no spot needed a second try or was given up, so the loops above judged nothing");
        }

        [Test]
        public void Drift_KeepsItsCentreAndEndsOutOfAForbiddenDisc()
        {
            // The disc sits on the strand's near edge, where drift lies (centre z ~1.45, edge ~1.37).
            foreach (var centre in new[] { new Vector2(0.2f, 1.37f), new Vector2(-0.5f, 1.38f) })
            {
                System.Func<Vector3, bool> disc = p => (new Vector2(p.x, p.z) - centre).magnitude < 0.25f;
                int cutAway = 0;
                foreach (var b in Beaches)
                    for (int seed = 0; seed < 200; seed++)
                    {
                        var free = WrackComposer.Compose(b, seed, null).Drift;
                        var drift = WrackComposer.Compose(b, seed, disc).Drift;
                        if (drift.Count < free.Count) cutAway++;
                        foreach (var d in drift)
                        {
                            var axis = Quaternion.Euler(0f, d.Yaw, 0f) * Vector3.right;
                            Assert.IsFalse(disc(d.Position), $"{b} seed {seed} {d.Species} centre");
                            Assert.IsFalse(disc(d.Position + 0.5f * d.Length * axis), $"{b} seed {seed} {d.Species} end a");
                            Assert.IsFalse(disc(d.Position - 0.5f * d.Length * axis), $"{b} seed {seed} {d.Species} end b");
                        }
                    }
                Assert.Greater(cutAway, 0, "the disc does take drift away somewhere: the test bites");
            }
        }

        [Test]
        public void Drift_ComesAfterTheSticks_AndTheFrondsHaveTheirOwnStream()
        {
            foreach (var b in Beaches)
                for (int seed = 0; seed < 30; seed++)
                {
                    var free = WrackComposer.Compose(b, seed, null);
                    var withoutDrift = WrackComposer.Compose(b, seed, null, new WrackSettings(WrackSettings.For(b).BaseZ, WrackSettings.For(b).HalfWidth, WrackSettings.For(b).FrondsPerMetre, WrackSettings.For(b).MaxDriftwood, 0));
                    Assert.AreEqual(Hash(withoutDrift.Pieces.Where(p => p.Kind == WrackKind.Driftwood)), Hash(free.Pieces.Where(p => p.Kind == WrackKind.Driftwood)), $"{b} seed {seed}: the sticks are the same with or without drift");
                    Assert.AreEqual(Hash(WrackComposer.Fronds(free.Path, WrackSettings.For(b), seed, null)), Hash(withoutDrift.Pieces.Where(p => p.Kind == WrackKind.Frond)), $"{b} seed {seed}: with no drift spot no frond is dropped, and the draws are the stream's own");
                    Assert.AreEqual(0, withoutDrift.Drift.Count);
                }
        }

        [Test]
        public void Compose_PositionsLieOnTheSand()
        {
            foreach (var b in Beaches)
                foreach (var p in WrackComposer.Compose(b, 5, null).Pieces)
                    Assert.AreEqual(SandRelief.Height(p.Position.x, p.Position.z), p.Position.y, 1e-5f);
        }

        [Test]
        public void Compose_EverythingForbidden_IsEmpty()
        {
            foreach (var b in Beaches)
                for (int seed = 0; seed < 20; seed++)
                {
                    var tide = WrackComposer.Compose(b, seed, _ => true);
                    Assert.AreEqual(0, tide.Pieces.Count, b.ToString());
                    Assert.AreEqual(0, tide.Drift.Count, b.ToString());
                }
        }

        [Test]
        public void Blocks_ADriftwoodAlongItsLength_NotBesideIt()
        {
            var stick = new List<WrackPiece> { Piece(WrackKind.Driftwood, 0f, 1.5f, 0f, 0.30f) };
            Assert.IsTrue(WrackComposer.Blocks(stick, new Vector3(0.12f, 0f, 1.5f)));
            // Beside the stick it blocks out to its radius (0.02 + 0.03 * length: thickness and bow) plus the margin.
            float beside = 0.02f + 0.03f * 0.30f + WrackComposer.SolidMargin;
            Assert.IsFalse(WrackComposer.Blocks(stick, new Vector3(0f, 0f, 1.5f + beside + 0.005f)));
            Assert.IsTrue(WrackComposer.Blocks(stick, new Vector3(0f, 0f, 1.5f + beside - 0.005f)));
        }

        [Test]
        public void Blocks_FrondsNeverBlock()
        {
            var soft = new List<WrackPiece> { Piece(WrackKind.Frond, 0f, 1.5f, 0f, 0.2f) };
            Assert.IsFalse(WrackComposer.Blocks(soft, new Vector3(0f, 0f, 1.5f)));
        }

        [Test]
        public void Blocks_ADriftwoodAtAQuarterTurn_LiesAlongMinusZ()
        {
            var c = new Vector3(0f, 0f, 1.5f);
            var quarter = new List<WrackPiece> { Piece(WrackKind.Driftwood, c.x, c.z, 90f, 0.30f) };
            Assert.IsTrue(WrackComposer.Blocks(quarter, c + new Vector3(0f, 0f, -0.12f)));
            Assert.IsFalse(WrackComposer.Blocks(quarter, c + new Vector3(0.12f, 0f, 0f)));
            var eighth = new List<WrackPiece> { Piece(WrackKind.Driftwood, c.x, c.z, 45f, 0.30f) };
            var axis = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            var perp = Quaternion.Euler(0f, 135f, 0f) * Vector3.right;
            Assert.IsTrue(WrackComposer.Blocks(eighth, c + 0.12f * axis));
            Assert.IsFalse(WrackComposer.Blocks(eighth, c + 0.12f * perp));
        }

        [Test]
        public void Blocks_DriftwoodEnds_AndEmpty()
        {
            var c = new Vector3(0f, 0f, 1.5f);
            var stick = new List<WrackPiece> { Piece(WrackKind.Driftwood, c.x, c.z, 0f, 0.30f) };
            float end = 0.5f * 0.30f + (0.02f + 0.03f * 0.30f) + WrackComposer.SolidMargin;   // half the length, the radius (0.02 + 0.03 * length), the margin
            Assert.IsFalse(WrackComposer.Blocks(stick, c + new Vector3(end + 0.01f, 0f, 0f)));
            Assert.IsTrue(WrackComposer.Blocks(stick, c + new Vector3(end - 0.01f, 0f, 0f)));
            Assert.IsFalse(WrackComposer.Blocks(new List<WrackPiece>(), c));
        }

        [Test]
        public void Compose_NoFrondsPerMetre_LaysNoFrond()
        {
            var s = new WrackSettings(1.45f, 0.08f, 0f, 0, 0);
            Assert.AreEqual(0, WrackComposer.Compose(Beach.GreveDuSoir, 1, null, s).Pieces.Count);
            var neg = new WrackSettings(1.45f, 0.08f, -5f, 0, 0);
            Assert.AreEqual(0, WrackComposer.Compose(Beach.GreveDuSoir, 1, null, neg).Pieces.Count);
        }

        [Test]
        public void Compose_SticksKeepTheirEndsOutOfAForbiddenDisc()
        {
            var centre = new Vector2(0.45f, 1.45f);
            System.Func<Vector3, bool> disc = p => (new Vector2(p.x, p.z) - centre).magnitude < 0.25f;
            foreach (var b in Beaches)
                for (int seed = 0; seed < 200; seed++)
                    foreach (var p in WrackComposer.Compose(b, seed, disc).Pieces)
                    {
                        if (p.Kind == WrackKind.Frond) continue;
                        var axis = Quaternion.Euler(0f, p.Yaw, 0f) * Vector3.right;
                        Assert.IsFalse(disc(p.Position), $"{b} seed {seed} {p.Kind} centre");
                        Assert.IsFalse(disc(p.Position + 0.5f * p.Length * axis), $"{b} seed {seed} {p.Kind} end a");
                        Assert.IsFalse(disc(p.Position - 0.5f * p.Length * axis), $"{b} seed {seed} {p.Kind} end b");
                    }
        }
    }
}
