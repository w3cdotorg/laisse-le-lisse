using UnityEngine;

namespace LaisseLeLisse
{
    public enum SkyKind { Physical, Gradient }

    /// <summary>
    /// Everything that makes one beach look and sound like itself (spec §3.2): sun, sky, exposure,
    /// fog, water, sand and ambient level. Pure data; BeachDresser applies it to the scene.
    /// Values chosen by eye on 2026-11-05 against the spec's moods.
    /// </summary>
    public readonly struct BeachPreset
    {
        public readonly Beach Beach;
        public readonly string NameFr, NameEn;
        public readonly LightState Light;      // sun, sky, exposure, fog (plan 19); a beach's day look
        public readonly float WaterWind, WaterChaos; public readonly Color WaterScattering;   // alpha 0 = leave the surface's own scattering
        public readonly Color SandColor;
        public readonly float AmbientVolume;
        public readonly bool IslandVisible;   // read on an evening beach only: the island and the lamp are la grève's (the dresser hides them wherever there is no evening)
        public readonly float SwellAmplitude, SwellWaveLength, SwellSpeed;   // the shore waves (plan 5): metres, metres, km/h (HDRP's unit)
        public readonly int SwellRepetition;
        public readonly float FoamAmount;                                     // WaterSurface.simulationFoamAmount, 0..1
        public readonly bool Evening;                                         // the beach whose light moves toward night (la grève only)
        public readonly float SwashAllowance;                                 // metres the sea surges above still water at the top of a run-up (plan 8c; until then the always-wet allowance), by eye
        public readonly Color RingTint;                                       // the rings a skipped stone leaves on the water (alpha: the builder's)
        public readonly Vector2 FarFocus;                                     // the depth of field's far focus at rest: start, end (metres)
        public readonly float Plankton;                                       // 0..1, the sea's own light (the night's only)
        public readonly bool NightSky;                                        // the night's sky turns (its clock) and its Milky Way is lit

        public BeachPreset(Beach beach, string nameFr, string nameEn, LightState light,
            float waterWind, float waterChaos, Color waterScattering, Color sandColor, float ambientVolume, bool islandVisible,
            float swellAmplitude, float swellWaveLength, float swellSpeed, int swellRepetition, float foamAmount, float swashAllowance, bool evening,
            Color ringTint, Vector2 farFocus, float plankton, bool nightSky)
        {
            RingTint = ringTint; FarFocus = farFocus; Plankton = plankton; NightSky = nightSky;
            Evening = evening;
            SwellAmplitude = swellAmplitude; SwellWaveLength = swellWaveLength; SwellSpeed = swellSpeed; SwellRepetition = swellRepetition; FoamAmount = foamAmount;
            SwashAllowance = swashAllowance;
            Beach = beach;
            NameFr = nameFr; NameEn = nameEn;
            Light = light;
            WaterWind = waterWind; WaterChaos = waterChaos; WaterScattering = waterScattering;
            SandColor = sandColor; AmbientVolume = ambientVolume; IslandVisible = islandVisible;
        }
    }

    public static class BeachPresets
    {
        static readonly Color Leave = new Color(0f, 0f, 0f, 0f);
        static readonly Color WarmRings = new Color(1f, 0.96f, 0.88f, 1f);   // warm white: the cold white read blue against the sunset (the builder's tint of plan 18)
        static readonly Vector2 DayFocus = new Vector2(2f, 25f);             // sharp from 2 m, the far blur full at 25 m: the hand's focus

        // Plan 25: the sky of each beach as one sees it lying down (all by eye, 2026-11-23). La mer de lait has no cloud: its Milky Way is the sky.
        /// <summary>
        /// La grève's cirrus with a few cumulus, the same on every key of the evening (a changed opacity bakes HDRP's layer again): the low
        /// sun sets them on fire, the dusk turns them red then dark against the first stars. At (0.25, 1) they were a curtain of flames.
        /// </summary>
        public static CloudState GreveClouds()
        {
            var c = CloudState.None;
            c.Cumulus = 0.2f; c.Cirrus = 0.7f; c.WindKmh = 15f; c.WindTowardDeg = 250f;
            return c;
        }

        /// <summary>The zenith over la grève while the eye looks up: slate blue behind the lit cirrus (opened by 3 stops, the sunset's zenith is a neutral grey without it).</summary>
        public static readonly Color GreveUpTint = new Color(0.5f, 0.68f, 1f, 1f);

        static LightState GreveLight()
        {
            var l = LightState.Day(new Vector3(6f, 180f, 0f), new Color(1f, 0.72f, 0.45f), 12000f,
                SkyKind.Physical, Color.black, Color.black, Color.black, 11f,
                false, Color.white, 1000f);
            l.Clouds = GreveClouds(); l.UpTint = GreveUpTint;   // the evening's keys carry the stops (EveningSky.ZenithEv)
            return l;
        }

