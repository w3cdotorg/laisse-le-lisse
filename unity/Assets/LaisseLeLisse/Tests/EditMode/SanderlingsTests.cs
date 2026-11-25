using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SanderlingsTests
    {
        GameObject host;
        Sanderlings birds;
        Material body, dark;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("sanderlings-test");
            birds = host.AddComponent<Sanderlings>();
            body = new Material(Shader.Find("HDRP/Lit"));
            dark = new Material(Shader.Find("HDRP/Lit"));
            birds.Body = body; birds.Dark = dark;
            birds.Peak = () => 0.25f;
            birds.Ground = (x, z) => 0.01f * z + 0.02f * x;
            birds.Ensure();
        }

        [TearDown]
        public void TearDown()
        {
            birds.ReleaseMeshes();
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(dark);
        }

        static LifeDraw.Plan Grande(int seed = 1) => LifeDraw.For(Beach.GrandePlage, seed);

        int ActiveBirds()
        {
            int n = 0;
            for (int i = 0; i < host.transform.childCount; i++) if (host.transform.GetChild(i).name.StartsWith("Sanderling") && host.transform.GetChild(i).gameObject.activeSelf) n++;
            return n;
        }

        float LowestLegTip(Transform bird)
        {
            float low = float.MaxValue;
            foreach (var name in new[] { "LegL", "LegR" })
            {
                var leg = bird.Find(name);
                var mesh = leg.GetComponent<MeshFilter>().sharedMesh;
                foreach (var v in mesh.vertices) low = Mathf.Min(low, leg.TransformPoint(v).y);
            }
            return low;
        }

        [Test]
        public void Ensure_NineBirds_NoCollider()
        {
            Assert.AreEqual(9 + 2, host.transform.childCount, "nine birds and the two voices");
            Assert.AreEqual(0, host.GetComponentsInChildren<Collider>(true).Length);
            for (int i = 0; i < 9; i++)
            {
                var t = host.transform.Find("Sanderling" + i);
                Assert.IsNotNull(t);
                Assert.IsFalse(t.gameObject.activeSelf);
                foreach (var part in new[] { "Body", "Head", "LegL", "LegR", "WingL", "WingR" })
                {
                    var p = t.Find(part);
                    Assert.IsNotNull(p, part);
                    Assert.IsNotNull(p.GetComponent<MeshRenderer>());
                }
            }
            birds.Ensure();
            Assert.AreEqual(9 + 2, host.transform.childCount, "nine birds and the two voices");
        }

        [Test]
        public void NewTide_NoFlock_AllHidden()
        {
            birds.NewTide(Beach.CriqueAuMole, LifeDraw.For(Beach.CriqueAuMole, 1));
            birds.Tick(0.05f, 1f);
            Assert.IsNull(birds.Flock);
            Assert.AreEqual(0, ActiveBirds());
        }

        [Test]
        public void NewTide_GrandePlage_ShowsTheFlock()
        {
            var plan = Grande();
            birds.NewTide(Beach.GrandePlage, plan);
            birds.Tick(0.05f, 1f);
            Assert.IsNotNull(birds.Flock);
            Assert.AreEqual(plan.FlockSize, ActiveBirds());
            for (int i = 0; i < 9; i++)
                Assert.AreEqual(i < plan.FlockSize, host.transform.Find("Sanderling" + i).gameObject.activeSelf, "bird " + i);
        }

        [Test]
        public void Tick_BirdsStandOnTheSand()
        {
            birds.NewTide(Beach.GrandePlage, Grande());
            float t = 0f;
            for (int s = 0; s < 400; s++)
            {
                t += 0.05f;
                birds.Tick(0.05f, t);
                for (int i = 0; i < birds.Flock.Birds.Count; i++)
                {
                    if (birds.Flock.Birds[i].Act != FlockLogic.Act.Run && birds.Flock.Birds[i].Act != FlockLogic.Act.Probe) continue;
                    var bird = host.transform.Find("Sanderling" + i);
                    var p = bird.position;
                    Assert.AreEqual(birds.Ground(p.x, p.z), LowestLegTip(bird), 0.003f, "bird " + i + " step " + s);
                }
            }
        }

        [Test]
        public void Tick_TheWingsShowOnlyInFlight()
        {
            birds.NewTide(Beach.GrandePlage, Grande());
            birds.Tick(0.05f, 1f);
            bool sawFlight = false;
            for (int i = 0; i < birds.Flock.Birds.Count; i++)
                Assert.IsFalse(host.transform.Find("Sanderling" + i + "/WingL").gameObject.activeSelf);
            birds.Scare(birds.Flock.Birds[0].Position);
            float t = 1f;
            for (int s = 0; s < 20; s++)
            {
                t += 0.05f; birds.Tick(0.05f, t);
                for (int i = 0; i < birds.Flock.Birds.Count; i++)
                {
                    bool fly = birds.Flock.Birds[i].Act == FlockLogic.Act.Fly;
                    sawFlight |= fly;
                    var bird = host.transform.Find("Sanderling" + i);
                    Assert.AreEqual(fly, bird.Find("WingL").gameObject.activeSelf);
                    Assert.AreEqual(fly, bird.Find("WingR").gameObject.activeSelf);
                }
            }
            Assert.IsTrue(sawFlight);
        }

        float FrontNow(float x) => ((System.Func<float, float>)typeof(Sanderlings).GetField("front", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(birds))(x);

        [Test]
        public void NewTide_TheFrontIsOfTheNewTideAtOnce()
        {
            birds.NewTide(Beach.GrandePlage, Grande());
            birds.Tick(0.05f, 500f);   // the last tick of the old beach, on a far clock
            birds.NewTide(Beach.GrandePlage, Grande(2));
            Assert.AreEqual(ShoreFront.Z(0f, Time.time, 0.25f), FrontNow(0f), 1e-4f, "the clock of now, not of the old beach's last tick");
        }

        [Test]
        public void NewTide_WithoutAPeak_UsesTheDefault()
        {
            birds.Peak = null;   // the session's Start has not wired it yet
            birds.NewTide(Beach.GrandePlage, Grande());
            Assert.AreEqual(ShoreFront.Z(0f, Time.time, 0.07f), FrontNow(0f), 1e-4f);
            Assert.DoesNotThrow(() => birds.Tick(0.05f, Time.time));
        }

        [Test]
        public void Evening_PastEight_TheyLeave()
        {
            birds.EveningMinutes = () => 9f;
            var plan = new LifeDraw.Plan(Beach.GreveDuSoir, 1, 4, false, 11, 22, 33);
            birds.NewTide(Beach.GreveDuSoir, plan);
            float t = 0f;
            for (int s = 0; s < 600; s++) { t += 0.05f; birds.Tick(0.05f, t); }
            foreach (var b in birds.Flock.Birds)
                Assert.IsTrue(b.Act == FlockLogic.Act.Away || b.Act == FlockLogic.Act.Gone, b.Act.ToString());
            Assert.AreEqual(0, ActiveBirds());
            for (int s = 0; s < 8000; s++) { t += 0.05f; birds.Tick(0.05f, t); }
            foreach (var b in birds.Flock.Birds) Assert.AreEqual(FlockLogic.Act.Gone, b.Act);
            Assert.AreEqual(0, ActiveBirds());
        }

        [Test]
        public void Meshes_HaveTheirSizes()
        {
            var body = CreatureMeshes.BirdBody();
            var leg = CreatureMeshes.BirdLeg();
            var head = CreatureMeshes.BirdHead();
            var wing = CreatureMeshes.BirdWing();
            try
            {
                Assert.AreEqual(0.15f, body.bounds.size.z, 0.005f);
                Assert.AreEqual(0.055f, body.bounds.size.x, 0.005f);
                Assert.AreEqual(0.035f, body.bounds.min.y, 0.003f);
                Assert.AreEqual(0.035f, leg.bounds.size.y, 0.002f);
                Assert.AreEqual(-0.035f, leg.bounds.min.y, 0.002f);
                Assert.AreEqual(2, head.subMeshCount);
                Assert.AreEqual(0.17f, wing.bounds.size.x, 0.005f);
                Assert.AreEqual(0f, wing.bounds.min.x, 0.002f);
            }
            finally
            {
                Object.DestroyImmediate(body); Object.DestroyImmediate(leg);
                Object.DestroyImmediate(head); Object.DestroyImmediate(wing);
            }
        }

        static AudioClip Clip(string name) => AudioClip.Create(name, 441, 1, 44100, false);

        AudioSource[] Voices() => new[] { host.transform.Find("Call0").GetComponent<AudioSource>(), host.transform.Find("Call1").GetComponent<AudioSource>() };

        [Test]
        public void Ensure_MakesTwoVoices_2D()
        {
            foreach (var s in Voices())
            {
                Assert.IsNotNull(s);
                Assert.AreEqual(0f, s.spatialBlend);
                Assert.IsFalse(s.playOnAwake);
                Assert.IsFalse(s.loop);
                Assert.IsNotNull(s.GetComponent<AudioLowPassFilter>());
            }
            birds.Ensure();
            Assert.AreEqual(2, host.GetComponentsInChildren<AudioSource>(true).Length, "idempotent");
        }

        [Test]
        public void NewTide_StopsTheVoices()
        {
            var calls = new[] { Clip("a"), Clip("b"), Clip("c") }; var flush = new[] { Clip("f") };
            birds.Calls = calls; birds.Flush = flush;
            birds.NewTide(Beach.GrandePlage, Grande());
            float t = 0f;
            for (int i = 0; i < 60 * 30 && birds.CallsStarted == 0; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); }
            Assert.Greater(birds.CallsStarted, 0, "a call within 30 s");
            Assert.IsTrue(System.Array.Exists(Voices(), v => v.clip != null));
            birds.NewTide(Beach.GrandePlage, Grande(2));
            foreach (var v in Voices()) { Assert.IsNull(v.clip); Assert.IsFalse(v.isPlaying); }
            birds.NewTide(Beach.GrandePlage, Grande());
            for (int i = 0; i < 60 * 30 && birds.CallsStarted == 0; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); }
            birds.Forget();
            foreach (var v in Voices()) Assert.IsNull(v.clip);
            foreach (var c in calls) Object.DestroyImmediate(c);
            foreach (var c in flush) Object.DestroyImmediate(c);
        }

        [Test]
        public void NoClips_NoException()
        {
            birds.NewTide(Beach.GrandePlage, Grande());
            float t = 0f;
            Assert.DoesNotThrow(() => { for (int i = 0; i < 60 * 60; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); } });
            birds.Scare(new Vector3(birds.Flock.Birds[0].Position.x, 0f, birds.Flock.Birds[0].Position.z));
            Assert.DoesNotThrow(() => { for (int i = 0; i < 60 * 5; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); } });
            Assert.AreEqual(0, birds.CallsStarted);
        }

        [Test]
        public void ASwarmTakingWing_StartsAFlushClip()
        {
            var calls = new[] { Clip("a"), Clip("b") }; var flush = new[] { Clip("f") };
            birds.Calls = calls; birds.Flush = flush;
            birds.NewTide(Beach.GrandePlage, Grande());
            float t = 0f;
            for (int i = 0; i < 10; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); }
            Assert.AreEqual(0, birds.CallsStarted);
            var b0 = birds.Flock.Birds[0].Position;
            birds.Scare(b0);
            t += 1f / 60f; birds.Tick(1f / 60f, t);
            Assert.AreEqual(1, birds.CallsStarted);
            Assert.IsTrue(System.Array.Exists(Voices(), v => v.clip == flush[0]));
            birds.Forget();
            foreach (var c in calls) Object.DestroyImmediate(c);
            foreach (var c in flush) Object.DestroyImmediate(c);
        }

        static AudioClip Clip(string name, float seconds) => AudioClip.Create(name, Mathf.RoundToInt(44100 * seconds), 1, 44100, false);

        float RunUntilCall(ref float t, int maxSeconds = 30)
        {
            for (int i = 0; i < 60 * maxSeconds && birds.CallsStarted == 0; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); }
            return t;
        }

        [Test]
        public void Level_Zero_GivesVolumeZeroAtPlay()
        {
            var calls = new[] { Clip("a", 0.2f), Clip("b", 0.2f) };
            birds.Calls = calls; birds.Flush = new AudioClip[0];
            Assert.AreEqual(1f, birds.Level, "full by default");
            birds.Level = 0f;
            birds.NewTide(Beach.GrandePlage, Grande());
            float t = 0f; RunUntilCall(ref t);
            Assert.Greater(birds.CallsStarted, 0);
            foreach (var v in Voices()) Assert.AreEqual(0f, v.volume);
            foreach (var c in calls) Object.DestroyImmediate(c);
        }

        [Test]
        public void APlayingVoice_FollowsALevelChangeOnTheNextTick()
        {
            var calls = new[] { Clip("a", 3f), Clip("b", 3f) };
            birds.Calls = calls; birds.Flush = new AudioClip[0];
            birds.NewTide(Beach.GrandePlage, Grande());
            float t = 0f; RunUntilCall(ref t);
            var v = System.Array.Find(Voices(), x => x.clip != null);
            float full = v.volume;
            Assert.Greater(full, 0f);
            birds.Level = 0.25f;
            t += 1f / 60f; birds.Tick(1f / 60f, t);
            Assert.AreEqual(full * 0.25f, v.volume, 1e-5f);
            birds.Level = 0f;
            t += 1f / 60f; birds.Tick(1f / 60f, t);
            Assert.AreEqual(0f, v.volume);
            foreach (var c in calls) Object.DestroyImmediate(c);
        }

        [Test]
        public void AFlush_IsNotStoppedByTheSinglesThatFollow()
        {
            var calls = new[] { Clip("a", 0.2f), Clip("b", 0.2f), Clip("c", 0.2f) }; var flush = new[] { Clip("f", 0.65f) };
            birds.Calls = calls; birds.Flush = flush;
            for (int seed = 1; seed <= 10; seed++)
            {
                birds.NewTide(Beach.GrandePlage, Grande(seed));
                float t = 0f;
                for (int i = 0; i < 20; i++) { t += 1f / 60f; birds.Tick(1f / 60f, t); }
                birds.Scare(birds.Flock.Birds[0].Position);
                float start = t + 1f / 60f;
                for (int i = 0; i < 36; i++)   // 0.6 s: the flush still sounds
                {
                    t += 1f / 60f; birds.Tick(1f / 60f, t);
                    Assert.IsTrue(System.Array.Exists(Voices(), v => v.clip == flush[0]), "seed " + seed + " at " + (t - start));
                }
            }
            foreach (var c in calls) Object.DestroyImmediate(c);
            foreach (var c in flush) Object.DestroyImmediate(c);
        }
    }
}
