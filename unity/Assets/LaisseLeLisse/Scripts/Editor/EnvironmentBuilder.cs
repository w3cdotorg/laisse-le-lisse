using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Editor
{
    /// <summary>
    /// Scene building blocks shared by the Beach and pebble workbench builders: sitting camera,
    /// low sun, HDRP ocean, shore waves, sand and ambient noise.
    /// </summary>
    public static class EnvironmentBuilder
    {
        internal const string MaterialsDir = "Assets/LaisseLeLisse/Materials";
        const string GeneratedDir = "Assets/LaisseLeLisse/Generated";
        const string DefaultVolumeProfilePath = "Assets/Settings/HDRPDefaultResources/DefaultSettingsVolumeProfile.asset";

        const float EyeHeight = 0.9f;
        internal const float SandSize = 30f, SandCell = 0.25f;   // the beach mesh: a 30 m square at 25 cm (plan 6)

        internal static void EnsureFolders()
        {
            foreach (var dir in new[] { "Assets/LaisseLeLisse/Scenes", MaterialsDir, GeneratedDir })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                    AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(dir).Replace('\\', '/'), System.IO.Path.GetFileName(dir));
            }
        }

        internal static void EnableWaterSupport()
        {
            var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            if (asset == null) { Debug.LogError("EnvironmentBuilder: no HDRP asset active"); return; }
            var so = new SerializedObject(asset);
            bool changed = SetBool(so, "m_RenderPipelineSettings.supportWater", true);
            // Dynamic resolution stays OFF: enabling it (hardware mode) on Metal cost 37 ms per frame
            // (60 -> 23 fps, results/spike-hdrp-scale-1.0-drs-on-23fps-10min.json) and the scaler
            // still reported an applied scale of 1. The -renderScale argument is therefore a no-op
            // here; the old stats JSON reported it honestly.
            changed |= SetBool(so, "m_RenderPipelineSettings.dynamicResolutionSettings.enabled", false);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        static bool SetBool(SerializedObject so, string path, bool value)
        {
            var prop = so.FindProperty(path);
            if (prop == null) { Debug.LogWarning("EnvironmentBuilder: property not found " + path); return false; }
            if (prop.boolValue == value) return false;
            prop.boolValue = value;
            return true;
        }

        public static GameObject AddCamera()
        {
            var go = new GameObject("Eye");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0f, EyeHeight, 0f);
            go.transform.LookAt(new Vector3(0f, 0.6f, 2f));
            var cam = go.AddComponent<Camera>();
            cam.usePhysicalProperties = true;
            cam.fieldOfView = 50f;
            cam.aperture = 5.6f;
            cam.focusDistance = 0.6f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1000f;
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            // By eye, 2026-11-16 (four states tried with a key): at Medium with HDRP's defaults the arm left a
            // trail that read as a low frame rate, with every frame counted at 60 fps. History is rejected where
            // things move fast; anti-ringing and the blend factor only exist at High.
            hd.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;
            hd.taaMotionVectorRejection = 1f;
            hd.taaAntiHistoryRinging = true;
            hd.taaBaseBlendFactor = 0.8f;
            hd.allowDynamicResolution = false;
            cam.allowDynamicResolution = false;
            go.AddComponent<AudioListener>();
            var muffle = go.AddComponent<AudioLowPassFilter>();   // the ear's share of lying down (plan 25): needs the listener beside it; off while sitting
            muffle.enabled = false;
            muffle.cutoffFrequency = LieDown.MuffleOpenHz;
            return go;
        }

        /// <summary>The directional sun, from the preset's direction, colour and lux (the same units BeachDresser applies at runtime).</summary>
        public static Light AddSun(BeachPreset p)
        {
            var go = new GameObject("Sun");
            go.transform.rotation = p.Light.SunRotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = p.Light.SunColor;
            light.shadows = LightShadows.Soft;
            var hd = go.AddComponent<HDAdditionalLightData>();
            light.lightUnit = LightUnit.Lux;
            light.intensity = p.Light.SunLux;
            hd.EnableShadows(true);
            return light;
        }

        internal const string VolumeProfilePath = GeneratedDir + "/SpikeVolumeProfile.asset";

        // ---- plan 25: the clouds. HDRP's cloud layer on a map of our own: its default map, emptied near the horizon ----

        /// <summary>The map is empty under this elevation (degrees), and the default map's own from CloudsFullDeg up; smoothstep between.</summary>
        public const float CloudsFromDeg = 10f, CloudsFullDeg = 24f;
        public const string HighCloudsPath = GeneratedDir + "/HighClouds.png";

        const string DefaultCloudMapAssetPath = "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipelineResources/Texture/DefaultCloudMap.png";

        /// <summary>
        /// HDRP's default cloud map, the one a CloudLayer uses when none is given. CloudLayer takes it from HDRenderPipelineRuntimeTextures,
        /// which is internal to the package: the package's own path is used (the resource's [ResourcePath] says the same).
        /// </summary>
        public static Texture2D DefaultCloudMap() => AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultCloudMapAssetPath);

        /// <summary>The default map's PNG on disk (a package asset: its real path is in the package cache).</summary>
        public static string DefaultCloudMapSourcePath()
        {
            var assetPath = AssetDatabase.GetAssetPath(DefaultCloudMap());
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            return info == null ? assetPath : System.IO.Path.Combine(info.resolvedPath, assetPath.Substring(info.assetPath.Length + 1));
        }

        static float Smoothstep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Generated/HighClouds.png: the default cloud map with its four channels multiplied by smoothstep(CloudsFromDeg, CloudsFullDeg)
        /// of each row's elevation (the bottom row is the horizon, 0 degrees; the top row the zenith, 90: the layer's map covers the
        /// upper hemisphere). The sitting frame looks no higher than 6 degrees, so it keeps the sky it had. Same bytes when run again;
        /// the importer takes the default map's settings.
        /// </summary>
        public static void BuildHighClouds()
        {
            EnsureFolders();
            var source = DefaultCloudMap();
            if (source == null) throw new System.InvalidOperationException("EnvironmentBuilder: HDRP's default cloud map was not found at " + DefaultCloudMapAssetPath);
            var sourcePath = DefaultCloudMapSourcePath();
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!decoded.LoadImage(System.IO.File.ReadAllBytes(sourcePath), false)) throw new System.InvalidOperationException("EnvironmentBuilder: cannot decode " + sourcePath);
                int w = decoded.width, h = decoded.height;
                var px = decoded.GetPixels32();
                for (int y = 0; y < h; y++)
                {
                    float k = Smoothstep(CloudsFromDeg, CloudsFullDeg, (y + 0.5f) / h * 90f);
                    if (k >= 1f) continue;
                    for (int x = 0; x < w; x++)
                    {
                        var p = px[y * w + x];
                        px[y * w + x] = new Color32((byte)Mathf.RoundToInt(p.r * k), (byte)Mathf.RoundToInt(p.g * k), (byte)Mathf.RoundToInt(p.b * k), (byte)Mathf.RoundToInt(p.a * k));
                    }
                }
                decoded.SetPixels32(px);
                var bytes = decoded.EncodeToPNG();
                bool fresh = !System.IO.File.Exists(HighCloudsPath);
                if (fresh || !System.Linq.Enumerable.SequenceEqual(System.IO.File.ReadAllBytes(HighCloudsPath), bytes))
                {
                    System.IO.File.WriteAllBytes(HighCloudsPath, bytes);
                    AssetDatabase.ImportAsset(HighCloudsPath, ImportAssetOptions.ForceUpdate);
                }
            }
            finally { Object.DestroyImmediate(decoded); }

            var theirs = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source));
            var mine = (TextureImporter)AssetImporter.GetAtPath(HighCloudsPath);
            if (mine == null || theirs == null) return;
            bool differs = mine.textureType != theirs.textureType || mine.sRGBTexture != theirs.sRGBTexture || mine.mipmapEnabled != theirs.mipmapEnabled
                || mine.wrapModeU != theirs.wrapModeU || mine.wrapModeV != theirs.wrapModeV || mine.filterMode != theirs.filterMode
                || mine.textureCompression != theirs.textureCompression || mine.compressionQuality != theirs.compressionQuality
                || mine.maxTextureSize != theirs.maxTextureSize || mine.npotScale != TextureImporterNPOTScale.None || mine.isReadable
                || mine.alphaSource != theirs.alphaSource || mine.alphaIsTransparency != theirs.alphaIsTransparency;
            if (!differs) return;
            mine.textureType = theirs.textureType; mine.sRGBTexture = theirs.sRGBTexture; mine.mipmapEnabled = theirs.mipmapEnabled;
            mine.wrapModeU = theirs.wrapModeU; mine.wrapModeV = theirs.wrapModeV; mine.filterMode = theirs.filterMode;
            mine.textureCompression = theirs.textureCompression; mine.compressionQuality = theirs.compressionQuality;
            mine.maxTextureSize = theirs.maxTextureSize; mine.npotScale = TextureImporterNPOTScale.None; mine.isReadable = false;
            mine.alphaSource = theirs.alphaSource; mine.alphaIsTransparency = theirs.alphaIsTransparency;
            mine.SaveAndReimport();
        }

        /// <summary>
        /// The cloud layer's values that never change, on a new or an existing profile: the map, one layer, the upper hemisphere,
        /// 1024, procedural wind, no shadows, six steps. Adds the component when missing and touches no other. Idempotent.
        /// The per-moment values (opacities, tint, exposure, lighting, the scroll) are BeachDresser.ApplyLight's.
        /// </summary>
        public static void EnsureClouds(VolumeProfile profile)
        {
            if (profile == null) return;
            BuildHighClouds();
            if (!profile.TryGet<CloudLayer>(out var cl)) cl = AddComponent<CloudLayer>(profile);
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(HighCloudsPath);
            if (map == null) throw new System.InvalidOperationException("EnvironmentBuilder: the cloud map was not found at " + HighCloudsPath + " after BuildHighClouds");
            cl.layerA.cloudMap.value = map; cl.layerA.cloudMap.overrideState = true;
            cl.layers.value = CloudMapMode.Single; cl.layers.overrideState = true;
            cl.upperHemisphereOnly.value = true; cl.upperHemisphereOnly.overrideState = true;
            cl.resolution.value = CloudResolution.CloudResolution1024; cl.resolution.overrideState = true;
            cl.layerA.distortionMode.value = CloudDistortionMode.Procedural; cl.layerA.distortionMode.overrideState = true;
            cl.layerA.castShadows.value = false; cl.layerA.castShadows.overrideState = true;
            cl.layerA.steps.value = 6; cl.layerA.steps.overrideState = true;
            EditorUtility.SetDirty(cl);
            EditorUtility.SetDirty(profile);
        }

        internal static void AddSky()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null) profile = CreateVolumeProfile();
            EnsureClouds(profile);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Post");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        static VolumeProfile CreateVolumeProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            // Volume components are separate objects: they persist only as sub-assets of the profile.
            var env = AddComponent<VisualEnvironment>(profile);
            env.skyType.value = (int)SkyType.PhysicallyBased;
            AddComponent<PhysicallyBasedSky>(profile);

            var gradient = AddComponent<GradientSky>(profile);   // used by the overcast beach; the dresser switches the sky type
            gradient.exposure.value = 0f;
            var fog = AddComponent<Fog>(profile);                // off here, the dresser enables it per beach
            fog.enabled.value = false;
            var exposure = AddComponent<Exposure>(profile);
            exposure.mode.value = ExposureMode.Fixed;
            exposure.fixedExposure.value = 11f;

            var dof = AddComponent<DepthOfField>(profile);
            // Manual ranges: sharp from 0.3 m to 2 m, the horizon softly out of focus.
            dof.focusMode.value = DepthOfFieldMode.Manual;
            dof.nearFocusStart.value = 0.1f;
            dof.nearFocusEnd.value = 0.3f;
            dof.farFocusStart.value = 2f;
            dof.farFocusEnd.value = 25f;

            var bloom = AddComponent<Bloom>(profile);
            bloom.intensity.value = 0.15f;

            var tone = AddComponent<Tonemapping>(profile);
            tone.mode.value = TonemappingMode.ACES;
            EditorUtility.SetDirty(profile);
            return profile;
        }

        internal static T AddComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ---- plan 19: the island and the far shore, cut out of a reference photograph (tools/horizon/cut_island.py), and the lighthouse ----

        const string IslandTexturePath = "Assets/LaisseLeLisse/Backdrops/greve-island.png";
        const string ShoreTexturePath = "Assets/LaisseLeLisse/Backdrops/greve-shore.png";
        const string LampTexturePath = GeneratedDir + "/LampGlow.png";

        // Where the cut-outs stand: degrees right of straight ahead (the sunset's azimuth), metres from the eye. By eye, 2026-11-18.
        public const float IslandDistance = 800f, IslandFromDeg = 11f, IslandToDeg = 35f;
        /// <summary>The island's strip is 3675 x 260 pixels of the photograph; the sea's surface under it is at 0.92 of its height from the top.</summary>
        public const float IslandAspect = 3675f / 260f, IslandWaterline = 0.92f;
        internal const float ShoreDistance = 950f, ShoreFromDeg = 6.5f, ShoreToDeg = 42f;
        /// <summary>How high the far shore's crest stands over the horizon, in degrees (its texture's top is twice that).</summary>
        internal const float ShoreCrestDeg = 0.3f;
        internal const float LampDistance = 940f, LampAzimuthDeg = 8f, LampElevationDeg = 0.25f, LampSizeDeg = 0.3f;

        /// <summary>
        /// The island with its fort and the far shore behind it (plan 19): two alpha-clipped, lit strips standing in the sea, each
        /// facing the eye. Backlit by the sunset they are silhouettes by themselves, and they darken with the evening. The
        /// lighthouse's lamp is a child, on the far shore's left end (the headland).
        /// </summary>
        public static GameObject AddIsland()
        {
            var root = new GameObject("Island");
            float islandWidth = Chord(IslandDistance, IslandToDeg - IslandFromDeg), islandHeight = islandWidth / IslandAspect;
            Strip(root.transform, "IslandStrip", IslandTexturePath, "Island", IslandDistance, (IslandFromDeg + IslandToDeg) * 0.5f,
                islandWidth, islandHeight, islandHeight * (IslandWaterline - 0.5f));
            float shoreWidth = Chord(ShoreDistance, ShoreToDeg - ShoreFromDeg);
            float shoreHeight = 2f * (EyeHeight + ShoreDistance * Mathf.Tan(ShoreCrestDeg * Mathf.Deg2Rad));
            Strip(root.transform, "FarShore", ShoreTexturePath, "FarShore", ShoreDistance, (ShoreFromDeg + ShoreToDeg) * 0.5f,
                shoreWidth, shoreHeight, shoreHeight * 0.5f - 0.5f);   // its foot half a metre under the sea
            AddLamp(root.transform);
            return root;
        }

        /// <summary>The width of a flat strip that spans `degrees` seen from the eye at `distance` (to its middle).</summary>
        static float Chord(float distance, float degrees) => 2f * distance * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);

        /// <summary>A point `distance` metres from the eye's foot, `azimuthDeg` right of +z, at height y.</summary>
        static Vector3 Out(float distance, float azimuthDeg, float y)
        {
            float a = azimuthDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * distance, y, Mathf.Cos(a) * distance);
        }

        static void Strip(Transform parent, string name, string texturePath, string materialName, float distance, float azimuthDeg, float width, float height, float centreY)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.position = Out(distance, azimuthDeg, centreY);
            quad.transform.rotation = Quaternion.Euler(0f, azimuthDeg, 0f);   // a quad shows its face to -z: turned with its azimuth it faces the eye
            quad.transform.localScale = new Vector3(width, height, 1f);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = CutOutMaterial(materialName, texturePath);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>HDRP/Lit, alpha-clipped, double-sided, matte: created once, refreshed in place.</summary>
        static Material CutOutMaterial(string name, string texturePath)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            if (importer != null && (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp || !importer.mipMapsPreserveCoverage || importer.npotScale != TextureImporterNPOTScale.None))
            {
                importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipMapsPreserveCoverage = true; importer.alphaTestReferenceValue = 0.5f;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex == null) Debug.LogError("EnvironmentBuilder: " + texturePath + " is missing (python3 tools/horizon/cut_island.py)");
            string path = MaterialsDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Lit")) { name = name };
            mat.SetTexture("_BaseColorMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.05f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_AlphaCutoffEnable", 1f);
            mat.SetFloat("_AlphaCutoff", 0.5f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The lamp: a small additive quad on the headland, its light written by <see cref="Lighthouse"/> through a property block.</summary>
        static void AddLamp(Transform parent)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Lighthouse";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.position = Out(LampDistance, LampAzimuthDeg, EyeHeight + LampDistance * Mathf.Tan(LampElevationDeg * Mathf.Deg2Rad));
            quad.transform.rotation = Quaternion.Euler(0f, LampAzimuthDeg, 0f);
            float size = Chord(LampDistance, LampSizeDeg);
            quad.transform.localScale = new Vector3(size, size, 1f);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = LampMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lamp = quad.AddComponent<Lighthouse>();
            lamp.Lamp = r;
            lamp.Ensure();
        }

        static Material LampMaterial()
        {
            string path = MaterialsDir + "/Lamp.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Unlit")) { name = "Lamp" };
            var glow = LampGlow();
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 1f);   // additive (HDRP BlendMode.Additive; the enum is internal)
            mat.SetColor("_UnlitColor", Color.black);
            mat.SetTexture("_EmissiveColorMap", glow);
            HDMaterial.SetEmissiveColor(mat, Color.white);
            mat.SetFloat("_EmissiveExposureWeight", 1f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The sparks of a licked pebble (plan 20): unlit, additive, the lamp's glow as emissive map, blue-green. Made once, refreshed in place.</summary>
        public static Material SparkMaterial()
        {
            string path = MaterialsDir + "/Spark.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/Unlit")) { name = "Spark" };
            HDMaterial.SetSurfaceType(mat, true);
            mat.SetFloat("_BlendMode", 1f);   // additive
            mat.SetColor("_UnlitColor", Color.black);
            mat.SetTexture("_EmissiveColorMap", LampGlow());
            HDMaterial.SetEmissiveColor(mat, new Color(0.35f * 5f, 0.8f * 5f, 5f, 1f));
            mat.SetFloat("_EmissiveExposureWeight", 1f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            HDMaterial.ValidateMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, path); else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A soft round glow, 64 px, white on black (the lamp is additive): written once.</summary>
        internal static Texture2D LampGlow()
        {
            if (!System.IO.File.Exists(LampTexturePath))
            {
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = Mathf.Clamp01(Mathf.Exp(-d * d * 9f) - Mathf.Exp(-9f));   // a gaussian that reaches black at the rim
                    byte b = (byte)Mathf.RoundToInt(v * 255f);
                    px[y * n + x] = new Color32(b, b, b, 255);
                }
                tex.SetPixels32(px);
                System.IO.File.WriteAllBytes(LampTexturePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(LampTexturePath);
                var importer = (TextureImporter)AssetImporter.GetAtPath(LampTexturePath);
                importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(LampTexturePath);
        }

        public static WaterSurface AddWater(BeachPreset p)
        {
            var go = new GameObject("Sea");
            go.transform.position = Vector3.zero;
            var water = go.AddComponent<WaterSurface>();
            water.surfaceType = WaterSurfaceType.OceanSeaLake;
            water.geometryType = WaterGeometryType.Infinite;
            water.largeWindSpeed = p.WaterWind;
            // Swell travelling toward the camera (-z): measured on 2026-11-05 by sampling the CPU simulation,
            // 270 degrees moves crests toward -z, 90 away, 0 across the view. A low chaos keeps the
            // crests parallel to the shore like in reference photographs.
            water.largeOrientationValue = 270f;
            water.largeChaos = p.WaterChaos;
            water.ripplesOrientationValue = 270f;
            water.foam = true;
            return water;
        }

        /// <summary>
        /// A copy of HDRP's "Water Decal Sample" graph whose shore wave is a bore: the water stays up behind the crest instead
        /// of a one-metre bell between flat stretches, so a wave running up the beach stays joined to the sea (plan 8b,
        /// Shaders/ShoreBore.hlsl). The box and bow-wave functions are HDRP's, included.
        /// </summary>
        internal const string ShoreWaveShaderPath = "Assets/LaisseLeLisse/Shaders/Shore Wave Bore.shadergraph";
        public static readonly Vector2 ShoreRegion = new Vector2(16f, 60f);   // x = along the travel (toward the camera), y = along the shore

        /// <summary>
        /// One shore-wave decal across the waterline, waves travelling toward the camera (-z): HDRP's
        /// decal advances along its local X, so local X is turned onto world -z. Built on the
        /// "Water Decal Sample" graph with the shore-wave type, the way HDRP migrates a legacy
        /// deformer (the legacy WaterDeformer component migrates in Awake, before any field can be
        /// set: it froze as a static sphere, plan 5 review). The surface gets deformation and foam
        /// decals over a 60 x 40 region anchored at the waterline.
        /// </summary>
        public static WaterDecal AddShoreWaves(BeachPreset preset, WaterSurface water)
        {
            water.deformation = true;
            water.deformationRes = WaterSurface.WaterDecalRegionResolution.Resolution512;
            water.foam = true;
            water.foamResolution = WaterSurface.WaterDecalRegionResolution.Resolution512;
            water.foamSmoothness = 0.3f;
            water.simulationFoamAmount = preset.FoamAmount;
            water.decalRegionSize = new Vector2(60f, 40f);
            var region = new GameObject("WaterRegion").transform;
            region.SetParent(water.transform, false);
            region.position = new Vector3(0f, 0f, 8f);
            water.decalRegionAnchor = region;
            water.waterMask = ShoreWaterMask();
            water.waterMaskExtent = new Vector2(200f, ShoreMaskDepth);
            water.waterMaskOffset = new Vector2(0f, ShoreMaskMinZ + ShoreMaskDepth * 0.5f);
            water.waterMaskRemap = new Vector2(0f, 1f);

            var go = new GameObject("ShoreWaves");
            // Its landward edge sits at the still waterline: HDRP's own attenuation fades the waves to nothing there, so they
            // die out at sea and the run-up on the sand is the whole sea rising (SeaSurge, plan 8c).
            go.transform.position = new Vector3(0f, 0f, SandRelief.WaterlineZ + ShoreRegion.x * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);   // local X → world -z
            var d = go.AddComponent<WaterDecal>();
            d.scaleMode = DecalScaleMode.ScaleInvariant;
            d.regionSize = ShoreRegion;
            d.amplitude = preset.SwellAmplitude;
            d.resolution = new Vector2Int(256, 256);
            d.updateMode = CustomRenderTextureUpdateMode.Realtime;
            d.surfaceFoamDimmer = 1f; d.deepFoamDimmer = 0.6f;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShoreWaveShaderPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/ShoreWaves.mat");
            if (mat == null)
            {
                mat = new Material(shader) { name = "ShoreWaves" };
                if (AssetDatabase.IsValidFolder(MaterialsDir)) AssetDatabase.CreateAsset(mat, MaterialsDir + "/ShoreWaves.mat");
            }
            else if (mat.shader != shader) mat.shader = shader;   // an asset made on an earlier graph follows the current one
            ShoreWaveMaterial.Configure(mat, preset, ShoreRegion);
            HDMaterial.ValidateMaterial(mat);
            EditorUtility.SetDirty(mat);
            d.material = mat;
            return d;
        }

        const float ShoreMaskMinZ = -2f, ShoreMaskDepth = 40f;
        /// <summary>Swell kept near the shore (z under 7), full from 12 m out: measured 0.7 cm at the shore against 3-4 cm offshore.</summary>
        internal const float ShoreSwellKept = 0.2f;

        /// <summary>
        /// The water mask that flattens the swell near the shore (plan 8c): ±4 cm of swell running up on its own cut the waterline
        /// into tongues and lenses. R, G and B attenuate the three simulation bands; v runs along world z.
        /// </summary>
        static Texture2D ShoreWaterMask()
        {
            const string path = "Assets/LaisseLeLisse/Generated/ShoreWaterMask.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool created = tex == null;
            if (created) tex = new Texture2D(4, 64, TextureFormat.RGBA32, false, true) { name = "ShoreWaterMask", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[4 * 64];
            for (int y = 0; y < 64; y++)
            {
                float z = ShoreMaskMinZ + (y + 0.5f) / 64f * ShoreMaskDepth;
                byte b = (byte)Mathf.RoundToInt(255f * Mathf.Lerp(ShoreSwellKept, 1f, Mathf.SmoothStep(0f, 1f, (z - 7f) / 5f)));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px); tex.Apply(false, false);
            if (created) AssetDatabase.CreateAsset(tex, path); else EditorUtility.SetDirty(tex);
            return tex;
        }

        internal const float SandGrainTiling = 24f;   // on the 30 m plane: one tile per 1.25 m, 1024 px per tile = 1.2 mm per pixel; finer grains averaged into smoothness from the sitting height (2026-11-06)

        /// <summary>
        /// The sand material (plan 6): HDRP/LayeredLit, layer 0 dry grain, layer 1 the same grain darker
        /// and glossy for wet sand, blended by the shore wetness mask (a black placeholder here, the
        /// <see cref="ShoreWetnessUpdater"/> swaps in its own). Grainy since 2026-11-06:
        /// a speckled albedo (white, so the beach tint still multiplies) and a normal map from fine noise.
        /// </summary>
        internal static void ConfigureSandMaterial(Material mat)
        {
            var sandColour = new Color(0.76f, 0.70f, 0.58f);
            mat.SetFloat("_LayerCount", 2f);
            mat.SetFloat("_UseHeightBasedBlend", 0f);
            mat.SetColor("_BaseColor0", sandColour);
            mat.SetColor("_BaseColor1", sandColour * BeachDresser.WetSandDarkening);
            var albedo = SandGrainAlbedo(); var ripples = SandRipplesNormal(); var glints = SandGlintMask(); var grain = SandGrainDetail();
            for (int layer = 0; layer < 2; layer++)
            {
                // Journey's layers within HDRP Lit (plan 6b): wind ripples as the base normal, grain as the detail
                // normal, a sprinkle of mirror grains in the mask's smoothness (HDRP's specular and bloom do the glitter).
                mat.SetTexture("_BaseColorMap" + layer, albedo);
                mat.SetTextureScale("_BaseColorMap" + layer, new Vector2(SandGrainTiling, SandGrainTiling));   // HDRP tiles the normal and mask maps of a layer with its base map's ST
                mat.SetTexture("_NormalMap" + layer, ripples);
                mat.SetFloat("_NormalScale" + layer, 1.0f);
                mat.SetTexture("_MaskMap" + layer, glints);
                mat.SetTexture("_DetailMap" + layer, grain);
                mat.SetTextureScale("_DetailMap" + layer, new Vector2(SandGrainTiling * 4f, SandGrainTiling * 4f));   // four grain tiles per ripple tile: 0.3 mm per pixel
                mat.SetFloat("_DetailNormalScale" + layer, 0.6f);
                mat.SetFloat("_DetailAlbedoScale" + layer, 0f);
                mat.SetFloat("_DetailSmoothnessScale" + layer, 0f);
                mat.SetFloat("_LinkDetailsWithBase" + layer, 0f);
                mat.SetFloat("_SmoothnessRemapMax" + layer, 1f);
            }
            mat.SetFloat("_SmoothnessRemapMin0", 0.10f);   // dry: matte with rare glints
            // Wet: a glossy sheet with the sky in it (a reference photograph). A damp 0.35-0.7 was tried in plan 8b against the basins
            // and made them look worse; the basins were the run-ups, fixed by the sea surging as one mass (plan 8c).
            mat.SetFloat("_SmoothnessRemapMin1", 0.60f);
            mat.SetTexture("_LayerMaskMap", PebbleWorkbenchBuilder.Placeholder("PlaceholderBlack", new Color32(0, 0, 0, 255), true));
            HDMaterial.ValidateMaterial(mat);
        }

        internal const int RipplesPerTile = 16;   // 1.25 m tile → 7.8 cm wind ripples (by eye from beach photos, 2026-11-06)

        /// <summary>
        /// Wind ripples as a tangent-space normal map: ridges along x (parallel to the shore), sinuous through a
        /// periodic phase wobble (seamless), asymmetric crests (the lee side steeper). Tilt along z only, so the
        /// ridge lines read under the low sun without a grid.
        /// </summary>
        public static Texture2D SandRipplesNormal()
        {
            string path = GeneratedDir + "/SandRipplesNormal.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int n = 1024;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
            {
                float v = (y + 0.5f) / n;
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n;
                    // Every frequency is an integer number of cycles per tile, so the map tiles without a seam
                    // (a 0.5 v term drew a line across the pebbles at the z 1.0 tile edge, 2026-11-06).
                    float wobble = 0.18f * Mathf.Sin(2f * Mathf.PI * (3f * u + 1f * v)) + 0.10f * Mathf.Sin(2f * Mathf.PI * (7f * u - 1f * v + 0.3f)) + 0.05f * Mathf.Sin(2f * Mathf.PI * (11f * u + 2f * v + 0.7f));
                    float phase = 2f * Mathf.PI * (v * RipplesPerTile + wobble);
                    // Patches: the ripples fade in and out over the tile (periodic, so seamless), as on a real beach where
                    // only some stretches are rippled; the pebbles then sit on calmer sand here and there.
                    float patch = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (1f * u + 2f * v + 0.2f))) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (2f * u - 1f * v + 0.3f)));
                    h[y * n + x] = patch * (Mathf.Sin(phase) + 0.3f * Mathf.Sin(2f * phase));   // skewed crest
                }
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "SandRipplesNormal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color32[n * n];
            const float strength = 0.5f;   // a few millimetres over 7.8 cm: a sheen that catches the low sun, not a corrugated roof (first try at 1.6 did, 2026-11-06)
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (h[y * n + (x + 1) % n] - h[y * n + (x - 1 + n) % n]) * 0.5f * strength * (n / (2f * Mathf.PI * RipplesPerTile)) / 4f;
                float dy = (h[((y + 1) % n) * n + x] - h[((y - 1 + n) % n) * n + x]) * 0.5f * strength * (n / (2f * Mathf.PI * RipplesPerTile)) / 4f;
                var nrm = new Vector3(-dx, -dy, 1f).normalized;
                px[y * n + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f), (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
            }
            tex.SetPixels32(px); tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        /// <summary>HDRP mask (R metallic, G occlusion, B detail mask, A smoothness): matte sand with 1.5 % mirror grains (Journey's glitter, by the material's own specular).</summary>
        public static Texture2D SandGlintMask()
        {
            string path = GeneratedDir + "/SandGlintMask.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int n = 1024;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "SandGlintMask", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color32[n * n];
            var rng = new System.Random(2028);
            for (int i = 0; i < px.Length; i++)
            {
                byte smooth = rng.NextDouble() < 0.015 ? (byte)230 : (byte)(38 + rng.Next(0, 20));
                px[i] = new Color32(0, 255, 255, smooth);   // B = 255: the detail (grain) layer stays on, HDRP reads the mask's blue as the detail mask
            }
            tex.SetPixels32(px); tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        /// <summary>HDRP detail map layout: R albedo (0.5 = none), G normal y, B smoothness (0.5 = none), A normal x.</summary>
        static Texture2D SandGrainDetail()
        {
            string path = GeneratedDir + "/SandGrainDetail.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var normal = SandGrainNormal();
            var src = normal.GetPixels32(0);
            int n = normal.width;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "SandGrainDetail", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color32[src.Length];
            for (int i = 0; i < src.Length; i++) px[i] = new Color32(128, src[i].g, 128, src[i].r);
            tex.SetPixels32(px); tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static Texture2D SandGrainAlbedo()
        {
            string path = GeneratedDir + "/SandGrainAlbedo.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int n = 1024;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "SandGrainAlbedo", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color32[n * n];
            var rng = new System.Random(2026);
            for (int i = 0; i < px.Length; i++)
            {
                float v = 1f - 0.18f * (float)rng.NextDouble();          // most grains darker than the tint, by up to 18 %
                if (rng.NextDouble() < 0.03) v *= 0.5f;                   // a few dark grains (shell, schist)
                else if (rng.NextDouble() < 0.02) v = Mathf.Min(1f, v + 0.12f);   // a few bright quartz grains
                byte b = (byte)Mathf.RoundToInt(v * 255f);
                px[i] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px); tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static Texture2D SandGrainNormal()
        {
            string path = GeneratedDir + "/SandGrainNormal.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            const int n = 1024;
            var rng = new System.Random(2027);
            var h = new float[n * n];
            for (int i = 0; i < h.Length; i++) h[i] = (float)rng.NextDouble();
            // Two blur passes make grains of two or three pixels: fine, but not single-pixel noise.
            var tmp = new float[n * n];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float sum = 0f;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) sum += h[((y + dy + n) % n) * n + ((x + dx + n) % n)];
                    tmp[y * n + x] = sum / 9f;
                }
                var t = h; h = tmp; tmp = t;
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "SandGrainNormal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var px = new Color32[n * n];
            const float strength = 6f;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (h[y * n + (x + 1) % n] - h[y * n + (x - 1 + n) % n]) * strength;
                float dy = (h[((y + 1) % n) * n + x] - h[((y - 1 + n) % n) * n + x]) * strength;
                var nrm = new Vector3(-dx, -dy, 1f).normalized;
                px[y * n + x] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f), (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
            }
            tex.SetPixels32(px); tex.Apply(true, false);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        /// <summary>The beach: a relief mesh following <see cref="SandRelief"/> (saved as an asset, refreshed on every build) on the layered sand material; a collider for picking.</summary>
        public static Renderer AddSand()
        {
            var go = new GameObject("Sand");
            string meshPath = GeneratedDir + "/SandMesh.asset";
            var built = SandMesh.Build(SandSize, SandCell, SandRelief.WaterlineZ);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) { AssetDatabase.CreateAsset(built, meshPath); mesh = built; }
            else { EditorUtility.CopySerialized(built, mesh); Object.DestroyImmediate(built); EditorUtility.SetDirty(mesh); }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Sand.mat");
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("HDRP/LayeredLit")) { name = "Sand" };
            else if (mat.shader.name != "HDRP/LayeredLit") mat.shader = Shader.Find("HDRP/LayeredLit");
            ConfigureSandMaterial(mat);
            if (created) AssetDatabase.CreateAsset(mat, MaterialsDir + "/Sand.mat"); else EditorUtility.SetDirty(mat);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>The skin subsurface profile (the hand and tongue materials): created on a fresh clone, registered in the default volume profile.</summary>
        public static DiffusionProfileSettings EnsureSkinProfile()
        {
            string path = GeneratedDir + "/SkinDiffusionProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<DiffusionProfileSettings>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var so = new SerializedObject(profile);
            so.FindProperty("profile.scatteringDistance").colorValue = new Color(0.76f, 0.34f, 0.20f);
            so.FindProperty("profile.ior").floatValue = 1.4f;
            so.FindProperty("profile.worldScale").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);

            RegisterDiffusionProfile(profile);
            return profile;
        }

        /// <summary>Adds a diffusion profile to the default volume profile's list, once (the skin's stays, the glass's goes beside it).</summary>
        static void RegisterDiffusionProfile(DiffusionProfileSettings profile)
        {
            var defaults = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultVolumeProfilePath);
            if (defaults != null)
            {
                if (!defaults.TryGet<DiffusionProfileList>(out var list)) list = defaults.Add<DiffusionProfileList>(true);
                var current = list.diffusionProfiles.value ?? new DiffusionProfileSettings[0];
                if (!current.Contains(profile))
                {
                    list.diffusionProfiles.value = current.Append(profile).ToArray();
                    list.diffusionProfiles.overrideState = true;
                    EditorUtility.SetDirty(list);
                    EditorUtility.SetDirty(defaults);
                }
            }
            else Debug.LogWarning("EnvironmentBuilder: default volume profile not found, diffusion profile not registered");
        }

        public const string GlassProfilePath = GeneratedDir + "/GlassDiffusionProfile.asset";

        /// <summary>
        /// The glass subsurface profile (plan 21): light passes through a thin shard. Colourless on purpose: the glass's
        /// colour is its albedo, so the profile only decides how far and how evenly light goes through. Registered beside the skin's.
        /// </summary>
        public static DiffusionProfileSettings EnsureGlassProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<DiffusionProfileSettings>(GlassProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<DiffusionProfileSettings>();
                AssetDatabase.CreateAsset(profile, GlassProfilePath);
            }
            var so = new SerializedObject(profile);
            so.FindProperty("profile.scatteringDistance").colorValue = new Color(1f, 1f, 1f);
            so.FindProperty("profile.transmissionTint").colorValue = Color.white;
            so.FindProperty("profile.transmissionMode").enumValueIndex = (int)DiffusionProfileTransmissionThin;
            so.FindProperty("profile.thicknessRemap").vector2Value = new Vector2(0f, 6f);   // millimetres
            so.FindProperty("profile.ior").floatValue = 1.5f;
            so.FindProperty("profile.worldScale").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EnsureHash(profile);
            EditorUtility.SetDirty(profile);
            RegisterDiffusionProfile(profile);
            return profile;
        }

        /// <summary>
        /// A profile made by code has hash 0 until HDRP's hash table has seen the saved asset (it derives the hash from the GUID);
        /// materials copy that hash, so it must exist before a material takes the profile. HDRP's table is internal: asked by reflection.
        /// </summary>
        static void EnsureHash(DiffusionProfileSettings profile)
        {
            var so = new SerializedObject(profile);
            if (so.FindProperty("profile.hash").uintValue != 0) return;
            var table = typeof(DiffusionProfileSettings).Assembly.GetType("UnityEditor.Rendering.HighDefinition.DiffusionProfileHashTable");
            var update = table?.GetMethod("UpdateDiffusionProfileHashNow");
            if (update == null) { Debug.LogError("EnvironmentBuilder: HDRP's DiffusionProfileHashTable moved, the glass profile has no hash"); return; }
            update.Invoke(null, new object[] { profile });
        }

        const int DiffusionProfileTransmissionThin = 1;   // DiffusionProfile.TransmissionMode.ThinObject (the type is internal to HDRP)

        /// <summary>
        /// Points a subsurface material at the skin profile. The material is marked dirty only when the profile it referenced
        /// changed (a regenerated asset has a new guid), so a normal rebuild leaves committed .mat files untouched.
        /// Pass the profile when the caller already ensured it; null ensures it here.
        /// </summary>
        public static void ApplySkinProfile(Material m, DiffusionProfileSettings profile = null)
        {
            if (m == null) return;
            if (profile == null) profile = EnsureSkinProfile();
            var before = m.HasProperty("_DiffusionProfileAsset") ? m.GetVector("_DiffusionProfileAsset") : Vector4.zero;
            HDMaterial.SetDiffusionProfile(m, profile);
            var after = m.HasProperty("_DiffusionProfileAsset") ? m.GetVector("_DiffusionProfileAsset") : Vector4.zero;
            if (before != after) EditorUtility.SetDirty(m);
        }

        internal static void AddAudio(GameObject camera)
        {
            // The bed makes its own child sources; nothing else needs an AudioSource on the camera.
            var bed = camera.AddComponent<AmbientBed>();
            bed.Bank = SoundBankBuilder.Ensure();
            bed.Ensure();
        }
    }
}
