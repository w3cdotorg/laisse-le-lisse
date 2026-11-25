using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class AmbientBedTests
    {
        static AudioClip Clip(string name) => AudioClip.Create(name, 44100, 1, 44100, false);

        static AudioClip[] Waves(int sea, int n)
        {
            var w = new AudioClip[n];
            for (int k = 0; k < n; k++) w[k] = Clip("wave" + sea + "_" + k);
            return w;
        }

        static SoundBank MakeBank(bool seas1Empty = false, bool gulls = true, bool far = true, bool wind = true, int waves = 3)
        {
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            for (int i = 0; i < 4; i++)
            {
                if (i == 1 && seas1Empty) continue;
                bank.Seas[i] = new SoundBank.Sea { Waves = Waves(i, waves), Far = far ? Clip("far" + i) : null };
            }
            bank.Wind = wind ? Clip("wind") : null;
            bank.Gulls = gulls ? new[] { Clip("gull0"), Clip("gull1"), Clip("gull2") } : new AudioClip[0];
            return bank;
        }

        static void DestroyBank(SoundBank bank)
        {
            if (bank == null) return;
            foreach (var s in bank.Seas)
            {
                if (s.Waves != null) foreach (var w in s.Waves) Object.DestroyImmediate(w);
                Object.DestroyImmediate(s.Far);
            }
            Object.DestroyImmediate(bank.Wind);
            foreach (var g in bank.Gulls) Object.DestroyImmediate(g);
            Object.DestroyImmediate(bank);
        }

        static AmbientBed MakeBed(out GameObject go, SoundBank bank)
        {
            go = new GameObject("Bed");
            var bed = go.AddComponent<AmbientBed>();
            bed.Bank = bank;
            bed.Ensure();
            return bed;
        }

        static void Destroy(GameObject go, AmbientBed bed)
        {
            if (bed != null) bed.ReleaseFallback();
            if (go != null) Object.DestroyImmediate(go);
        }

        [Test]
        public void SetVolume_WritesThroughToEverySourceAtOnce()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GrandePlage, 1);
                bed.SetVolume(1f);
                bed.Tick(1f, 0.02f);
                bed.Tick(1.5f, 0.5f);   // the wave started inside its clip has faded in
                Assert.That(bed.Waves[0].volume, Is.GreaterThan(0f));
                Assert.That(bed.Far.volume, Is.GreaterThan(0f));
                Assert.That(bed.Wind.volume, Is.GreaterThan(0f));
                bed.SetVolume(0f);
                Assert.That(bed.Waves[0].volume, Is.EqualTo(0f));
                Assert.That(bed.Waves[1].volume, Is.EqualTo(0f));
                Assert.That(bed.Far.volume, Is.EqualTo(0f));
                Assert.That(bed.Wind.volume, Is.EqualTo(0f));
                Assert.That(bed.Volume, Is.EqualTo(0f));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void WithoutABank_PlaysBrownNoiseAtTodaysLevel()
        {
            GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, null);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.SetVolume(BeachPresets.For(Beach.GreveDuSoir).AmbientVolume);
                bed.Tick(1f, 0.02f);
                Assert.That(bed.Recorded, Is.False);
                Assert.That(bed.Waves[0].clip.name, Is.EqualTo("BrownNoise"));
                Assert.That(bed.Waves[0].volume, Is.EqualTo(0.2f).Within(1e-4f));
                Assert.That(bed.Far.clip == null);
                Assert.That(bed.Wind.clip == null);
                Assert.That(bed.NextGullIn, Is.EqualTo(float.PositiveInfinity));
            }
            finally { Destroy(go, bed); }
        }

        [Test]
        public void WithABeachMissingItsWaves_FallsBackForThatBeachOnly()
        {
            var bank = MakeBank(seas1Empty: true); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                Assert.That(bed.Recorded, Is.True);
                bed.SetBeach(Beach.CriqueAuMole, 1);
                Assert.That(bed.Recorded, Is.False);
                Assert.That(bed.Waves[0].clip.name, Is.EqualTo("BrownNoise"));
                bed.SetBeach(Beach.GreveDuSoir, 1);
                Assert.That(bed.Recorded, Is.True);
                Assert.That(bed.Waves[0].clip == null, "the brown noise is gone with the beach that needed it");
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void SetBeach_StopsBothWaveVoices_AndTheNextTickFiresTheNewBeachsWave()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.Tick(5f, 0.1f);
                Assert.That(bed.WavesPlayed, Is.EqualTo(1));
                bed.SetBeach(Beach.GrandePlage, 1);
                Assert.That(bed.Waves[0].clip == null && bed.Waves[1].clip == null, Is.True);
                Assert.That(bed.Far.clip, Is.SameAs(bank.Seas[2].Far));
                Assert.That(bed.Wind.clip, Is.SameAs(bank.Wind));
                bed.Tick(5.1f, 0.1f);
                Assert.That(System.Array.IndexOf(bank.Seas[2].Waves, bed.Waves[bed.LastWaveVoice].clip), Is.GreaterThanOrEqualTo(0));
                bed.SetBeach(Beach.GreveDuSoir, 1);
                Assert.That(bed.Wind.clip == null, "no wind on la grève");
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_OneEveryNineSeconds_AlternatingVoices_NeverTheSameClipTwice()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                int seen = 0, lastVoice = -1; AudioClip lastClip = null;
                for (float t = 0f; t <= 90f; t += 0.5f)
                {
                    bed.Tick(t, 0.5f);
                    if (bed.WavesPlayed == seen) continue;
                    seen = bed.WavesPlayed;
                    Assert.That(bed.LastWaveVoice, Is.EqualTo(AmbientMix.WaveIndexAt(t) & 1));
                    if (lastVoice >= 0) Assert.That(bed.LastWaveVoice, Is.Not.EqualTo(lastVoice));
                    Assert.That(bed.LastWaveClip, Is.Not.SameAs(lastClip));
                    Assert.That(bed.Waves[bed.LastWaveVoice].clip, Is.SameAs(bed.LastWaveClip));
                    lastVoice = bed.LastWaveVoice; lastClip = bed.LastWaveClip;
                }
                Assert.That(bed.WavesPlayed, Is.EqualTo(11));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_AFirstTickInsideTheCycle_StartsInsideTheWave()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.SetVolume(1f);
                bed.Tick(4.0f, 0.02f);
                Assert.That(bed.LastWaveOffset, Is.EqualTo(5.0f).Within(1e-3f));
                Assert.That(bed.Waves[bed.LastWaveVoice].volume, Is.EqualTo(0f), "a wave started inside its clip fades in");
                for (int i = 0; i < 30; i++) bed.Tick(4.02f + 0.02f * i, 0.02f);
                Assert.That(bed.Waves[bed.LastWaveVoice].volume, Is.GreaterThan(0.5f));
                // a wave started on time is at its level at once
                bed.SetBeach(Beach.GreveDuSoir, 2);
                bed.Tick(AmbientMix.WaveStart(3), 0.02f);
                Assert.That(bed.LastWaveOffset, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(bed.Waves[bed.LastWaveVoice].volume, Is.GreaterThan(0.5f));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_WithOneClipOnly_ItPlaysEveryCycle()
        {
            var bank = MakeBank(waves: 1); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                Assert.DoesNotThrow(() => { for (float t = 0f; t <= 40f; t += 0.5f) bed.Tick(t, 0.5f); });
                Assert.That(bed.WavesPlayed, Is.EqualTo(5));
                Assert.That(bed.LastWaveClip, Is.SameAs(bank.Seas[0].Waves[0]));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_WithNullSlots_SkipsThem()
        {
            var bank = MakeBank(waves: 3); GameObject go = null; AmbientBed bed = null;
            try
            {
                Object.DestroyImmediate(bank.Seas[0].Waves[1]);
                bank.Seas[0].Waves[1] = null;
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                for (float t = 0f; t <= 90f; t += 0.5f) { bed.Tick(t, 0.5f); if (bed.WavesPlayed > 0) Assert.That(bed.LastWaveClip == null, Is.False); }
                Assert.That(bed.WavesPlayed, Is.EqualTo(11));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void ABeachWithOnlyFarMissing_StillPlaysWavesAndWind()
        {
            var bank = MakeBank(far: false); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GrandePlage, 1);
                bed.SetVolume(1f); bed.Tick(1f, 0.02f);
                Assert.That(bed.Recorded, Is.True);
                Assert.That(bed.Far.clip == null && bed.Far.volume == 0f, Is.True);
                Assert.That(bed.Wind.clip == null, Is.False);
                Assert.That(bed.Wind.volume, Is.GreaterThan(0f));
                Assert.That(bed.WavesPlayed, Is.EqualTo(1));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void ABeachWithOnlyWindMissing_StillPlaysWavesAndFar()
        {
            var bank = MakeBank(wind: false); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GrandePlage, 1);
                bed.SetVolume(1f); bed.Tick(1f, 0.02f);
                Assert.That(bed.Recorded, Is.True);
                Assert.That(bed.Wind.clip == null && bed.Wind.volume == 0f, Is.True);
                Assert.That(bed.Far.volume, Is.GreaterThan(0f));
                Assert.That(bed.WavesPlayed, Is.EqualTo(1));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Volume_StartsAtZero_AndEverySourceIsBornSilent()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                Assert.That(bed.Volume, Is.EqualTo(0f));
                var sources = go.GetComponentsInChildren<AudioSource>();
                Assert.That(sources.Length, Is.EqualTo(6));
                foreach (var v in sources) Assert.That(v.volume, Is.EqualTo(0f), v.name + " must not default to 1.0");
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void WaveVolume_IsMasterTimesGainTimesFade_AndClamped()
        {
            Assert.That(AmbientBed.WaveVolume(1f, 1.5f, 1f), Is.EqualTo(1f));
            Assert.That(AmbientBed.WaveVolume(1f, 1.5f, 0f), Is.EqualTo(0f));
            Assert.That(AmbientBed.WaveVolume(0.5f, 0.8f, 0.5f), Is.EqualTo(0.2f).Within(1e-5f));
        }

        [Test]
        public void Waves_AWaveStartedInsideItsClip_FadesInOverAThirdOfASecond()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.SetVolume(1f);
                bed.Tick(4.0f, 0.02f);
                Assert.That(bed.Waves[bed.LastWaveVoice].volume, Is.EqualTo(0f));
                for (int i = 1; i <= 15; i++) bed.Tick(4.0f + 0.02f * i, 0.02f);
                Assert.That(bed.Waves[bed.LastWaveVoice].volume, Is.GreaterThan(0.7f));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_TheFirstTickAtZero_StartsOneSecondInside()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.Tick(0f, 0.02f);
                Assert.That(bed.LastWaveOffset, Is.EqualTo(1.0f).Within(1e-3f));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_AHitch_FiresOneWaveNotABurst()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.Tick(0f, 0.02f);
                bed.Tick(100f, 100f);
                Assert.That(bed.WavesPlayed, Is.EqualTo(2));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_TheNextWaveDoesNotCutTheOneStillRinging()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.Tick(0f, 0.02f);
                var first = bed.Waves[0].clip;
                Assert.That(first == null, Is.False);
                bed.Tick(AmbientMix.WaveStart(1), 0.02f);
                Assert.That(bed.LastWaveVoice, Is.EqualTo(1));
                Assert.That(bed.Waves[0].clip, Is.SameAs(first));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_NeverLoop_EvenAfterTheFallbackLooped()
        {
            var bank = MakeBank(seas1Empty: true); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.CriqueAuMole, 1);
                Assert.That(bed.Waves[0].loop, Is.True, "the brown noise loops");
                bed.SetBeach(Beach.GreveDuSoir, 1);
                bed.Tick(0f, 0.02f);
                Assert.That(bed.Waves[0].loop, Is.False);
                Assert.That(bed.Waves[bed.LastWaveVoice].loop, Is.False);
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void TheNight_WithoutItsSea_PlaysTheBrownNoiseAndThrowsNothing()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                foreach (var w in bank.Seas[3].Waves) Object.DestroyImmediate(w);   // a bank whose night has no sea (a clone without the files)
                Object.DestroyImmediate(bank.Seas[3].Far);
                bank.Seas[3] = default;
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.MerDeLait, 1);
                bed.SetVolume(BeachPresets.For(Beach.MerDeLait).AmbientVolume);
                for (int i = 0; i < 40; i++) bed.Tick(1f + 0.1f * i, 0.1f);
                Assert.That(bed.Recorded, Is.False);
                Assert.That(bed.Waves[0].volume, Is.EqualTo(0.25f).Within(1e-4f));
                Assert.That(bed.Far.volume, Is.EqualTo(0f));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void SwitchingFromRecordedToFallback_LeavesEverythingButTheBrownNoiseSilent()
        {
            var bank = MakeBank(seas1Empty: true); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GrandePlage, 1);
                bed.SetVolume(1f);
                for (int i = 0; i < 40; i++) bed.Tick(1f + 0.1f * i, 0.1f);
                Assert.That(bed.Far.volume, Is.GreaterThan(0f));
                bed.SetBeach(Beach.CriqueAuMole, 1);
                Assert.That(bed.Far.volume, Is.EqualTo(0f));
                Assert.That(bed.Wind.volume, Is.EqualTo(0f));
                Assert.That(bed.Waves[1].volume, Is.EqualTo(0f));
                Assert.That(bed.Waves[0].volume, Is.EqualTo(Mathf.Clamp01(AmbientRecipes.FallbackGain(Beach.CriqueAuMole))).Within(1e-4f));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Waves_TheSameClipInEverySlot_StillPlaysEveryCycle()
        {
            var bank = MakeBank(waves: 3); GameObject go = null; AmbientBed bed = null;
            try
            {
                var w = bank.Seas[0].Waves;
                w[1] = w[0]; w[2] = w[0];
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                for (float t = 0f; t <= 40f; t += 0.5f) bed.Tick(t, 0.5f);
                Assert.That(bed.WavesPlayed, Is.EqualTo(5));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void ABankNulledAfterSetBeach_DoesNotThrowEveryFrame()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.CriqueAuMole, 1);
                bed.Bank = null;
                Assert.DoesNotThrow(() =>
                {
                    bed.Tick(7.9f, 0.1f);
                    bed.Tick(8.1f, 0.2f);
                    bed.Tick(200f, 100f);
                    bed.Tick(200.1f, 0.1f);
                });
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Ensure_TwiceMakesNoSecondChild()
        {
            GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, null);
                int n = go.transform.childCount;
                Assert.That(n, Is.GreaterThan(0));
                bed.Ensure();
                Assert.That(go.transform.childCount, Is.EqualTo(n));
                // a component that lost its references finds its children by name
                bed.Waves = null; bed.Far = null; bed.Wind = null;
                bed.Ensure();
                Assert.That(go.transform.childCount, Is.EqualTo(n));
                Assert.That(bed.Waves.Length, Is.EqualTo(2));
            }
            finally { Destroy(go, bed); }
        }

        [Test]
        public void ReleaseFallback_LeavesTheClipNull()
        {
            GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, null);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                Assert.That(bed.FallbackClip == null, Is.False);
                bed.ReleaseFallback();
                Assert.That(bed.FallbackClip == null, Is.True);
            }
            finally { Destroy(go, bed); }
        }

        [Test]
        public void TheBrownNoise_PlaysAtItsOldLevelOnEveryBeach_WhateverThePresetsMaster()
        {
            var want = new[] { (Beach.GreveDuSoir, 0.2f), (Beach.CriqueAuMole, 0.3f), (Beach.GrandePlage, 0.35f), (Beach.MerDeLait, 0.25f) };
            foreach (var (beach, level) in want)
            {
                GameObject go = null; AmbientBed bed = null;
                try
                {
                    bed = MakeBed(out go, null);
                    bed.SetBeach(beach, 1);
                    bed.SetVolume(BeachPresets.For(beach).AmbientVolume);
                    bed.Tick(1f, 0.02f);
                    Assert.That(bed.Waves[0].volume, Is.EqualTo(level).Within(1e-4f), beach.ToString());
                }
                finally { Destroy(go, bed); }
            }
        }

        [Test]
        public void Restart_CountsItself()
        {
            GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, null);
                Assert.That(bed.Restarts, Is.EqualTo(0));
                bed.Restart(); bed.Restart();
                Assert.That(bed.Restarts, Is.EqualTo(2));
            }
            finally { Destroy(go, bed); }
        }

        [Test]
        public void Restart_RebuildsTheFallbackClip()
        {
            GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, null);
                bed.SetBeach(Beach.GreveDuSoir, 1);
                var before = bed.FallbackClip;
                bed.Restart();
                Assert.That(before == null, Is.True, "the old clip is destroyed");
                Assert.That(bed.FallbackClip == null, Is.False);
                Assert.That(bed.Waves[0].clip, Is.SameAs(bed.FallbackClip));
            }
            finally { Destroy(go, bed); }
        }

        [Test]
        public void Gulls_OnlyOnTheCove_AndNoneLeftAfterASwitch()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.CriqueAuMole, 1);
                Assert.That(bed.NextGullIn, Is.InRange(12f, 75f));
                bed.Tick(10f, 80f);
                Assert.That(bed.GullsPlayed, Is.EqualTo(1));
                bed.SetBeach(Beach.GreveDuSoir, 1);
                Assert.That(bed.NextGullIn, Is.EqualTo(float.PositiveInfinity));
                foreach (var voice in go.GetComponentsInChildren<AudioSource>())
                {
                    Assert.That(voice.isPlaying, Is.False);
                    if (voice.name.StartsWith("Gull"))
                        Assert.That(voice.clip == null, "no gull of the cove may be left on another beach");
                }
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Gulls_WithoutClips_NeverFire()
        {
            var bank = MakeBank(gulls: false); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.CriqueAuMole, 1);
                Assert.That(bed.NextGullIn, Is.EqualTo(float.PositiveInfinity));
                bed.Tick(10f, 500f);
                Assert.That(bed.GullsPlayed, Is.EqualTo(0));
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }

        [Test]
        public void Restart_GivesEverySourceItsClipBack()
        {
            var bank = MakeBank(); GameObject go = null; AmbientBed bed = null;
            try
            {
                bed = MakeBed(out go, bank);
                bed.SetBeach(Beach.GrandePlage, 1);
                var far = bed.Far.clip; var wind = bed.Wind.clip;
                bed.Far.clip = null; bed.Wind.clip = null; bed.Far.loop = false; bed.Wind.loop = false;
                bed.Restart();
                Assert.That(bed.Far.clip, Is.SameAs(far));
                Assert.That(bed.Wind.clip, Is.SameAs(wind));
                Assert.That(bed.Far.loop && bed.Wind.loop, Is.True);
            }
            finally { Destroy(go, bed); DestroyBank(bank); }
        }
    }
}
