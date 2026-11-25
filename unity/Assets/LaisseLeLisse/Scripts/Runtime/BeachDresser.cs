using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// Applies a BeachPreset to the scene objects the builder wires: sun, volume overrides (sky kind,
    /// gradient colours, exposure, fog, the Milky Way's cube), the star dome, the night's clock, the far focus, water, sand, the swash's plankton, the island and ambient level. Every reference may be
    /// null (the Workbench has none). Volume changes go to the runtime profile instance, never the asset.
    /// </summary>
    public sealed class BeachDresser : MonoBehaviour
    {
        public Light Sun;
        public Volume Volume;
        public WaterSurface Water;
        public WaterDecal Shore;      // the shore-wave decal (plan 5); its per-beach swell rides a property block
        public MaterialPropertyBlock ShoreBlock { get; private set; }
        /// <summary>Wet sand's tint against dry (plan 6b: darker, so the swash puddles sit in a visibly wet sheet).</summary>
        public const float WetSandDarkening = 0.62f;
        public ShoreWetnessUpdater Wetness;   // the wet-sand readback (plan 6)
        public SeaSurge Surge;                // the sea rising and falling as one mass; its height is per beach (plan 8c)
        public Renderer Sand;
        public GameObject Island;   // the cut-out island and its lamp in front of the evening sky (plan 19); the builder wires it, null only where the scene has none

        /// <summary>The grève's evening clock (plan 19); ticked by <see cref="TickEvening"/> on an evening beach only.</summary>
        public EveningClock Evening { get; } = new EveningClock();
        /// <summary>The green flash is on tonight (drawn at Apply, or set by hand from the readout).</summary>
        public bool GreenFlashTonight;
        /// <summary>The last preset applied has an evening.</summary>
        public bool OnEvening { get; private set; }
        public AmbientBed Ambient;
        public Lighthouse Lamp;   // the lighthouse lamp (plan 19); the builder wires it, null only where the scene has none

        /// <summary>The stars (plan 25b): drawn by <see cref="StarsPass"/>; the builder wires it, null in older scenes and test rigs.</summary>
        public StarDome Stars;
        /// <summary>The Milky Way's map (plan 25b), set as the physical sky's space emission; same null rule.</summary>
        public Cubemap MilkyWay;
        /// <summary>The night's clock (plan 25b); ticked by <see cref="TickNight"/> on the night beach only.</summary>
        public NightClock Night { get; } = new NightClock();
        /// <summary>The last preset applied has the night's sky.</summary>
        public bool OnNight { get; private set; }

        /// <summary>The gaze whose rest focus the beach's far focus sets (plan 20); null: the dresser writes the volume's depth of field itself.</summary>
        public SeaGaze Gaze;

        /// <summary>0..1 multiplier on the preset's ambient volume (the opening ramps it up).</summary>
        public float AmbientScale = 1f;

        float ambientTarget = 0.2f;
        bool islandVisible;
        Renderer sandOwned;   // the renderer this component holds the runtime material of
        Material sandMaterial;

        /// <summary>
        /// The sand's one runtime material (layered, plan 6), made on first use whatever the order of Awake and Start
        /// between this and <see cref="ShoreWetnessUpdater"/>, and the renderer's <c>sharedMaterial</c>. Null without a sand renderer.
        /// </summary>
        public Material SandMaterial
        {
            get
            {
                if (sandOwned == null && Sand != null) { sandOwned = Sand; sandMaterial = RuntimeMaterial.Acquire(sandOwned); }
                return sandMaterial;
            }
        }

        /// <summary>The two fill lights (SkyFill, SandFill); ApplyLight scales their built lux and colour. Null, empty or null entries are fine.</summary>
        public Light[] Fills;

        /// <summary>The last light state applied.</summary>
        public LightState Light { get; private set; }

        Light[] fillsSeen;           // the array instance the built values below were read from
        float[] fillBuiltLux;
        Color[] fillBuiltColor;

        /// <summary>
        /// Writes one moment's light to the scene: the sun (rotation, colour, lux, shadow dimmer, disc tint), the volume's
        /// sky, exposure, fog and physical-sky overrides, and the fills (their built values times the scale and tint).
        /// Anything not wired is skipped. No allocation after the first call.
        /// </summary>
        public void ApplyLight(in LightState s)
        {
            Light = s;
            if (Lamp != null) Lamp.Lit01 = s.Lamp01;
            if (Sun != null)
            {
                Sun.transform.rotation = s.SunRotation;
                Sun.color = s.SunColor;
                Sun.intensity = s.SunLux;
                if (Sun.TryGetComponent<HDAdditionalLightData>(out var hd))
                {
                    hd.shadowDimmer = s.ShadowDimmer;
                    hd.surfaceTint = s.SunDiscTint;
                    hd.flareTint = s.SunDiscTint; hd.flareMultiplier = s.SunFlare; hd.flareSize = s.SunFlareSizeDeg;
                }
            }
            if (Volume != null)
            {
                var profile = Volume.profile;   // instance, not the shared asset
                if (profile.TryGet<VisualEnvironment>(out var env))
                {
                    env.skyType.value = (int)(s.Sky == SkyKind.Gradient ? SkyType.Gradient : SkyType.PhysicallyBased);
                    env.skyType.overrideState = true;
                }
                if (profile.TryGet<GradientSky>(out var gradient))
                {
                    gradient.top.value = s.SkyTop; gradient.middle.value = s.SkyMiddle; gradient.bottom.value = s.SkyBottom;
                    gradient.top.overrideState = gradient.middle.overrideState = gradient.bottom.overrideState = true;
                    // Gradient colours are LDR: under a fixed camera exposure they must be lifted by about as many EV, or the sky is black.
                    gradient.exposure.value = s.ExposureEv - 1f; gradient.exposure.overrideState = true;
                }
                if (profile.TryGet<Exposure>(out var exposure)) { exposure.fixedExposure.value = s.ExposureEv; exposure.fixedExposure.overrideState = true; }
                if (profile.TryGet<Fog>(out var fog))
                {
                    fog.enabled.value = s.FogOn; fog.enabled.overrideState = true;
                    fog.tint.value = s.FogTint; fog.tint.overrideState = true;
                    fog.meanFreePath.value = s.FogMeanFreePath; fog.meanFreePath.overrideState = true;
                }
                if (profile.TryGet<PhysicallyBasedSky>(out var pbr))
                {
                    pbr.horizonTint.value = s.HorizonTint; pbr.horizonTint.overrideState = true;
                    pbr.horizonZenithShift.value = s.HorizonZenithShift; pbr.horizonZenithShift.overrideState = true;
                    pbr.aerosolDensity.value = s.AerosolDensity; pbr.aerosolDensity.overrideState = true;
                    pbr.aerosolTint.value = s.AerosolTint; pbr.aerosolTint.overrideState = true;
                    pbr.spaceEmissionMultiplier.value = s.GlowGain; pbr.spaceEmissionMultiplier.overrideState = true;
                    pbr.spaceRotation.value = SkyFrame.CubeRotation(s.SpaceRotation).eulerAngles; pbr.spaceRotation.overrideState = true;
                    if (MilkyWay != null)
                    {
                        if (!ReferenceEquals(pbr.spaceEmissionTexture.value, MilkyWay)) pbr.spaceEmissionTexture.value = MilkyWay;
                        pbr.spaceEmissionTexture.overrideState = true;
                    }
                }
            }
            if (Stars != null) Stars.Set(s.StarsGain, s.SpaceRotation, s.PlanetGain);
            lightApplied = true;
            WriteUp(s);
            if (Fills != null && Fills.Length > 0)
            {
                if (!ReferenceEquals(fillsSeen, Fills))
                {
                    fillsSeen = Fills;
                    fillBuiltLux = new float[Fills.Length]; fillBuiltColor = new Color[Fills.Length];
                    for (int i = 0; i < Fills.Length; i++)
                        if (Fills[i] != null) { fillBuiltLux[i] = Fills[i].intensity; fillBuiltColor[i] = Fills[i].color; }
                }
                for (int i = 0; i < Fills.Length; i++)
                {
                    if (Fills[i] == null) continue;
                    Fills[i].intensity = fillBuiltLux[i] * s.FillScale;
                    Fills[i].color = fillBuiltColor[i] * s.FillTint;
                }
            }
        }

        /// <summary>
        /// How far the eye looks up, 0 (sitting, the horizon) to 1 (the sky), set by <see cref="LieDown"/> through <see cref="LookUp"/>
        /// (plan 25). The clouds and <see cref="LightState.UpTint"/> exist only by it: at 0 no cloud layer is drawn at all and the
        /// zenith keeps its own tint, so the sitting picture is exactly what it was before there were clouds (always on, their
        /// reflection warmed the sunset sea by a tenth and the sand by 4 percent: measured, 2026-11-23), and costs nothing more.
        /// </summary>
        public float Up01 { get; private set; }
        bool lightApplied;   // a default LightState has a black tint: nothing of it may reach the sky before a real light was written

        /// <summary>
        /// The least the cloud layer is drawn at while the eye is not sitting, and during the launch's warm-up: not to be seen (a 256th),
        /// and not 0, at which HDRP's renderer returns before it makes or bakes anything. So the layer is made on the first frame of the way
        /// down, while the eye has barely moved, and its very first use (0.8 s on the built app, 2026-11-24) is paid behind the opening's black.
        /// </summary>
        public const float MinUp = 1f / 256f;
        /// <summary>
        /// The sky's LIGHT follows the fade in this many steps (measured on the built app: asked for at every value, forty frames running, the
        /// lighting cubemap cost four or five doubled frames each way). The sky one sees fades every frame.
        /// </summary>
        public const int LightSteps = 8;
        /// <summary>Asks HDRP to render the sky's lighting again; tests put a counter here.</summary>
        internal System.Action RequestSkyLight;
        int lightStep;   // the step the sky's light was last asked for: 0 sitting, LightSteps looking up
        int warm;        // frames left of the launch's warm-up

        /// <summary>
        /// Builds the star dome's mesh and material, and draws the cloud layer, unseen, for a few frames (the session, at launch, behind the opening's black): HDRP's first use of it is
        /// paid there and not on the first L. Works for a beach without clouds too (the others will want it). Nothing before a first light.
        /// </summary>
        public void WarmSky(int frames = 3)
        {
            if (Stars != null) Stars.Warm();   // the star mesh (9 000 quads) and the stars' material instance, behind the same black
            if (!lightApplied || frames <= 0) return;
            warm = frames;
            WriteUp(Light);
        }

        /// <summary>One frame of the warm-up gone (Update); the last one puts the sitting sky back.</summary>
        internal void TickWarm()
        {
            if (warm <= 0) return;
            if (--warm == 0 && lightApplied) WriteUp(Light);
        }

        /// <summary>The eye looks up this far (0..1; anything else is 0): the clouds and the zenith's tint follow at once.</summary>
        public void LookUp(float up01)
        {
            up01 = up01 > 0f ? Mathf.Min(up01, 1f) : 0f;   // NaN is not looking up
            if (up01 == Up01) return;
            Up01 = up01;
            if (lightApplied) WriteUp(Light);
        }

        // what the warm-up draws on a beach that has no cloud of its own: any cloud will do, it is not seen
        static readonly CloudState WarmClouds = new CloudState { Cirrus = 1f, Tint = Color.white, Lit = true };

        /// <summary>
        /// What the sky shows only to an eye that looks up: its clouds (the whole layer's opacity is <see cref="Up01"/>: that one is
        /// not in HDRP's baking hash, so fading costs no bake) and the zenith's tint. No allocation.
        /// </summary>
        void WriteUp(in LightState s)
        {
            if (Volume == null) return;
            var profile = Volume.profile;   // instance, not the shared asset
            CloudLayer clouds = null;
            float shown = warm > 0 ? Mathf.Max(Up01, MinUp) : Up01;
            bool drawn = shown > 0f && (s.Clouds.Any || warm > 0) && profile.TryGet(out clouds);
            if (drawn)
            {
                ApplyClouds(clouds, s.Clouds.Any ? s.Clouds : WarmClouds);
                if (clouds.opacity.value != shown) clouds.opacity.value = shown;
                clouds.opacity.overrideState = true;
            }
            if (profile.TryGet<VisualEnvironment>(out var env))
            {
                int cloudType = drawn ? (int)CloudType.CloudLayer : 0;
                if (env.cloudType.value != cloudType) env.cloudType.value = cloudType;
                env.cloudType.overrideState = true;
            }
            if (profile.TryGet<PhysicallyBasedSky>(out var pbr))
            {
                var tint = Up01 > 0f ? Color.Lerp(s.ZenithTint, s.ZenithTint * s.UpTint, Up01) : s.ZenithTint;
                var was = pbr.zenithTint.value;   // channel by channel: Color's != is approximate, and sitting the zenith's tint is its own bit for bit
                if (was.r != tint.r || was.g != tint.g || was.b != tint.b || was.a != tint.a) pbr.zenithTint.value = tint;
                pbr.zenithTint.overrideState = true;
            }

            // The sky's light: while the gaze is on its way (0 < Up01 < 1) HDRP renders it on demand, and it is asked for when the fade
            // crosses a step; settled, HDRP is on change again and sees the last difference itself, once. Sitting, nothing here is written.
            bool fading = Up01 > 0f && Up01 < 1f;
            var mode = fading ? EnvironmentUpdateMode.OnDemand : EnvironmentUpdateMode.OnChanged;
            if (pbr != null && pbr.updateMode.value != mode) { pbr.updateMode.value = mode; pbr.updateMode.overrideState = true; }
            if (profile.TryGet<GradientSky>(out var gradient) && gradient.updateMode.value != mode) { gradient.updateMode.value = mode; gradient.updateMode.overrideState = true; }
            if (fading)
            {
                int step = Mathf.RoundToInt(Up01 * LightSteps);
                if (step != lightStep)
                {
                    lightStep = step;
                    if (RequestSkyLight != null) RequestSkyLight();
                    else if (RenderPipelineManager.currentPipeline is HDRenderPipeline hdrp) hdrp.RequestSkyEnvironmentUpdate();
                }
            }
            else lightStep = Up01 > 0f ? LightSteps : 0;
        }

        /// <summary>
        /// Writes one state to HDRP's cloud layer, only what differs (this runs every 2 s, and every frame of a beach switch:
        /// nothing is allocated and an unchanged layer is not touched, so HDRP does not bake it again). The scroll is in the
        /// custom mode, so it depends on no global wind of the Visual Environment.
        /// </summary>
        static void ApplyClouds(CloudLayer cl, in CloudState c)
        {
            var a = cl.layerA;
            if (a.opacityR.value != c.Cumulus) a.opacityR.value = c.Cumulus;
            if (a.opacityG.value != c.Stratus) a.opacityG.value = c.Stratus;
            if (a.opacityB.value != c.Cirrus) a.opacityB.value = c.Cirrus;
            if (a.opacityA.value != c.Veil) a.opacityA.value = c.Veil;
            var tint = a.tint.value;
            if (tint.r != c.Tint.r || tint.g != c.Tint.g || tint.b != c.Tint.b || tint.a != c.Tint.a) a.tint.value = c.Tint;
            if (a.exposure.value != c.Ev) a.exposure.value = c.Ev;
            if (a.lighting.value != c.Lit) a.lighting.value = c.Lit;
            var speed = a.scrollSpeed.value;
            if (speed.mode != WindParameter.WindOverrideMode.Custom || speed.customValue != c.WindKmh)
            {
                speed.mode = WindParameter.WindOverrideMode.Custom; speed.customValue = c.WindKmh;
                a.scrollSpeed.value = speed;
            }
            var orientation = a.scrollOrientation.value;
            if (orientation.mode != WindParameter.WindOverrideMode.Custom || orientation.customValue != c.WindTowardDeg)
            {
                orientation.mode = WindParameter.WindOverrideMode.Custom; orientation.customValue = c.WindTowardDeg;
                a.scrollOrientation.value = orientation;
            }
            a.opacityR.overrideState = a.opacityG.overrideState = a.opacityB.overrideState = a.opacityA.overrideState = true;
            a.tint.overrideState = a.exposure.overrideState = a.lighting.overrideState = true;
            a.scrollSpeed.overrideState = a.scrollOrientation.overrideState = true;
        }

        /// <summary>Ticks the evening clock and writes the light when it says so, or each frame of a green flash. Nothing on a beach without an evening.</summary>
        public void TickEvening(float dt)
        {
            if (!OnEvening) return;
            var step = Evening.Tick(dt);
            var flash = GreenFlashTonight && GreenFlash.Intensity(Evening.Minutes) > 0f;
            if (step || flash) WriteEvening();
        }

        /// <summary>
        /// Ticks the night's clock on the night beach: the dome turns every frame (one matrix), the physical sky's cube once a step
        /// (its rotation alone: the fills, fog and clouds are not written again). Nothing elsewhere. No allocation.
        /// </summary>
        public void TickNight(float dt)
        {
            if (!OnNight) return;
            var step = Night.Tick(dt);
            var rotation = SkyFrame.Night(Night.Minutes);
            if (Stars != null) Stars.Turn(rotation);
            if (!step) return;
            var l = Light; l.SpaceRotation = rotation; Light = l;   // a later ApplyLight(Light) or WriteUp(Light) does not jump back
            if (Volume == null || !Volume.profile.TryGet<PhysicallyBasedSky>(out var pbr)) return;
            var euler = SkyFrame.CubeRotation(rotation).eulerAngles;
            if (pbr.spaceRotation.value != euler) pbr.spaceRotation.value = euler;
            pbr.spaceRotation.overrideState = true;
        }

        void WriteEvening()
        {
            ApplyLight(EveningSky.At(Evening.Minutes, GreenFlashTonight ? GreenFlash.Intensity(Evening.Minutes) : 0f));
            if (Island != null) Island.SetActive(islandVisible);
        }

        public void Apply(BeachPreset p)
        {
            OnEvening = p.Evening; islandVisible = p.IslandVisible; OnNight = p.NightSky;
            ApplyFarFocus(p);
            if (p.Evening)
            {
                Evening.Restart();
                GreenFlashTonight = GreenFlash.Tonight(System.Environment.TickCount);
                WriteEvening();   // the first frame is right without waiting for Update
            }
            else
            {
                var light = p.Light;
                if (p.NightSky) { Night.Restart(); light.SpaceRotation = SkyFrame.Night(Night.Minutes); }
                ApplyLight(light);
            }
            if (Water != null)
            {
                Water.largeWindSpeed = p.WaterWind;
                Water.largeChaos = p.WaterChaos;
                if (p.WaterScattering.a > 0f) Water.scatteringColor = p.WaterScattering;
                Water.simulationFoamAmount = p.FoamAmount;
            }
            if (Shore != null)
            {
                Shore.amplitude = p.SwellAmplitude;
                ShoreBlock = new MaterialPropertyBlock();
                ShoreWaveMaterial.Fill(ShoreBlock, p, Shore.regionSize);
                Shore.SetPropertyBlock(ShoreBlock);
            }
            if (Surge != null) Surge.Peak = p.SwashAllowance;
            if (Wetness != null) Wetness.Allowance = ShoreWetnessUpdater.SurgeAllowance;
            if (Wetness != null && Wetness.Film != null)
            {
                var wet = (Color32)(p.SandColor * WetSandDarkening);
                wet.a = 255;
                Wetness.Film.WaterTint = wet;   // the swash sheet is wet sand under glossy water (plan 8)
                Wetness.Film.Plankton = p.Plankton;   // the night's swash is lit by plankton (plan 20); nothing runs elsewhere
            }
            if (Sand != null)
            {
                var sand = SandMaterial;   // layered (plan 6): dry layer 0, wet layer 1 darker, blended by the shore wetness mask
                sand.SetColor("_BaseColor0", p.SandColor);
                sand.SetColor("_BaseColor1", p.SandColor * WetSandDarkening);
            }
            if (!p.Evening)
            {
                if (Island != null) Island.SetActive(false);
            }
            ambientTarget = p.AmbientVolume;
            if (Ambient != null) Ambient.SetBeach(p.Beach, System.Environment.TickCount);
            ApplyAmbient();
        }

        void ApplyFarFocus(BeachPreset p)
        {
            if (Gaze != null) { Gaze.SetRest(p.FarFocus.x, p.FarFocus.y); return; }
            if (Volume == null || !Volume.profile.TryGet<DepthOfField>(out var dof)) return;
            dof.farFocusStart.value = p.FarFocus.x; dof.farFocusStart.overrideState = true;
            dof.farFocusEnd.value = p.FarFocus.y; dof.farFocusEnd.overrideState = true;
        }

        void Update() { TickEvening(Time.unscaledDeltaTime); TickNight(Time.unscaledDeltaTime); if (Lamp != null) Lamp.Tick(Time.time); ApplyAmbient(); TickWarm(); }

        // ReferenceEquals, not Unity's overloaded != null: that is false for a renderer destroyed first, which skipped the release (plan 13).
        void OnDestroy()
        {
            if (!ReferenceEquals(sandOwned, null)) RuntimeMaterial.Release(sandOwned);
        }

        void ApplyAmbient()
        {
            if (Ambient != null) Ambient.SetVolume(ambientTarget * Mathf.Clamp01(AmbientScale));
        }
    }
}
