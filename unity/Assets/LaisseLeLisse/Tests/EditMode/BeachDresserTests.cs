using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class BeachDresserTests
    {
        [Test]
        public void Apply_WritesTheSwellToTheDecal()
        {
            var go = new GameObject("Shore"); var water = new GameObject("Sea").AddComponent<WaterSurface>();
            try
            {
                var shore = go.AddComponent<WaterDecal>(); shore.regionSize = new Vector2(16f, 60f);
                var dresser = go.AddComponent<BeachDresser>(); dresser.Shore = shore; dresser.Water = water;
                dresser.Apply(BeachPresets.For(Beach.GrandePlage));
                Assert.That(shore.amplitude, Is.EqualTo(0.35f).Within(1e-4f));
                Assert.That(shore.HasPropertyBlock(), Is.True, "the per-beach swell rides a property block");
                Assert.That(dresser.ShoreBlock.GetFloat("_Wave_Length"), Is.EqualTo(12f / 60f).Within(1e-4f));
                Assert.That(dresser.ShoreBlock.GetFloat("_Wave_Speed"), Is.EqualTo(6f / 3.6f / 60f).Within(1e-5f));
                Assert.That(dresser.ShoreBlock.GetFloat("_Skipped_Waves"), Is.EqualTo(5f));
                Assert.That(water.simulationFoamAmount, Is.EqualTo(0.6f).Within(1e-4f));
                dresser.Apply(BeachPresets.For(Beach.CriqueAuMole));
                Assert.That(dresser.ShoreBlock.GetFloat("_Skipped_Waves"), Is.EqualTo(8f), "the old swell does not linger");
                Assert.That(dresser.ShoreBlock.GetFloat("_Wave_Length"), Is.EqualTo(5f / 60f).Within(1e-4f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(water.gameObject); }
        }

        [Test]
        public void Apply_TintsBothSandLayers()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var original = new Material(Shader.Find("HDRP/LayeredLit"));
            BeachDresser dresser = null;
            try
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = original;
                dresser = go.AddComponent<BeachDresser>(); dresser.Sand = r;
                var p = BeachPresets.For(Beach.GrandePlage);
                dresser.Apply(p);
                Assert.That(r.sharedMaterial.GetColor("_BaseColor0"), Is.EqualTo(p.SandColor), "dry layer");
                Assert.That(r.sharedMaterial.GetColor("_BaseColor1").r, Is.EqualTo(p.SandColor.r * BeachDresser.WetSandDarkening).Within(1e-4f), "wet layer, darker");
            }
            finally
            {
                if (dresser != null) Call(dresser, "OnDestroy");   // releases the RuntimeMaterial entry, as the player would
                Object.DestroyImmediate(go); Object.DestroyImmediate(original);
            }
        }

        // ---- ApplyLight (plan 19) ----

        static LightState OddState() => new LightState
        {
            SunRotation = Quaternion.Euler(11f, 123f, 4f), SunColor = new Color(0.9f, 0.3f, 0.2f), SunLux = 777f, ShadowDimmer = 0.25f,
            Sky = SkyKind.Gradient, SkyTop = new Color(0.1f, 0.2f, 0.3f), SkyMiddle = new Color(0.4f, 0.5f, 0.6f), SkyBottom = new Color(0.7f, 0.8f, 0.9f),
            ExposureEv = 7.5f,
            FogOn = true, FogTint = new Color(0.3f, 0.2f, 0.1f), FogMeanFreePath = 321f,
            HorizonTint = new Color(0.9f, 0.5f, 0.4f), ZenithTint = new Color(0.2f, 0.3f, 0.8f), HorizonZenithShift = -0.4f,
            AerosolDensity = 0.07f, AerosolTint = new Color(0.6f, 0.5f, 0.4f),
            StarsGain = 3.5f, SpaceRotation = Quaternion.Euler(20f, 40f, 60f), GlowGain = 2.5f, PlanetGain = 1f,
            FillScale = 0.5f, FillTint = new Color(0.5f, 0.6f, 0.7f),
            SunDiscTint = new Color(1f, 0.4f, 0.3f), SunFlare = 0.3f, SunFlareSizeDeg = 0.7f, Lamp01 = 1f, Gleam = 0.2f,
        };

        static VolumeProfile FullProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<VisualEnvironment>(); profile.Add<PhysicallyBasedSky>(); profile.Add<GradientSky>(); profile.Add<Exposure>(); profile.Add<Fog>();
            return profile;
        }

        [Test]
        public void ApplyLight_WritesTheSunAndItsDisc()
        {
            var go = new GameObject("Sun");
            try
            {
                var sun = go.AddComponent<Light>(); sun.type = LightType.Directional;
                var hd = go.AddComponent<HDAdditionalLightData>();
                var dresser = go.AddComponent<BeachDresser>(); dresser.Sun = sun;
                var s = OddState();
                dresser.ApplyLight(s);
                Assert.That(Quaternion.Angle(sun.transform.rotation, s.SunRotation), Is.LessThan(0.001f));
                Assert.That(sun.color, Is.EqualTo(s.SunColor));
                Assert.That(sun.intensity, Is.EqualTo(777f));
                Assert.That(hd.shadowDimmer, Is.EqualTo(0.25f).Within(1e-5f));
                Assert.That(hd.surfaceTint, Is.EqualTo(s.SunDiscTint));
                Assert.That(hd.flareTint, Is.EqualTo(s.SunDiscTint), "the glow round the disc takes its tint");
                Assert.That(hd.flareMultiplier, Is.EqualTo(0.3f)); Assert.That(hd.flareSize, Is.EqualTo(0.7f));
                Assert.That(dresser.Light.SunLux, Is.EqualTo(777f), "Light is the last state applied");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ApplyLight_WithNothingWired_IsHarmless()
        {
            var go = new GameObject("Dresser");
            var other = new GameObject("Other");
            try
            {
                var dresser = go.AddComponent<BeachDresser>();
                Assert.DoesNotThrow(() => dresser.ApplyLight(OddState()));
                dresser.Fills = new Light[0];
                Assert.DoesNotThrow(() => dresser.ApplyLight(OddState()));
                dresser.Fills = new Light[] { null, other.AddComponent<Light>() };
                Assert.DoesNotThrow(() => dresser.ApplyLight(OddState()));
                dresser.Volume = go.AddComponent<Volume>();   // a volume whose profile has none of the components
                Assert.DoesNotThrow(() => dresser.ApplyLight(OddState()));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(other); }
        }

        [Test]
        public void ApplyLight_WritesEveryVolumeField()
        {
            var go = new GameObject("Dresser");
            var profile = FullProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume;
                var s = OddState();
                dresser.ApplyLight(s);

                Assert.That(profile.TryGet<VisualEnvironment>(out var env), Is.True);
                Assert.That(env.skyType.value, Is.EqualTo((int)SkyType.Gradient)); Assert.That(env.skyType.overrideState, Is.True);
                Assert.That(profile.TryGet<GradientSky>(out var g), Is.True);
                Assert.That(g.top.value, Is.EqualTo(s.SkyTop)); Assert.That(g.middle.value, Is.EqualTo(s.SkyMiddle)); Assert.That(g.bottom.value, Is.EqualTo(s.SkyBottom));
                Assert.That(g.exposure.value, Is.EqualTo(6.5f), "the gradient sky is lifted to the exposure minus one EV");
                Assert.That(g.top.overrideState && g.middle.overrideState && g.bottom.overrideState && g.exposure.overrideState, Is.True);
                Assert.That(profile.TryGet<Exposure>(out var ex), Is.True);
                Assert.That(ex.fixedExposure.value, Is.EqualTo(7.5f)); Assert.That(ex.fixedExposure.overrideState, Is.True);
                Assert.That(profile.TryGet<Fog>(out var fog), Is.True);
                Assert.That(fog.enabled.value, Is.True); Assert.That(fog.tint.value, Is.EqualTo(s.FogTint)); Assert.That(fog.meanFreePath.value, Is.EqualTo(321f));
                Assert.That(fog.enabled.overrideState && fog.tint.overrideState && fog.meanFreePath.overrideState, Is.True);
                Assert.That(profile.TryGet<PhysicallyBasedSky>(out var pbr), Is.True);
                Assert.That(pbr.horizonTint.value, Is.EqualTo(s.HorizonTint)); Assert.That(pbr.zenithTint.value, Is.EqualTo(s.ZenithTint));
                Assert.That(pbr.horizonZenithShift.value, Is.EqualTo(-0.4f));
                Assert.That(pbr.aerosolDensity.value, Is.EqualTo(0.07f)); Assert.That(pbr.aerosolTint.value, Is.EqualTo(s.AerosolTint));
                Assert.That(pbr.spaceEmissionMultiplier.value, Is.EqualTo(2.5f), "the cube's multiplier is the Milky Way's gain, not the dome's");
                Assert.That(Quaternion.Angle(Quaternion.Euler(pbr.spaceRotation.value), SkyFrame.CubeRotation(s.SpaceRotation)), Is.LessThan(0.01f));
                Assert.That(pbr.horizonTint.overrideState && pbr.zenithTint.overrideState && pbr.horizonZenithShift.overrideState
                    && pbr.aerosolDensity.overrideState && pbr.aerosolTint.overrideState && pbr.spaceEmissionMultiplier.overrideState && pbr.spaceRotation.overrideState, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        static VolumeProfile CloudyProfile()
        {
            var profile = FullProfile();
            profile.Add<CloudLayer>();
            return profile;
        }

        [Test]
        public void ApplyLight_WritesTheCloudLayer()
        {
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume; dresser.LookUp(1f);   // the eye on the sky: the clouds are for an eye that looks up
                var s = OddState();
                s.Clouds = new CloudState { Cirrus = 1f, Cumulus = 0.25f, Veil = 0.5f, Stratus = 0.75f, Tint = new Color(0.5f, 0.6f, 0.7f), Ev = 1.5f, WindKmh = 15f, WindTowardDeg = 250f, Lit = false };
                dresser.ApplyLight(s);

                Assert.That(profile.TryGet<VisualEnvironment>(out var env), Is.True);
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer)); Assert.That(env.cloudType.overrideState, Is.True);
                Assert.That(profile.TryGet<CloudLayer>(out var cl), Is.True);
                Assert.That(cl.opacity.value, Is.EqualTo(1f)); Assert.That(cl.opacity.overrideState, Is.True);
                var a = cl.layerA;
                Assert.That(a.opacityR.value, Is.EqualTo(0.25f)); Assert.That(a.opacityG.value, Is.EqualTo(0.75f));
                Assert.That(a.opacityB.value, Is.EqualTo(1f)); Assert.That(a.opacityA.value, Is.EqualTo(0.5f));
                Assert.That(a.tint.value, Is.EqualTo(s.Clouds.Tint)); Assert.That(a.exposure.value, Is.EqualTo(1.5f));
                Assert.That(a.lighting.value, Is.False);
                Assert.That(a.scrollSpeed.value.mode, Is.EqualTo(WindParameter.WindOverrideMode.Custom)); Assert.That(a.scrollSpeed.value.customValue, Is.EqualTo(15f));
                Assert.That(a.scrollOrientation.value.mode, Is.EqualTo(WindParameter.WindOverrideMode.Custom)); Assert.That(a.scrollOrientation.value.customValue, Is.EqualTo(250f));
                Assert.That(a.opacityR.overrideState && a.opacityG.overrideState && a.opacityB.overrideState && a.opacityA.overrideState
                    && a.tint.overrideState && a.exposure.overrideState && a.lighting.overrideState && a.scrollSpeed.overrideState && a.scrollOrientation.overrideState, Is.True);

                s.Clouds = CloudState.None;
                dresser.ApplyLight(s);
                Assert.That(env.cloudType.value, Is.EqualTo(0), "no cloud: the type is None");
                Assert.That(a.opacityB.value, Is.EqualTo(1f), "and the layer's values are left alone");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void ApplyLight_CloudsGoneAndBack_AreWrittenAgain()
        {
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume; dresser.LookUp(1f);   // the eye on the sky: the clouds are for an eye that looks up
                var s = OddState();
                s.Clouds = new CloudState { Cirrus = 1f, Tint = Color.white, Lit = true };
                dresser.ApplyLight(s);
                profile.TryGet<VisualEnvironment>(out var env); profile.TryGet<CloudLayer>(out var cl);
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer)); Assert.That(cl.layerA.opacityB.value, Is.EqualTo(1f));
                s.Clouds = CloudState.None;
                dresser.ApplyLight(s);
                Assert.That(env.cloudType.value, Is.EqualTo(0), "gone");
                var tint = new Color(0.4f, 0.5f, 0.6f, 1f);
                s.Clouds = new CloudState { Cumulus = 0.7f, Tint = tint, Lit = true };
                dresser.ApplyLight(s);
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer), "back");
                Assert.That(cl.layerA.opacityR.value, Is.EqualTo(0.7f)); Assert.That(cl.layerA.opacityB.value, Is.EqualTo(0f), "the old cirrus is not left behind");
                Assert.That(cl.layerA.tint.value, Is.EqualTo(tint));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        /// <summary>
        /// Honest scope: nothing the test can read tells a skipped write from a repeated one (HDRP keeps no write counter and a parameter
        /// set to its own value looks the same), so this checks that two applies of one state leave the state's values, nothing more.
        /// </summary>
        [Test]
        public void ApplyLight_SameCloudsTwice_LeavesTheStatesValues()
        {
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume; dresser.LookUp(1f);   // the eye on the sky: the clouds are for an eye that looks up
                var s = OddState();
                s.Clouds = new CloudState { Cumulus = 0.3f, Cirrus = 0.9f, Tint = new Color(0.5f, 0.6f, 0.7f), Ev = 0.5f, WindKmh = 12f, WindTowardDeg = 200f, Lit = true };
                dresser.ApplyLight(s); dresser.ApplyLight(s);
                profile.TryGet<CloudLayer>(out var cl); var a = cl.layerA;
                Assert.That(a.opacityR.value, Is.EqualTo(0.3f)); Assert.That(a.opacityB.value, Is.EqualTo(0.9f));
                Assert.That(a.tint.value, Is.EqualTo(s.Clouds.Tint)); Assert.That(a.exposure.value, Is.EqualTo(0.5f)); Assert.That(a.lighting.value, Is.True);
                Assert.That(a.scrollSpeed.value.customValue, Is.EqualTo(12f)); Assert.That(a.scrollOrientation.value.customValue, Is.EqualTo(200f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void ApplyLight_WithoutACloudLayer_DoesNotThrow()
        {
            var go = new GameObject("Dresser");
            var profile = FullProfile();
            var bare = ScriptableObject.CreateInstance<VolumeProfile>();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume; dresser.LookUp(1f);   // the eye on the sky: the clouds are for an eye that looks up
                var s = OddState(); s.Clouds = CloudState.None; s.Clouds.Cirrus = 1f;
                Assert.DoesNotThrow(() => dresser.ApplyLight(s), "a profile without a CloudLayer");
                Assert.That(profile.TryGet<VisualEnvironment>(out var env), Is.True);
                Assert.That(env.cloudType.value, Is.EqualTo(0), "nothing to draw them with: the type stays None");
                volume.profile = bare;
                Assert.DoesNotThrow(() => dresser.ApplyLight(s), "a profile without a VisualEnvironment either");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); Object.DestroyImmediate(bare); }
        }

        [Test]
        public void ApplyLight_ScalesTheFillsFromTheirBuiltValues_Twice()
        {
            var go = new GameObject("Dresser"); var a = new GameObject("A"); var b = new GameObject("B");
            try
            {
                var la = a.AddComponent<Light>(); la.intensity = 3500f; la.color = new Color(1f, 0.8f, 0.65f);
                var lb = b.AddComponent<Light>(); lb.intensity = 1200f; lb.color = new Color(1f, 0.75f, 0.55f);
                var dresser = go.AddComponent<BeachDresser>(); dresser.Fills = new[] { la, null, lb };
                var s = OddState(); s.FillScale = 0.5f; s.FillTint = new Color(0.5f, 0.6f, 0.7f);
                dresser.ApplyLight(s);
                Assert.That(la.intensity, Is.EqualTo(1750f).Within(0.01f)); Assert.That(lb.intensity, Is.EqualTo(600f).Within(0.01f));
                Assert.That(la.color.g, Is.EqualTo(0.8f * 0.6f).Within(1e-5f));
                s.FillScale = 1f; s.FillTint = Color.white;
                dresser.ApplyLight(s);
                Assert.That(la.intensity, Is.EqualTo(3500f).Within(0.01f), "back to the built lux, no compounding");
                Assert.That(lb.intensity, Is.EqualTo(1200f).Within(0.01f));
                Assert.That(la.color.r, Is.EqualTo(1f).Within(1e-5f)); Assert.That(la.color.g, Is.EqualTo(0.8f).Within(1e-5f)); Assert.That(la.color.b, Is.EqualTo(0.65f).Within(1e-5f));
                Assert.That(lb.color.b, Is.EqualTo(0.55f).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }

        [Test]
        public void Apply_AnotherBeachUndoesAnEveningState()
        {
            var go = new GameObject("Sun"); var fillGo = new GameObject("Fill");
            var profile = FullProfile();
            try
            {
                var sun = go.AddComponent<Light>(); sun.type = LightType.Directional;
                var hd = go.AddComponent<HDAdditionalLightData>();
                var fill = fillGo.AddComponent<Light>(); fill.intensity = 3500f; fill.color = new Color(1f, 0.8f, 0.65f);
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Sun = sun; dresser.Volume = volume; dresser.Fills = new[] { fill };
                dresser.ApplyLight(OddState());
                var p = BeachPresets.For(Beach.CriqueAuMole);
                dresser.Apply(p);
                var d = p.Light;
                Assert.That(Quaternion.Angle(sun.transform.rotation, d.SunRotation), Is.LessThan(0.001f));
                Assert.That(sun.color, Is.EqualTo(d.SunColor)); Assert.That(sun.intensity, Is.EqualTo(d.SunLux));
                Assert.That(hd.shadowDimmer, Is.EqualTo(1f)); Assert.That(hd.surfaceTint, Is.EqualTo(Color.white));
                Assert.That(profile.TryGet<GradientSky>(out var g)); Assert.That(g.top.value, Is.EqualTo(d.SkyTop)); Assert.That(g.exposure.value, Is.EqualTo(d.ExposureEv - 1f));
                Assert.That(profile.TryGet<Exposure>(out var ex)); Assert.That(ex.fixedExposure.value, Is.EqualTo(d.ExposureEv));
                Assert.That(profile.TryGet<Fog>(out var fog)); Assert.That(fog.enabled.value, Is.EqualTo(d.FogOn)); Assert.That(fog.meanFreePath.value, Is.EqualTo(d.FogMeanFreePath));
                Assert.That(profile.TryGet<PhysicallyBasedSky>(out var pbr));
                Assert.That(pbr.horizonTint.value, Is.EqualTo(Color.white)); Assert.That(pbr.zenithTint.value, Is.EqualTo(Color.white)); Assert.That(pbr.horizonZenithShift.value, Is.EqualTo(0f));
                Assert.That(pbr.aerosolDensity.value, Is.EqualTo(LightState.DefaultAerosolDensity)); Assert.That(pbr.spaceEmissionMultiplier.value, Is.EqualTo(0f));
                Assert.That(Quaternion.Angle(Quaternion.Euler(pbr.spaceRotation.value), SkyFrame.CubeRotation(Quaternion.identity)), Is.LessThan(0.01f), "the cube's frame: the identity sky is the map's turn, not a zero euler");
                Assert.That(fill.intensity, Is.EqualTo(3500f).Within(0.01f)); Assert.That(fill.color.g, Is.EqualTo(0.8f).Within(1e-5f));
                Assert.That(dresser.Light.SunLux, Is.EqualTo(d.SunLux));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(fillGo); Object.DestroyImmediate(profile); }
        }

        // Edit mode runs no Awake or OnDestroy for plain MonoBehaviours; the tests call them as the player would.
        static void Call(Component c, string method) =>
            c.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(c, null);

        [TestCase(true)]
        [TestCase(false)]
        public void Dresser_AndWetness_ShareOneSandMaterial(bool dresserFirst)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var original = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = original;
                var updater = go.AddComponent<ShoreWetnessUpdater>(); updater.Sand = r;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Sand = r;
                var p = BeachPresets.For(Beach.GrandePlage);
                if (dresserFirst) { dresser.Apply(p); Call(updater, "Awake"); }
                else { Call(updater, "Awake"); dresser.Apply(p); }

                var instance = r.sharedMaterial;
                Assert.That(instance, Is.Not.SameAs(original), "the sand has its own runtime instance");
                Assert.That(dresser.SandMaterial, Is.SameAs(instance), "the dresser owns the one instance");
                Assert.That(instance.GetColor("_BaseColor0"), Is.EqualTo(p.SandColor), "the tint written through the dresser is on the shared instance");
                Assert.That(instance.GetTexture("_LayerMaskMap"), Is.Not.Null.And.Property("name").EqualTo("ShoreWetMask"), "the wetness mask written through the updater is on it too");
                Assert.That(original.GetTexture("_LayerMaskMap"), Is.Null, "the shared asset is never written");
                Assert.That(r.sharedMaterial, Is.SameAs(instance), "still one instance after both initialised");

                Call(updater, "OnDestroy"); Call(dresser, "OnDestroy");
                Assert.That(instance == null, Is.True, "the instance is destroyed with its owners");
                Assert.That(r.sharedMaterial, Is.SameAs(original), "the renderer has its original shared material back");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(original); }
        }

        [Test]
        public void Release_AfterTheRendererDied_DropsTheEntry()
        {
            // Plan 12 leftover: Unity's overloaded != null is false for a destroyed renderer, which skipped the release.
            var sand = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var host = new GameObject("Host");
            var original = new Material(Shader.Find("HDRP/LayeredLit"));
            var other = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Material fresh = null;
            try
            {
                var r = sand.GetComponent<Renderer>();
                r.sharedMaterial = original;
                var updater = host.AddComponent<ShoreWetnessUpdater>(); updater.Sand = r;
                var dresser = host.AddComponent<BeachDresser>(); dresser.Sand = r;
                Call(updater, "Awake");
                var instance = dresser.SandMaterial;
                Assert.That(instance, Is.Not.SameAs(original));

                Object.DestroyImmediate(sand);   // the renderer dies before its owners
                Assert.DoesNotThrow(() => { Call(updater, "OnDestroy"); Call(dresser, "OnDestroy"); });
                Assert.That(instance == null, Is.True, "the owners released the entry: the instance is destroyed");

                var r2 = other.GetComponent<Renderer>();
                r2.sharedMaterial = original;
                fresh = RuntimeMaterial.Acquire(r2);
                Assert.That(fresh, Is.Not.SameAs(instance));
                Assert.That(fresh == null, Is.False, "a new instance for a new renderer");
            }
            finally
            {
                if (other != null && fresh != null) RuntimeMaterial.Release(other.GetComponent<Renderer>());
                Object.DestroyImmediate(host); Object.DestroyImmediate(other); Object.DestroyImmediate(original);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Release_InEitherOrder_KeepsTheInstanceUntilTheLastOwner(bool dresserFirst)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var original = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = original;
                var updater = go.AddComponent<ShoreWetnessUpdater>(); updater.Sand = r;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Sand = r;
                Call(updater, "Awake");
                var instance = dresser.SandMaterial;

                Call(dresserFirst ? (Component)dresser : updater, "OnDestroy");
                Assert.That(instance == null, Is.False, "the first owner letting go keeps the instance");
                Assert.That(r.sharedMaterial, Is.SameAs(instance), "and it is still the renderer's material");

                Call(dresserFirst ? (Component)updater : dresser, "OnDestroy");
                Assert.That(instance == null, Is.True, "the last owner destroys it");
                Assert.That(r.sharedMaterial, Is.SameAs(original), "the original is back");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(original); }
        }

        [Test]
        public void Apply_WritesTheSwashHeightToTheSurge()
        {
            var go = new GameObject("Shoreline");
            try
            {
                var updater = go.AddComponent<ShoreWetnessUpdater>();
                var surge = go.AddComponent<SeaSurge>();
                var dresser = go.AddComponent<BeachDresser>(); dresser.Wetness = updater; dresser.Surge = surge;
                updater.Allowance = 0.09f;   // a plan 6b value: Apply must replace it
                dresser.Apply(BeachPresets.For(Beach.CriqueAuMole));
                Assert.That(surge.Peak, Is.EqualTo(BeachPresets.For(Beach.CriqueAuMole).SwashAllowance));
                dresser.Apply(BeachPresets.For(Beach.GreveDuSoir));
                Assert.That(surge.Peak, Is.EqualTo(BeachPresets.For(Beach.GreveDuSoir).SwashAllowance), "the old beach's swash does not linger");
                Assert.That(updater.Allowance, Is.LessThanOrEqualTo(0.01f), "the sea itself carries the run-up now (plan 8c)");
                Assert.That(updater.BandMinZ, Is.InRange(1.3f, 1.5f), "the band starts where the flat reach ends, so the run-up is never cut straight at 2 m");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Apply_TintsTheSwashFilmLikeTheWetSand()
        {
            // Plan 8: a film darker than the wet sand drew pools of its own, cut off by the clear shallow sea; it takes the
            // wet sand's colour and adds only gloss and foam.
            var go = new GameObject("Shoreline");
            try
            {
                var updater = go.AddComponent<ShoreWetnessUpdater>();
                var film = new GameObject("Film").AddComponent<ShoreFilmView>(); film.transform.SetParent(go.transform);
                updater.Film = film;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Wetness = updater;
                var p = BeachPresets.For(Beach.GrandePlage);
                dresser.Apply(p);
                var wet = (Color32)(p.SandColor * BeachDresser.WetSandDarkening);
                Assert.That(film.WaterTint.r, Is.EqualTo(wet.r)); Assert.That(film.WaterTint.g, Is.EqualTo(wet.g)); Assert.That(film.WaterTint.b, Is.EqualTo(wet.b));
                Assert.That(film.WaterTint.a, Is.EqualTo(255));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Apply_TheNight_LightsThePlankton_AndADayBeachPutsItOut()
        {
            var go = new GameObject("Shoreline");
            try
            {
                var updater = go.AddComponent<ShoreWetnessUpdater>();
                var film = new GameObject("Film").AddComponent<ShoreFilmView>(); film.transform.SetParent(go.transform);
                updater.Film = film;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Wetness = updater;
                Assert.That(film.Plankton, Is.EqualTo(0f));
                dresser.Apply(BeachPresets.For(Beach.MerDeLait));
                Assert.That(film.Plankton, Is.EqualTo(BeachPresets.For(Beach.MerDeLait).Plankton)); Assert.That(film.Plankton, Is.GreaterThan(0f));
                dresser.Apply(BeachPresets.For(Beach.GrandePlage));
                Assert.That(film.Plankton, Is.EqualTo(0f), "a day beach puts it out");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Dresser_Apply_SetsTheBedsBeach()
        {
            var go = new GameObject("Dresser");
            try
            {
                var bed = go.AddComponent<AmbientBed>(); bed.Ensure();
                var dresser = go.AddComponent<BeachDresser>(); dresser.Ambient = bed;
                dresser.Apply(BeachPresets.For(Beach.CriqueAuMole));
                Assert.That(bed.Beach, Is.EqualTo(Beach.CriqueAuMole));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Dresser_AmbientScaleZero_SilencesTheBed()
        {
            var go = new GameObject("Dresser");
            try
            {
                var bed = go.AddComponent<AmbientBed>(); bed.Ensure();
                bed.SetVolume(0.5f);
                var dresser = go.AddComponent<BeachDresser>(); dresser.Ambient = bed; dresser.AmbientScale = 0f;
                dresser.Apply(BeachPresets.For(Beach.GrandePlage));
                Assert.That(bed.Volume, Is.EqualTo(0f));
                foreach (var s in go.GetComponentsInChildren<AudioSource>(true))
                    Assert.That(s.volume, Is.EqualTo(0f), s.name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Dresser_AmbientScaleOne_WritesThePresetsVolume()
        {
            var go = new GameObject("Dresser");
            try
            {
                var bed = go.AddComponent<AmbientBed>(); bed.Ensure();
                var dresser = go.AddComponent<BeachDresser>(); dresser.Ambient = bed; dresser.AmbientScale = 1f;
                float[] want = { 0.375f, 0.34f, 0.45f, 0.30f };
                foreach (Beach b in System.Enum.GetValues(typeof(Beach)))
                {
                    dresser.Apply(BeachPresets.For(b));
                    Assert.That(bed.Volume, Is.EqualTo(want[(int)b]).Within(1e-4f), b.ToString());
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---- the evening (plan 19, task 3) ----

        static BeachDresser EveningDresser(out GameObject go, out Light sun)
        {
            go = new GameObject("EveningDresser");
            sun = go.AddComponent<Light>(); sun.type = LightType.Directional;
            go.AddComponent<HDAdditionalLightData>();
            var d = go.AddComponent<BeachDresser>(); d.Sun = sun;
            return d;
        }

        [Test]
        public void Apply_TheGreve_StartsTheEvening()
        {
            var d = EveningDresser(out var go, out _);
            try
            {
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                d.Evening.Nudge(30f);
                d.TickEvening(1f / 60f);
                Assert.That(d.Light.Lamp01, Is.EqualTo(1f));
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                Assert.That(d.Evening.Minutes, Is.EqualTo(EveningClock.StartMinutes));
                Assert.That(d.Light.Lamp01, Is.EqualTo(0f));
                Assert.That(d.OnEvening, Is.True);
            }
            finally { Object.DestroyImmediate(go); }
        }

        static bool SameBits(Quaternion a, Quaternion b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;

        static void AssertSameLight(LightState got, LightState want)
        {
            Assert.That(Quaternion.Angle(got.SunRotation, want.SunRotation), Is.LessThan(0.001f));
            Assert.That(got.SunLux, Is.EqualTo(want.SunLux).Within(1e-3f)); Assert.That(got.SunColor, Is.EqualTo(want.SunColor));
            Assert.That(got.Sky, Is.EqualTo(want.Sky)); Assert.That(got.ExposureEv, Is.EqualTo(want.ExposureEv).Within(1e-5f));
            Assert.That(got.FogOn, Is.EqualTo(want.FogOn)); Assert.That(got.FogMeanFreePath, Is.EqualTo(want.FogMeanFreePath).Within(1e-3f));
            Assert.That(got.StarsGain, Is.EqualTo(want.StarsGain).Within(1e-6f)); Assert.That(got.FillScale, Is.EqualTo(want.FillScale).Within(1e-6f));
            Assert.That(got.FillTint, Is.EqualTo(want.FillTint));
            Assert.That(got.Lamp01, Is.EqualTo(want.Lamp01).Within(1e-6f)); Assert.That(got.Gleam, Is.EqualTo(want.Gleam).Within(1e-6f));
            Assert.That(got.SunDiscTint, Is.EqualTo(want.SunDiscTint));
            Assert.That(got.SunFlare, Is.EqualTo(want.SunFlare).Within(1e-5f)); Assert.That(got.SunFlareSizeDeg, Is.EqualTo(want.SunFlareSizeDeg).Within(1e-5f));
        }

        [Test]
        public void Apply_AnotherBeach_StopsWritingTheEvening()
        {
            var d = EveningDresser(out var go, out _);
            try
            {
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                d.Evening.Nudge(30f); d.TickEvening(1f / 60f);
                Assert.That(d.Light.StarsGain, Is.GreaterThan(0f), "the evening is really running");
                Assert.That(d.Light.Lamp01, Is.EqualTo(1f)); Assert.That(d.Light.ExposureEv, Is.LessThan(9f));
                var crique = BeachPresets.For(Beach.CriqueAuMole);
                d.Apply(crique);
                AssertSameLight(d.Light, crique.Light);
                Assert.That(d.OnEvening, Is.False);
                var minutes = d.Evening.Minutes; var before = d.Light;
                for (var i = 0; i < 3600; i++) d.TickEvening(1f / 60f);
                Assert.That(d.Evening.Minutes, Is.EqualTo(minutes), "the clock does not tick");
                Assert.That(SameBits(d.Light.SunRotation, before.SunRotation), Is.True);
                AssertSameLight(d.Light, crique.Light);
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                Assert.That(d.Evening.Minutes, Is.EqualTo(EveningClock.StartMinutes)); Assert.That(d.Light.Lamp01, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TickEvening_StopsAtTheEnd_AndStays()
        {
            var d = EveningDresser(out var go, out _);
            try
            {
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                d.GreenFlashTonight = false;
                d.Evening.Nudge(100f); d.TickEvening(1f / 60f);
                Assert.That(d.Evening.Minutes, Is.EqualTo(EveningClock.EndMinutes));
                var want = EveningSky.At(EveningClock.EndMinutes);
                AssertSameLight(d.Light, want);
                var written = d.Light;
                for (var i = 0; i < 10000; i++) d.TickEvening(1f / 60f);
                d.TickEvening(3600f);
                Assert.That(d.Evening.Minutes, Is.EqualTo(EveningClock.EndMinutes));
                Assert.That(SameBits(d.Light.SunRotation, written.SunRotation), Is.True); AssertSameLight(d.Light, want);
                d.Evening.Nudge(1f);
                Assert.That(d.Evening.Minutes, Is.EqualTo(EveningClock.EndMinutes));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Apply_TheGreve_ShowsItsIsland_AndNoOtherBeachDoes()
        {
            var d = EveningDresser(out var go, out _);
            var island = new GameObject("Island");
            try
            {
                d.Island = island;
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                Assert.That(island.activeSelf, Is.True);
                d.Evening.Nudge(12f); d.TickEvening(1f / 60f);
                Assert.That(island.activeSelf, Is.True);
                d.Apply(BeachPresets.For(Beach.CriqueAuMole));
                Assert.That(island.activeSelf, Is.False);
                d.Apply(BeachPresets.For(Beach.GrandePlage));
                Assert.That(island.activeSelf, Is.False);
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                Assert.That(island.activeSelf, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(island); }
        }

        // Counts the ticks after which the sun's rotation (bit for bit; it turns at every write) differs from before the tick.
        static int Writes(BeachDresser d, int ticks)
        {
            var n = 0;
            for (var i = 0; i < ticks; i++)
            {
                var before = d.Light.SunRotation;
                d.TickEvening(1f / 60f);
                if (!SameBits(before, d.Light.SunRotation)) n++;
            }
            return n;
        }

        [Test]
        public void TickEvening_WritesOnlyOnAStep()
        {
            var d = EveningDresser(out var go, out _);
            try
            {
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                d.GreenFlashTonight = false;
                d.Evening.Nudge(10f);   // minute 0, far from the flash
                Assert.That(Writes(d, 1), Is.EqualTo(1), "the write the nudge asked for");
                Assert.That(Writes(d, 60), Is.EqualTo(0), "no step crossed in the next second");
                var more = Writes(d, 240);   // about four more seconds: two steps
                Assert.That(more, Is.InRange(2, 3));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TickEvening_WritesEveryFrameOfAFlashEvening_AndOnceWithoutOne()
        {
            foreach (var flash in new[] { true, false })
            {
                var d = EveningDresser(out var go, out _);
                try
                {
                    d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                    d.GreenFlashTonight = flash;
                    d.Evening.Nudge(SunPath.LastLightMinutes - 2.3f / 60f - d.Evening.Minutes);
                    d.TickEvening(1f / 60f);
                    var changes = 0;
                    for (var i = 0; i < 30; i++)
                    {
                        var color = d.Light.SunDiscTint; var rotation = d.Light.SunRotation;
                        d.TickEvening(1f / 60f);
                        if (flash ? d.Light.SunDiscTint != color : !SameBits(rotation, d.Light.SunRotation)) changes++;
                    }
                    if (flash) Assert.That(changes, Is.GreaterThanOrEqualTo(25), "every frame of the flash writes");
                    else Assert.That(changes, Is.LessThanOrEqualTo(1), "without a flash, only a step writes");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        // ---- the stars and the lamp (plan 19, task 4; plan 25b: the dome and the map) ----

        static BeachDresser SkyDresser(out GameObject go, out VolumeProfile profile, out Volume volume)
        {
            go = new GameObject("SkyDresser");
            volume = go.AddComponent<Volume>(); volume.isGlobal = true;
            profile = FullProfile(); volume.profile = profile;
            var d = go.AddComponent<BeachDresser>(); d.Volume = volume;
            return d;
        }

        // a dome with no catalogue and no material (null-safe) and a small map, both owned by the caller
        static BeachDresser WornDresser(out GameObject go, out VolumeProfile profile, out StarDome dome, out Cubemap map)
        {
            var d = SkyDresser(out go, out profile, out _);
            dome = go.AddComponent<StarDome>();
            map = new Cubemap(16, TextureFormat.RGBA32, false);
            d.Stars = dome; d.MilkyWay = map;
            return d;
        }

        static PhysicallyBasedSky Pbr(VolumeProfile profile) { profile.TryGet<PhysicallyBasedSky>(out var pbr); return pbr; }

        static void SameSky(PhysicallyBasedSky pbr, Quaternion sky, string why) =>
            Assert.That(Quaternion.Angle(Quaternion.Euler(pbr.spaceRotation.value), SkyFrame.CubeRotation(sky)), Is.LessThan(0.01f), why);

        [Test]
        public void ApplyLight_WearsTheMilkyWayAndTheDome()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                var s = OddState();
                d.ApplyLight(s);
                var pbr = Pbr(profile);
                Assert.That(pbr.spaceEmissionMultiplier.value, Is.EqualTo(2.5f));
                SameSky(pbr, s.SpaceRotation, "the cube's rotation is the map's frame under the stars");
                Assert.That(pbr.spaceEmissionTexture.value, Is.SameAs(map)); Assert.That(pbr.spaceEmissionTexture.overrideState, Is.True);
                Assert.That(dome.Gain, Is.EqualTo(3.5f)); Assert.That(dome.PlanetGain, Is.EqualTo(1f));
                Assert.That(Quaternion.Angle(dome.Rotation, s.SpaceRotation), Is.LessThan(0.01f));
                var again = OddState(); again.StarsGain = 0f; again.GlowGain = 0f; again.PlanetGain = 0f;
                d.ApplyLight(again);
                Assert.That(pbr.spaceEmissionMultiplier.value, Is.EqualTo(0f), "every field every time");
                Assert.That(dome.Gain, Is.EqualTo(0f)); Assert.That(dome.PlanetGain, Is.EqualTo(0f));
                Assert.That(pbr.spaceEmissionTexture.value, Is.SameAs(map), "the map stays: a gain of 0 hides it");
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void Apply_WithNoDomeAndNoCube_DressesTheNightAndTheDay()
        {
            var d = SkyDresser(out var go, out var profile, out _);
            try
            {
                Assert.DoesNotThrow(() => d.Apply(BeachPresets.For(Beach.MerDeLait)));
                var pbr = Pbr(profile);
                Assert.That(pbr.spaceEmissionMultiplier.value, Is.EqualTo(BeachPresets.For(Beach.MerDeLait).Light.GlowGain), "the night's Milky Way gain");
                Assert.That(pbr.spaceEmissionMultiplier.value, Is.GreaterThan(0f));
                Assert.That(pbr.spaceEmissionTexture.value, Is.Null, "no map wired, none set");
                Assert.DoesNotThrow(() => d.TickNight(0.05f));
                Assert.DoesNotThrow(() => d.Apply(BeachPresets.For(Beach.GreveDuSoir)));
                Assert.DoesNotThrow(() => d.Apply(BeachPresets.For(Beach.CriqueAuMole)));
                Assert.That(pbr.spaceEmissionMultiplier.value, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
            var d2 = EveningDresser(out var go2, out _);   // and no volume at all
            try { Assert.DoesNotThrow(() => { d2.Apply(BeachPresets.For(Beach.MerDeLait)); d2.TickNight(0.05f); }); }
            finally { Object.DestroyImmediate(go2); }
        }

        [Test]
        public void Apply_TheGreve_PutsTheEveningStarInTheDome_AndTheMapOutOfSight()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                d.Apply(BeachPresets.For(Beach.GreveDuSoir));
                Assert.That(dome.PlanetGain, Is.EqualTo(1f)); Assert.That(dome.Gain, Is.EqualTo(0f), "the sun is up: the pass is off");
                Assert.That(dome.Visible, Is.False);
                Assert.That(Quaternion.Angle(dome.Rotation, SkyFrame.Greve(EveningClock.StartMinutes)), Is.LessThan(0.01f));
                Assert.That(Pbr(profile).spaceEmissionMultiplier.value, Is.EqualTo(0f), "no Milky Way on la grève");
                d.Evening.Nudge(40f - d.Evening.Minutes); d.TickEvening(1f / 60f);
                Assert.That(dome.Visible, Is.True, "at +30 the stars come");
                Assert.That(Quaternion.Angle(dome.Rotation, SkyFrame.Greve(d.Evening.Minutes)), Is.LessThan(0.5f));
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        // ---- the night turns (plan 25b) ----

        [Test]
        public void Apply_TheNight_StartsItsClock_AndTheDomeStandsAtMinuteZero()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                Assert.That(d.OnNight, Is.False);
                d.Night.Nudge(90f);
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                Assert.That(d.OnNight, Is.True); Assert.That(d.OnEvening, Is.False);
                Assert.That(d.Night.Minutes, Is.EqualTo(0f), "arriving restarts the clock");
                Assert.That(dome.Visible, Is.True);
                Assert.That(Quaternion.Angle(dome.Rotation, SkyFrame.Night(0f)), Is.LessThan(0.01f));
                SameSky(Pbr(profile), SkyFrame.Night(0f), "and the cube is the same sky");
                Assert.That(Quaternion.Angle(d.Light.SpaceRotation, SkyFrame.Night(0f)), Is.LessThan(0.01f));
                Assert.That(dome.PlanetGain, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void TickNight_OnADayBeach_DoesNothing()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                d.Apply(BeachPresets.For(Beach.CriqueAuMole));
                var domeBefore = dome.Rotation; var skyBefore = Pbr(profile).spaceRotation.value;
                for (var i = 0; i < 100; i++) d.TickNight(0.05f);
                Assert.That(dome.Rotation.Equals(domeBefore), Is.True); Assert.That(Pbr(profile).spaceRotation.value == skyBefore, Is.True);
                Assert.That(d.Night.Minutes, Is.EqualTo(0f));
                d.Night.Nudge(60f); d.TickNight(0.05f);   // even a nudged clock is not read off the night
                Assert.That(dome.Rotation.Equals(domeBefore), Is.True);
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void TickNight_OnTheNight_WritesTheDomeAndTheCube_AndNothingElse()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                profile.TryGet<Fog>(out var fog);
                fog.meanFreePath.value = 5f;   // a marker: ApplyLight would write the light's again
                d.Night.Nudge(60f);
                d.TickNight(0.05f);
                var want = SkyFrame.Night(60f + 0.05f / 60f);
                Assert.That(Quaternion.Angle(dome.Rotation, want), Is.LessThan(0.01f));
                SameSky(Pbr(profile), want, "the sky's cube on a step");
                Assert.That(Quaternion.Angle(d.Light.SpaceRotation, Quaternion.Euler(Pbr(profile).spaceRotation.value) * SkyFrame.MapToCube), Is.LessThan(0.01f), "the light keeps the rotation written");
                Assert.That(fog.meanFreePath.value, Is.EqualTo(5f), "not the whole ApplyLight");
                d.ApplyLight(d.Light);
                SameSky(Pbr(profile), want, "a later ApplyLight does not jump back");
                Assert.That(Quaternion.Angle(dome.Rotation, want), Is.LessThan(0.01f));
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void TickNight_BetweenTwoSteps_TurnsTheDome_AndLeavesTheCube()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                d.Night.Nudge(60f);
                d.TickNight(0.05f);   // the step the nudge asked for
                var pbr = Pbr(profile);
                var before = dome.Rotation;
                var marker = new Vector3(1f, 2f, 3f);
                pbr.spaceRotation.value = marker;
                d.TickNight(0.05f);
                Assert.That(dome.Rotation.Equals(before), Is.False, "the stars glide every frame");
                Assert.That(pbr.spaceRotation.value == marker, Is.True, "the cube is written once a step, not between");
                for (var i = 0; i < 40; i++) d.TickNight(0.05f);   // two seconds on
                Assert.That(pbr.spaceRotation.value == marker, Is.False, "and on the next step it is");
                Assert.That(Quaternion.Angle(Quaternion.Euler(pbr.spaceRotation.value), SkyFrame.CubeRotation(dome.Rotation)), Is.LessThan(0.05f), "never more than a step of 2 s (0.008 degrees) behind the dome");
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void TickNight_AtTheEndOfTheNight_StopsWithoutNaN()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                d.Night.Nudge(1000f);
                for (var i = 0; i < 10; i++) d.TickNight(0.1f);
                Assert.That(d.Night.Minutes, Is.EqualTo(NightClock.EndMinutes));
                var q = dome.Rotation;
                Assert.That(float.IsNaN(q.x + q.y + q.z + q.w), Is.False);
                var e = Pbr(profile).spaceRotation.value;
                Assert.That(float.IsNaN(e.x + e.y + e.z), Is.False);
                Assert.That(Quaternion.Angle(q, SkyFrame.Night(NightClock.EndMinutes)), Is.LessThan(0.01f));
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void LeavingTheNight_GivesTheDomeTheNextBeachsGain_AndComingBackRestartsTheClock()
        {
            var d = WornDresser(out var go, out var profile, out var dome, out var map);
            try
            {
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                d.Night.Nudge(100f); d.TickNight(0.05f);
                Assert.That(dome.Gain, Is.EqualTo(BeachPresets.For(Beach.MerDeLait).Light.StarsGain));
                d.Apply(BeachPresets.For(Beach.GrandePlage));
                Assert.That(d.OnNight, Is.False);
                Assert.That(dome.Gain, Is.EqualTo(0f)); Assert.That(dome.Visible, Is.False, "the pass is off by day");
                Assert.That(Pbr(profile).spaceEmissionMultiplier.value, Is.EqualTo(0f));
                var domeDay = dome.Rotation;
                d.TickNight(0.05f);
                Assert.That(dome.Rotation.Equals(domeDay), Is.True, "the night's clock no longer turns it");
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                Assert.That(d.OnNight, Is.True); Assert.That(d.Night.Minutes, Is.EqualTo(0f));
                Assert.That(Quaternion.Angle(dome.Rotation, SkyFrame.Night(0f)), Is.LessThan(0.01f));
                SameSky(Pbr(profile), dome.Rotation, "the stars and their Milky Way are the same rotation again");
            }
            finally { Object.DestroyImmediate(map); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void Apply_WritesTheFarFocus_ThroughTheGazeWhenThereIsOne()
        {
            var d = SkyDresser(out var go, out var profile, out var volume);
            var gazeGo = new GameObject("gaze");
            try
            {
                var dof = profile.Add<DepthOfField>(true);
                dof.farFocusStart.value = 2f; dof.farFocusEnd.value = 25f;
                // no gaze: straight to the profile
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                Assert.That(dof.farFocusStart.value, Is.EqualTo(3000f)); Assert.That(dof.farFocusEnd.value, Is.EqualTo(9000f));
                d.Apply(BeachPresets.For(Beach.GrandePlage));
                Assert.That(dof.farFocusStart.value, Is.EqualTo(2f)); Assert.That(dof.farFocusEnd.value, Is.EqualTo(25f));
                // with a gaze: through it, so that it comes back to the new rest
                var gaze = gazeGo.AddComponent<SeaGaze>(); gaze.Volume = volume; gaze.Ensure();
                d.Gaze = gaze;
                d.Apply(BeachPresets.For(Beach.MerDeLait));
                Assert.That(dof.farFocusStart.value, Is.EqualTo(3000f)); Assert.That(dof.farFocusEnd.value, Is.EqualTo(9000f));
                gaze.Tick(1f); gaze.Restore();
                Assert.That(dof.farFocusEnd.value, Is.EqualTo(9000f), "the gaze rests on the night's focus");
                d.Apply(BeachPresets.For(Beach.CriqueAuMole));
                gaze.Restore();
                Assert.That(dof.farFocusStart.value, Is.EqualTo(2f)); Assert.That(dof.farFocusEnd.value, Is.EqualTo(25f));
            }
            finally { Call(d, "OnDestroy"); Object.DestroyImmediate(gazeGo); Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void ApplyLight_WritesTheLamp()
        {
            var d = EveningDresser(out var go, out _);
            var lampGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var material = new Material(Shader.Find("HDRP/Unlit"));
            try
            {
                lampGo.GetComponent<Renderer>().sharedMaterial = material;
                var lamp = lampGo.AddComponent<Lighthouse>(); lamp.Lamp = lampGo.GetComponent<Renderer>(); lamp.Ensure();
                d.Lamp = lamp;
                var s = OddState(); s.Lamp01 = 0.75f;
                d.ApplyLight(s);
                Assert.That(lamp.Lit01, Is.EqualTo(0.75f));
                s.Lamp01 = 0f; d.ApplyLight(s);
                Assert.That(lamp.Lit01, Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(lampGo); Object.DestroyImmediate(material); Object.DestroyImmediate(go); }
        }
        [Test]
        public void Clouds_AndTheUpTint_AreOnlyForAnEyeThatLooksUp()
        {
            // Sitting (Up01 0), a light that has clouds and a tint for the sky seen from below changes nothing of the sitting picture:
            // no cloud layer at all (its reflection warmed the sunset sea by a tenth, measured 2026-11-23) and the zenith's own tint.
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume;
                var s = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, 11f, false, Color.white, 1000f);
                s.ZenithTint = new Color(1f, 0.9f, 0.8f, 1f);
                s.UpTint = new Color(0.5f, 0.68f, 1f, 1f);
                s.Clouds = CloudState.None; s.Clouds.Cirrus = 0.7f;
                dresser.ApplyLight(s);
                profile.TryGet<VisualEnvironment>(out var env); profile.TryGet<CloudLayer>(out var cl); profile.TryGet<PhysicallyBasedSky>(out var pbr);
                Assert.That(dresser.Up01, Is.EqualTo(0f));
                Assert.That(env.cloudType.value, Is.EqualTo(0), "sitting: no cloud is drawn, reflected or lit");
                Assert.That(pbr.zenithTint.value, Is.EqualTo(s.ZenithTint), "sitting: the zenith's own tint, exactly");

                dresser.LookUp(0.5f);
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer));
                Assert.That(cl.opacity.value, Is.EqualTo(0.5f), "the whole layer fades in with the gaze");
                Assert.That(cl.layerA.opacityB.value, Is.EqualTo(0.7f), "the mix itself does not move: HDRP bakes it");
                var half = Color.Lerp(s.ZenithTint, s.ZenithTint * s.UpTint, 0.5f);
                Assert.That(pbr.zenithTint.value.r, Is.EqualTo(half.r).Within(1e-5f)); Assert.That(pbr.zenithTint.value.b, Is.EqualTo(half.b).Within(1e-5f));

                dresser.LookUp(1f);
                Assert.That(cl.opacity.value, Is.EqualTo(1f));
                Assert.That(pbr.zenithTint.value.r, Is.EqualTo(0.5f).Within(1e-5f)); Assert.That(pbr.zenithTint.value.g, Is.EqualTo(0.9f * 0.68f).Within(1e-5f));

                dresser.ApplyLight(s);   // the evening writes again while one lies there: the eye stays on the sky
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer));
                Assert.That(cl.opacity.value, Is.EqualTo(1f));
                Assert.That(pbr.zenithTint.value.r, Is.EqualTo(0.5f).Within(1e-5f));

                dresser.LookUp(0f);
                Assert.That(env.cloudType.value, Is.EqualTo(0), "seated again: gone");
                Assert.That(pbr.zenithTint.value, Is.EqualTo(s.ZenithTint), "and the zenith's own tint, exactly");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void LookUp_BeforeAnyLight_OrWithoutAVolume_WritesNothing()
        {
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var dresser = go.AddComponent<BeachDresser>();
                dresser.LookUp(1f);   // no volume: never throws
                var volume = go.AddComponent<Volume>(); volume.profile = profile; dresser.Volume = volume;
                profile.TryGet<PhysicallyBasedSky>(out var pbr);
                var before = pbr.zenithTint.value;
                dresser.LookUp(0.4f);   // no light applied yet: a default light's black tint must not reach the sky
                Assert.That(pbr.zenithTint.value, Is.EqualTo(before));
                dresser.LookUp(float.NaN);
                Assert.That(dresser.Up01, Is.EqualTo(0f), "not a number is not looking up");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void LookUp_BackToZero_GivesTheZenithsTintBitForBit()
        {
            // Unity's Color != is approximate (1e-5): after a last lying frame barely on the sky, "the same" was not the same, and the
            // sitting picture's zenith was a hair off what it was before lying down.
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume;
                var s = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, 11f, false, Color.white, 1000f);
                s.ZenithTint = new Color(0.6f, 0.7f, 0.8f, 1f);
                s.UpTint = new Color(0.5f, 0.68f, 1f, 1f);
                dresser.ApplyLight(s);
                profile.TryGet<PhysicallyBasedSky>(out var pbr);
                dresser.LookUp(1f);
                dresser.LookUp(1e-6f);
                dresser.LookUp(0f);
                var t = pbr.zenithTint.value;
                Assert.AreEqual(s.ZenithTint.r, t.r); Assert.AreEqual(s.ZenithTint.g, t.g); Assert.AreEqual(s.ZenithTint.b, t.b);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        static LightState CloudyDay()
        {
            var s = LightState.Day(new Vector3(30f, 0f, 0f), Color.white, 1000f, SkyKind.Physical, Color.black, Color.black, Color.black, 11f, false, Color.white, 1000f);
            s.ZenithTint = new Color(0.9f, 0.9f, 1f, 1f); s.UpTint = new Color(0.5f, 0.68f, 1f, 1f);
            s.Clouds = CloudState.None; s.Clouds.Cirrus = 0.7f;
            return s;
        }

        [Test]
        public void LookUp_WhileFading_TheSkysLightIsAskedForInSteps_NotEveryFrame()
        {
            // Measured on the built app, 2026-11-24: every value of the fade made HDRP render the sky's lighting again (a 1024 cubemap, its
            // convolution, the ambient probe), forty frames running, and four or five of them took two refreshes. The sky one sees fades
            // every frame; its light follows in eight steps (on demand while fading, on change again once the gaze has settled).
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume;
                int asked = 0;
                dresser.RequestSkyLight = () => asked++;
                profile.TryGet<PhysicallyBasedSky>(out var pbr); profile.TryGet<GradientSky>(out var gradient); profile.TryGet<CloudLayer>(out var cl);
                var s = CloudyDay();
                dresser.ApplyLight(s); dresser.ApplyLight(s);
                Assert.That(asked, Is.EqualTo(0), "sitting: nothing is asked");
                Assert.That(pbr.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnChanged));
                Assert.That(pbr.updateMode.overrideState, Is.False, "sitting: the update mode is not even claimed");

                for (int i = 1; i < 40; i++)
                {
                    dresser.LookUp(i / 40f);
                    Assert.That(cl.opacity.value, Is.EqualTo(i / 40f), "the sky one sees fades every frame");
                    Assert.That(pbr.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnDemand), "step " + i);
                    Assert.That(gradient.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnDemand), "the gradient sky too (la crique)");
                }
                Assert.That(asked, Is.InRange(6, 8), "the light in steps of an eighth");
                dresser.LookUp(1f);
                Assert.That(pbr.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnChanged), "settled: HDRP sees the change itself, once");
                int up = asked;
                dresser.ApplyLight(s);   // an evening write while lying
                Assert.That(asked, Is.EqualTo(up));

                for (int i = 39; i > 0; i--) dresser.LookUp(i / 40f);
                Assert.That(pbr.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnDemand));
                Assert.That(asked - up, Is.InRange(6, 8));
                dresser.LookUp(0f);
                Assert.That(pbr.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnChanged), "seated: as it was");
                Assert.That(gradient.updateMode.value, Is.EqualTo(EnvironmentUpdateMode.OnChanged));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }

        [Test]
        public void WarmSky_DrawsTheLayerForAFewFrames_ThenNothing()
        {
            // The first time HDRP draws its cloud layer costs 0.8 s on the built app (measured, 2026-11-24): paid at launch behind the
            // opening's black, not on the first L.
            var go = new GameObject("Dresser");
            var profile = CloudyProfile();
            try
            {
                var volume = go.AddComponent<Volume>(); volume.profile = profile;
                var dresser = go.AddComponent<BeachDresser>(); dresser.Volume = volume;
                dresser.RequestSkyLight = () => { };
                profile.TryGet<VisualEnvironment>(out var env); profile.TryGet<CloudLayer>(out var cl); profile.TryGet<PhysicallyBasedSky>(out var pbr);
                dresser.WarmSky(2);   // before any light: nothing to warm with, nothing happens
                Assert.That(env.cloudType.value, Is.EqualTo(0));
                var s = CloudyDay();
                dresser.ApplyLight(s);
                dresser.WarmSky(2);
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer));
                Assert.That(cl.opacity.value, Is.EqualTo(BeachDresser.MinUp), "drawn, and not to be seen");
                Assert.That(dresser.Up01, Is.EqualTo(0f), "the eye does not look up");
                Assert.That(pbr.zenithTint.value, Is.EqualTo(s.ZenithTint));
                dresser.TickWarm();
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer));
                dresser.TickWarm();
                Assert.That(env.cloudType.value, Is.EqualTo(0), "then the sitting sky again");
                dresser.TickWarm();   // nothing left to do
                Assert.That(env.cloudType.value, Is.EqualTo(0));

                var clear = s; clear.Clouds = CloudState.None;   // la mer de lait at launch: the layer is warmed all the same, for the beaches to come
                dresser.ApplyLight(clear);
                dresser.WarmSky(1);
                Assert.That(env.cloudType.value, Is.EqualTo((int)CloudType.CloudLayer));
                dresser.TickWarm();
                Assert.That(env.cloudType.value, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(profile); }
        }
    }
}
