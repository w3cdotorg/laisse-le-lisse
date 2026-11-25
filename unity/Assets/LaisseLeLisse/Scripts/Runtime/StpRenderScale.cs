using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// The render scale of the STP comparison app (plan 19, task 7). The picture is presented at the window's size and
    /// rendered at <c>-renderLines n</c> lines. Pure part: the percentage from the command line.
    /// </summary>
    public static class StpRenderScale
    {
        public const float MinPercent = 50f, MaxPercent = 100f;

        /// <summary>The percentage in force, or NaN (off). Set by <see cref="StpRenderScaleApply"/>, read by the fps smoke report.</summary>
        public static float InForce = float.NaN;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => InForce = float.NaN;

        /// <summary>100 * lines / screenHeight clamped to 50..100, or NaN: no -renderLines, no or bad value, a height of 0.</summary>
        public static float Percent(string[] args, int screenHeight)
        {
            if (args == null || screenHeight <= 0) return float.NaN;
            // `open --args` may hand "fps -renderLines 800" over as one element: split every element on spaces.
            var flat = new System.Collections.Generic.List<string>();
            foreach (var a in args)
                if (a != null) flat.AddRange(a.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            for (int i = 0; i + 1 < flat.Count; i++)
            {
                if (flat[i] != "-renderLines") continue;
                if (!float.TryParse(flat[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lines)
                    || float.IsNaN(lines) || float.IsInfinity(lines) || lines <= 0f) return float.NaN;
                return Mathf.Clamp(100f * lines / screenHeight, MinPercent, MaxPercent);
            }
            return float.NaN;
        }

        /// <summary>The size the picture is rendered at: the screen times the forced percentage, or the screen itself when off (NaN).</summary>
        public static Vector2Int RenderedSize(int screenWidth, int screenHeight, float percent) =>
            float.IsNaN(percent) ? new Vector2Int(screenWidth, screenHeight)
                : new Vector2Int(Mathf.RoundToInt(screenWidth * percent / 100f), Mathf.RoundToInt(screenHeight * percent / 100f));

        /// <summary>The scale line of the fps report: the percentage in force, or "off".</summary>
        public static string Label(float percent) => float.IsNaN(percent) ? "off" : percent.ToString("F2", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Turns the forced render scale on, in the STP app only (the build puts STP, dynamic resolution and a forced percentage on the
    /// HDRP asset, which is the marker) and only with -renderLines. Everything is done in Start: no Update, nothing per frame.
    /// With a forced percentage on the asset HDRP ignores the user scaler, so the percentage goes to the asset's forcedPercentage.
    /// </summary>
    public sealed class StpRenderScaleApply : MonoBehaviour
    {
        void Start()
        {
            if (Application.isEditor) return;
            var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
            if (asset == null || !asset.isStpUsed) return;
            var settings = asset.currentPlatformRenderPipelineSettings;
            var drs = settings.dynamicResolutionSettings;
            if (!drs.enabled || !drs.forceResolution) return;
            float percent = StpRenderScale.Percent(LaunchArgs.All, Screen.height);
            if (float.IsNaN(percent)) return;
            drs.forcedPercentage = percent;
            settings.dynamicResolutionSettings = drs;
            asset.currentPlatformRenderPipelineSettings = settings;
            var cam = GetComponent<Camera>();
            if (cam != null) cam.allowDynamicResolution = true;
            var hd = GetComponent<HDAdditionalCameraData>();
            if (hd != null) hd.allowDynamicResolution = true;
            StpRenderScale.InForce = percent;
        }
    }
}
