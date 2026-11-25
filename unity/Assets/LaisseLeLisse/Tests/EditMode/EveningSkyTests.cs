using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class EveningSkyTests
    {
        [Test]
        public void Track_CoversTheWholeClock()
        {
            Assert.That(EveningSky.Track.Start, Is.LessThanOrEqualTo(EveningClock.StartMinutes));
            Assert.That(EveningSky.Track.End, Is.GreaterThanOrEqualTo(38f), "the last key is at +38; the track clamps after it");
            Assert.That(EveningSky.At(EveningClock.EndMinutes).ExposureEv, Is.EqualTo(EveningSky.Track.At(EveningSky.Track.End).ExposureEv));
        }

        [Test]
        public void At_TurnsSunAndStarsTogether()
        {
            foreach (var m in new[] { -10f, -3f, 0f, 7f, 40f })
            {
                var s = EveningSky.At(m);
                Assert.That(Quaternion.Angle(s.SunRotation, SunPath.LightRotation(m)), Is.LessThan(0.01f));
                Assert.That(Quaternion.Angle(s.SpaceRotation, SkyFrame.Greve(m)), Is.LessThan(0.01f), "plan 25b: the real sky's frame, not SunPath.Turn alone");
            }
        }

        [Test]
        public void TheEvening_HasNoMilkyWay_AndTheEveningStar()
        {
            foreach (var m in new[] { -10f, -4f, -1.7f, 0f, 1.7f, 5f, 12f, 25f, 38f })
            {
                Assert.That(EveningSky.At(m).GlowGain, Is.EqualTo(0f), "no Milky Way forty minutes after sunset: " + m);
                Assert.That(EveningSky.At(m).PlanetGain, Is.EqualTo(1f), "the evening star is in the dome: " + m);
            }
        }

        [Test]
        public void At_TheSunLightsTheSkyAllEvening_AndItsGlowGoesWithTheDisc()
        {
            // HDRP's physical sky takes its light from the sun's lux: turned off under the horizon, the dusk would be black.
            Assert.That(EveningSky.At(20f).SunLux, Is.EqualTo(EveningSky.At(-10f).SunLux));
            Assert.That(EveningSky.At(-10f).SunLux, Is.GreaterThan(0f));
            Assert.That(EveningSky.At(-5f).SunFlare, Is.EqualTo(1f), "the glowing ball before the disc touches the sea");
            Assert.That(EveningSky.At(0f).SunFlare, Is.InRange(0.2f, 0.8f), "half gone with half the disc");
            for (float m = 1.7f; m <= 40f; m += 0.5f) Assert.That(EveningSky.At(m).SunFlare, Is.EqualTo(0f), "no ball left over the horizon at " + m);
        }

        [Test]
        public void TheOpening_KeepsTheValidatedExposure_AndDuskStaysReadable()
        {
            Assert.That(EveningSky.At(-10f).ExposureEv, Is.EqualTo(11f), "main's exposure: the sand of the opening is main's (by eye, 2026-11-18)");
            Assert.That(EveningSky.At(-10f).FillScale, Is.EqualTo(1f));
            var dusk = EveningSky.At(38f);
            Assert.That(dusk.ExposureEv, Is.InRange(4f, 7f));
            // what lights the hand at blue hour is the fills: their light on screen (scale times two to the stops opened) does not fall under the opening's
            Assert.That(dusk.FillScale * Mathf.Pow(2f, 11f - dusk.ExposureEv), Is.GreaterThan(1f));
            Assert.That(dusk.FillTint.b, Is.GreaterThan(dusk.FillTint.r), "blue hour is blue");
        }

        [Test]
        public void ZenithEv_ByTheMinute()
        {
            Assert.That(EveningSky.At(-10f).ZenithEv, Is.EqualTo(3f).Within(1e-3f));
            Assert.That(EveningSky.At(8.5f).ZenithEv, Is.EqualTo(2.5f).Within(1e-3f));
            Assert.That(EveningSky.At(38f).ZenithEv, Is.EqualTo(0f).Within(1e-3f), "the night is looked at as it is: the stars want a dark sky (by eye, 2026-11-23)");
            Assert.That(EveningSky.At(31.5f).ZenithEv, Is.EqualTo(1f).Within(1e-3f));
        }

        [Test]
        public void UpTint_BlueUntilDusk_NoneByNight()
        {
            var blue = new Color(0.5f, 0.68f, 1f, 1f);
            Assert.That(EveningSky.At(-10f).UpTint, Is.EqualTo(blue));
            Assert.That(EveningSky.At(12f).UpTint, Is.EqualTo(blue));
            Assert.That(EveningSky.At(38f).UpTint, Is.EqualTo(Color.white), "the night's own blue");
            var dusk = EveningSky.At(25f).UpTint;
            Assert.That(dusk.r, Is.EqualTo(0.75f).Within(1e-4f)); Assert.That(dusk.g, Is.EqualTo(0.84f).Within(1e-4f)); Assert.That(dusk.b, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Exposure_NeverRises()
        {
            var last = float.MaxValue;
            for (var m = EveningClock.StartMinutes; m <= EveningClock.EndMinutes; m += 0.5f)
            {
                var e = EveningSky.At(m).ExposureEv;
                Assert.That(e, Is.LessThanOrEqualTo(last + 1e-5f), "at " + m);
                last = e;
            }
        }

        [Test]
        public void Fills_NeverRise()
        {
            var last = float.MaxValue;
            for (var m = EveningClock.StartMinutes; m <= EveningClock.EndMinutes; m += 0.5f)
            {
                var f = EveningSky.At(m).FillScale;
                Assert.That(f, Is.LessThanOrEqualTo(last + 1e-5f), "at " + m);
                last = f;
            }
        }

        [Test]
        public void Lamp_IsDarkBeforeSunset_LitAtDusk()
        {
            Assert.That(EveningSky.At(-5f).Lamp01, Is.EqualTo(0f));
            Assert.That(EveningSky.At(0f).Lamp01, Is.EqualTo(0f));
            Assert.That(EveningSky.At(10f).Lamp01, Is.GreaterThan(0.9f));
        }

        [Test]
        public void Stars_ComeAfterSunset()
        {
            Assert.That(EveningSky.At(-5f).StarsGain, Is.EqualTo(0f));
            Assert.That(EveningSky.At(0f).StarsGain, Is.EqualTo(0f));
            Assert.That(EveningSky.At(1.7f).StarsGain, Is.EqualTo(0f), "still 0 up to +1.7");
            Assert.That(EveningSky.At(30f).StarsGain, Is.GreaterThan(0f));
            Assert.That(EveningSky.At(38f).StarsGain, Is.GreaterThan(EveningSky.At(12f).StarsGain), "rising after");
        }

        [Test]
        public void GreenFlash_TintsTheDisc()
        {
            var m = SunPath.LastLightMinutes - 0.01f;
            var on = EveningSky.At(m, 1f); var off = EveningSky.At(m, 0f);
            Assert.That(on.SunDiscTint, Is.EqualTo(GreenFlash.Tint));
            Assert.That(on.SunColor, Is.EqualTo(off.SunColor), "the sky takes its colour from the sun's: a green light would turn the whole sky green");
            Assert.That(on.SunFlare, Is.EqualTo(EveningSky.FlashFlare)); Assert.That(on.SunFlareSizeDeg, Is.EqualTo(EveningSky.FlashFlareSizeDeg));
            Assert.That(off.SunFlareSizeDeg, Is.EqualTo(2f));
            Assert.That(off.SunDiscTint, Is.EqualTo(EveningSky.Track.At(m).SunDiscTint));
        }
    }
}
