using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShellGeneratorV101Tests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
        static readonly ShellGeneratorV101 Gen = new ShellGeneratorV101();
        static readonly ShellSpecies[] Nine =
        {
            ShellSpecies.Limpet, ShellSpecies.Periwinkle, ShellSpecies.Cockle, ShellSpecies.DogWhelk, ShellSpecies.Mussel,
            ShellSpecies.Scallop, ShellSpecies.Razor, ShellSpecies.Ormer, ShellSpecies.Cowrie,
        };

        static bool Same(FoundShape a, FoundShape b) =>
            a.Vertices.SequenceEqual(b.Vertices) && a.Normals.SequenceEqual(b.Normals) && a.Uv.SequenceEqual(b.Uv)
            && a.Triangles.SequenceEqual(b.Triangles) && a.Size == b.Size && a.RestOffset == b.RestOffset;

        static float Longest(FoundShape s) => Mathf.Max(s.Size.x, Mathf.Max(s.Size.y, s.Size.z));

        [Test]
        public void Mixes_SumToOne_AndListEverySpeciesOnce()
        {
            foreach (var beach in Beaches)
            {
                float sum = 0f;
                var seen = new HashSet<ShellSpecies>();
                foreach (var (species, weight) in ShellMixes101.For(beach))
                {
                    Assert.That(weight, Is.GreaterThan(0f), $"{beach} {species}");
                    Assert.That(seen.Add(species), Is.True, $"{beach}: {species} listed twice");
                    sum += weight;
                }
                Assert.That(sum, Is.EqualTo(1f).Within(1e-5f), beach.ToString());
                Assert.That(seen.Count, Is.EqualTo(9), beach.ToString());
            }
        }

        [Test]
        public void EveryPalette_IsWhole()
        {
            Assert.That(ShellPalettes101.All.Count, Is.EqualTo(9));
            Assert.That(ShellPalettes101.All.Select(p => p.Species).OrderBy(s => (int)s), Is.EqualTo(Nine.OrderBy(s => (int)s)));
            foreach (var p in ShellPalettes101.All)
            {
                var name = p.Species.ToString();
                Assert.That(p.OuterHex.Length, Is.GreaterThanOrEqualTo(1), name);
                Assert.That(p.InnerHex.Length, Is.EqualTo(2), name);
                foreach (var hex in p.OuterHex.Concat(p.InnerHex).Append(p.BandHex))
                    Assert.DoesNotThrow(() => PebbleKernel.FromHex(hex), name + " " + hex);
                if (p.BandsAround) Assert.That(p.Ribs % 2, Is.EqualTo(0), name);
                if (p.Mottle > 0f)
                {
                    Assert.That(p.MottleHex, Is.Not.Null.And.Not.Empty, name);
                    Assert.DoesNotThrow(() => PebbleKernel.FromHex(p.MottleHex), name);
                }
                Assert.That(ShellPalettes101.Get(p.Species), Is.SameAs(p), name);
            }
        }

        [Test]
        public void TheThreeOldSpecies_KeepTheirPalettes()
        {
            foreach (var species in new[] { ShellSpecies.Limpet, ShellSpecies.Periwinkle, ShellSpecies.Cockle })
            {
                var o = ShellPalettes.Get(species); var n = ShellPalettes101.Get(species);
                Assert.That(n, Is.Not.SameAs(o), species + ": a copy, not the same object");
                Assert.That(n.Species, Is.EqualTo(o.Species), species + " Species"); Assert.That(n.Form, Is.EqualTo(o.Form), species + " Form");
                Assert.That(n.OuterHex, Is.EqualTo(o.OuterHex), species + " OuterHex"); Assert.That(n.BandHex, Is.EqualTo(o.BandHex), species + " BandHex");
                Assert.That(n.InnerHex, Is.EqualTo(o.InnerHex), species + " InnerHex");
                Assert.That(n.Ribs, Is.EqualTo(o.Ribs), species + " Ribs"); Assert.That(n.RibStrength, Is.EqualTo(o.RibStrength), species + " RibStrength");
                Assert.That(n.Rings, Is.EqualTo(o.Rings), species + " Rings"); Assert.That(n.RingStrength, Is.EqualTo(o.RingStrength), species + " RingStrength");
                Assert.That(n.BandsAround, Is.EqualTo(o.BandsAround), species + " BandsAround"); Assert.That(n.Nacre, Is.EqualTo(o.Nacre), species + " Nacre");
                Assert.That(n.ChalkSmoothMin, Is.EqualTo(o.ChalkSmoothMin), species + " ChalkSmoothMin");
                Assert.That(n.ChalkSmoothMax, Is.EqualTo(o.ChalkSmoothMax), species + " ChalkSmoothMax");
                Assert.That(n.InnerSmooth, Is.EqualTo(o.InnerSmooth), species + " InnerSmooth");
                Assert.That(n.WetValue, Is.EqualTo(o.WetValue), species + " WetValue"); Assert.That(n.WetSaturation, Is.EqualTo(o.WetSaturation), species + " WetSaturation");
                Assert.That(n.BandStrength, Is.EqualTo(o.BandStrength), species + " BandStrength"); Assert.That(n.RingRelief, Is.EqualTo(o.RingRelief), species + " RingRelief");
                Assert.That(n.InnerEdgeAtRim, Is.EqualTo(o.InnerEdgeAtRim), species + " InnerEdgeAtRim");
                Assert.That(n.Mottle, Is.EqualTo(o.Mottle), species + " Mottle"); Assert.That(n.MottleHex, Is.EqualTo(o.MottleHex), species + " MottleHex");
                Assert.That(n.Holes, Is.EqualTo(o.Holes), species + " Holes"); Assert.That(n.HoleAngle, Is.EqualTo(o.HoleAngle), species + " HoleAngle");
                Assert.That(n.Spots, Is.EqualTo(o.Spots), species + " Spots"); Assert.That(n.Slit, Is.EqualTo(o.Slit), species + " Slit");
            }
        }

        static void CheckOnAWorker(FoundKey key, System.Func<FoundModel> build)
        {
            int mainThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var a = build(); var b = build();
            int workerThread = mainThread;
            var (worker, tw) = Task.Run(() =>
            {
                workerThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                var m = build();
                return (m, m.Look.Bake(key.Seed, 32));   // production bakes on a worker too
            }).GetAwaiter().GetResult();
            Assert.That(workerThread, Is.Not.EqualTo(mainThread), key + ": the task ran on another thread");
            Assert.That(Same(a.Shape, b.Shape), Is.True, key.ToString());
            Assert.That(Same(a.Shape, worker.Shape), Is.True, key + " on a worker");
            var ta = a.Look.Bake(key.Seed, 32); var tb = b.Look.Bake(key.Seed, 32);
            Assert.That(ta.Albedo, Is.EqualTo(tb.Albedo), key.ToString());
            Assert.That(ta.Albedo, Is.EqualTo(tw.Albedo), key + " on a worker");
        }

        [Test]
        public void Build_IsDeterministic_AndTheSameOnAWorker()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 40; seed++)
                {
                    var key = new FoundKey(seed, 101, beach);
                    CheckOnAWorker(key, () => Gen.Build(key));
                }
        }

        [Test]
        public void EverySpecies_IsDeterministic_AndTheSameOnAWorker()
        {
            foreach (var species in Nine)
                for (int seed = 1; seed <= 5; seed++)
                {
                    var key = new FoundKey(seed, 101, Beach.CriqueAuMole);
                    var sp = species;
                    CheckOnAWorker(key, () => Gen.BuildSpecies(key, sp));
                }
        }

        [Test]
        public void EverySpecies_Builds_AndFitsTheBag()
        {
            foreach (var species in Nine)
                for (int seed = 1; seed <= 30; seed++)
                {
                    var key = new FoundKey(seed, 101, Beach.GreveDuSoir);
                    var tag = species + " " + seed;
                    var shape = Gen.BuildSpecies(key, species).Shape;
                    foreach (var v in shape.Vertices) Assert.That(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z), Is.False, tag + " vertex");
                    foreach (var n in shape.Normals) Assert.That(float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z), Is.False, tag + " normal");
                    Assert.That(shape.Size.x, Is.GreaterThan(0f), tag); Assert.That(shape.Size.y, Is.GreaterThan(0f), tag); Assert.That(shape.Size.z, Is.GreaterThan(0f), tag);
                    Assert.That(Longest(shape), Is.InRange(0.012f, 0.072f), tag);
                    Assert.That(shape.ShowsItsTop, Is.True, tag);
                }
        }

        [Test]
        public void SpeciesOf_AgreesWithBuild_AndFollowsTheMix()
        {
            var seen = new HashSet<ShellSpecies>();
            foreach (var beach in Beaches)
            {
                var counts = new Dictionary<ShellSpecies, int>();
                for (int seed = 1; seed <= 2000; seed++)
                {
                    var key = new FoundKey(seed, 101, beach);
                    var species = Gen.SpeciesOf(key);
                    seen.Add(species);
                    counts[species] = counts.TryGetValue(species, out var c) ? c + 1 : 1;
                    if (seed <= 30) Assert.That(((ShellLook)Gen.Build(key).Look).Palette.Species, Is.EqualTo(species), key.ToString());
                }
                foreach (var (species, weight) in ShellMixes101.For(beach))
                {
                    float share = (counts.TryGetValue(species, out var n) ? n : 0) / 2000f;
                    Assert.That(share, Is.EqualTo(weight).Within(0.03f), $"{beach} {species}");
                }
            }
            Assert.That(seen.Count, Is.EqualTo(9), "every species turns up");
        }

        [Test]
        public void ForcedSpecies_KeepsTheKeysOtherDraws()
        {
            foreach (var beach in Beaches)
                for (int seed = 1; seed <= 30; seed++)
                {
                    var key = new FoundKey(seed, 101, beach);
                    var built = Gen.Build(key);
                    var forced = Gen.BuildSpecies(key, Gen.SpeciesOf(key));
                    Assert.That(Same(built.Shape, forced.Shape), Is.True, key.ToString());
                    var a = (ShellLook)built.Look; var b = (ShellLook)forced.Look;
                    Assert.That(a.Outer, Is.EqualTo(b.Outer), key.ToString()); Assert.That(a.Band, Is.EqualTo(b.Band), key.ToString());
                    Assert.That(a.Inner, Is.EqualTo(b.Inner), key.ToString()); Assert.That(a.Inner2, Is.EqualTo(b.Inner2), key.ToString());
                    Assert.That(a.Mottle, Is.EqualTo(b.Mottle), key.ToString());
                    Assert.That(a.BandPhase, Is.EqualTo(b.BandPhase), key.ToString()); Assert.That(a.RibJitter, Is.EqualTo(b.RibJitter), key.ToString());
                }
        }

        [Test]
        public void TheLook_CarriesTheMottle_WhenThePaletteHasOne()
        {
            var ormer = (ShellLook)Gen.BuildSpecies(new FoundKey(2, 101, Beach.GreveDuSoir), ShellSpecies.Ormer).Look;
            Assert.That(ormer.Mottle, Is.EqualTo(PebbleKernel.FromHex("B8A888")));
            var scallop = (ShellLook)Gen.BuildSpecies(new FoundKey(2, 101, Beach.GreveDuSoir), ShellSpecies.Scallop).Look;
            Assert.That(scallop.Mottle, Is.EqualTo(PebbleKernel.FromHex("F2E8DA")));
        }

        [Test]
        public void ASpeciesItDoesNotKnow_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                Gen.BuildSpecies(new FoundKey(1, 101, Beach.GreveDuSoir), (ShellSpecies)99));
        }

        // The last argument is how the mean lip compares with ratio * Length. A limpet's rim is a plain ellipse: 1. A mussel's taper
        // narrows the rim in z, so the lip across z is thinner (measured 0.861 to 0.881 over seeds 1..30); a razor's squared rim
        // (exponent 5) puts the corners further out, so the lip is wider (measured 1.163, constant). Both are the geometry, pinned here.
        [TestCase(ShellSpecies.Limpet, 0.035f, 1f)]
        [TestCase(ShellSpecies.Mussel, 0.03f, 0.87f)]
        [TestCase(ShellSpecies.Razor, 0.02f, 1.163f)]
        public void CapThickness_FollowsLength(ShellSpecies species, float ratio, float lipOverWanted)
        {
            const int cols = ShellCap.Segments + 1;
            for (int seed = 1; seed <= 30; seed++)
            {
                var key = new FoundKey(seed, 101, Beach.GreveDuSoir);
                var shape = Gen.BuildSpecies(key, species).Shape;
                // The grid's rim rows: the outer surface ends at row OuterRings, the inner begins at the next one. The rim ribs push the
                // outer row in and out, so one column proves nothing (a limpet's column 0 alone was 0.23 to 1.63 of the wanted width over
                // 30 seeds); the ribs sum to zero round the rim, so the mean over every column is the thickness.
                float sum = 0f;
                for (int i = 0; i < ShellCap.Segments; i++)
                    sum += Vector3.Distance(shape.Vertices[ShellCap.OuterRings * cols + i], shape.Vertices[(ShellCap.OuterRings + 1) * cols + i]);
                float lip = sum / ShellCap.Segments;
                // Length is the x extent (the rim scallop stretches it by at most 5 %).
                float wanted = ratio * shape.Size.x * lipOverWanted;
                                Assert.That(lip, Is.EqualTo(wanted).Within(0.08f * wanted), species + " " + seed);
            }
        }

        static bool DomeUp(FoundShape s) => s.Vertices.Average(v => v.y) > 0f;   // as ShellGoldenTests does: where the dome sits

        [Test]
        public void ARazorUnderTheFinger_StaysOnItsFace()
        {
            // Ruling: a razor lying bowl up meets the finger on its cavity floor, so it is held above the lowest vertex plus half the
            // thickness, not above the middle; a dome-up razor must stay above the middle.
            int up = 0, down = 0;
            for (int seed = 1; seed <= 20 && (up == 0 || down == 0); seed++)
            {
                bool isUp = DomeUp(Gen.BuildSpecies(new FoundKey(seed, 101, Beach.GreveDuSoir), ShellSpecies.Razor).Shape);
                if (isUp && up == 0) up = seed;
                if (!isUp && down == 0) down = seed;
            }
            Assert.That(up, Is.GreaterThan(0), "a dome-up razor within seeds 1..20");
            Assert.That(down, Is.GreaterThan(0), "a bowl-up razor within seeds 1..20");
            foreach (var seed in new[] { up, down })
            {
                var shape = Gen.BuildSpecies(new FoundKey(seed, 101, Beach.GreveDuSoir), ShellSpecies.Razor).Shape;
                bool domeUp = seed == up;
                var mesh = shape.ToMesh();
                try
                {
                    var map = new SurfaceMap(mesh);
                    float length = Longest(shape);
                    float floor = domeUp ? 0f : -shape.Size.y / 2f + 0.5f * 0.02f * shape.Size.x;
                    var (farPairs, below, worst) = Contiguity(map, length, floor);
                    var tag = (domeUp ? "dome up" : "bowl up") + " seed " + seed;
                    Assert.That(farPairs, Is.EqualTo(0), $"{tag}: pairs 2 degrees apart 15 % of the length or more apart; largest jump {worst / length:P1}");
                    Assert.That(below, Is.EqualTo(0), $"{tag}: points at or below {floor}");

                    // The thumb's line, as BeachSession.LateUpdate draws it for a shell: the same direction (toward the eye, here +y), the line
                    // passing through Handling.ThumbOffset (low on the face, sliding with the stroke). The razor shown lengthwise (eye up along
                    // its length: the largest drop) and across. Each point on the shown face, the three strokes less than 60 % of the length apart.
                    foreach (bool lengthwise in new[] { true, false })
                    {
                        Vector3 eyeUp = lengthwise ? Vector3.right : Vector3.forward, sideDir = lengthwise ? Vector3.forward : Vector3.right;
                        float extUp = Handling.ExtentAlong(shape.Size, Quaternion.identity, eyeUp), extSide = Handling.ExtentAlong(shape.Size, Quaternion.identity, sideDir);
                        var pts = new Vector3[3];
                        for (int k = 0; k < 3; k++)
                        {
                            var offset = Handling.ThumbOffset(eyeUp, sideDir, extUp, extSide, k - 1);
                            pts[k] = map.LocalPointToward(Vector3.up, offset);
                            Assert.That(pts[k].y, Is.GreaterThan(floor), $"{tag}, {(lengthwise ? "lengthwise" : "across")}: stroke {k - 1} is on the other face");
                        }
                        for (int k = 0; k < 3; k++)
                            for (int m = k + 1; m < 3; m++)
                                Assert.That(Vector3.Distance(pts[k], pts[m]), Is.LessThan(0.6f * length),
                                    $"{tag}, {(lengthwise ? "lengthwise" : "across")}: strokes {k - 1} and {m - 1} are {Vector3.Distance(pts[k], pts[m]) / length:P0} of the length apart");
                    }
                }
                finally { Object.DestroyImmediate(mesh); }
            }
        }

        /// <summary>
        /// 2000 directions within a 40 degree cone about +y, each with a second one 2 degrees from it: how many pairs meet points 15 % of the
        /// length or more apart (the wet patch must not jump), how many points lie at or below <paramref name="floor"/>, and the largest jump.
        /// </summary>
        static (int farPairs, int below, float worst) Contiguity(SurfaceMap map, float length, float floor)
        {
            var rng = new System.Random(77);
            int farPairs = 0, below = 0; float worst = 0f;
            for (int k = 0; k < 2000; k++)
            {
                // a direction within a 40 degree cone about +y, and a second one 2 degrees from it
                Vector3 d = Cone(rng, 40f);
                Vector3 side = Vector3.Cross(d, Vector3.right).normalized, other = Vector3.Cross(d, side);
                float turn = (float)(rng.NextDouble() * 2.0 * System.Math.PI);
                Vector3 axis = Mathf.Cos(turn) * side + Mathf.Sin(turn) * other;   // any axis perpendicular to d
                Vector3 e = Quaternion.AngleAxis(2f, axis) * d;
                Vector3 p = map.LocalPointToward(d), q = map.LocalPointToward(e);
                float jump = Vector3.Distance(p, q);
                worst = Mathf.Max(worst, jump);
                if (jump >= 0.15f * length) farPairs++;
                if (p.y <= floor) below++;
                if (q.y <= floor) below++;
            }
            return (farPairs, below, worst);
        }

        static void AssertContiguous(FoundShape shape, string tag)
        {
            var mesh = shape.ToMesh();
            try
            {
                var map = new SurfaceMap(mesh);
                float length = Longest(shape);
                var (farPairs, _, worst) = Contiguity(map, length, float.NegativeInfinity);
                Assert.That(farPairs, Is.EqualTo(0), $"{tag}: pairs 2 degrees apart 15 % of the length or more apart; largest jump {worst / length:P1}");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void AScallopDomeUp_IsTouchedContiguously()
        {
            // the eared scallop (Ears 0.30 to 0.38): its straight hinge line and ears are the new outline SurfaceMap has not met
            int found = 0;
            for (int seed = 1; seed <= 40 && found < 3; seed++)
            {
                var shape = Gen.BuildSpecies(new FoundKey(seed, 101, Beach.GreveDuSoir), ShellSpecies.Scallop).Shape;
                if (!DomeUp(shape)) continue;
                found++;
                AssertContiguous(shape, "scallop dome up, seed " + seed);
            }
            Assert.That(found, Is.GreaterThan(0), "a dome-up scallop within seeds 1..40");
        }

        [Test]
        public void ACowrie_IsTouchedContiguously()
        {
            for (int seed = 1; seed <= 3; seed++)
                AssertContiguous(Gen.BuildSpecies(new FoundKey(seed, 101, Beach.GrandePlage), ShellSpecies.Cowrie).Shape, "cowrie, seed " + seed);
        }

        // A direction in a cone about +y, uniform over the cap of the sphere.
        static Vector3 Cone(System.Random rng, float degrees)
        {
            float cosMax = Mathf.Cos(degrees * Mathf.Deg2Rad);
            float cosT = 1f - (float)rng.NextDouble() * (1f - cosMax), sinT = Mathf.Sqrt(1f - cosT * cosT);
            float phi = (float)(rng.NextDouble() * 2.0 * System.Math.PI);
            return new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));
        }

        [Test]
        public void Registered_AndCurrent()
        {
            Assert.That(FoundGenerators.Get(101), Is.InstanceOf<ShellGeneratorV101>());
            Assert.That(FoundGenerators.Get(100), Is.InstanceOf<ShellGeneratorV100>());
            Assert.That(FoundGenerators.Get(101).Kind, Is.EqualTo(FoundKind.Shell));
            Assert.That(FoundGenerators.CurrentShell, Is.EqualTo(101));
            foreach (var beach in Beaches)
            {
                var versions = SpawnTable.For(beach).Select(e => e.version).ToArray();
                Assert.That(versions.Contains(101), Is.True, beach.ToString());
                Assert.That(versions.Contains(100), Is.False, beach + ": 100 is no longer spawned");
            }
        }
    }
}
