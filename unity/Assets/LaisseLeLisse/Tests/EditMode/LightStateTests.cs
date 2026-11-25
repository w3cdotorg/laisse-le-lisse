using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class LightStateTests
    {
        static LightState A() => LightState.Day(new Vector3(10f, 20f, 0f), Color.red, 100000f, SkyKind.Physical,
            Color.black, Color.gray, Color.white, 11f, true, new Color(1f, 1f, 1f, 1f), 100f);
        static LightState B() => LightState.Day(new Vector3(50f, 20f, 0f), Color.blue, 0f, SkyKind.Gradient,
            Color.white, Color.gray, Color.black, 5f, false, Color.black, 300f);

        [Test]
        public void Day_FillsTheNeutralValues()
        {
            var s = A();
            Assert.That(Quaternion.Angle(s.SunRotation, Quaternion.Euler(10f, 20f, 0f)), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(s.SunColor, Is.EqualTo(Color.red));
            Assert.That(s.SunLux, Is.EqualTo(100000f));
            Assert.That(s.ExposureEv, Is.EqualTo(11f));
            Assert.That(s.FogOn, Is.True);
            Assert.That(s.FogMeanFreePath, Is.EqualTo(100f));
            Assert.That(s.ShadowDimmer, Is.EqualTo(1f));
            Assert.That(s.HorizonTint, Is.EqualTo(Color.white));
            Assert.That(s.ZenithTint, Is.EqualTo(Color.white));
            Assert.That(s.HorizonZenithShift, Is.EqualTo(0f));
            Assert.That(s.AerosolDensity, Is.EqualTo(LightState.DefaultAerosolDensity));
            Assert.That(s.AerosolTint, Is.EqualTo(new Color(0.9f, 0.9f, 0.9f)));
            Assert.That(s.StarsGain, Is.EqualTo(0f));
            Assert.That(s.GlowGain, Is.EqualTo(0f)); Assert.That(s.PlanetGain, Is.EqualTo(0f));
            Assert.That(Quaternion.Angle(s.SpaceRotation, Quaternion.identity), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(s.FillScale, Is.EqualTo(1f));
            Assert.That(s.FillTint, Is.EqualTo(Color.white));
            Assert.That(s.SunDiscTint, Is.EqualTo(Color.white));
            Assert.That(s.SunFlare, Is.EqualTo(1f), "HDRP's own flare"); Assert.That(s.SunFlareSizeDeg, Is.EqualTo(2f));
            Assert.That(s.Lamp01, Is.EqualTo(0f));
            Assert.That(s.Gleam, Is.EqualTo(1f));
            Assert.That(s.ZenithEv, Is.EqualTo(0f), "plan 25: no eye-opening unless a moment asks");
            var n = CloudState.None;
            Assert.That(s.Clouds.Any, Is.False, "plan 25: a day has no cloud unless a moment brings some");
            Assert.That(s.Clouds.Tint, Is.EqualTo(n.Tint)); Assert.That(s.Clouds.Lit, Is.EqualTo(n.Lit));
            Assert.That(s.Clouds.WindKmh, Is.EqualTo(n.WindKmh)); Assert.That(s.Clouds.Ev, Is.EqualTo(n.Ev));
        }

        [Test]
        public void Lerp_BlendsTheClouds()
        {
            var a = A(); var b = B();
            a.Clouds = CloudState.None; b.Clouds = CloudState.None; b.Clouds.Cirrus = 1f; b.Clouds.WindKmh = 20f;
            Assert.That(LightState.Lerp(a, b, 0.5f).Clouds.Cirrus, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(LightState.Lerp(a, b, 0.5f).Clouds.WindKmh, Is.EqualTo(20f), "from none the wind of the clouds that come");
            Assert.That(LightState.Lerp(a, b, 1f).Clouds.Cirrus, Is.EqualTo(1f));
        }

        [Test]
        public void Lerp_AtZeroIsA_AtOneIsB_HalfwayIsBetween()
        {
            var a = A(); var b = B();
            var z = LightState.Lerp(a, b, 0f); var o = LightState.Lerp(a, b, 1f); var h = LightState.Lerp(a, b, 0.5f);
            Assert.That(z.SunLux, Is.EqualTo(a.SunLux)); Assert.That(z.ExposureEv, Is.EqualTo(a.ExposureEv));
            Assert.That(z.SunColor, Is.EqualTo(a.SunColor));
            Assert.That(Quaternion.Angle(z.SunRotation, a.SunRotation), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(o.SunLux, Is.EqualTo(b.SunLux)); Assert.That(o.ExposureEv, Is.EqualTo(b.ExposureEv));
            Assert.That(o.SunColor, Is.EqualTo(b.SunColor));
            Assert.That(Quaternion.Angle(o.SunRotation, b.SunRotation), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(h.SunLux, Is.EqualTo(50000f).Within(1e-2f));
            var dim = b; dim.SunFlare = 0f; dim.SunFlareSizeDeg = 0.5f;
            var half = LightState.Lerp(a, dim, 0.5f);
            Assert.That(half.SunFlare, Is.EqualTo(0.5f).Within(1e-5f)); Assert.That(half.SunFlareSizeDeg, Is.EqualTo(1.25f).Within(1e-5f));
            Assert.That(h.ExposureEv, Is.EqualTo(8f).Within(1e-4f));
            Assert.That(h.FogMeanFreePath, Is.EqualTo(200f).Within(1e-3f));
            Assert.That(h.SunColor.r, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(h.SunColor.b, Is.EqualTo(0.5f).Within(1e-4f));
            var total = Quaternion.Angle(a.SunRotation, b.SunRotation);
            Assert.That(Quaternion.Angle(a.SunRotation, h.SunRotation), Is.EqualTo(total / 2f).Within(1e-2f));
            Assert.That(Quaternion.Angle(h.SunRotation, b.SunRotation), Is.EqualTo(total / 2f).Within(1e-2f));
        }

        [Test]
        public void Lerp_BlendsTheMilkyWaysGainAndTheEveningStar()
        {
            var a = A(); a.GlowGain = 0f; a.PlanetGain = 1f; a.StarsGain = 10f;
            var b = B(); b.GlowGain = 4f; b.PlanetGain = 0f; b.StarsGain = 0f;
            var h = LightState.Lerp(a, b, 0.5f);
            Assert.That(h.GlowGain, Is.EqualTo(2f).Within(1e-5f)); Assert.That(h.PlanetGain, Is.EqualTo(0.5f).Within(1e-5f)); Assert.That(h.StarsGain, Is.EqualTo(5f).Within(1e-5f));
            Assert.That(LightState.Lerp(a, b, 1f).GlowGain, Is.EqualTo(4f)); Assert.That(LightState.Lerp(a, b, 0f).PlanetGain, Is.EqualTo(1f));
        }

        [Test]
        public void Lerp_BlendsZenithEv()
        {
            var a = A(); a.ZenithEv = 1f;
            var b = B(); b.ZenithEv = 3f;
            Assert.That(LightState.Lerp(a, b, 0.5f).ZenithEv, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(LightState.Lerp(a, b, 0f).ZenithEv, Is.EqualTo(1f));
            Assert.That(LightState.Lerp(a, b, 1f).ZenithEv, Is.EqualTo(3f));
        }

        [Test]
        public void UpTint_IsWhiteByDay_AndBlends()
        {
            Assert.That(A().UpTint, Is.EqualTo(Color.white), "white: the sky seen from below is the sky as it is");
            var a = A(); a.UpTint = new Color(0.5f, 0.6f, 1f, 1f);
            var b = B(); b.UpTint = Color.white;
            Assert.That(LightState.Lerp(a, b, 0.5f).UpTint.r, Is.EqualTo(0.75f).Within(1e-5f));
        }

        [Test]
        public void Lerp_ClampsT()
        {
            var a = A(); var b = B();
            Assert.That(LightState.Lerp(a, b, -3f).SunLux, Is.EqualTo(a.SunLux));
            Assert.That(LightState.Lerp(a, b, 7f).SunLux, Is.EqualTo(b.SunLux));
            Assert.That(LightState.Lerp(a, b, 7f).Sky, Is.EqualTo(SkyKind.Gradient));
        }

        [Test]
        public void Lerp_KeepsSkyAndFogOfAUntilOne()
        {
            var a = A(); var b = B();
            var almost = LightState.Lerp(a, b, 0.999f);
            Assert.That(almost.Sky, Is.EqualTo(SkyKind.Physical));
            Assert.That(almost.FogOn, Is.True);
            var one = LightState.Lerp(a, b, 1f);
            Assert.That(one.Sky, Is.EqualTo(SkyKind.Gradient));
            Assert.That(one.FogOn, Is.False);
        }

        [Test]
        public void EmissiveScale_IsOneAtElevenEv_HalvesPerStopDown()
        {
            var s = A();
            s.ExposureEv = 11f; Assert.That(s.EmissiveScale, Is.EqualTo(1f).Within(1e-5f));
            s.ExposureEv = 10f; Assert.That(s.EmissiveScale, Is.EqualTo(0.5f).Within(1e-5f));
            s.ExposureEv = 8f; Assert.That(s.EmissiveScale, Is.EqualTo(0.125f).Within(1e-5f));
        }

        [Test]
        public void DefaultAerosolDensity_IsHdrps()
        {
            var sky = ScriptableObject.CreateInstance<PhysicallyBasedSky>();
            try { Assert.That(LightState.DefaultAerosolDensity, Is.EqualTo(sky.aerosolDensity.value).Within(1e-6f)); }
            finally { UnityEngine.Object.DestroyImmediate(sky); }
        }

        [Test]
        public void Track_ClampsOutside_InterpolatesBetween()
        {
            var a = A(); var b = B();
            var track = new LightTrack((0f, a), (10f, b));
            Assert.That(track.Start, Is.EqualTo(0f)); Assert.That(track.End, Is.EqualTo(10f));
            Assert.That(track.At(-5f).SunLux, Is.EqualTo(a.SunLux));
            Assert.That(track.At(99f).SunLux, Is.EqualTo(b.SunLux));
            Assert.That(track.At(5f).SunLux, Is.EqualTo(50000f).Within(1e-2f));
            Assert.That(track.At(2.5f).ExposureEv, Is.EqualTo(9.5f).Within(1e-4f));
        }

        [Test]
        public void Track_RefusesUnsortedOrEmpty()
        {
            var a = A();
            Assert.Throws<ArgumentException>(() => new LightTrack());
            Assert.Throws<ArgumentException>(() => new LightTrack((5f, a), (1f, a)));
        }

        [Test]
        public void Track_OneKeyIsConstant()
        {
            var track = new LightTrack((3f, A()));
            Assert.That(track.Start, Is.EqualTo(3f)); Assert.That(track.End, Is.EqualTo(3f));
            Assert.That(track.At(-100f).SunLux, Is.EqualTo(100000f));
            Assert.That(track.At(100f).SunLux, Is.EqualTo(100000f));
        }
    }
}
