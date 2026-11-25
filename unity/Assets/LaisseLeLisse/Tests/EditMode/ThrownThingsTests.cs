using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ThrownThingsTests
    {
        static readonly Vector3 From = new Vector3(0.06f, 0.75f, 0.35f);
        readonly List<GameObject> made = new List<GameObject>();
        GameObject host;
        ThrownThings things;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("thrown-test");
            things = host.AddComponent<ThrownThings>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
            made.Clear();
            Object.DestroyImmediate(host);
        }

        Transform Body(string name = "body")
        {
            var g = new GameObject(name);
            g.transform.position = From;
            made.Add(g);
            return g.transform;
        }

        static SkimPath Path(float strength = 1f, float quality = 0.9f, float side = 1f)
            => SkimLaw.Throw(From, strength, side, new SkimTraits(quality, false), 0f, SandRelief.Height);

        [Test]
        public void ABody_FollowsItsPath()
        {
            var b = Body(); var p = Path();
            things.Launch(b, p, true);
            Assert.That(things.InFlight, Is.EqualTo(1));
            things.Tick(0.2f);
            Assert.That(Vector3.Distance(b.position, p.PositionAt(0.2f)), Is.LessThan(1e-5f));
            things.Tick(0.3f);
            Assert.That(Vector3.Distance(b.position, p.PositionAt(0.5f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void EveryTouch_IsRaisedOnce_InOrder_EvenInOneLongFrame()
        {
            var b = Body(); var p = Path();
            var skipped = new List<(Vector3 at, int index, float speed)>();
            var sank = new List<(Vector3 at, float speed)>();
            var order = new List<string>();
            int gone = 0;
            things.Skipped += (at, i, s) => { skipped.Add((at, i, s)); order.Add("skip"); };
            things.Sank += (at, n, s) => { sank.Add((at, s)); order.Add("sank"); };
            things.Gone += t => { gone++; order.Add("gone"); };
            things.Launch(b, p, true);
            things.Tick(10f);
            Assert.That(skipped.Count, Is.EqualTo(p.Skips));
            Assert.That(p.Skips, Is.GreaterThan(2));
            for (int i = 0; i < skipped.Count; i++)
            {
                Assert.That(skipped[i].index, Is.EqualTo(i));
                Assert.That(skipped[i].at, Is.EqualTo(p.Touches[i]));
                Assert.That(skipped[i].speed, Is.EqualTo(p.TouchSpeeds[i]));
            }
            Assert.That(sank.Count, Is.EqualTo(1));
            Assert.That(sank[0].at, Is.EqualTo(p.Touches[p.Touches.Count - 1]));
            Assert.That(gone, Is.EqualTo(1), "the long frame carries the sinking too");
            Assert.That(order[order.Count - 2], Is.EqualTo("sank"));
            Assert.That(order[order.Count - 1], Is.EqualTo("gone"));
            Assert.That(things.InFlight, Is.EqualTo(0));
            things.Tick(1f);
            Assert.That(skipped.Count + sank.Count + gone, Is.EqualTo(p.Skips + 2), "nothing is raised twice");
        }

        [Test]
        public void ASunkBody_GoesUnder_ThenIsGone()
        {
            var b = Body(); var p = Path();
            int gone = 0; Transform goneBody = null;
            things.Gone += t => { gone++; goneBody = t; };
            things.Launch(b, p, true);
            things.Tick(p.Duration + 0.001f);
            Assert.That(gone, Is.EqualTo(0));
            Assert.That(things.InFlight, Is.EqualTo(1), "still ours while it goes under");
            things.Tick(ThrownThings.SinkSeconds * 0.5f);
            Assert.That(b.position.y, Is.LessThan(p.EndPoint.y - 0.005f));
            Assert.That(b.position.y, Is.GreaterThan(p.EndPoint.y - 0.06f));
            Assert.That(gone, Is.EqualTo(0));
            things.Tick(ThrownThings.SinkSeconds);
            Assert.That(gone, Is.EqualTo(1));
            Assert.That(goneBody, Is.SameAs(b));
            Assert.That(b.position.y, Is.EqualTo(p.EndPoint.y - 0.06f).Within(1e-4f));
            Assert.That(things.InFlight, Is.EqualTo(0));
            Assert.That(b != null, "the body is never destroyed here: the caller does");
        }

        [Test]
        public void AThingOnTheSand_IsHandedBack()
        {
            var b = Body();
            var p = SkimLaw.Throw(From, 0.5f, 1f, new SkimTraits(0f, true), 0f, SandRelief.Height);
            Assert.That(p.End, Is.EqualTo(SkimEnd.Fluttered));
            int landed = 0, gone = 0, skipped = 0, sank = 0; Vector3 at = Vector3.zero; SkimEnd kind = SkimEnd.Sank; Transform who = null;
            things.Landed += (t, v, k) => { landed++; who = t; at = v; kind = k; };
            things.Gone += t => gone++;
            things.Skipped += (v, i, s) => skipped++;
            things.Sank += (v, n, s) => sank++;
            things.Launch(b, p, false);
            things.Tick(p.Duration * 0.5f);
            Assert.That(landed, Is.EqualTo(0));
            things.Tick(p.Duration);
            Assert.That(landed, Is.EqualTo(1));
            Assert.That(who, Is.SameAs(b));
            Assert.That(at, Is.EqualTo(p.EndPoint));
            Assert.That(kind, Is.EqualTo(SkimEnd.Fluttered));
            Assert.That(b.position, Is.EqualTo(p.EndPoint));
            Assert.That(gone + skipped + sank, Is.EqualTo(0));
            Assert.That(things.InFlight, Is.EqualTo(0));
        }

        [Test]
        public void AThrowThatCameDownOnTheSand_AfterBouncing_RaisesItsSkipsThenLands()
        {
            var b = Body();
            System.Func<float, float, float> shore = (x, z) => z > 26f ? 0.2f : -0.5f;
            var p = SkimLaw.Throw(From, 1f, 1f, new SkimTraits(1f, false), 0f, shore);
            Assert.That(p.End, Is.EqualTo(SkimEnd.OnSand));
            int skipped = 0, landed = 0, gone = 0; SkimEnd kind = SkimEnd.Sank;
            things.Skipped += (v, i, s) => skipped++;
            things.Landed += (t, v, k) => { landed++; kind = k; };
            things.Gone += t => gone++;
            things.Launch(b, p, true);
            things.Tick(p.Duration + 5f);
            Assert.That(skipped, Is.EqualTo(p.Skips));
            Assert.That(landed, Is.EqualTo(1));
            Assert.That(kind, Is.EqualTo(SkimEnd.OnSand));
            Assert.That(gone, Is.EqualTo(0));
        }

        [Test]
        public void TwoBodies_FlyApart()
        {
            var a = Body("a"); var b = Body("b");
            var pa = Path(1f, 0.9f, 1f);
            var pb = Path(0.2f, 0.2f, -1f);
            var skipsA = new List<Vector3>(); var skipsB = new List<Vector3>();
            var sankAt = new Dictionary<Transform, Vector3>(); var goneOf = new List<Transform>();
            things.Skipped += (at, i, s) => { if (Mathf.Sign(at.x - From.x) > 0f) skipsA.Add(at); else skipsB.Add(at); };
            things.Sank += (at, n, s) => sankAt[Mathf.Sign(at.x - From.x) > 0f ? a : b] = at;
            things.Gone += t => goneOf.Add(t);
            things.Launch(a, pa, true);
            things.Tick(0.3f);
            things.Launch(b, pb, true);
            Assert.That(things.InFlight, Is.EqualTo(2));
            Vector3 aBefore = a.position;
            things.Tick(0.1f);
            Assert.That(Vector3.Distance(a.position, pa.PositionAt(0.4f)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(b.position, pb.PositionAt(0.1f)), Is.LessThan(1e-4f), "the second one has its own clock");
            for (int i = 0; i < 400 && things.InFlight > 0; i++) things.Tick(0.05f);
            Assert.That(things.InFlight, Is.EqualTo(0));
            Assert.That(skipsA.Count, Is.EqualTo(pa.Skips));
            Assert.That(skipsB.Count, Is.EqualTo(pb.Skips));
            for (int i = 0; i < skipsA.Count; i++) Assert.That(skipsA[i], Is.EqualTo(pa.Touches[i]));
            for (int i = 0; i < skipsB.Count; i++) Assert.That(skipsB[i], Is.EqualTo(pb.Touches[i]));
            Assert.That(sankAt[a], Is.EqualTo(pa.EndPoint));
            Assert.That(sankAt[b], Is.EqualTo(pb.EndPoint));
            Assert.That(goneOf, Is.EquivalentTo(new[] { a, b }));
        }

        [Test]
        public void Clear_EndsEverythingNow()
        {
            var a = Body("a"); var b = Body("b");
            var goneOf = new List<Transform>(); int other = 0;
            things.Gone += t => goneOf.Add(t);
            things.Skipped += (v, i, s) => other++;
            things.Sank += (v, n, s) => other++;
            things.Landed += (t, v, k) => other++;
            things.Launch(a, Path(), true);
            things.Launch(b, Path(0.5f, 0.5f, -1f), false);
            things.Tick(0.1f);
            things.Clear();
            Assert.That(goneOf, Is.EquivalentTo(new[] { a, b }));
            Assert.That(things.InFlight, Is.EqualTo(0));
            things.Tick(10f);
            Assert.That(goneOf.Count, Is.EqualTo(2));
            Assert.That(other, Is.EqualTo(0), "no later event");
            things.Clear();
            Assert.That(goneOf.Count, Is.EqualTo(2));
        }

        [Test]
        public void AFlatBody_SpinsLevel()
        {
            var b = Body();
            b.rotation = Quaternion.Euler(35f, 20f, 50f);
            things.Launch(b, Path(), true);
            things.Tick(ThrownThings.LevelSeconds + 0.01f);
            Assert.That(Vector3.Angle(b.up, Vector3.up), Is.LessThan(2f));
            float yaw0 = b.eulerAngles.y;
            var q0 = b.rotation;
            things.Tick(0.01f);
            Assert.That(Vector3.Angle(b.up, Vector3.up), Is.LessThan(2f), "stays level");
            Assert.That(Quaternion.Angle(q0, b.rotation), Is.GreaterThan(5f), "while it spins about the vertical");
            Assert.That(Quaternion.Angle(q0, b.rotation), Is.EqualTo(360f * ThrownThings.SpinTurnsPerSecond * 0.01f).Within(1f));
        }

        [Test]
        public void ARoundBody_Tumbles_NotLevel()
        {
            var b = Body();
            things.Launch(b, Path(1f, 0.1f), false);
            float worst = 0f;
            for (int i = 0; i < 20; i++) { things.Tick(0.02f); worst = Mathf.Max(worst, Vector3.Angle(b.up, Vector3.up)); }
            Assert.That(worst, Is.GreaterThan(20f));
        }

        // GC.GetAllocatedBytesForCurrentThread answers 0 in the Editor's Mono (checked: 256 arrays of 256 bytes, still 0), so the
        // meter is the Mono heap in use. It moves in blocks and other threads touch it: the measures run long (25 000 ticks) and
        // allow MeterNoise, so that anything allocating a byte per tick shows.
        const string NoMeter = "the Mono heap meter does not move in this runtime: the measure would prove nothing";
        const long MeterNoise = 16384;
        static System.Collections.Generic.List<byte[]> keep;   // kept alive so the allocations stay on the heap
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
            // The meter moves in blocks: allocate in rounds of 256 arrays of 256 bytes until it has grown by 32 768 bytes, at most 64 rounds.
            return Grew(() =>
            {
                keep = new System.Collections.Generic.List<byte[]>();
                long start = Meter();
                for (int round = 0; round < 64 && Meter() - start < 32768; round++)
                    for (int i = 0; i < 256; i++) keep.Add(new byte[256]);
            }) >= 32768;
        }

        [Test]
        public void AllocationMeter_Counts()
        {
            Assert.That(MeterWorks(), Is.True, "256 arrays of 256 bytes must move the Mono heap meter");
        }

        [Test]
        public void Tick_AllocatesNothing()
        {
            if (!MeterWorks()) Assert.Ignore(NoMeter);
            var a = Body("a"); var b = Body("b"); var c = Body("c");
            int skipped = 0, sank = 0, gone = 0, landed = 0;
            things.Skipped += (v, i, s) => skipped++;
            things.Sank += (v, n, s) => sank++;
            things.Gone += t => gone++;
            things.Landed += (t, v, k) => landed++;
            var pa = Path(0f, 0.9f);                                         // skips, then sinks, then is gone
            var pb = Path(0.3f, 0.1f, -1f);                                  // a plop and a sink
            var pc = SkimLaw.Throw(From, 0.5f, 1f, new SkimTraits(0f, true), 0f, SandRelief.Height);   // flutters down to the sand
            bool ok = true;                                                  // no NUnit constraint inside the measure: they allocate
            void Round()
            {
                ok &= things.Launch(a, pa, true);
                ok &= things.Launch(b, pb, false);
                ok &= things.Launch(c, pc, false);
                int n = 0;
                while (things.InFlight > 0 && n++ < 2000) things.Tick(0.004f);
                ok &= things.InFlight == 0;
            }
            Round(); Round();                                                // warm up: the pool grows here, at Launch
            int ticksBefore = skipped + sank + gone + landed;
            int runs = 2;
            long grew = Grew(() => { for (int r = 0; r < 100; r++) { Round(); runs++; } });   // ~25 000 ticks across every touch, sink, Gone and landing
            Assert.That(ok, Is.True, "every launch accepted, every flight ended");
            Assert.That(skipped + sank + gone + landed - ticksBefore, Is.GreaterThan(500), "events fired in the measure");
            Assert.That(sank, Is.EqualTo(2 * runs)); Assert.That(gone, Is.EqualTo(2 * runs)); Assert.That(landed, Is.EqualTo(runs));
            Assert.That(grew, Is.Not.EqualTo(long.MinValue), "a window without a collection");
            Assert.That(grew, Is.LessThan(MeterNoise), "more than a byte a tick would have shown");
        }

        [Test]
        public void Launch_RefusesWhatCannotFly_AndWhatAlreadyFlies()
        {
            var b = Body();
            Assert.That(things.Launch(null, Path(), true), Is.False);
            Assert.That(things.Launch(b, null, true), Is.False);
            Assert.That(things.InFlight, Is.EqualTo(0));
            Assert.That(things.Launch(b, Path(), true), Is.True);
            Assert.That(things.Launch(b, Path(0.5f, 0.5f), false), Is.False, "the same transform twice");
            Assert.That(things.InFlight, Is.EqualTo(1));
            int gone = 0;
            things.Gone += t => gone++;
            things.Tick(10f);
            Assert.That(gone, Is.EqualTo(1), "one flight, one Gone");
            Assert.That(things.Launch(b, Path(), true), Is.True, "once it is out of the air it can be thrown again");
        }

        [Test]
        public void AHandler_ThatClearsAndRelaunches_LeavesTheNewFlightItsOwnClock()
        {
            var oldBody = Body("old"); var newBody = Body("new");
            var oldPath = Path(1f, 0.9f); var newPath = Path(0.5f, 0.9f, -1f);
            var oldEvents = new List<int>(); var newEvents = new List<int>(); var goneOf = new List<Transform>();
            bool done = false;
            things.Gone += t => goneOf.Add(t);
            things.Skipped += (at, i, s) =>
            {
                bool isOld = at.x > From.x;
                (isOld ? oldEvents : newEvents).Add(i);
                if (!done) { done = true; things.Clear(); Assert.That(things.Launch(newBody, newPath, true), Is.True); }
            };
            things.Launch(oldBody, oldPath, true);
            things.Tick(10f);
            Assert.That(oldEvents, Is.EqualTo(new[] { 0 }), "the old flight raised its first touch and nothing more");
            Assert.That(goneOf, Is.EqualTo(new[] { oldBody }), "Clear ended it");
            Assert.That(things.InFlight, Is.EqualTo(1), "the new one is flying, untouched by the long frame that launched it");
            Assert.That(newEvents.Count, Is.EqualTo(0));
            Assert.That(Vector3.Distance(newBody.position, newPath.PositionAt(0f)), Is.LessThan(1e-5f));
            things.Tick(10f);
            Assert.That(newEvents.Count, Is.EqualTo(newPath.Skips));
            for (int i = 0; i < newEvents.Count; i++) Assert.That(newEvents[i], Is.EqualTo(i));
            Assert.That(goneOf, Is.EqualTo(new[] { oldBody, newBody }));
            Assert.That(things.InFlight, Is.EqualTo(0));
        }

        [Test]
        public void AtSea_CountsTheFlightsThatReachTheWater_NotTheFeathers()
        {
            Assert.That(things.AtSea, Is.EqualTo(0));
            var feather = SkimLaw.Throw(From, 0.5f, 1f, new SkimTraits(0f, true), 0f, SandRelief.Height);
            Assert.That(feather.End, Is.EqualTo(SkimEnd.Fluttered));
            things.Launch(Body("feather"), feather, false);
            Assert.That(things.InFlight, Is.EqualTo(1));
            Assert.That(things.AtSea, Is.EqualTo(0), "a feather fluttering down near the hand is not at sea");
            things.Launch(Body("stone"), Path(), true);
            Assert.That(things.InFlight, Is.EqualTo(2));
            Assert.That(things.AtSea, Is.EqualTo(1));
            things.Tick(100f);
            Assert.That(things.AtSea, Is.EqualTo(0));
            Assert.That(things.InFlight, Is.EqualTo(0));
        }

        [Test]
        public void Sank_SaysHowManySkipsCameBefore()
        {
            var p = Path();
            Assert.That(p.End, Is.EqualTo(SkimEnd.Sank));
            Assert.That(p.Skips, Is.GreaterThan(1));
            var said = new List<int>();
            things.Sank += (at, n, s) => said.Add(n);
            things.Launch(Body(), p, true);
            things.Tick(10f);
            Assert.That(said, Is.EqualTo(new[] { p.Touches.Count - 1 }));
            Assert.That(said[0], Is.EqualTo(p.Skips));

            // a stone that sinks at its first touch says 0
            said.Clear();
            SkimPath weak = null;
            for (float st = 0.02f; st < 1f && weak == null; st += 0.02f)
            {
                var c = SkimLaw.Throw(From, st, 1f, new SkimTraits(0.05f, false), 0f, SandRelief.Height);
                if (c.End == SkimEnd.Sank && c.Touches.Count == 1) weak = c;
            }
            Assert.That(weak, Is.Not.Null, "some weak throw sinks at its first touch");
            things.Launch(Body("weak"), weak, true);
            things.Tick(10f);
            Assert.That(said, Is.EqualTo(new[] { 0 }));
        }
    }
}
