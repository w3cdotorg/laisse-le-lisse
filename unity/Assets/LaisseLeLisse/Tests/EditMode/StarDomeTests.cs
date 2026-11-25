using System.Text.RegularExpressions;
using LaisseLeLisse.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LaisseLeLisse.Tests
{
    public class StarDomeTests
    {
        static readonly int GainId = Shader.PropertyToID("_StarGain");

        static StarDome Make(out GameObject go) { go = new GameObject("Dome"); return go.AddComponent<StarDome>(); }

        // OnDestroy does not run in edit mode: the player's destruction is called by hand, as the dresser's tests do, then the object goes.
        static void Wreck(StarDome d, GameObject go)
        {
            if (d != null) typeof(StarDome).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(d, null);
            Object.DestroyImmediate(go);
        }

        [Test]
        public void Visible_NeedsAGain_AnActiveObject()
        {
            var d = Make(out var go);
            try
            {
                Assert.That(d.Visible, Is.False, "gain 0: the pass is off");
                d.Set(1f, Quaternion.identity, 0f);
                Assert.That(d.Visible, Is.True);
                go.SetActive(false);
                Assert.That(d.Visible, Is.False, "disabled: off");
                go.SetActive(true);
                d.Set(0f, Quaternion.identity, 1f);
                Assert.That(d.Visible, Is.False, "the planet alone is not enough: the pass is off whenever the gain is 0");
            }
            finally { Wreck(d, go); }
        }

        [Test]
        public void WithoutACatalogue_TheMeshIsThePlanetsQuad_AndWithoutAMaterialThereIsNoLive()
        {
            var d = Make(out var go);
            try
            {
                Assert.That(d.Mesh, Is.Not.Null);
                Assert.That(d.Mesh.vertexCount, Is.EqualTo(4), "one quad: the evening star's");
                Assert.That(d.Live, Is.Null);
                Assert.DoesNotThrow(() => { d.Warm(); d.Set(2f, Quaternion.Euler(10f, 20f, 30f), 1f); d.Turn(Quaternion.identity); });
                Assert.That(d.Mesh, Is.SameAs(d.Mesh), "built once");
            }
            finally { Wreck(d, go); }
        }

        [Test]
        public void Set_ClampsTheGain_AndThePlanetsGain()
        {
            var d = Make(out var go);
            try
            {
                d.Set(-3f, Quaternion.identity, -1f); Assert.That(d.Gain, Is.EqualTo(0f)); Assert.That(d.PlanetGain, Is.EqualTo(0f));
                d.Set(float.NaN, Quaternion.identity, float.NaN); Assert.That(d.Gain, Is.EqualTo(0f)); Assert.That(d.PlanetGain, Is.EqualTo(0f));
                d.Set(7f, Quaternion.identity, 3f); Assert.That(d.Gain, Is.EqualTo(7f)); Assert.That(d.PlanetGain, Is.EqualTo(1f));
                d.Set(1f, Quaternion.identity, 0.5f); Assert.That(d.PlanetGain, Is.EqualTo(0.5f));
            }
            finally { Wreck(d, go); }
        }

        [Test]
        public void Turn_IgnoresAZeroQuaternionAndANaNOne()
        {
            var d = Make(out var go);
            try
            {
                var q = Quaternion.Euler(10f, 50f, 20f);
                d.Set(1f, q, 0f);
                d.Turn(new Quaternion(0f, 0f, 0f, 0f)); Assert.That(d.Rotation.Equals(q), Is.True, "a zero quaternion is not a rotation");
                d.Turn(new Quaternion(float.NaN, 0f, 0f, 1f)); Assert.That(d.Rotation.Equals(q), Is.True, "nor is a NaN one");
                d.Set(1f, new Quaternion(0f, 0f, 0f, 0f), 0f); Assert.That(d.Rotation.Equals(q), Is.True, "Set turns through the same door");
                var r = Quaternion.Euler(0f, 90f, 0f);
                d.Turn(r); Assert.That(d.Rotation.Equals(r), Is.True);
            }
            finally { Wreck(d, go); }
        }

        [Test]
        public void WithTheRealCatalogue_TheMeshHasAQuadAStarAndThePlanets()
        {
            var d = Make(out var go);
            try
            {
                d.Catalog = SkyAssets.Catalog();
                var catalog = StarCatalog.Parse(d.Catalog.bytes);
                var count = StarMesh.CountUpTo(catalog, StarDome.FaintestMagnitude);
                Assert.That(count, Is.GreaterThan(1000));
                Assert.That(d.Mesh.vertexCount, Is.EqualTo(4 * (count + 1)));
            }
            finally { Wreck(d, go); }
        }

        [Test]
        public void ACatalogueThatCannotBeRead_LogsOneError_AndLeavesThePlanetsQuad()
        {
            var d = Make(out var go);
            var bad = new TextAsset("this is not a star catalogue");
            try
            {
                d.Catalog = bad;
                LogAssert.Expect(LogType.Error, new Regex("star catalogue"));
                Assert.That(d.Mesh.vertexCount, Is.EqualTo(4));
                Assert.That(d.Mesh.vertexCount, Is.EqualTo(4), "and no second error: the mesh is built once");
                d.Warm(); d.Set(1f, Quaternion.identity, 1f);
            }
            finally { Wreck(d, go); Object.DestroyImmediate(bad); }
        }

        [Test]
        public void TheLiveMaterial_IsAnInstance_ThatGetsTheGain_NotTheAsset()
        {
            var d = Make(out var go);
            var asset = new Material(Shader.Find(SkyAssets.StarsShader));
            try
            {
                asset.SetFloat(GainId, 0.25f);
                d.Material = asset;
                var live = d.Live;
                Assert.That(live, Is.Not.Null); Assert.That(live, Is.Not.SameAs(asset)); Assert.That(d.Live, Is.SameAs(live), "one instance");
                d.Set(6f, Quaternion.identity, 1f);
                Assert.That(live.GetFloat(GainId), Is.EqualTo(6f)); Assert.That(live.GetFloat("_PlanetGain"), Is.EqualTo(1f));
                Assert.That(asset.GetFloat(GainId), Is.EqualTo(0.25f), "the asset on disk never changes");
                d.Turn(Quaternion.Euler(0f, 90f, 0f));
                Assert.That(live.GetMatrix("_StarRotation").MultiplyVector(Vector3.forward).x, Is.EqualTo(1f).Within(1e-4f));
            }
            finally { Wreck(d, go); Object.DestroyImmediate(asset); }
        }

        [Test]
        public void TheLiveMaterial_WearsTheDomesLook_WhateverTheAssetHolds()
        {
            // A material asset keeps the values its shader had the day it was made: the look is the dome's constants, written to the instance.
            var d = Make(out var go);
            var shader = Shader.Find("LaisseLeLisse/Stars");
            Assert.That(shader, Is.Not.Null);
            var stale = new Material(shader);
            stale.SetFloat("_Contrast", 0.123f); stale.SetFloat("_Pixels", 9f); stale.SetFloat("_Grow", 7f); stale.SetFloat("_Halo", 3f);
            stale.SetFloat("_Twinkle", 0.9f); stale.SetFloat("_Faintest", 2f); stale.SetVector("_AirDepth", new Vector4(1f, 1f, 1f, 0f));
            d.Material = stale;
            try
            {
                var live = d.Live;
                Assert.That(live.GetFloat("_Contrast"), Is.EqualTo(StarDome.Contrast));
                Assert.That(live.GetFloat("_Pixels"), Is.EqualTo(StarDome.Pixels));
                Assert.That(live.GetFloat("_Grow"), Is.EqualTo(StarDome.Grow));
                Assert.That(live.GetFloat("_Halo"), Is.EqualTo(StarDome.Halo));
                Assert.That(live.GetFloat("_Twinkle"), Is.EqualTo(StarDome.Twinkle));
                Assert.That(live.GetFloat("_Faintest"), Is.EqualTo(StarDome.FaintestMagnitude));
                Assert.That(live.GetVector("_AirDepth"), Is.EqualTo(StarDome.AirDepth));
                Assert.That(stale.GetFloat("_Contrast"), Is.EqualTo(0.123f), "the asset is left alone");
            }
            finally { typeof(StarDome).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(d, null); Object.DestroyImmediate(go); Object.DestroyImmediate(stale); }
        }

        [Test]
        public void HasStars_NeedsAMaterialAndMoreThanThePlanet()
        {
            // What the night smoke asks: a dome that is "visible" with no material, or with the planet's quad alone, draws no star.
            var d = Make(out var go);
            var shader = Shader.Find("LaisseLeLisse/Stars");
            var mat = new Material(shader);
            try
            {
                Assert.That(d.HasStars, Is.False, "no material, no catalogue");
                d.Material = mat;
                Assert.That(d.HasStars, Is.False, "a material, but the planet's quad alone");
            }
            finally { typeof(StarDome).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(d, null); Object.DestroyImmediate(go); }
            var full = Make(out var go2);
            try
            {
                full.Catalog = LaisseLeLisse.Editor.SkyAssets.Catalog();
                Assert.That(full.HasStars, Is.False, "the stars, but nothing to draw them with");
                full.Material = mat;
                Assert.That(full.HasStars, Is.True);
            }
            finally { typeof(StarDome).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(full, null); Object.DestroyImmediate(go2); Object.DestroyImmediate(mat); }
        }

        [Test]
        public void Turn_MakesARotationOfWhatItIsGiven()
        {
            var d = Make(out var go);
            try
            {
                var q = Quaternion.Euler(10f, 20f, 30f);
                d.Turn(new Quaternion(q.x * 3f, q.y * 3f, q.z * 3f, q.w * 3f));
                Assert.That(Quaternion.Angle(d.Rotation, q), Is.LessThan(0.01f));
                var r = d.Rotation;
                Assert.That(Mathf.Sqrt(r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w), Is.EqualTo(1f).Within(1e-5f), "a longer quaternion would skew the stars");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Destroying_DestroysTheInstanceAndTheMesh()
        {
            var d = Make(out var go);
            var asset = new Material(Shader.Find(SkyAssets.StarsShader));
            try
            {
                d.Material = asset;
                var live = d.Live; var mesh = d.Mesh;
                Assert.That(live != null && mesh != null);
                Wreck(d, go);
                Assert.That(live == null, Is.True, "the instance is gone"); Assert.That(mesh == null, Is.True, "the mesh is gone");
                Assert.That(asset != null, Is.True, "the asset is not touched");
            }
            finally { if (go != null) Wreck(d, go); Object.DestroyImmediate(asset); }
        }
    }
}
