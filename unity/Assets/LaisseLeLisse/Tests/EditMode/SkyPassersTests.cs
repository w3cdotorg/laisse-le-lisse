using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SkyPassersTests
    {
        GameObject camHost, host;
        SkyPassers passers;
        Material gull, streak;

        [SetUp]
        public void SetUp()
        {
            camHost = new GameObject("passers-cam");
            camHost.transform.position = new Vector3(0f, 0.4f, -0.5f);
            camHost.transform.rotation = Quaternion.Euler(-78f, 0f, 0f);
            var cam = camHost.AddComponent<Camera>();
            gull = new Material(Shader.Find("HDRP/Lit")); streak = new Material(Shader.Find("HDRP/Unlit"));
            host = new GameObject("passers");
            passers = host.AddComponent<SkyPassers>();
            passers.Camera = cam; passers.GullMaterial = gull; passers.StreakMaterial = streak;
            passers.Reseed(42);
            passers.Ensure();
        }

        [TearDown]
        public void TearDown()
        {
            passers.ReleaseMeshes();
            Object.DestroyImmediate(host); Object.DestroyImmediate(camHost);
            Object.DestroyImmediate(gull); Object.DestroyImmediate(streak);
        }

        static LightState Day() => LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, 11f, false, Color.white, 1000f);
        static LightState Night() { var l = Day(); l.StarsGain = 2f; return l; }

        static void Run(SkyPassers p, float seconds, bool lying, in LightState light)
        {
            int n = Mathf.CeilToInt(seconds / 0.05f);
            for (int i = 0; i < n; i++) p.Tick(0.05f, lying, light);
        }

        [Test]
        public void Lying_ByDay_AGullCrosses_ThenHides()
        {
            var light = Day();
            Assert.That(passers.Passing, Is.Null);
            Assert.That(passers.GullRoot.gameObject.activeSelf, Is.False, "hidden between crossings");
            passers.Force();
            passers.Tick(0.05f, true, light);
            Assert.That(passers.Passing, Is.EqualTo(PasserKind.Gull));
            Assert.That(passers.GullRoot.gameObject.activeSelf, Is.True);
            Assert.That(passers.StreakRoot.gameObject.activeSelf, Is.False);
            Run(passers, 25f, true, light);   // 140 m at 8..10 m/s: under 18 s
            Assert.That(passers.Passing, Is.Null);
            Assert.That(passers.GullRoot.gameObject.activeSelf, Is.False);
            Assert.That(passers.Passed, Is.EqualTo(1));
        }

        [Test]
        public void TheGull_FliesOverTheEye_AtHeight()
        {
            var light = Day();
            passers.Force();
            passers.Tick(0.05f, true, light);
            float closest = float.MaxValue; var eye = passers.Camera.transform.position;
            for (int i = 0; i < 400 && passers.Passing.HasValue; i++)
            {
                passers.Tick(0.05f, true, light);
                var d = passers.GullRoot.position - eye;
                closest = Mathf.Min(closest, new Vector2(d.x, d.z).magnitude);
                Assert.That(float.IsNaN(passers.GullRoot.position.x), Is.False);
            }
            Assert.That(closest, Is.LessThan(20f));
        }

        [Test]
        public void StarsOut_AStreak()
        {
            var light = Night();
            passers.Force();
            passers.Tick(0.05f, true, light);
            Assert.That(passers.Passing, Is.EqualTo(PasserKind.Star));
            Assert.That(passers.StreakRoot.gameObject.activeSelf, Is.True);
            Assert.That(passers.GullRoot.gameObject.activeSelf, Is.False);
            Run(passers, 2f, true, light);
            Assert.That(passers.Passing, Is.Null);
            Assert.That(passers.StreakRoot.gameObject.activeSelf, Is.False);
            Assert.That(passers.Passed, Is.EqualTo(1));
        }

        [Test]
        public void OneAtATime()
        {
            var light = Day();
            passers.Force();
            passers.Tick(0.05f, true, light);
            var at = passers.GullRoot.position;
            passers.Force();
            passers.Tick(0.05f, true, light);
            Assert.That(passers.Passing, Is.EqualTo(PasserKind.Gull));
            Assert.That(passers.Passed, Is.EqualTo(0));
            Assert.That((passers.GullRoot.position - at).magnitude, Is.LessThan(1.5f), "the same gull, 0.05 s later");
            Run(passers, 25f, true, light);
            Assert.That(passers.Passed, Is.EqualTo(1), "the forced second one did not wait in line");
        }

        [Test]
        public void SittingUp_LetsThePasserFinish()
        {
            var light = Day();
            passers.Force();
            passers.Tick(0.05f, true, light);
            passers.Tick(0.05f, false, light);
            Assert.That(passers.Passing, Is.EqualTo(PasserKind.Gull));
            Run(passers, 25f, false, light);
            Assert.That(passers.Passing, Is.Null);
            Assert.That(passers.Passed, Is.EqualTo(1));
            for (int i = 0; i < 2000; i++) passers.Tick(0.05f, false, light);
            Assert.That(passers.Passed, Is.EqualTo(1), "nothing new starts while not lying");
        }

        [Test]
        public void Destroy_ReleasesMeshes()
        {
            var meshes = host.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(meshes.Length, Is.GreaterThanOrEqualTo(4));
            var shared = new Mesh[meshes.Length];
            for (int i = 0; i < meshes.Length; i++) { shared[i] = meshes[i].sharedMesh; Assert.That(shared[i] != null, Is.True); }
            passers.ReleaseMeshes();
            for (int i = 0; i < shared.Length; i++) Assert.That(shared[i] == null, Is.True, "mesh " + i + " destroyed");
            passers.Ensure();   // and a later Ensure makes new ones
            Assert.That(host.GetComponentInChildren<MeshFilter>(true).sharedMesh != null, Is.True);
        }

        [Test]
        public void TheGullsGlow_IsOnItsOwnInstance_AndTheSameGreyAtEveryOpening()
        {
            // On screen a nit counts for 2^-(ExposureEv - ZenithEv) while one lies there: the glow times that must not change between la
            // greve's sunset (11, opened by 3) and la grande plage (14, opened by 1.5). And the asset is never written.
            var asset = gull.GetColor("_EmissiveColor");
            float OnScreen(float exposureEv, float zenithEv)
            {
                var light = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, exposureEv, false, Color.white, 1000f);
                light.ZenithEv = zenithEv;
                passers.Force();
                passers.Tick(0.05f, true, light);
                Assert.That(passers.Passing, Is.EqualTo(PasserKind.Gull));
                var worn = passers.GullRoot.Find("Body").GetComponent<MeshRenderer>().sharedMaterial;
                Assert.That(worn, Is.Not.SameAs(gull), "the gull wears an instance");
                float nits = worn.GetColor("_EmissiveColor").r;
                Run(passers, 25f, false, light);   // let it finish
                return nits * Mathf.Pow(2f, -(exposureEv - zenithEv));
            }
            float sunset = OnScreen(11f, 3f), noon = OnScreen(14f, 1.5f), overcast = OnScreen(11.5f, 0f);
            Assert.That(sunset, Is.GreaterThan(0f));
            Assert.That(noon, Is.EqualTo(sunset).Within(sunset * 1e-3f));
            Assert.That(overcast, Is.EqualTo(sunset).Within(sunset * 1e-3f));
            Assert.That(gull.GetColor("_EmissiveColor"), Is.EqualTo(asset), "the shared material is never written");
        }

        [Test]
        public void ReleaseMeshes_AlsoReleasesTheInstances()
        {
            var worn = passers.GullRoot.Find("Body").GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(worn != null, Is.True);
            passers.ReleaseMeshes();
            Assert.That(worn == null, Is.True, "destroyed: a test, or a scene unloaded in the Editor, leaves no material behind");
            passers.Ensure();
            Assert.That(passers.GullRoot.Find("Body").GetComponent<MeshRenderer>().sharedMaterial != null, Is.True, "and made again when needed");
        }

        [Test]
        public void NotANumberOfTime_NeverSticksAPasser()
        {
            var light = Day();
            passers.Force();
            passers.Tick(0.05f, true, light);
            passers.Tick(float.NaN, true, light);
            Assert.That(float.IsNaN(passers.GullRoot.position.x), Is.False);
            Run(passers, 25f, true, light);
            Assert.That(passers.Passing.HasValue, Is.False, "it still ends");
        }

        [Test]
        public void Cancel_TakesAPasserOutOfTheSky_AndCountsNothing()
        {
            // A beach changed while one lies there (the keys 1 to 4 do not sit one up): the gull of the old sky must not cross the new one.
            // Over la mer de lait it crossed the Milky Way as a pale grey bird (whole-branch review, 2026-11-24).
            var light = Day();
            passers.Force(); passers.Tick(0.05f, true, light);
            Assert.That(passers.Passing, Is.EqualTo(PasserKind.Gull));
            passers.Cancel();
            Assert.That(passers.Passing.HasValue, Is.False);
            Assert.That(passers.GullRoot.gameObject.activeSelf, Is.False);
            Assert.That(passers.Passed, Is.EqualTo(0), "it did not pass");
            passers.Cancel();   // nothing on its way: nothing happens
            passers.Force(); passers.Tick(0.05f, true, Night());
            Assert.That(passers.Passing, Is.EqualTo(PasserKind.Star), "and the new sky's own may come");
            passers.Cancel();
            Assert.That(passers.StreakRoot.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void TheStar_IsTheSameOnScreenAtEveryOpening()
        {
            // At la greve's dusk the stars are out while the eye is still opened by 2.5 stops: the streak tuned on la mer de lait (opened by
            // none) would be a flash six times brighter there. On screen a nit counts for 2^-(ExposureEv - ZenithEv).
            float OnScreen(float exposureEv, float zenithEv)
            {
                var light = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, exposureEv, false, Color.white, 1000f);
                light.StarsGain = 2f; light.ZenithEv = zenithEv;
                passers.Reseed(42);   // the same streak each time
                passers.Force();
                passers.Tick(0.05f, true, light);
                Assert.That(passers.Passing, Is.EqualTo(PasserKind.Star));
                float nits = passers.StreakRoot.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_EmissiveColor").r;
                passers.Cancel();
                return nits * Mathf.Pow(2f, -(exposureEv - zenithEv));
            }
            float night = OnScreen(0.5f, 0f), dusk = OnScreen(9.7f, 2.5f);
            Assert.That(night, Is.GreaterThan(0f));
            Assert.That(dusk, Is.EqualTo(night).Within(night * 1e-3f));
        }
    }
}
