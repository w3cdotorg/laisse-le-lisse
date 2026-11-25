using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Editor
{
    /// <summary>Headless macOS (Apple Silicon) build of the Beach scene.</summary>
    public static class Builder
    {
        public const string OutputPath = "Builds/LaisseLeLisse.app";
        public const string NoDisplayLinkOutputPath = "Builds/LaisseLeLisse-NoDisplayLink.app";
        public const string StpOutputPath = "Builds/LaisseLeLisse-Stp.app";
        public const string WindowsD3D11OutputPath = "Builds/Windows-D3D11/LaisseLeLisse.exe", WindowsVulkanOutputPath = "Builds/Windows-Vulkan/LaisseLeLisse.exe";

        /// <summary>The Windows player that is published (plan 28): Direct3D 11, the screen's own size, no <c>lll-args.txt</c> (the trial's players keep theirs).</summary>
        public const string WindowsReleaseOutputPath = "Builds/Windows-Release/LaisseLeLisse.exe";

        /// <summary>
        /// The app's identifier (plan 28): the reverse of a name its publisher holds, the GitHub pages of the account that publishes it. It was "org.w3c.laisse-le-lisse"
        /// until the app was to be published: w3c.org is the W3C's, and an identifier under it reads as theirs. It also names the folder of the player's save on macOS
        /// (~/Library/Application Support/<identifier>) and the preferences' file: it must not change again once people have collections.
        /// </summary>
        public const string AppIdentifier = "io.github.w3cdotorg.laisse-le-lisse";

        /// <summary>The version every player carries (plan 28: the plans counted so far; the first one published). Read by tools/release.sh from this line.</summary>
        public const string Version = "0.26.0";

        /// <summary>The text written as lll-args.txt beside each Windows exe (plan 26). Every comment line starts with #; the one live line is -lines 540 (the overlay was on by default while the handheld was measured: it hides the top of the picture, and one plays there now, plan 26b).</summary>
        public const string TrialArgs =
            "# Arguments the player reads at launch, on Windows only (plan 26, the handheld trial).\n" +
            "# They are added before the command line's own, so what is typed on the command line wins.\n" +
            "# Double quotes keep spaces in one argument. %EXE% stands for the folder of the exe.\n" +
            "# Flags worth knowing:\n" +
            "#   -diag : an overlay (the device, frames per second, switches on the stick clicks), and lll-diag.txt and lll-log.txt beside the exe.\n" +
            "#   -lines <n> : render at n lines, full screen.\n" +
            "#   -smoke ladder -smokeOut %EXE%\\out : the ladder of switches, one report, then quit.\n" +
            "#   -smoke fps -smokeOut %EXE%\\out : ten seconds counted.\n" +
            "#   -smoke pad -smokeOut %EXE%\\out : a made-up controller plays a few seconds; captures of the pointer, the hints, the menu.\n" +
            "-lines 540\n";

        /// <summary>
        /// The app presents through Metal's display link (player setting metalUseMetalDisplayLink, no public API): in plan 7
        /// it held a 1 % low of 60.0 fps in every run where the plain present path dipped to 57-59 (2026-11-06).
        /// </summary>
        public static void PerformBuild()
        {
            RequireNoStpState();
            Build(OutputPath, displayLink: true);
        }

        /// <summary>The same app without the display link, for comparisons. The project setting is restored after the build.</summary>
        public static void PerformBuildNoDisplayLink()
        {
            RequireNoStpState();
            Build(NoDisplayLinkOutputPath, displayLink: false);
        }

        /// <summary>Plan 26: the Windows trial player drawn through Direct3D 11 (DXVK turns it into Vulkan on the handheld).</summary>
        public static void PerformBuildWindowsD3D11()
        {
            BuildWindows(WindowsD3D11OutputPath, GraphicsDeviceType.Direct3D11);
        }

        /// <summary>
        /// Plan 28: the Windows player that is published. Direct3D 11 (what every PC of the last ten years has, and what the trial ran best on), a full-screen
        /// window at the screen's own size (the game then renders at the picture's fineness: 720 lines until the menu says otherwise), and no lll-args.txt.
        /// </summary>
        public static void PerformBuildWindowsRelease()
        {
            BuildWindows(WindowsReleaseOutputPath, GraphicsDeviceType.Direct3D11, release: true);
        }

        /// <summary>Plan 26: the Windows trial player drawn through Vulkan, one translation layer fewer.</summary>
        public static void PerformBuildWindowsVulkan()
        {
            BuildWindows(WindowsVulkanOutputPath, GraphicsDeviceType.Vulkan);
        }

        /// <summary>
        /// One graphics API alone, Mono, a 960 x 540 full-screen window; the player settings touched are put back in a finally, and the output
        /// folder is emptied first so no file of an older build stays beside the new one.
        /// </summary>
        static void BuildWindows(string outputPath, GraphicsDeviceType api, bool release = false)
        {
            RequireNoStpState();
            ApplyBuildScenes();
            const BuildTarget target = BuildTarget.StandaloneWindows64;
            var backendTarget = NamedBuildTarget.Standalone;
            bool useDefaultBefore = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
            var apisBefore = PlayerSettings.GetGraphicsAPIs(target);
            int widthBefore = PlayerSettings.defaultScreenWidth, heightBefore = PlayerSettings.defaultScreenHeight;
            bool nativeBefore = PlayerSettings.defaultIsNativeResolution;
            var fullScreenBefore = PlayerSettings.fullScreenMode;
            var backendBefore = PlayerSettings.GetScriptingBackend(backendTarget);
            try
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, new[] { api });
                PlayerSettings.defaultScreenWidth = release ? 1280 : 960;
                PlayerSettings.defaultScreenHeight = release ? 720 : 540;
                PlayerSettings.defaultIsNativeResolution = release;   // published: the screen's own size, the game sets its render lines; the trial: 960 x 540
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                if (backendBefore != ScriptingImplementation.Mono2x) PlayerSettings.SetScriptingBackend(backendTarget, ScriptingImplementation.Mono2x);

                string folder = Path.GetDirectoryName(outputPath);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                BuildTo(outputPath, target);
                if (!release) File.WriteAllText(Path.Combine(folder, "lll-args.txt"), TrialArgs);
            }
            finally
            {
                PlayerSettings.SetGraphicsAPIs(target, apisBefore);
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, useDefaultBefore);
                PlayerSettings.defaultScreenWidth = widthBefore;
                PlayerSettings.defaultScreenHeight = heightBefore;
                PlayerSettings.defaultIsNativeResolution = nativeBefore;
                PlayerSettings.fullScreenMode = fullScreenBefore;
                if (PlayerSettings.GetScriptingBackend(backendTarget) != backendBefore) PlayerSettings.SetScriptingBackend(backendTarget, backendBefore);
            }
        }

        const string DynRoot = "m_RenderPipelineSettings.dynamicResolutionSettings.";

        /// <summary>
        /// Null when the HDRP asset is as the plain app needs it; else why not and how to recover. A STP build that died before its finally
        /// leaves dynamic resolution on and STP listed on the asset, and the plain app would ship that.
        /// </summary>
        public static string StpStateProblem(bool dynamicResolutionEnabled, System.Collections.Generic.IReadOnlyList<string> upscalerNames, string assetPath)
        {
            bool stp = false;
            if (upscalerNames != null)
                for (int i = 0; i < upscalerNames.Count; i++) if (upscalerNames[i] == AdvancedUpscalers.STP.ToString()) stp = true;
            if (!dynamicResolutionEnabled && !stp) return null;
            return "The HDRP asset " + assetPath + " is in the STP state (" + (dynamicResolutionEnabled ? "dynamic resolution is enabled" : "")
                + (dynamicResolutionEnabled && stp ? ", " : "") + (stp ? "STP is listed among the advanced upscalers" : "")
                + "): an STP build was probably interrupted. A plain build would ship it. Recover with: git checkout -- \"" + assetPath + "\"";
        }

        static void RequireNoStpState()
        {
            var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            if (asset == null) throw new BuildFailedException("No HDRP asset is active");
            var so = new SerializedObject(asset);
            var names = Find(so, DynRoot + "advancedUpscalerNames");
            var list = new string[names.arraySize];
            for (int i = 0; i < list.Length; i++) list[i] = names.GetArrayElementAtIndex(i).stringValue;
            var problem = StpStateProblem(Find(so, DynRoot + "enabled").boolValue, list, AssetDatabase.GetAssetPath(asset));
            if (problem != null) throw new System.InvalidOperationException(problem);
        }

        /// <summary>
        /// Plan 19: the STP comparison app (never shipped). On the active HDRP asset, for the build only: dynamic resolution on, software type,
        /// STP the only advanced upscaler, and a forced screen percentage (HDRP lets STP run in software mode only when the percentage is
        /// forced; StpRenderScaleApply then sets the value from -renderLines). The asset is the marker the player reads: the shipping apps
        /// have none of this. Every touched property is put back and the asset saved again in a finally.
        /// </summary>
        public static void PerformBuildStp()
        {
            var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            if (asset == null) throw new BuildFailedException("No HDRP asset is active");
            var so = new SerializedObject(asset);
            const string root = DynRoot;
            var enabled = Find(so, root + "enabled");
            var type = Find(so, root + "dynResType");
            var names = Find(so, root + "advancedUpscalerNames");
            var force = Find(so, root + "forceResolution");
            var percent = Find(so, root + "forcedPercentage");
            bool enabledBefore = enabled.boolValue, forceBefore = force.boolValue;
            int typeBefore = type.intValue;
            float percentBefore = percent.floatValue;
            var namesBefore = new string[names.arraySize];
            for (int i = 0; i < namesBefore.Length; i++) namesBefore[i] = names.GetArrayElementAtIndex(i).stringValue;
            // The STP build makes HDRP add an STP resource entry to the global settings asset (tracked); keep its bytes to put them back.
            var globalSettings = GraphicsSettings.GetSettingsForRenderPipeline<HDRenderPipeline>() as UnityEngine.Object;
            string globalPath = globalSettings != null ? AssetDatabase.GetAssetPath(globalSettings) : "";
            byte[] globalBytes = globalPath != "" ? File.ReadAllBytes(globalPath) : null;
            byte[] globalMetaBytes = globalPath != "" && File.Exists(globalPath + ".meta") ? File.ReadAllBytes(globalPath + ".meta") : null;
            Debug.Log("PerformBuildStp before: enabled=" + enabledBefore + " dynResType=" + typeBefore + " advancedUpscalerNames=[" + string.Join(",", namesBefore)
                + "] forceResolution=" + forceBefore + " forcedPercentage=" + percentBefore + " asset=" + AssetDatabase.GetAssetPath(asset));
            try
            {
                enabled.boolValue = true;
                type.intValue = (int)DynamicResolutionType.Software;
                names.arraySize = 1;
                names.GetArrayElementAtIndex(0).stringValue = AdvancedUpscalers.STP.ToString();
                force.boolValue = true;
                percent.floatValue = 100f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                Build(StpOutputPath, displayLink: true);
            }
            finally
            {
                var so2 = new SerializedObject(asset);
                so2.FindProperty(root + "enabled").boolValue = enabledBefore;
                so2.FindProperty(root + "dynResType").intValue = typeBefore;
                var n = so2.FindProperty(root + "advancedUpscalerNames");
                n.arraySize = namesBefore.Length;
                for (int i = 0; i < namesBefore.Length; i++) n.GetArrayElementAtIndex(i).stringValue = namesBefore[i];
                so2.FindProperty(root + "forceResolution").boolValue = forceBefore;
                so2.FindProperty(root + "forcedPercentage").floatValue = percentBefore;
                so2.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                RestoreBytes(globalPath, globalBytes);
                RestoreBytes(globalPath + ".meta", globalMetaBytes);
                if (globalBytes != null) AssetDatabase.ImportAsset(globalPath);
            }
        }

        static void RestoreBytes(string path, byte[] saved)
        {
            if (saved == null || path == ".meta") return;
            if (!File.Exists(path) || !System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(path), saved)) File.WriteAllBytes(path, saved);
        }

        static SerializedProperty Find(SerializedObject so, string path)
        {
            var p = so.FindProperty(path);
            if (p == null) throw new BuildFailedException("HDRP asset property not found: " + path);
            return p;
        }

        static void Build(string outputPath, bool displayLink)
        {
            ApplyBuildScenes();
            var settings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var link = settings.FindProperty("metalUseMetalDisplayLink");
            if (link == null) throw new BuildFailedException("metalUseMetalDisplayLink not found in the player settings");
            bool before = link.boolValue;
            link.boolValue = displayLink;
            settings.ApplyModifiedPropertiesWithoutUndo();
            try { BuildTo(outputPath, BuildTarget.StandaloneOSX); }
            finally
            {
                link.boolValue = before;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>The app icon: tools/icon/pebble.py (Blender) composed by tools/icon/make_icon.py (2026-11-06).</summary>
        public const string IconPath = "Assets/LaisseLeLisse/Textures/Icon/AppIcon.png";

        /// <summary>Sets the default application icon; Unity derives the macOS .icns sizes from it.</summary>
        public static void ApplyIcon()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            if (importer == null) throw new BuildFailedException("Missing app icon " + IconPath + ": run tools/icon/");
            if (!importer.alphaIsTransparency || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Application);
        }

        /// <summary>Makes the Beach scene the only scene of the build; the workbench scene stays in the project but does not ship.</summary>
        public static void ApplyBuildScenes()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BeachSceneBuilder.ScenePath, true) };
        }

        /// <summary>The target is a parameter; the full-screen mode, native resolution and architecture below are the Mac's alone (the Windows path sets and restores its own).</summary>
        static void BuildTo(string outputPath, BuildTarget target)
        {
            ApplyIcon();
            PlayerSettings.companyName = "Laisse-le lisse";
            PlayerSettings.productName = "Laisse-le lisse";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, AppIdentifier);
            PlayerSettings.runInBackground = true;
            PlayerSettings.enableFrameTimingStats = true; // FrameTimingManager GPU/CPU times in the in-game stats
            if (target == BuildTarget.StandaloneOSX)
            {
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                PlayerSettings.defaultIsNativeResolution = true;
                UnityEditor.OSXStandalone.UserBuildSettings.architecture = UnityEditor.Build.OSArchitecture.ARM64;
            }

            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0) throw new BuildFailedException("No scene in the build settings");
            var scenePaths = new string[scenes.Length];
            for (int i = 0; i < scenes.Length; i++) scenePaths[i] = scenes[i].path;

            var options = new BuildPlayerOptions
            {
                scenes = scenePaths,
                locationPathName = outputPath,
                target = target,
                options = BuildOptions.None,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Build " + report.summary.result + ": " + report.summary.totalErrors + " errors");
            Debug.Log("Build succeeded: " + outputPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
        }
    }
}
