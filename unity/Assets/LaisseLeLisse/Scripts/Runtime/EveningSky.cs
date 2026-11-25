using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The light of the grève's evening as a pure function of the minute (0 is the disc's centre on the horizon). The sky
    /// turns by <see cref="SunPath"/> (<see cref="SkyFrame.Greve"/> puts the real stars in it); what a formula cannot give is in the table below, set by eye on 2026-11-18 against
    /// reference photographs of a sunset (one at minus 33 minutes, others at minus 4 and 3, one at the last light).
    /// </summary>
    public static class EveningSky
    {
        /// <summary>
        /// The sun above the air: HDRP's physical sky reddens and dims it by itself as it goes down, and takes its own light
        /// from it, so the lux never falls (the dusk sky would be black). A whiter, stronger sun than main's lit one gives the
        /// photograph's gold in the sky and main's sand at minus ten.
        /// </summary>
        static readonly Color Sun = new Color(1f, 0.88f, 0.7f);
        const float SunLux = 16000f;

        //                                          gold                  the disc goes         afterglow     dusk          blue hour
        static readonly float[] Minutes  = { -10f,  -4f,   -1.7f,  0f,    1.7f,   5f,    12f,   25f,    38f };
        /// <summary>Six stops in forty-eight minutes: the eye opens as the light goes, and the horizon keeps its glow.</summary>
        static readonly float[] Exposure = { 11f,   10.9f, 10.75f, 10.6f, 10.35f, 9.7f,  8.4f,  6.6f,   5f };
        /// <summary>The fills stand for the sky's light on the sand: falling in lux, holding on screen once the sun is gone.</summary>
        static readonly float[] Fill     = { 1f,    0.93f, 0.84f,  0.8f,  0.76f,  0.65f, 0.3f,  0.12f,  0.06f };
        static readonly Color[] FillTint =
        {
            Color.white, Color.white, Color.white, Color.white, new Color(0.95f, 0.95f, 1f),
            new Color(0.8f, 0.88f, 1.05f), new Color(0.6f, 0.78f, 1.15f), new Color(0.45f, 0.68f, 1.25f), new Color(0.4f, 0.62f, 1.3f),
        };
        /// <summary>The glow round the disc, 2 degrees wide: left on, a ball would stand on the horizon twelve minutes after sunset.</summary>
        static readonly float[] Flare    = { 1f,    1f,    1f,     0.5f,  0f,     0f,    0f,    0f,     0f };
        /// <summary>The stars are there all along; this is only kept at 0 while the sun is up. The exposure brings them out, the evening star first.
        /// The dome's gain, by eye, 2026-11-24 (Vega alone at +12, the bright ones at +25; the old numbers were a cube's).</summary>
        static readonly float[] Stars    = { 0f,    0f,    0f,     0f,    0f,     8f,    12f,   18f,    45f };
        static readonly float[] Lamp     = { 0f,    0f,    0f,     0f,    0f,     1f,    1f,    1f,     1f };
        /// <summary>Plan 25: the stops the eye opens by lying down (the sky above 45 degrees is black at the sunset's exposure), by eye, 2026-11-23.</summary>
        static readonly float[] ZenithEv = { 3f,    3f,    3f,     3f,    3f,     2.5f,  2.5f,  2f,     0f };   // the night as it is: opened by 1 it was a royal blue and the stars were lost in it
        /// <summary>Plan 25: the zenith's tint for an eye that looks up: slate blue until dusk, the night's own blue after (by eye, 2026-11-23).</summary>
        static readonly Color[] UpTint =
        {
            BeachPresets.GreveUpTint, BeachPresets.GreveUpTint, BeachPresets.GreveUpTint, BeachPresets.GreveUpTint, BeachPresets.GreveUpTint,
            BeachPresets.GreveUpTint, BeachPresets.GreveUpTint, new Color(0.75f, 0.84f, 1f, 1f), Color.white,
        };
        static readonly float[] Gleam    = { 1f,    1f,    1f,     0.9f,  0.8f,   0.65f, 0.55f, 0.45f,  0.4f };

        /// <summary>The green flash's own glow: small and faint, a dot on the horizon, not a sun come back.</summary>
        public const float FlashFlare = 0.1f, FlashFlareSizeDeg = 0.5f;

        public static readonly LightTrack Track = BuildTrack();

        static LightTrack BuildTrack()
        {
            var keys = new (float, LightState)[Minutes.Length];
            for (var i = 0; i < keys.Length; i++) keys[i] = (Minutes[i], Key(i));
            return new LightTrack(keys);
        }

        static LightState Key(int i)
        {
            var s = LightState.Day(Vector3.zero, Sun, SunLux, SkyKind.Physical, Color.black, Color.black, Color.black, Exposure[i], false, Color.white, 1000f);
            s.FillScale = Fill[i]; s.FillTint = FillTint[i]; s.SunFlare = Flare[i];
            s.StarsGain = Stars[i]; s.GlowGain = 0f; s.PlanetGain = 1f;   // forty minutes after sunset there is no Milky Way to see; the evening star is in the dome
            s.Lamp01 = Lamp[i]; s.Gleam = Gleam[i]; s.ZenithEv = ZenithEv[i];
            s.Clouds = BeachPresets.GreveClouds();   // plan 25: the same clouds on every key
            s.UpTint = UpTint[i];
            return s;
        }

        /// <summary>
        /// The state at a minute from sunset. greenFlash01 turns the disc and its glow green and draws the glow in to a dot;
        /// the sun's own colour is left alone (the sky takes its colour from it).
        /// </summary>
        public static LightState At(float minutes, float greenFlash01 = 0f)
        {
            var s = Track.At(minutes);
            s.SunRotation = SunPath.LightRotation(minutes);
            s.SpaceRotation = SkyFrame.Greve(minutes);
            if (greenFlash01 > 0f)
            {
                s.SunDiscTint = Color.Lerp(s.SunDiscTint, GreenFlash.Tint, greenFlash01);
                s.SunFlare = Mathf.Lerp(s.SunFlare, FlashFlare, greenFlash01);
                s.SunFlareSizeDeg = FlashFlareSizeDeg;
            }
            return s;
        }
    }
}
