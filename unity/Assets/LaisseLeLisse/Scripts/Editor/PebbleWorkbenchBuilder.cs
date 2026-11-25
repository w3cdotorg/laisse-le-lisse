using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Editor
{
    /// <summary>Builds the pebble workbench scene: the beach's light, sky, sea and sand, plus one FoundView and the workbench driver.</summary>
    public static class PebbleWorkbenchBuilder
    {
        public const string ScenePath = "Assets/LaisseLeLisse/Scenes/Workbench.unity";
        public const string MaterialPath = "Assets/LaisseLeLisse/Materials/PebbleLayered.mat";

        [MenuItem("Laisse-le lisse/Build Workbench Scene")]
        public static void Build()
        {
            EnvironmentBuilder.EnsureFolders();
            EnvironmentBuilder.EnableWaterSupport();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = EnvironmentBuilder.AddCamera();
            var preset = BeachPresets.For(Beach.GreveDuSoir);
            EnvironmentBuilder.AddSun(preset);
            EnvironmentBuilder.AddSky();
            EnvironmentBuilder.AddWater(preset);
            EnvironmentBuilder.AddSand();
            EnvironmentBuilder.AddAudio(camera);
            AddSkyFill();

            var workbench = new GameObject("Workbench");
            var materials = workbench.AddComponent<FoundMaterials>();
            materials.Stone = CreateTemplateMaterial();
            materials.Shell = CreateShellTemplateMaterial();
            materials.Reveal = CreateRevealTemplateMaterial();
            materials.Glass = CreateGlassTemplateMaterial();
            var pebble = new GameObject("HeldPebble");
            pebble.transform.SetParent(workbench.transform, false);
            var view = pebble.AddComponent<FoundView>();
            view.Materials = materials;
            var driver = workbench.AddComponent<PebbleWorkbench>();
            driver.View = view;
            driver.Materials = materials;

            SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Saves the scene. The build list is Builder.ApplyBuildScenes's business: the workbench never ships.</summary>
        public static void SaveScene(UnityEngine.SceneManagement.Scene scene, string path) =>
            EditorSceneManager.SaveScene(scene, path);

        /// <summary>
        /// Stand-in for the sky behind us and the light the sand throws back at a held pebble:
        /// there is no global illumination in the scene, so the side facing us would otherwise be
        /// black at sunset. Near horizontal from behind the camera: HDRP ignores a directional
        /// light that shines upward from below the horizon.
        /// </summary>
        internal static void AddSkyFill()
        {
            var go = new GameObject("SkyFill");
            go.transform.rotation = Quaternion.Euler(15f, 0f, 0f);   // from behind the camera, slightly above
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.8f, 0.65f);
            light.shadows = LightShadows.None;
            NoDisc(go.AddComponent<HDAdditionalLightData>());
            light.lightUnit = UnityEngine.Rendering.LightUnit.Lux;
            light.intensity = 3500f;

            var low = new GameObject("SandFill");
            low.transform.rotation = Quaternion.Euler(40f, -60f, 0f);   // from the left, above: fills the underside the sand would light
            var fill = low.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(1f, 0.75f, 0.55f);
            fill.shadows = LightShadows.None;
            NoDisc(low.AddComponent<HDAdditionalLightData>());
            fill.lightUnit = UnityEngine.Rendering.LightUnit.Lux;
            fill.intensity = 1200f;
        }

        /// <summary>
        /// The physical sky draws every directional light as a sun disc with its glow; a fill must light the sky's side and not be
        /// seen in it (plan 25: lying down, SandFill showed as a second sun 40 degrees up).
        /// </summary>
        static void NoDisc(HDAdditionalLightData hd)
        {
            // The disc's size is diameterOverride unless the multiplier mode is on (HDRP's FillCelestialBodyData): angularDiameter alone
            // left a half-degree orange sun in la grande plage's sky (seen lying, 2026-11-23). A zero radius is "no body" to the sky shader.
            hd.diameterMultiplerMode = false; hd.diameterOverride = 0f;
            // angularDiameter is left at HDRP's default: it is not what sizes the disc, and it sets the light's minimum roughness (the fills'
            // highlights on a stone polished past 0.99 would have changed: sitting, nothing may)
            hd.flareSize = 0f; hd.flareMultiplier = 0f;
        }

        /// <summary>
        /// A saved asset carrying the layer keywords, so the LayeredLit variants ship in builds:
        /// _NORMALMAP0/1 and _MASKMAP0/1 are shader_feature_local, stripped unless a material in the
        /// build has them, and ValidateMaterial on a runtime instance is too late. Tiny placeholder
        /// textures (saved as assets too) make ValidateMaterial enable them here.
        /// </summary>
        internal static Material CreateTemplateMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/LayeredLit")) { name = "PebbleLayered" };
            mat.SetFloat("_LayerCount", 2f);
            mat.SetFloat("_UseHeightBasedBlend", 0f);
            var white = Placeholder("PlaceholderWhite", new Color32(255, 255, 255, 255), false);
            var normal = Placeholder("PlaceholderNormal", new Color32(128, 128, 255, 255), true);
            var mask = Placeholder("PlaceholderMask", new Color32(0, 255, 0, 128), true);
            var black = Placeholder("PlaceholderBlack", new Color32(0, 0, 0, 255), true);
            mat.SetTexture("_BaseColorMap0", white);
            mat.SetTexture("_BaseColorMap1", white);
            mat.SetTexture("_NormalMap0", normal);
            mat.SetTexture("_NormalMap1", normal);
            mat.SetTexture("_MaskMap0", mask);
            mat.SetTexture("_MaskMap1", mask);
            mat.SetTexture("_LayerMaskMap", black);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, MaterialPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        public const string ShellMaterialPath = "Assets/LaisseLeLisse/Generated/ShellLayered.mat";

        /// <summary>The shell recipe's template: three layers, every map it binds has a placeholder so its keywords ship (see CreateTemplateMaterial).</summary>
        internal static Material CreateShellTemplateMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ShellMaterialPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/LayeredLit")) { name = "ShellLayered" };
            mat.SetFloat("_LayerCount", 3f);
            mat.SetFloat("_UseHeightBasedBlend", 0f);
            var white = Placeholder("PlaceholderWhite", new Color32(255, 255, 255, 255), false);
            var normal = Placeholder("PlaceholderNormal", new Color32(128, 128, 255, 255), true);
            var mask = Placeholder("PlaceholderMask", new Color32(0, 255, 0, 128), true);
            var black = Placeholder("PlaceholderBlack", new Color32(0, 0, 0, 255), true);
            for (int i = 0; i < 3; i++)
            {
                mat.SetTexture("_BaseColorMap" + i, white);
                mat.SetTexture("_NormalMap" + i, normal);
                mat.SetTexture("_MaskMap" + i, mask);
            }
            mat.SetTexture("_LayerMaskMap", black);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, ShellMaterialPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        public const string RevealMaterialPath = "Assets/LaisseLeLisse/Generated/RevealLayered.mat";

        /// <summary>
        /// The reveal recipe's template (plan 21): three layers like the shell's, a placeholder on every map, and alpha
        /// test and double sides switched on so that _ALPHATEST_ON and _DOUBLESIDED_ON ship (a hole, task 3, clips with
        /// them; with every alpha at 255 and a cutoff of 0 nothing is ever clipped).
        /// </summary>
        internal static Material CreateRevealTemplateMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RevealMaterialPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/LayeredLit")) { name = "RevealLayered" };
            mat.SetFloat("_LayerCount", 3f);
            mat.SetFloat("_UseHeightBasedBlend", 0f);
            var white = Placeholder("PlaceholderWhite", new Color32(255, 255, 255, 255), false);
            var normal = Placeholder("PlaceholderNormal", new Color32(128, 128, 255, 255), true);
            var mask = Placeholder("PlaceholderMask", new Color32(0, 255, 0, 128), true);
            var black = Placeholder("PlaceholderBlack", new Color32(0, 0, 0, 255), true);
            for (int i = 0; i < 3; i++)
            {
                mat.SetTexture("_BaseColorMap" + i, white);
                mat.SetTexture("_NormalMap" + i, normal);
                mat.SetTexture("_MaskMap" + i, mask);
            }
            mat.SetTexture("_LayerMaskMap", black);
            mat.SetFloat("_AlphaCutoffEnable", 1f);
            mat.SetFloat("_AlphaCutoff", 0f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, RevealMaterialPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        public const string GlassMaterialPath = "Assets/LaisseLeLisse/Generated/GlassLayered.mat";

        /// <summary>
        /// The glass recipe's template (plan 21): two layers like the stone's, Translucent material type (_MaterialID 5) with
        /// transmission on and the glass diffusion profile on both layers, so that light comes through a held shard.
        /// A runtime copy inherits the profile (attaching one to a non-persistent material throws), so it is set here, on the saved asset.
        /// </summary>
        public static Material CreateGlassTemplateMaterial()
        {
            var profile = EnvironmentBuilder.EnsureGlassProfile();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/LayeredLit")) { name = "GlassLayered" };
            mat.SetFloat("_LayerCount", 2f);
            mat.SetFloat("_UseHeightBasedBlend", 0f);
            var white = Placeholder("PlaceholderWhite", new Color32(255, 255, 255, 255), false);
            var normal = Placeholder("PlaceholderNormal", new Color32(128, 128, 255, 255), true);
            var mask = Placeholder("PlaceholderMask", new Color32(0, 255, 0, 128), true);
            var black = Placeholder("PlaceholderBlack", new Color32(0, 0, 0, 255), true);
            mat.SetTexture("_BaseColorMap0", white);
            mat.SetTexture("_BaseColorMap1", white);
            mat.SetTexture("_NormalMap0", normal);
            mat.SetTexture("_NormalMap1", normal);
            mat.SetTexture("_MaskMap0", mask);
            mat.SetTexture("_MaskMap1", mask);
            mat.SetTexture("_LayerMaskMap", black);
            mat.SetFloat("_MaterialID", (float)MaterialId.LitTranslucent);
            mat.SetFloat("_TransmissionEnable", 1f);
            if (created) AssetDatabase.CreateAsset(mat, GlassMaterialPath);   // asset first: the profile's reference needs a persistent material
            SetLayerDiffusionProfiles(mat, profile);
            HDMaterial.ValidateMaterial(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Puts one diffusion profile on both layers of a saved LayeredLit material. HDRP's public call (HDMaterial.SetDiffusionProfile)
        /// only writes the single-layer names (_DiffusionProfileAsset/_DiffusionProfileHash), which LayeredLit does not have, and the
        /// vector encoding is internal. So the route taken: a saved HDRP/Lit carrier takes the profile through the public call, and its
        /// vector and hash are copied to _DiffusionProfileAsset0/1 and _DiffusionProfileHash0/1 (the carrier is deleted afterwards).
        /// </summary>
        static void SetLayerDiffusionProfiles(Material mat, DiffusionProfileSettings profile)
        {
            const string carrierPath = "Assets/LaisseLeLisse/Generated/GlassProfileCarrier.mat";
            var carrier = new Material(Shader.Find("HDRP/Lit")) { name = "GlassProfileCarrier" };
            AssetDatabase.CreateAsset(carrier, carrierPath);
            try
            {
                HDMaterial.SetDiffusionProfile(carrier, profile);
                var asset = carrier.GetVector("_DiffusionProfileAsset");
                float hash = carrier.GetFloat("_DiffusionProfileHash");
                for (int i = 0; i < 2; i++)
                {
                    mat.SetVector("_DiffusionProfileAsset" + i, asset);
                    mat.SetFloat("_DiffusionProfileHash" + i, hash);
                }
            }
            finally { AssetDatabase.DeleteAsset(carrierPath); }
        }

        internal static Texture2D Placeholder(string name, Color32 colour, bool linear)
        {
            string path = "Assets/LaisseLeLisse/Generated/" + name + ".asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            tex = new Texture2D(4, 4, TextureFormat.RGBA32, false, linear) { name = name };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = colour;
            tex.SetPixels32(px);
            tex.Apply(false, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }
    }
}
