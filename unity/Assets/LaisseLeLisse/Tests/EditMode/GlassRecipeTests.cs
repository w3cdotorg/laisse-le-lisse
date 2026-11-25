using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    /// <summary>Plan 21, task 5: the glass's own translucent template and its diffusion profile.</summary>
    public class GlassRecipeTests
    {
        const string DefaultVolumePath = "Assets/Settings/HDRPDefaultResources/DefaultSettingsVolumeProfile.asset";
        const string SkinProfilePath = "Assets/LaisseLeLisse/Generated/SkinDiffusionProfile.asset";

        static Texture2D Tex(string name, bool linear = false) => new Texture2D(2, 2, TextureFormat.RGBA32, false, linear) { name = name };

        static Material SavedGlass() => AssetDatabase.LoadAssetAtPath<Material>(LaisseLeLisse.Editor.PebbleWorkbenchBuilder.GlassMaterialPath);

        [Test]
        public void TheGlassProfile_IsSaved_AndRegisteredOnce()
        {
            var first = LaisseLeLisse.Editor.EnvironmentBuilder.EnsureGlassProfile();
            var second = LaisseLeLisse.Editor.EnvironmentBuilder.EnsureGlassProfile();
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.SameAs(first));
            Assert.That(AssetDatabase.GetAssetPath(first), Is.EqualTo(LaisseLeLisse.Editor.EnvironmentBuilder.GlassProfilePath));
            Assert.That(LaisseLeLisse.Editor.EnvironmentBuilder.GlassProfilePath, Is.EqualTo("Assets/LaisseLeLisse/Generated/GlassDiffusionProfile.asset"));
            var defaults = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumePath);
            Assert.That(defaults.TryGet<DiffusionProfileList>(out var list), Is.True);
            var registered = list.diffusionProfiles.value;
            Assert.That(registered.Count(p => p == first), Is.EqualTo(1), "the glass profile, once");
            var skin = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(SkinProfilePath);
            Assert.That(skin, Is.Not.Null);
            Assert.That(registered.Count(p => p == skin), Is.EqualTo(1), "the skin's stays");
        }

        [Test]
        public void TheSavedGlassTemplate_IsTranslucent()
        {
            var mat = SavedGlass();
            Assert.That(mat, Is.Not.Null, "glass template asset missing");
            Assert.That(mat.shader.name, Is.EqualTo("HDRP/LayeredLit"));
            Assert.That(mat.GetFloat("_LayerCount"), Is.EqualTo(2f));
            Assert.That(mat.GetFloat("_MaterialID"), Is.EqualTo(5f), "Translucent");
            Assert.That(mat.GetFloat("_TransmissionEnable"), Is.EqualTo(1f));
            foreach (var kw in new[] { "_MATERIAL_FEATURE_TRANSMISSION", "_NORMALMAP0", "_NORMALMAP1", "_MASKMAP0", "_MASKMAP1" })
                Assert.That(mat.IsKeywordEnabled(kw), Is.True, kw);
            float h0 = mat.GetFloat("_DiffusionProfileHash0"), h1 = mat.GetFloat("_DiffusionProfileHash1");
            Assert.That(h0, Is.Not.EqualTo(0f), "layer 0 carries the glass profile");
            Assert.That(h1, Is.EqualTo(h0), "both layers carry the same profile");
            Assert.That(mat.GetVector("_DiffusionProfileAsset0"), Is.EqualTo(mat.GetVector("_DiffusionProfileAsset1")));
            Assert.That(mat.GetVector("_DiffusionProfileAsset0"), Is.Not.EqualTo(Vector4.zero));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(mat.GetTexture("_BaseColorMap" + i), Is.Not.Null, "_BaseColorMap" + i);
                Assert.That(mat.GetTexture("_NormalMap" + i), Is.Not.Null, "_NormalMap" + i);
                Assert.That(mat.GetTexture("_MaskMap" + i), Is.Not.Null, "_MaskMap" + i);
            }
            Assert.That(mat.GetTexture("_LayerMaskMap"), Is.Not.Null);
        }

        [Test]
        public void TheSavedGlassProfile_HoldsTheFrozenValues_AndTheTemplateCarriesItsHash()
        {
            // Read from disk as saved, never through EnsureGlassProfile (which would write the literals back and accept anything).
            var profile = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(LaisseLeLisse.Editor.EnvironmentBuilder.GlassProfilePath);
            Assert.That(profile, Is.Not.Null, "the saved glass profile");
            var so = new SerializedObject(profile);
            Assert.That(so.FindProperty("profile.scatteringDistance").colorValue, Is.EqualTo(new Color(1f, 1f, 1f, 1f)));
            Assert.That(so.FindProperty("profile.transmissionTint").colorValue, Is.EqualTo(Color.white));
            Assert.That(so.FindProperty("profile.transmissionMode").enumValueIndex, Is.EqualTo(1), "thin object");
            Assert.That(so.FindProperty("profile.thicknessRemap").vector2Value, Is.EqualTo(new Vector2(0f, 6f)), "millimetres");
            Assert.That(so.FindProperty("profile.ior").floatValue, Is.EqualTo(1.5f));
            Assert.That(so.FindProperty("profile.worldScale").floatValue, Is.EqualTo(1f));
            uint hash = so.FindProperty("profile.hash").uintValue;
            Assert.That(hash, Is.Not.EqualTo(0u));
            // HDRP stores a profile's hash in a material as the float with the same bits.
            float asFloat = System.BitConverter.Int32BitsToSingle(unchecked((int)hash));
            var template = SavedGlass();
            Assert.That(template.GetFloat("_DiffusionProfileHash0"), Is.EqualTo(asFloat), "layer 0 names the saved profile");
            Assert.That(template.GetFloat("_DiffusionProfileHash1"), Is.EqualTo(asFloat), "layer 1 names the saved profile");
        }

        [Test]
        public void GlassRecipe_Template_IsTheGlassOne()
        {
            var materials = new GameObject("Materials").AddComponent<FoundMaterials>();
            var stone = new Material(Shader.Find("HDRP/LayeredLit"));
            var glass = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                materials.Stone = stone; materials.Glass = glass;
                Assert.That(GlassRecipe.Instance.Template(materials), Is.SameAs(glass));
            }
            finally { Object.DestroyImmediate(materials.gameObject); Object.DestroyImmediate(stone); Object.DestroyImmediate(glass); }
        }

        [Test]
        public void Bind_SetsBothLayersThicknessAndTransmission()
        {
            var material = new Material(SavedGlass());
            var set = new FoundTextureSet { Albedo = Tex("a"), WetAlbedo = Tex("w"), Normal = Tex("n", true), Mask = Tex("m", true) };
            var layerMask = Tex("lm", true);
            try
            {
                GlassRecipe.Instance.Bind(material, new GlassLook(), set, layerMask);
                Assert.That(material.GetFloat("_Thickness0"), Is.EqualTo(GlassRecipe.FrostedThickness));
                Assert.That(material.GetFloat("_Thickness1"), Is.EqualTo(GlassRecipe.WetThickness));
                Assert.That(material.GetFloat("_TransmissionMask0"), Is.EqualTo(GlassRecipe.FrostedTransmission));
                Assert.That(material.GetFloat("_TransmissionMask1"), Is.EqualTo(GlassRecipe.WetTransmission));
                // The values are taste (by eye, 2026-11-18): what is pinned is that they are what is bound, and in range.
                Assert.That(GlassRecipe.FrostedThickness, Is.InRange(0f, 1f));
                Assert.That(GlassRecipe.WetThickness, Is.InRange(0f, 1f));
                Assert.That(GlassRecipe.FrostedTransmission, Is.InRange(0f, 1f));
                Assert.That(GlassRecipe.WetTransmission, Is.InRange(0f, 1f));
            }
            finally { Object.DestroyImmediate(material); Object.DestroyImmediate(layerMask); set.Destroy(); }
        }

        [Test]
        public void Apply_GivesASatinSkin()
        {
            var material = new Material(SavedGlass());
            try
            {
                GlassRecipe.Instance.Apply(material, 0f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(0f).Within(1e-6f));
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(1f).Within(1e-6f));
                GlassRecipe.Instance.Apply(material, 1f);
                Assert.That(material.GetFloat("_SmoothnessRemapMin0"), Is.EqualTo(GlassRecipe.PolishedFloor).Within(1e-6f));
                Assert.That(material.GetFloat("_NormalScale0"), Is.EqualTo(GlassRecipe.PolishedNormal).Within(1e-6f));
                Assert.That(GlassRecipe.PolishedFloor, Is.GreaterThan(0f).And.LessThan(GlassRecipe.WetSmoothMin), "polished glass is satin, never as glossy as wet glass");
                Assert.That(GlassRecipe.PolishedNormal, Is.InRange(0f, GlassRecipe.DryNormalScale));
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void TheWetLayer_LetsMoreLightThrough()
        {
            Assert.That(GlassRecipe.WetThickness, Is.LessThan(GlassRecipe.FrostedThickness));
            Assert.That(GlassRecipe.WetTransmission, Is.GreaterThanOrEqualTo(GlassRecipe.FrostedTransmission));
        }

        [Test]
        public void ARuntimeCopy_KeepsTheProfileAndTheKeyword()
        {
            var saved = SavedGlass();
            var copy = new Material(saved);
            try
            {
                HDMaterial.ValidateMaterial(copy);
                Assert.That(copy.GetFloat("_DiffusionProfileHash0"), Is.EqualTo(saved.GetFloat("_DiffusionProfileHash0")));
                Assert.That(copy.GetFloat("_DiffusionProfileHash1"), Is.EqualTo(saved.GetFloat("_DiffusionProfileHash1")));
                Assert.That(copy.GetFloat("_DiffusionProfileHash0"), Is.Not.EqualTo(0f));
                Assert.That(copy.IsKeywordEnabled("_MATERIAL_FEATURE_TRANSMISSION"), Is.True);
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
