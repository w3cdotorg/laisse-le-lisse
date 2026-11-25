using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class SandBuilderTests
    {
        [Test]
        public void Sand_IsAReliefMeshWithALayeredMaterial()
        {
            Renderer sand = null;
            try
            {
                sand = LaisseLeLisse.Editor.EnvironmentBuilder.AddSand();
                var mesh = sand.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.vertexCount, Is.EqualTo(121 * 121), "a 30 m grid at 25 cm");
                var m = sand.sharedMaterial;
                Assert.That(m.shader.name, Is.EqualTo("HDRP/LayeredLit"));
                Assert.That(m.GetFloat("_LayerCount"), Is.EqualTo(2f));
                Assert.That(m.GetTextureScale("_BaseColorMap0").x, Is.EqualTo(24f), "dry grain tiling");
                Assert.That(m.GetTextureScale("_BaseColorMap1").x, Is.EqualTo(24f), "wet grain tiling");
                Assert.That(m.GetTexture("_LayerMaskMap"), Is.Not.Null, "a placeholder mask keeps the keyword in builds");
                Assert.That(sand.GetComponent<MeshCollider>(), Is.Not.Null);
            }
            finally { if (sand != null) Object.DestroyImmediate(sand.gameObject); }
        }

        [Test]
        public void Island_StandsInTheSeaRightOfTheSunset_WithItsLamp()
        {
            GameObject island = null;
            try
            {
                island = LaisseLeLisse.Editor.EnvironmentBuilder.AddIsland();
                var strip = island.transform.Find("IslandStrip"); var shore = island.transform.Find("FarShore"); var lamp = island.GetComponentInChildren<Lighthouse>(true);
                Assert.That(strip, Is.Not.Null); Assert.That(shore, Is.Not.Null); Assert.That(lamp, Is.Not.Null);
                foreach (var t in new[] { strip, shore })
                {
                    var m = t.GetComponent<Renderer>().sharedMaterial;
                    Assert.That(m.shader.name, Is.EqualTo("HDRP/Lit"), "lit: backlit by the sunset it is a silhouette by itself, and it darkens with the evening");
                    Assert.That(m.GetFloat("_AlphaCutoffEnable"), Is.EqualTo(1f), "cut out, in the depth buffer (the far blur and the gaze treat it as a thing)");
                    Assert.That(m.GetTexture("_BaseColorMap"), Is.Not.Null, "python3 tools/horizon/cut_island.py makes the two textures");
                    Assert.That(t.position.x, Is.GreaterThan(0f), "right of the sunset");
                    Assert.That(t.position.z, Is.InRange(500f, 990f), "far, and inside the camera's 1000 m");
                }
                // the island's foot is at the sea's level: the row of its waterline lies at y = 0
                float top = strip.position.y + strip.localScale.y * 0.5f;
                Assert.That(top - strip.localScale.y * LaisseLeLisse.Editor.EnvironmentBuilder.IslandWaterline, Is.EqualTo(0f).Within(0.01f));
                Assert.That(lamp.Lamp, Is.Not.Null, "the lamp's renderer is wired");
                Assert.That(lamp.Lamp.sharedMaterial.shader.name, Is.EqualTo("HDRP/Unlit"));
                float azimuth = Mathf.Atan2(lamp.transform.position.x, lamp.transform.position.z) * Mathf.Rad2Deg;
                Assert.That(azimuth, Is.InRange(5f, LaisseLeLisse.Editor.EnvironmentBuilder.IslandFromDeg), "on the headland, left of the island's reef");
                Assert.That(lamp.transform.position.y, Is.GreaterThan(1f), "over the horizon");
            }
            finally { if (island != null) Object.DestroyImmediate(island); }
        }

        [Test]
        public void Sand_RipplesRunAlongTheShore()
        {
            var n = LaisseLeLisse.Editor.EnvironmentBuilder.SandRipplesNormal();
            var px = n.GetPixels32(0);
            double tiltX = 0, tiltY = 0;
            for (int i = 0; i < px.Length; i += 7) { tiltX += Mathf.Abs(px[i].r - 127.5f); tiltY += Mathf.Abs(px[i].g - 127.5f); }
            Assert.That(tiltX, Is.LessThan(tiltY * 0.35), "ridges parallel to the shore tilt the normal along z (G), hardly along x (R)");
            Assert.That(tiltY / (px.Length / 7), Is.GreaterThan(4.0), "and the ripples are not flat (soft by design: 7.6 at strength 0.5)");
        }

        [Test]
        public void Sand_GlintsAreRare()
        {
            var m = LaisseLeLisse.Editor.EnvironmentBuilder.SandGlintMask();
            var px = m.GetPixels32(0);
            int bright = 0;
            for (int i = 0; i < px.Length; i++) if (px[i].a > 204) bright++;
            float fraction = (float)bright / px.Length;
            Assert.That(fraction, Is.InRange(0.005f, 0.03f), "a sprinkle of mirror grains, not a sequinned beach");
            Assert.That(px[0].g, Is.EqualTo(255), "no occlusion in the mask");
            Assert.That(px[0].b, Is.EqualTo(255), "the mask's blue is HDRP's detail mask: 0 would switch the grain detail layer off");
        }

        [Test]
        public void Sand_MaterialCarriesRipplesGrainAndGlints()
        {
            Renderer sand = null;
            try
            {
                sand = LaisseLeLisse.Editor.EnvironmentBuilder.AddSand();
                var m = sand.sharedMaterial;
                for (int layer = 0; layer < 2; layer++)
                {
                    Assert.That(m.GetTexture("_NormalMap" + layer).name, Is.EqualTo("SandRipplesNormal"), "ripples on layer " + layer);
                    Assert.That(m.GetTexture("_DetailMap" + layer).name, Is.EqualTo("SandGrainDetail"), "grain on the detail of layer " + layer);
                    Assert.That(m.GetTexture("_MaskMap" + layer).name, Is.EqualTo("SandGlintMask"), "glints on layer " + layer);
                    Assert.That(m.GetTextureScale("_DetailMap" + layer).x, Is.GreaterThan(m.GetTextureScale("_BaseColorMap" + layer).x), "grain finer than the ripples");
                }
                Assert.That(m.GetFloat("_SmoothnessRemapMin1"), Is.GreaterThan(m.GetFloat("_SmoothnessRemapMin0")), "the wet layer stays glossier");
            }
            finally { if (sand != null) Object.DestroyImmediate(sand.gameObject); }
        }

        [Test]
        public void Sun_ComesFromThePreset()
        {
            Light sun = null;
            try
            {
                var preset = BeachPresets.For(Beach.GrandePlage);
                sun = LaisseLeLisse.Editor.EnvironmentBuilder.AddSun(preset);
                Assert.That(Mathf.DeltaAngle(sun.transform.eulerAngles.x, 52f), Is.EqualTo(0f).Within(0.01f), "euler x from the preset");
                Assert.That(sun.intensity, Is.EqualTo(80000f), "lux from the preset");
                Assert.That(sun.color, Is.EqualTo(preset.Light.SunColor));
                Assert.That(sun.GetComponent<HDAdditionalLightData>(), Is.Not.Null);
            }
            finally { if (sun != null) Object.DestroyImmediate(sun.gameObject); }
        }

        const string DefaultVolumePath = "Assets/Settings/HDRPDefaultResources/DefaultSettingsVolumeProfile.asset";

        static DiffusionProfileSettings[] DefaultDiffusionList()
        {
            var defaults = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumePath);
            return defaults.TryGet<DiffusionProfileList>(out var list) && list.diffusionProfiles.value != null
                ? (DiffusionProfileSettings[])list.diffusionProfiles.value.Clone() : new DiffusionProfileSettings[0];
        }

        [Test]
        public void SkinProfile_IsCreatedWhenMissing()
        {
            const string path = "Assets/LaisseLeLisse/Generated/SkinDiffusionProfile.asset";
            const string aside = "Assets/LaisseLeLisse/Generated/SkinDiffusionProfile.aside.asset";
            var listBefore = DefaultDiffusionList();
            // Move the committed asset aside (its .meta and guid travel with it) instead of deleting it.
            Assert.That(AssetDatabase.MoveAsset(path, aside), Is.Empty, "set the committed profile aside");
            try
            {
                var profile = LaisseLeLisse.Editor.EnvironmentBuilder.EnsureSkinProfile();
                Assert.That(profile, Is.Not.Null);
                Assert.That(AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(path), Is.Not.Null, "regenerated at the expected path");
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);   // the regenerated copy
                // EnsureSkinProfile registered the regenerated copy in the default volume profile: put the list back exactly,
                // before anything that can fail.
                var defaults = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumePath);
                if (defaults.TryGet<DiffusionProfileList>(out var list))
                {
                    list.diffusionProfiles.value = listBefore;
                    EditorUtility.SetDirty(list);
                    EditorUtility.SetDirty(defaults);
                }
                Assert.That(AssetDatabase.MoveAsset(aside, path), Is.Empty, "put the committed profile back");
            }
            var after = DefaultDiffusionList();
            Assert.That(after, Is.EqualTo(listBefore), "default volume profile list restored: same entries, same order");
            Assert.That(after, Has.None.Null);
        }

        [Test]
        public void SkinProfile_IsAppliedToAMaterial()
        {
            const string tempPath = "Assets/LaisseLeLisse/Generated/TempSkinTest.mat";
            var temp = new Material(Shader.Find("HDRP/Lit")) { name = "TempSkin" };
            AssetDatabase.CreateAsset(temp, tempPath);   // HDRP can only attach a profile to a persistent material
            try
            {
                temp.SetFloat("_MaterialID", (float)MaterialId.LitSSS);
                LaisseLeLisse.Editor.EnvironmentBuilder.ApplySkinProfile(temp);
                Assert.That(temp.GetFloat("_DiffusionProfileHash"), Is.Not.EqualTo(0f), "the profile's hash is on the material");
                LaisseLeLisse.Editor.EnvironmentBuilder.ApplySkinProfile(null);   // null-safe
            }
            finally { AssetDatabase.DeleteAsset(tempPath); }
        }
    }
}
