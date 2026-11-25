using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class BeachPresetTests
    {
        [Test]
        public void Presets_DefaultBeachIsTodaysScene()
        {
            var p = BeachPresets.For(Beach.GreveDuSoir);
            Assert.That(Quaternion.Angle(p.Light.SunRotation, Quaternion.Euler(6f, 180f, 0f)), Is.LessThan(0.001f));
            Assert.That(p.Light.SunLux, Is.EqualTo(12000f));
            Assert.That(p.Light.ExposureEv, Is.EqualTo(11f));
            Assert.That(p.Light.Sky, Is.EqualTo(SkyKind.Physical));
            Assert.That(p.IslandVisible, Is.True);
            Assert.That(p.NameFr, Is.EqualTo("La grève du soir"));
        }

        [Test]
        public void Presets_ThreeDistinctMoods()
        {
            var a = BeachPresets.For(Beach.GreveDuSoir); var b = BeachPresets.For(Beach.CriqueAuMole); var c = BeachPresets.For(Beach.GrandePlage);
            Assert.That(b.Light.Sky, Is.EqualTo(SkyKind.Gradient)); Assert.That(b.Light.FogOn, Is.True); Assert.That(b.IslandVisible, Is.False);
            Assert.That(c.Light.SunLux, Is.GreaterThan(a.Light.SunLux * 4f), "sunny afternoon is far brighter than sunset");
            Assert.That(c.Light.ExposureEv, Is.GreaterThan(a.Light.ExposureEv));
            Assert.That(a.Light.SunRotation.eulerAngles.x, Is.LessThan(b.Light.SunRotation.eulerAngles.x).And.LessThan(c.Light.SunRotation.eulerAngles.x), "the sunset sun is lowest");
            Assert.That(b.SandColor.grayscale, Is.LessThan(a.SandColor.grayscale).And.LessThan(c.SandColor.grayscale), "wet grey sand is darkest");
        }

        [Test]
        public void TheNight_IsTheDarkest()
        {
            var n = BeachPresets.For(Beach.MerDeLait);
            Assert.That(n.NameFr, Is.EqualTo("La mer de lait")); Assert.That(n.NameEn, Is.EqualTo("The milky sea"));
            foreach (var b in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage })
                Assert.That(n.Light.ExposureEv, Is.LessThan(BeachPresets.For(b).Light.ExposureEv), b.ToString());
            Assert.That(n.Light.FillScale, Is.EqualTo(0.003f)); Assert.That(n.Light.SunFlare, Is.EqualTo(0f));
            Assert.That(n.IslandVisible, Is.False); Assert.That(n.AmbientVolume, Is.EqualTo(0.30f));
        }

        [Test]
        public void Presets_OnlyTheGreveHasAnEvening()
        {
            Assert.That(BeachPresets.For(Beach.GreveDuSoir).Evening, Is.True);
            Assert.That(BeachPresets.For(Beach.CriqueAuMole).Evening, Is.False);
            Assert.That(BeachPresets.For(Beach.GrandePlage).Evening, Is.False);
            Assert.That(BeachPresets.For(Beach.MerDeLait).Evening, Is.False);
        }

        [Test]
        public void Presets_SwellsDiffer()
        {
            var a = BeachPresets.For(Beach.GreveDuSoir); var b = BeachPresets.For(Beach.CriqueAuMole); var c = BeachPresets.For(Beach.GrandePlage);
            Assert.That(c.SwellWaveLength, Is.GreaterThan(a.SwellWaveLength).And.GreaterThan(b.SwellWaveLength), "rollers are the longest");
            Assert.That(b.SwellRepetition, Is.GreaterThan(a.SwellRepetition), "chop has more crests");
            Assert.That(a.SwellAmplitude, Is.LessThan(c.SwellAmplitude), "the sunset sea is gentler than the rollers");
            Assert.That(a.SwellAmplitude, Is.GreaterThanOrEqualTo(0.2f), "but visible from the sand (2026-11-06)");
            foreach (var p in new[] { a, b, c, BeachPresets.For(Beach.MerDeLait) }) { Assert.That(p.SwellAmplitude, Is.InRange(0.05f, 0.35f), "above 0.35 the swash reaches the pebbles within reach (plan 5 geometry)"); Assert.That(p.FoamAmount, Is.InRange(0f, 1f)); }
        }

        [Test]
        public void Presets_SwashAllowanceFollowsTheBaseSwell()
        {
            var a = BeachPresets.For(Beach.GreveDuSoir); var b = BeachPresets.For(Beach.CriqueAuMole); var c = BeachPresets.For(Beach.GrandePlage);
            Assert.That(b.SwashAllowance, Is.GreaterThan(a.SwashAllowance), "the cove's chop (wind 11) laps higher than the sunset sea (wind 7)");
            Assert.That(a.SwashAllowance, Is.GreaterThanOrEqualTo(c.SwashAllowance), "the big beach's base swell (wind 5) is the calmest");
            foreach (var p in new[] { a, b, c, BeachPresets.For(Beach.MerDeLait) }) Assert.That(p.SwashAllowance, Is.InRange(0.01f, 0.10f));
        }

        [Test]
        public void EveryPreset_KnowsItsBeach()
        {
            foreach (Beach b in System.Enum.GetValues(typeof(Beach)))
                Assert.That(BeachPresets.For(b).Beach, Is.EqualTo(b));
        }

        [Test]
        public void OnlyTheNight_HasPlanktonAndANightSky()
        {
            foreach (Beach b in System.Enum.GetValues(typeof(Beach)))
            {
                var p = BeachPresets.For(b);
                Assert.That(p.NightSky, Is.EqualTo(b == Beach.MerDeLait), b.ToString());
                Assert.That(p.Plankton, Is.EqualTo(b == Beach.MerDeLait ? 1f : 0f), b.ToString());
            }
            var n = BeachPresets.For(Beach.MerDeLait);
            Assert.That(n.Light.StarsGain, Is.GreaterThan(0f), "the dome is on at night"); Assert.That(n.Light.GlowGain, Is.GreaterThan(0f), "the Milky Way is lit");
            Assert.That(n.Light.PlanetGain, Is.EqualTo(0f), "no evening star at night"); Assert.That(n.Light.ExposureEv, Is.EqualTo(0.5f));
            Assert.That(Quaternion.Angle(n.Light.SpaceRotation, SkyFrame.Night(0f)), Is.LessThan(0.001f), "the night starts where its clock starts");
            Assert.That(Quaternion.Angle(n.Light.SunRotation, SunPath.LightRotation(110f)), Is.LessThan(0.001f));
            Assert.That(n.RingTint.b, Is.GreaterThan(n.RingTint.r), "blue rings on the milky sea");
            foreach (var b in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage })
            {
                var p = BeachPresets.For(b);
                Assert.That(p.FarFocus, Is.EqualTo(new Vector2(2f, 25f)), b.ToString());
                Assert.That(p.RingTint, Is.EqualTo(new Color(1f, 0.96f, 0.88f)), b.ToString());
                Assert.That(p.Light.StarsGain, Is.EqualTo(0f), b.ToString());
                Assert.That(p.Light.GlowGain, Is.EqualTo(0f), "no other beach has a Milky Way: " + b);
            }
            Assert.That(n.FarFocus.y, Is.GreaterThan(1000f), "the horizon is not blurred at night");
            Assert.That(n.FarFocus.x, Is.GreaterThanOrEqualTo(1000f), "the sky is a kilometre away to the depth of field: a blur that starts before it turns the stars into blots");
        }
    }
}