        static LightState CriqueLight()
        {
            var l = LightState.Day(new Vector3(38f, 150f, 0f), new Color(0.80f, 0.82f, 0.86f), 9000f,
                SkyKind.Gradient, new Color(0.50f, 0.54f, 0.60f), new Color(0.70f, 0.72f, 0.75f), new Color(0.58f, 0.58f, 0.58f), 11.5f,
                true, new Color(0.75f, 0.77f, 0.80f), 600f);
            // an overcast with some shape in it: billows in the lid, no sun on them (lit, it was a storm; stratus and veil alone, a grey noise)
            l.Clouds = new CloudState { Cumulus = 0.5f, Stratus = 0.6f, Veil = 0.3f, Tint = new Color(0.6f, 0.62f, 0.66f), WindKmh = 20f, WindTowardDeg = 290f, Lit = false };
            return l;
        }

        static readonly BeachPreset GreveDuSoir = new BeachPreset(Beach.GreveDuSoir, "La grève du soir", "The evening shore",
            GreveLight(),
            7f, 0.35f, Leave, new Color(0.80f, 0.68f, 0.50f), 0.375f, true,   // warmer sand since plan 6b (Journey); volume by ear, 2026-11-16: the sea a little too loud against the hand (was 0.5 / 0.45 / 0.6, set by measurement)
            0.25f, 8f, 6f, 6, 0.35f, 0.07f, true,
            WarmRings, DayFocus, 0f, false);   // gentle backwash; the sea surges 7 cm up the shingle (plan 8c); base swell calmed (wind 10 → 7) so the shore waves lead (by eye, 2026-11-05)

        static readonly BeachPreset CriqueAuMole = new BeachPreset(Beach.CriqueAuMole, "La crique au môle", "The breakwater cove",
            CriqueLight(),
            11f, 0.6f, new Color(0.08f, 0.14f, 0.15f), new Color(0.46f, 0.43f, 0.39f), 0.34f, false,   // volume by ear, 2026-11-16 (was 0.45, set by measurement)
            0.20f, 5f, 7f, 8, 0.5f, 0.09f, false,
            WarmRings, DayFocus, 0f, false);    // lapping chop; the cove's sea surges higher (9 cm) than the sunset sea (plan 8c)

        // Plan 25: lying down, the zenith is a dark navy at 14 EV and a true blue 1.5 stops brighter (by eye, 2026-11-23).
        static LightState GrandePlageLight()
        {
            var l = LightState.Day(new Vector3(52f, 160f, 0f), new Color(1f, 0.97f, 0.92f), 80000f,
                SkyKind.Physical, Color.black, Color.black, Color.black, 14f,
                false, Color.white, 1000f);
            l.ZenithEv = 1.5f;
            // one big white cumulus on the summer's blue and a trace of cirrus (at (1, 0.6) HDRP's mix gave the cumulus 0.62 and streaked the blue)
            l.Clouds = new CloudState { Cumulus = 0.8f, Cirrus = 0.2f, Tint = Color.white, WindKmh = 25f, WindTowardDeg = 250f, Lit = true };
            return l;
        }

        static readonly BeachPreset GrandePlage = new BeachPreset(Beach.GrandePlage, "La grande plage", "The big beach",
            GrandePlageLight(),
            5f, 0.25f, new Color(0.05f, 0.22f, 0.28f), new Color(0.88f, 0.80f, 0.62f), 0.45f, false,   // warmer sand since plan 6b (Journey); volume by ear, 2026-11-16 (was 0.6, set by measurement)
            0.35f, 12f, 6f, 5, 0.6f, 0.07f, false,
            WarmRings, DayFocus, 0f, false);   // long rollers; a 7 cm surge

        // The night (plan 20): the sun well under the horizon (110 minutes of the sunset's turn), the Milky Way's cube lit and the real stars, the lowest exposure (0.5 EV), faint blue fills. By eye, 2026-11-18.
        static LightState NightLight()
        {
            var l = LightState.Day(new Vector3(-17f, 180f, 0f), new Color(1f, 0.88f, 0.7f), 16000f,
                SkyKind.Physical, Color.black, Color.black, Color.black, 0.5f,
                false, Color.white, 1000f);
            l.SunRotation = SunPath.LightRotation(110f); l.SpaceRotation = SkyFrame.Night(0f); l.StarsGain = 5f; l.GlowGain = 3f; l.PlanetGain = 0f;   // by eye, 2026-11-24: the real sky; at 2 and 2 the stars were lost, at 10 they were dots of one size
            l.FillScale = 0.003f; l.FillTint = new Color(0.4f, 0.6f, 1.3f); l.SunFlare = 0f;
            return l;
        }

        static readonly BeachPreset MerDeLait = new BeachPreset(Beach.MerDeLait, "La mer de lait", "The milky sea",
            NightLight(),
            4f, 0.2f, Leave, new Color(0.70f, 0.68f, 0.62f), 0.30f, false,
            0.20f, 6f, 5f, 6, 0.3f, 0.07f, false,
            new Color(0.45f, 0.85f, 1f, 1f), new Vector2(3000f, 9000f), 1f, true);   // a slow, low swell; a 7 cm surge. The far focus: the sky is a kilometre away to the depth of field (the far plane): a far blur that starts before it turns every star into a blot, sitting too (by eye, 2026-11-24)

        public static BeachPreset For(Beach beach)
        {
            switch (beach)
            {
                case Beach.CriqueAuMole: return CriqueAuMole;
                case Beach.GrandePlage: return GrandePlage;
                case Beach.MerDeLait: return MerDeLait;
                default: return GreveDuSoir;
            }
        }
    }
}
