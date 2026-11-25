using System.Linq;
using LaisseLeLisse.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    /// <summary>What the scene builder gives the real sky (plan 25b): the dome, its pass, the dresser's references, the map's import.</summary>
    public class StarsBuilderTests
    {
        [Test]
        public void AddStars_MakesOneDomeWithItsCatalogueAndMaterial_AndOnePassAtTheRightPoint()
        {
            var dresserGo = new GameObject("Dresser");
            StarDome dome = null;
            try
            {
                var dresser = dresserGo.AddComponent<BeachDresser>();
                dome = BeachSceneBuilder.AddStars(dresser);
                var domes = Object.FindObjectsByType<StarDome>(FindObjectsInactive.Include).Where(d => d.gameObject.scene == dresserGo.scene).ToArray();
                Assert.That(domes.Length, Is.EqualTo(1));
                Assert.That(domes[0], Is.SameAs(dome));
                Assert.That(dome.Catalog, Is.Not.Null); Assert.That(dome.Material, Is.Not.Null);
                Assert.That(dome.Material.shader.name, Is.EqualTo(SkyAssets.StarsShader));
                var volumes = dome.GetComponents<CustomPassVolume>();
                Assert.That(volumes.Length, Is.EqualTo(1));
                Assert.That(volumes[0].isGlobal, Is.True);
                Assert.That(volumes[0].injectionPoint, Is.EqualTo(CustomPassInjectionPoint.AfterOpaqueAndSky), "after HDRP's sky, before its cloud layer");
                Assert.That(volumes[0].customPasses.Count, Is.EqualTo(1));
                var pass = volumes[0].customPasses[0] as StarsPass;
                Assert.That(pass, Is.Not.Null); Assert.That(pass.Dome, Is.SameAs(dome));
                Assert.That(pass.clearFlags, Is.EqualTo(UnityEngine.Rendering.ClearFlag.None));
                Assert.That(dresser.Stars, Is.SameAs(dome));
                Assert.That(dresser.MilkyWay, Is.Not.Null);
                Assert.That(dresser.MilkyWay.name, Is.EqualTo("MilkyWay"));
            }
            finally { if (dome != null) Object.DestroyImmediate(dome.gameObject); Object.DestroyImmediate(dresserGo); }
        }

        [Test]
        public void AddStars_WithoutADresser_StillMakesTheDome()
        {
            StarDome dome = null;
            try { Assert.DoesNotThrow(() => dome = BeachSceneBuilder.AddStars(null)); Assert.That(dome, Is.Not.Null); }
            finally { if (dome != null) Object.DestroyImmediate(dome.gameObject); }
        }

        [Test]
        public void TheMilkyWaysMap_IsACubeRead_AsLinearHdr()
        {
            var cube = SkyAssets.EnsureMilkyWay();
            Assert.That(cube, Is.Not.Null);
            Assert.That(cube.dimension, Is.EqualTo(UnityEngine.Rendering.TextureDimension.Cube));
            var importer = AssetImporter.GetAtPath(SkyAssets.MilkyWayPath) as TextureImporter;
            Assert.That(importer, Is.Not.Null);
            Assert.That(importer.textureShape, Is.EqualTo(TextureImporterShape.TextureCube));
            Assert.That(importer.sRGBTexture, Is.False, "light, not colour: a gamma curve would bend the glow");
            Assert.That(importer.mipmapEnabled, Is.False);
        }

        [Test]
        public void ACatalogueThatCannotBeRead_StopsTheBuilder_AndTheRealOnePasses()
        {
            // At run time a bad catalogue is one error line nobody reads in a player and a sky without stars: the builder must refuse it.
            var bad = new TextAsset("not a catalogue");
            try
            {
                var e = Assert.Throws<System.InvalidOperationException>(() => SkyAssets.Validate(bad));
                Assert.That(e.Message, Does.Contain("build_sky.py"));
                Assert.Throws<System.InvalidOperationException>(() => SkyAssets.Validate(null));
            }
            finally { Object.DestroyImmediate(bad); }
            Assert.That(SkyAssets.Validate(SkyAssets.Catalog()), Is.GreaterThan(8000), "the naked eye's stars");
        }

        [Test]
        public void TheStarsMaterialAsset_HoldsTheDomesLook()
        {
            // The dome writes its constants to its live instance; the asset says the same, so that opening it misleads nobody.
            var mat = SkyAssets.EnsureStarsMaterial();
            Assert.That(mat.GetFloat("_Contrast"), Is.EqualTo(StarDome.Contrast));
            Assert.That(mat.GetFloat("_Pixels"), Is.EqualTo(StarDome.Pixels));
            Assert.That(mat.GetFloat("_Grow"), Is.EqualTo(StarDome.Grow));
            Assert.That(mat.GetFloat("_Halo"), Is.EqualTo(StarDome.Halo));
            Assert.That(mat.GetFloat("_Twinkle"), Is.EqualTo(StarDome.Twinkle));
            Assert.That(mat.GetFloat("_Faintest"), Is.EqualTo(StarDome.FaintestMagnitude));
            Assert.That(mat.GetVector("_AirDepth"), Is.EqualTo(StarDome.AirDepth));
        }
    }
}
