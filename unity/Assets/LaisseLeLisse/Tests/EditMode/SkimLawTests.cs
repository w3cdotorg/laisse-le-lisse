using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SkimLawTests
    {
        static readonly Vector3 From = new Vector3(0.06f, 0.75f, 0.35f);
        static readonly System.Func<float, float, float> Sand = SandRelief.Height;
        static readonly Vector3 FlatSize = new Vector3(0.10f, 0.03f, 0.10f);   // ratio 0.3: a flake

        static SkimPath Throw(float strength, float quality, float side = 1f)
            => SkimLaw.Throw(From, strength, side, new SkimTraits(quality, false), 0f, Sand);

        [Test]
        public void AFlatPolishedPebble_SkipsMany_ARoundRoughOne_AtMostOnce()
        {
            var good = Throw(1f, 0.9f);
            var bad = Throw(1f, 0.1f);
            Assert.That(good.Skips, Is.InRange(4, 9));
            Assert.That(bad.Skips, Is.LessThanOrEqualTo(1));
            Assert.That(good.End, Is.EqualTo(SkimEnd.Sank));
            Assert.That(bad.End, Is.EqualTo(SkimEnd.Sank));
        }

        [Test]
        public void ThePlansNumbers_HoldForTheLaw()
        {
            var a = Throw(1f, 0.9f);
            Assert.That(a.Skips, Is.EqualTo(6));
            Assert.That(a.Touches[0].z, Is.EqualTo(15.04f).Within(0.02f));
            Assert.That(Throw(1f, 0.1f).Skips, Is.EqualTo(1));
            Assert.That(Throw(0f, 0.9f).Touches[0].z, Is.EqualTo(7.68f).Within(0.02f));
            var b = Throw(1f, 1f);
            Assert.That(b.Skips, Is.EqualTo(8));
            Assert.That(b.Touches[b.Touches.Count - 1].z, Is.EqualTo(30.4f).Within(0.1f));
        }

        [Test]
        public void EveryThrow_FirstTouchesWaterBeyondTheSwash()
        {
            foreach (float s in new[] { 0f, 1f })
                foreach (float side in new[] { -1f, 1f })
                {
                    var p = Throw(s, 0.5f, side);
                    var t = p.Touches[0];
                    Assert.That(t.z, Is.InRange(7f, 16f), "strength " + s);
                    Assert.That(SandRelief.Height(t.x, t.z), Is.LessThan(0f), "the sand there is under the sea");
                }
        }

        [Test]
        public void Hops_GetShorterAndLower()
        {
            var p = Throw(1f, 1f);
            Assert.That(p.Touches.Count, Is.GreaterThan(4));
            float prevGap = float.MaxValue;
            for (int i = 1; i < p.Touches.Count; i++)
            {
                var d = p.Touches[i] - p.Touches[i - 1]; d.y = 0f;
                Assert.That(d.magnitude, Is.LessThan(prevGap), "gap " + i);
                prevGap = d.magnitude;
            }
            float prevApex = float.MaxValue;
            for (int i = 1; i < p.Hops.Count; i++)   // hop 0 is the arc from the hand
            {
                var h = p.Hops[i];
                float apex = h.From.y + h.Velocity.y * h.Velocity.y / (2f * SkimLaw.Gravity);
                Assert.That(apex, Is.LessThan(prevApex), "apex " + i);
                prevApex = apex;
            }
        }

        [Test]
        public void TheHeading_VeersToTheSweepsSide()
        {
            var r = Throw(0.6f, 0.8f, 1f);
            var l = Throw(0.6f, 0.8f, -1f);
            Assert.That(r.Touches.Count, Is.EqualTo(l.Touches.Count));
            for (int i = 0; i < r.Touches.Count; i++)
            {
                Assert.That(r.Touches[i].x, Is.GreaterThan(From.x));
                Assert.That(l.Touches[i].x, Is.LessThan(From.x));
                Assert.That(l.Touches[i].x - From.x, Is.EqualTo(-(r.Touches[i].x - From.x)).Within(1e-3f));
                Assert.That(l.Touches[i].z, Is.EqualTo(r.Touches[i].z).Within(1e-3f));
            }
        }

        [Test]
        public void ThePath_IsContinuous()
        {
            var p = Throw(0.8f, 0.9f);
            for (int i = 0; i + 1 < p.Hops.Count; i++)
            {
                var a = p.Hops[i]; var b = p.Hops[i + 1];
                var end = p.PositionAt(a.StartTime + a.Duration);
                Assert.That(Vector3.Distance(end, b.From), Is.LessThan(1e-3f), "hop " + i);
                Assert.That(Mathf.Abs(b.StartTime - (a.StartTime + a.Duration)), Is.LessThan(1e-4f));
            }
            for (float t = 0f; t <= p.Duration; t += 0.01f)
                Assert.That(p.PositionAt(t).y, Is.GreaterThan(0f - 0.01f), "t " + t);
            Assert.That(Vector3.Distance(p.PositionAt(0f), From), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(p.PositionAt(p.Duration + 5f), p.EndPoint), Is.LessThan(1e-4f), "clamped");
            Assert.That(Vector3.Distance(p.PositionAt(-1f), From), Is.LessThan(1e-4f), "clamped");
        }

        [Test]
        public void VelocityAt_IsTheDerivativeOfPositionAt()
        {
            var p = Throw(0.8f, 0.9f);
            foreach (float t in new[] { 0.1f, 0.5f, p.Duration * 0.5f })
            {
                var num = (p.PositionAt(t + 0.0005f) - p.PositionAt(t - 0.0005f)) / 0.001f;
                Assert.That(Vector3.Distance(num, p.VelocityAt(t)), Is.LessThan(0.05f), "t " + t);
            }
        }

        [Test]
        public void SameThrow_SamePath()
        {
            var a = Throw(0.55f, 0.7f); var b = Throw(0.55f, 0.7f);
            Assert.That(a.Touches.Count, Is.EqualTo(b.Touches.Count));
            for (int i = 0; i < a.Touches.Count; i++) Assert.That(a.Touches[i], Is.EqualTo(b.Touches[i]));
            Assert.That(a.Duration, Is.EqualTo(b.Duration));
        }

        [Test]
        public void ASunkPebble_EndsAtItsLastTouch()
        {
            var p = Throw(1f, 0.9f);
            Assert.That(p.End, Is.EqualTo(SkimEnd.Sank));
            Assert.That(p.EndPoint, Is.EqualTo(p.Touches[p.Touches.Count - 1]));
            Assert.That(p.Duration, Is.EqualTo(p.TouchTimes[p.TouchTimes.Count - 1]).Within(1e-4f));
            Assert.That(p.Skips, Is.EqualTo(p.Touches.Count - 1));
            Assert.That(p.TouchSpeeds.Count, Is.EqualTo(p.Touches.Count));
            Assert.That(p.TouchSpeeds[0], Is.EqualTo(16.63f).Within(0.05f));
            for (int i = 1; i < p.TouchSpeeds.Count; i++) Assert.That(p.TouchSpeeds[i], Is.LessThan(p.TouchSpeeds[i - 1]));
        }

        [Test]
        public void AFeather_FluttersOntoTheSand_NearBy()
        {
            foreach (float s in new[] { 0f, 1f })
            {
                var p = SkimLaw.Throw(From, s, 1f, SkimTraits.For(FoundKind.Drift, new Vector3(0.1f, 0.002f, 0.04f), 0.5f, DriftSpecies.Feather), 0f, Sand);
                Assert.That(p.End, Is.EqualTo(SkimEnd.Fluttered));
                Assert.That(p.Touches.Count, Is.EqualTo(0));
                Assert.That(p.Skips, Is.EqualTo(0));
                Assert.That(p.Duration, Is.EqualTo(SkimLaw.FlutterSeconds));
                Assert.That(Vector3.Distance(p.EndPoint, From), Is.LessThan(2.5f));
                Assert.That(p.EndPoint.y, Is.EqualTo(SandRelief.Height(p.EndPoint.x, p.EndPoint.z)).Within(1e-4f));
                Assert.That(p.EndPoint.z, Is.GreaterThan(From.z));
                Assert.That(Vector3.Distance(p.PositionAt(p.Duration), p.EndPoint), Is.LessThan(1e-4f));
                Assert.That(Vector3.Distance(p.PositionAt(0f), From), Is.LessThan(1e-4f));
            }
        }

        [Test]
        public void ACrabMoult_AlsoFlutters_ADriftwoodDoesNot()
        {
            Assert.That(SkimTraits.For(FoundKind.Drift, new Vector3(0.1f, 0.01f, 0.1f), 0.5f, DriftSpecies.CrabMoult).Flutters, Is.True);
            Assert.That(SkimTraits.For(FoundKind.Drift, new Vector3(0.1f, 0.03f, 0.1f), 0.5f, DriftSpecies.Driftwood).Flutters, Is.False);
            Assert.That(SkimTraits.For(FoundKind.Drift, new Vector3(0.1f, 0.03f, 0.1f), 0.5f, DriftSpecies.MermaidsPurse).Flutters, Is.False);
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(0.1f, 0.03f, 0.1f), 0.5f).Flutters, Is.False);
        }

        [Test]
        public void ADriftwood_IsAPoorPebble()
        {
            var pebble = SkimTraits.For(FoundKind.Pebble, FlatSize, 1f);
            var wood = SkimTraits.For(FoundKind.Drift, FlatSize, 1f, DriftSpecies.Driftwood);
            Assert.That(wood.Quality, Is.EqualTo(pebble.Quality * 0.4f).Within(1e-5f));
        }

        [Test]
        public void PolishingHelps()
        {
            var rough = SkimTraits.For(FoundKind.Pebble, FlatSize, 0f);
            var smooth = SkimTraits.For(FoundKind.Pebble, FlatSize, 1f);
            Assert.That(smooth.Quality, Is.GreaterThan(rough.Quality));
            foreach (float s in new[] { 0f, 0.3f, 0.7f, 1f })
            {
                int a = SkimLaw.Throw(From, s, 1f, rough, 0f, Sand).Skips;
                int b = SkimLaw.Throw(From, s, 1f, smooth, 0f, Sand).Skips;
                Assert.That(b, Is.GreaterThanOrEqualTo(a), "strength " + s);
            }
            Assert.That(SkimLaw.Throw(From, 0.7f, 1f, smooth, 0f, Sand).Skips, Is.GreaterThan(SkimLaw.Throw(From, 0.7f, 1f, rough, 0f, Sand).Skips));
        }

        [Test]
        public void Glass_SkipsNearlyLikeAFlatPebble()
        {
            foreach (var size in new[] { new Vector3(0.05f, 0.008f, 0.04f), new Vector3(0.04f, 0.02f, 0.04f), new Vector3(0.03f, 0.03f, 0.03f) })
                foreach (float smooth in new[] { 0f, 0.4f, 1f })
                {
                    var pebble = SkimTraits.For(FoundKind.Pebble, size, smooth);
                    var glass = SkimTraits.For(FoundKind.Glass, size, smooth);
                    Assert.That(glass.Quality, Is.EqualTo(pebble.Quality * 0.85f).Within(1e-5f), size + " " + smooth);
                    Assert.That(glass.Flutters, Is.False);
                }
        }

        [Test]
        public void AShellSkipsLessThanAPebbleOfTheSameShape()
        {
            var size = new Vector3(0.1f, 0.04f, 0.1f);
            var pebble = SkimTraits.For(FoundKind.Pebble, size, 0.5f);
            var shell = SkimTraits.For(FoundKind.Shell, size, 0.5f);
            Assert.That(shell.Quality, Is.EqualTo(pebble.Quality * 0.6f).Within(1e-5f));
            Assert.That(SkimLaw.Throw(From, 1f, 1f, shell, 0f, Sand).Skips, Is.LessThan(SkimLaw.Throw(From, 1f, 1f, pebble, 0f, Sand).Skips));
        }

        [Test]
        public void Traits_AFlakeIsOne_ABallIsZero()
        {
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(1f, 0.35f, 1f), 1f).Quality, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(1f, 0.8f, 1f), 0f).Quality, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(1f, 0.1f, 0.5f), 1f).Quality, Is.EqualTo(1f).Within(1e-5f), "thinner than 0.35 stays 1");
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(1f, 0.55f, 1f), 0f).Quality, Is.EqualTo(0.375f).Within(1e-4f), "halfway flat, no polish: 0.75 * 0.5");
        }

        [Test]
        public void Laws_AreMonotone()
        {
            Assert.That(SkimLaw.MinSkipSpeed(0f), Is.EqualTo(14f).Within(1e-5f));
            Assert.That(SkimLaw.MinSkipSpeed(1f), Is.EqualTo(4f).Within(1e-5f));
            Assert.That(SkimLaw.KeptSpeed(0f), Is.EqualTo(0.55f).Within(1e-5f));
            Assert.That(SkimLaw.KeptSpeed(1f), Is.EqualTo(0.82f).Within(1e-5f));
            Assert.That(SkimLaw.HopRise(0f), Is.EqualTo(0.08f).Within(1e-5f));
            Assert.That(SkimLaw.HopRise(1f), Is.EqualTo(0.14f).Within(1e-5f));
            for (float q = 0f; q < 1f; q += 0.1f)
            {
                Assert.That(SkimLaw.MinSkipSpeed(q + 0.1f), Is.LessThan(SkimLaw.MinSkipSpeed(q)));
                Assert.That(SkimLaw.KeptSpeed(q + 0.1f), Is.GreaterThan(SkimLaw.KeptSpeed(q)));
                Assert.That(SkimLaw.HopRise(q + 0.1f), Is.GreaterThan(SkimLaw.HopRise(q)));
            }
        }

        [Test]
        public void MoreThanTwelveHops_NeverHappens()
        {
            // 200 m/s would skip for ever (it keeps 82 % each time): the twelfth skip is the last.
            var p = SkimLaw.ThrowAtSpeed(From, 200f, 1f, new SkimTraits(1f, false), 0f, Sand);
            Assert.That(p.Hops.Count, Is.LessThanOrEqualTo(13));
            Assert.That(p.Skips, Is.EqualTo(12));
            Assert.That(p.End, Is.EqualTo(SkimEnd.Sank));
        }

        [Test]
        public void ALaunchSpeed_RunsFromMinToMax()
        {
            var weak = Throw(0f, 0.5f); var strong = Throw(1f, 0.5f);
            Assert.That(weak.Hops[0].Velocity.magnitude, Is.EqualTo(SkimLaw.MinLaunch).Within(1e-3f));
            Assert.That(strong.Hops[0].Velocity.magnitude, Is.EqualTo(SkimLaw.MaxLaunch).Within(1e-3f));
            Assert.That(weak.Hops[0].Velocity.y / weak.Hops[0].Velocity.magnitude, Is.EqualTo(Mathf.Sin(SkimLaw.LaunchPitchDeg * Mathf.Deg2Rad)).Within(1e-4f));
        }

        [Test]
        public void AFirstArcEndingOverTheSand_EndsOnSand_WithNoTouch()
        {
            // A sand higher than the sea everywhere (but under the hand): the arc comes down on it.
            var p = SkimLaw.Throw(From, 0.5f, 1f, new SkimTraits(0.9f, false), 0f, (x, z) => 0.3f);
            Assert.That(p.End, Is.EqualTo(SkimEnd.OnSand));
            Assert.That(p.Touches.Count, Is.EqualTo(0));
            Assert.That(p.Skips, Is.EqualTo(0));
            Assert.That(p.EndPoint.y, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(p.EndPoint.z, Is.GreaterThan(From.z + 3f));
            Assert.That(Vector3.Distance(p.PositionAt(p.Duration), p.EndPoint), Is.LessThan(1e-4f));
            for (float t = 0f; t <= p.Duration; t += 0.01f) Assert.That(p.PositionAt(t).y, Is.GreaterThan(0.3f - 1e-3f), "never through the sand, t " + t);
        }

        [Test]
        public void APebbleThatSkipsOntoTheSand_EndsOnSand_AfterItsTouches()
        {
            // The sea ends at z = 26: beyond it the ground is dry. A good skim runs out of water.
            System.Func<float, float, float> shore = (x, z) => z > 26f ? 0.2f : -0.5f;
            var p = SkimLaw.Throw(From, 1f, 1f, new SkimTraits(1f, false), 0f, shore);
            Assert.That(p.End, Is.EqualTo(SkimEnd.OnSand));
            Assert.That(p.Touches.Count, Is.GreaterThan(1));
            Assert.That(p.Skips, Is.EqualTo(p.Touches.Count), "every touch was a bounce");
            Assert.That(p.EndPoint.z, Is.GreaterThan(26f));
            Assert.That(p.EndPoint.y, Is.EqualTo(0.2f).Within(1e-4f));
        }

        [Test]
        public void PositionAndVelocity_AllocateNothing()
        {
            if (!MeterWorks()) Assert.Ignore("the Mono heap meter does not move in this runtime: the measure would prove nothing");
            var p = Throw(1f, 0.9f);
            var sink = Vector3.zero;
            for (int i = 0; i < 20; i++) { sink += p.PositionAt(0.1f * i); sink += p.VelocityAt(0.1f * i); }
            long grew = Grew(() => { var acc = Vector3.zero; for (int i = 0; i < 200000; i++) { acc += p.PositionAt(0.00001f * i); acc += p.VelocityAt(0.00001f * i); } sink = acc; });
            Assert.That(grew, Is.LessThan(16384L), "a byte per call would have shown");
            Assert.That(float.IsNaN(sink.x), Is.False);
        }

        // GC.GetAllocatedBytesForCurrentThread answers 0 in the Editor's Mono: the meter is the Mono heap in use (see ThrownThingsTests).
        static byte[][] keep;
        static long Meter() => UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        // Bytes the Mono heap grew by while `work` ran, retried while a collection ran in the window (it would hide growth).
        // long.MinValue when no clean window came in 10 tries.
        static long Grew(System.Action work)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int collections = System.GC.CollectionCount(0);
                long before = Meter();
                work();
                long after = Meter();
                if (System.GC.CollectionCount(0) == collections) return after - before;
            }
            return long.MinValue;
        }
        static bool MeterWorks()
        {
            return Grew(() => { keep = new byte[256][]; for (int i = 0; i < keep.Length; i++) keep[i] = new byte[256]; }) >= 32768;
        }

        [Test]
        public void AllocationMeter_Counts()
        {
            Assert.That(MeterWorks(), Is.True, "256 arrays of 256 bytes must move the Mono heap meter");
        }

        [Test]
        public void AThingLetGoUnderTheSea_OverSubmergedSand_SinksAtOnce()
        {
            // Over the sea, below the plane, nothing under it but water: no skip, no sand, it sinks where it is.
            var under = new Vector3(0.5f, -0.3f, 10f);
            var p = SkimLaw.Throw(under, 1f, 1f, new SkimTraits(1f, false), 0f, (x, z) => -1f);
            Assert.That(p.End, Is.EqualTo(SkimEnd.Sank));
            Assert.That(p.Touches.Count, Is.EqualTo(1));
            Assert.That(p.Touches[0], Is.EqualTo(under));
            Assert.That(p.EndPoint, Is.EqualTo(under));
            Assert.That(p.Skips, Is.EqualTo(0), "the one touch is the sinking, not a bounce");
            Assert.That(p.Duration, Is.EqualTo(0f));
            Assert.That(Vector3.Distance(p.PositionAt(0.3f), under), Is.LessThan(1e-5f));
        }

        [Test]
        public void ASeaHigherOrLower_ChangesNothingAboutTheSkims()
        {
            foreach (float sea in new[] { 0.07f, -0.02f })
                foreach (float s in new[] { 0f, 1f })
                {
                    var p = SkimLaw.Throw(From, s, 1f, new SkimTraits(0.9f, false), sea, Sand);
                    var at0 = SkimLaw.Throw(From, s, 1f, new SkimTraits(0.9f, false), 0f, Sand);
                    Assert.That(p.End, Is.EqualTo(SkimEnd.Sank), "sea " + sea + " strength " + s);
                    Assert.That(p.Touches[0].z, Is.InRange(7f, 16f));
                    Assert.That(SandRelief.Height(p.Touches[0].x, p.Touches[0].z), Is.LessThan(sea), "over water");
                    Assert.That(p.Touches[0].y, Is.EqualTo(sea).Within(1e-4f));
                    Assert.That(p.Skips, Is.EqualTo(at0.Skips), "the speeds do not depend on the plane's height");
                }
        }

        [Test]
        public void Traits_ZeroSize_IsNotNaN()
        {
            var t = SkimTraits.For(FoundKind.Pebble, Vector3.zero, 0.8f);
            Assert.That(float.IsNaN(t.Quality), Is.False);
            Assert.That(t.Quality, Is.EqualTo(0.25f * 0.8f).Within(1e-5f), "no flatness known: only the polish counts");
            Assert.That(SkimTraits.For(FoundKind.Shell, Vector3.zero, 0.8f).Quality, Is.EqualTo(0.25f * 0.8f * 0.6f).Within(1e-5f));
        }

        [Test]
        public void Traits_ThicknessTheLongestSide_HasNoFlatness()
        {
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(0.05f, 0.2f, 0.06f), 1f).Quality, Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(SkimTraits.For(FoundKind.Pebble, new Vector3(0.05f, 0.2f, 0.06f), 0f).Quality, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void Traits_EachKind_HasItsOwnScale()
        {
            var size = new Vector3(0.1f, 0.03f, 0.1f);
            float basis = SkimTraits.For(FoundKind.Pebble, size, 0.4f).Quality;
            Assert.That(basis, Is.EqualTo(0.75f + 0.25f * 0.4f).Within(1e-5f));
            Assert.That(SkimTraits.For(FoundKind.Shell, size, 0.4f).Quality, Is.EqualTo(basis * 0.6f).Within(1e-5f));
            Assert.That(SkimTraits.For(FoundKind.Drift, size, 0.4f, DriftSpecies.Driftwood).Quality, Is.EqualTo(basis * 0.4f).Within(1e-5f));
            Assert.That(SkimTraits.For(FoundKind.Shell, size, 0.4f).Flutters, Is.False);
            var feather = SkimTraits.For(FoundKind.Drift, size, 0.4f, DriftSpecies.Feather);
            Assert.That(feather.Flutters, Is.True);
        }

        [Test]
        public void Traits_ADriftThingWithNoSpecies_IsAPoorPebble_NeverFluttering()
        {
            var size = new Vector3(0.1f, 0.03f, 0.1f);
            var t = SkimTraits.For(FoundKind.Drift, size, 0.4f, null);
            Assert.That(t.Flutters, Is.False);
            Assert.That(t.Quality, Is.EqualTo(SkimTraits.For(FoundKind.Pebble, size, 0.4f).Quality * 0.4f).Within(1e-5f));
        }
    }
}
