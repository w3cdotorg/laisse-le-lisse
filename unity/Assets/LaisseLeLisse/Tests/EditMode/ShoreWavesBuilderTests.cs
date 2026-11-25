using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class ShoreWavesBuilderTests
    {
        [Test]
        public void ShoreWaves_TravelTowardTheCameraWithAWaveMaterial()
        {
            var sea = new GameObject("Sea"); var water = sea.AddComponent<WaterSurface>();
            WaterDecal decal = null;
            try
            {
                decal = LaisseLeLisse.Editor.EnvironmentBuilder.AddShoreWaves(BeachPresets.For(Beach.GreveDuSoir), water);
                Assert.That(Vector3.Dot(decal.transform.right, Vector3.back), Is.GreaterThan(0.99f), "the decal's local X (the wave travel axis) must point at the camera");
                Assert.That(decal.regionSize.x, Is.LessThan(decal.regionSize.y), "short along the travel, long along the shore");
                Assert.That(decal.material, Is.Not.Null);
                Assert.That(decal.material.shader.name, Does.Contain("Shore Wave Bore"), "the bore variant: water stays up behind the crest (plan 8b)");
                Assert.That(UnityEditor.ShaderUtil.ShaderHasError(decal.material.shader), Is.False, "the bore graph compiles");
                Assert.That(decal.material.GetFloat("_TYPE"), Is.EqualTo(ShoreWaveMaterial.ShoreWaveType));
                Assert.That(decal.material.GetFloat("_AffectFoam"), Is.EqualTo(1f));
                Assert.That(decal.updateMode, Is.EqualTo(CustomRenderTextureUpdateMode.Realtime));
                Assert.That(decal.material.GetFloat("_Wave_Length"), Is.EqualTo(8f / 60f).Within(1e-4f));
                Assert.That(water.deformation && water.foam, Is.True, "the surface carries deformation and foam");
                Assert.That(water.decalRegionAnchor, Is.Not.Null);
                Assert.That(decal.transform.position.z - decal.regionSize.x * 0.5f, Is.GreaterThanOrEqualTo(SandRelief.WaterlineZ),
                    "the decal's waves die out at sea; the run-up on the sand is the whole sea rising (plan 8c)");
                Assert.That(water.waterMask, Is.Not.Null, "the swell is flattened near the shore");
            }
            finally
            {
                if (decal != null) Object.DestroyImmediate(decal.gameObject);
                if (water.decalRegionAnchor != null) Object.DestroyImmediate(water.decalRegionAnchor.gameObject);
                Object.DestroyImmediate(sea);
            }
        }
    }
}
