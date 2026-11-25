using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Everything the light of a moment is: sun, sky, exposure, fog, artistic sky overrides, stars,
    /// fill lights, lighthouse lamp. Pure data; a <see cref="LightTrack"/> interpolates it over time.
    /// </summary>
    public struct LightState
    {
        public Quaternion SunRotation; public Color SunColor; public float SunLux; public float ShadowDimmer;
        public SkyKind Sky; public Color SkyTop, SkyMiddle, SkyBottom;                 // gradient sky only
        public float ExposureEv;
        public bool FogOn; public Color FogTint; public float FogMeanFreePath;
        public Color HorizonTint, ZenithTint; public float HorizonZenithShift;         // physical sky, artistic overrides
        public float AerosolDensity; public Color AerosolTint;
        public float StarsGain; public Quaternion SpaceRotation;                       // StarsGain: the star dome's gain (plan 25b); SpaceRotation: the sky's turn, for the dome and for the cube (spaceRotation)
        public float GlowGain;                                                         // the Milky Way's cube: spaceEmissionMultiplier (plan 25b)
        public float PlanetGain;                                                       // the evening star: 0 or 1 (plan 25b)
        public float FillScale; public Color FillTint;                                 // on the two fill lights' built values
        public Color SunDiscTint;                                                      // HDAdditionalLightData.surfaceTint and flareTint
        public float SunFlare, SunFlareSizeDeg;                                        // the glow HDRP draws round the disc: flareMultiplier, flareSize
        public float Lamp01;                                                           // the lighthouse: 0 dark, 1 lit
        public float Gleam;                                                            // 0..1 on what is display-referred (water rings)
        public float ZenithEv;                                                         // stops the eye opens by when it looks up (plan 25); Day() gives 0
        public CloudState Clouds;                                                      // what is up there (plan 25): HDRP's cloud layer; Day() gives none
        public Color UpTint;                                                           // times ZenithTint while the eye looks up (plan 25); Day() gives white: the sky as it is

        /// <summary>The exposure at which emissive values are authored.</summary>
        public const float ReferenceEv = 11f;
        /// <summary>HDRP 17.6's default aerosol density, pinned by a test.</summary>
        public const float DefaultAerosolDensity = 0.01192826f;

        /// <summary>Scale that keeps an emissive look constant on screen: 2^(ExposureEv - ReferenceEv).</summary>
        public float EmissiveScale => Mathf.Pow(2f, ExposureEv - ReferenceEv);

        /// <summary>A day state: the sun, the sky, the exposure and the fog given, everything else neutral.</summary>
        public static LightState Day(Vector3 sunEuler, Color sunColor, float sunLux, SkyKind sky, Color top, Color middle, Color bottom,
            float exposureEv, bool fogOn, Color fogTint, float fogMeanFreePath)
        {
            return new LightState
            {
                SunRotation = Quaternion.Euler(sunEuler), SunColor = sunColor, SunLux = sunLux, ShadowDimmer = 1f,
                Sky = sky, SkyTop = top, SkyMiddle = middle, SkyBottom = bottom,
                ExposureEv = exposureEv,
                FogOn = fogOn, FogTint = fogTint, FogMeanFreePath = fogMeanFreePath,
                HorizonTint = Color.white, ZenithTint = Color.white, HorizonZenithShift = 0f,
                AerosolDensity = DefaultAerosolDensity, AerosolTint = new Color(0.9f, 0.9f, 0.9f),
                StarsGain = 0f, SpaceRotation = Quaternion.identity, GlowGain = 0f, PlanetGain = 0f,
                FillScale = 1f, FillTint = Color.white,
                SunDiscTint = Color.white, SunFlare = 1f, SunFlareSizeDeg = 2f,   // HDRP's defaults
                Lamp01 = 0f, Gleam = 1f,
                Clouds = CloudState.None, UpTint = Color.white,
            };
        }

        /// <summary>Blends two states; t is clamped. Sky and FogOn stay a's until t reaches 1.</summary>
        public static LightState Lerp(in LightState a, in LightState b, float t)
        {
            t = Mathf.Clamp01(t);
            var end = t >= 1f;
            return new LightState
            {
                SunRotation = Quaternion.Slerp(a.SunRotation, b.SunRotation, t),
                SunColor = Color.Lerp(a.SunColor, b.SunColor, t),
                SunLux = Mathf.Lerp(a.SunLux, b.SunLux, t),
                ShadowDimmer = Mathf.Lerp(a.ShadowDimmer, b.ShadowDimmer, t),
                Sky = end ? b.Sky : a.Sky,
                SkyTop = Color.Lerp(a.SkyTop, b.SkyTop, t),
                SkyMiddle = Color.Lerp(a.SkyMiddle, b.SkyMiddle, t),
                SkyBottom = Color.Lerp(a.SkyBottom, b.SkyBottom, t),
                ExposureEv = Mathf.Lerp(a.ExposureEv, b.ExposureEv, t),
                FogOn = end ? b.FogOn : a.FogOn,
                FogTint = Color.Lerp(a.FogTint, b.FogTint, t),
                FogMeanFreePath = Mathf.Lerp(a.FogMeanFreePath, b.FogMeanFreePath, t),
                HorizonTint = Color.Lerp(a.HorizonTint, b.HorizonTint, t),
                ZenithTint = Color.Lerp(a.ZenithTint, b.ZenithTint, t),
                HorizonZenithShift = Mathf.Lerp(a.HorizonZenithShift, b.HorizonZenithShift, t),
                AerosolDensity = Mathf.Lerp(a.AerosolDensity, b.AerosolDensity, t),
                AerosolTint = Color.Lerp(a.AerosolTint, b.AerosolTint, t),
                StarsGain = Mathf.Lerp(a.StarsGain, b.StarsGain, t),
                SpaceRotation = Quaternion.Slerp(a.SpaceRotation, b.SpaceRotation, t),
                GlowGain = Mathf.Lerp(a.GlowGain, b.GlowGain, t),
                PlanetGain = Mathf.Lerp(a.PlanetGain, b.PlanetGain, t),
                FillScale = Mathf.Lerp(a.FillScale, b.FillScale, t),
                FillTint = Color.Lerp(a.FillTint, b.FillTint, t),
                SunDiscTint = Color.Lerp(a.SunDiscTint, b.SunDiscTint, t),
                SunFlare = Mathf.Lerp(a.SunFlare, b.SunFlare, t),
                SunFlareSizeDeg = Mathf.Lerp(a.SunFlareSizeDeg, b.SunFlareSizeDeg, t),
                Lamp01 = Mathf.Lerp(a.Lamp01, b.Lamp01, t),
                Gleam = Mathf.Lerp(a.Gleam, b.Gleam, t),
                ZenithEv = Mathf.Lerp(a.ZenithEv, b.ZenithEv, t),
                Clouds = CloudState.Lerp(a.Clouds, b.Clouds, t),
                UpTint = Color.Lerp(a.UpTint, b.UpTint, t),
            };
        }
    }
}
