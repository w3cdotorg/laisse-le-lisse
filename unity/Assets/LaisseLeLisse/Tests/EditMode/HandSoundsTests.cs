using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HandSoundsTests
    {
        static AudioClip Clip(string name) => AudioClip.Create(name, 4410, 1, 44100, false);

        static AudioClip[] Clips(string name, int n)
        {
            var a = new AudioClip[n];
            for (int i = 0; i < n; i++) a[i] = Clip(name + i);
            return a;
        }

        class Rig
        {
            public SoundBank Bank; public GameObject Root, SynthGo; public HandSounds Hand; public StrokeSound Synth;

            public Rig(int clicks, int creaks, bool rub, int thuds = 0, int skips = 0, int plops = 0)
            {
                Bank = ScriptableObject.CreateInstance<SoundBank>();
                Bank.Clicks = Clips("click", clicks);
                Bank.Creaks = Clips("creak", creaks);
                Bank.Thuds = Clips("thud", thuds);
                Bank.Skips = Clips("skip", skips);
                Bank.Plops = Clips("plop", plops);
                if (rub) Bank.Rub = Clip("rub");
                SynthGo = new GameObject("Synth");
                SynthGo.AddComponent<AudioSource>();
                Synth = SynthGo.AddComponent<StrokeSound>();
                Root = new GameObject("Hand");
                Hand = Root.AddComponent<HandSounds>();
                Hand.Bank = Bank; Hand.Synth = Synth; Hand.Beach = Beach.GreveDuSoir;
                Hand.Ensure();
            }

            public void Dispose()
            {
                if (Root != null) Object.DestroyImmediate(Root);
                if (SynthGo != null) Object.DestroyImmediate(SynthGo);
                if (Bank != null)
                {
                    foreach (var c in Bank.Clicks) Object.DestroyImmediate(c);
                    foreach (var c in Bank.Creaks) Object.DestroyImmediate(c);
                    foreach (var c in Bank.Thuds) Object.DestroyImmediate(c);
                    foreach (var c in Bank.Skips) Object.DestroyImmediate(c);
                    foreach (var c in Bank.Plops) Object.DestroyImmediate(c);
                    if (Bank.Rub != null) Object.DestroyImmediate(Bank.Rub);
                    Object.DestroyImmediate(Bank);
                }
            }
        }

        [Test]
        public void Twitch_IsAHighQuietClick_AndSilentWithoutClips()
        {
            var r = new Rig(2, 0, false);
            try
            {
                r.Hand.Twitch();
                Assert.That(r.Hand.Played, Is.EqualTo(1));
                Assert.That(r.Bank.Clicks, Does.Contain(r.Hand.LastClip));
                var v = r.Hand.VoiceSources[r.Hand.LastVoice];
                Assert.That(v.pitch, Is.InRange(1.6f * 0.94f - 1e-4f, 1.6f * 1.06f + 1e-4f));
                Assert.That(v.GetComponent<AudioLowPassFilter>().cutoffFrequency, Is.EqualTo(6000f));
                Assert.That(v.volume, Is.LessThan(0.8f * AmbientMix.Linear(-16f) + 1e-4f));
            }
            finally { r.Dispose(); }
            var none = new Rig(0, 0, false);
            try { Assert.DoesNotThrow(() => none.Hand.Twitch()); Assert.That(none.Hand.Played, Is.EqualTo(0)); }
            finally { none.Dispose(); }
            var bare = new GameObject("bare-hand").AddComponent<HandSounds>();
            try { Assert.DoesNotThrow(() => bare.Twitch(), "no bank at all"); }
            finally { Object.DestroyImmediate(bare.gameObject); }
        }

        [Test]
        public void WithAnEmptyBank_EverythingGoesToTheSynth()
        {
            var r = new Rig(0, 0, false);
            try
            {
                r.Hand.Click(); r.Hand.Creak(); r.Hand.Rattle(5); r.Hand.SetStroke(0.7f);
                Assert.That(r.Synth.ClickPending, Is.True);
                Assert.That(r.Synth.CreakPending, Is.True);
                Assert.That(r.Synth.RattleRequested, Is.EqualTo(5));
                Assert.That(r.Synth.StrokeTarget, Is.EqualTo(0.7f));
                Assert.That(r.Hand.Played, Is.EqualTo(0));
                Assert.That(r.Hand.PendingClicks, Is.EqualTo(0));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void WithClicksButNoCreaks_OnlyTheCreakIsSynthesised()
        {
            var r = new Rig(4, 0, false);
            try
            {
                r.Hand.Click();
                Assert.That(r.Hand.Played, Is.EqualTo(1));
                Assert.That(r.Synth.ClickPending, Is.False);
                r.Hand.Creak();
                Assert.That(r.Synth.CreakPending, Is.True);
                Assert.That(r.Hand.Played, Is.EqualTo(1));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Knock_FiresOneVoice_AndSaysSo()
        {
            var r = new Rig(4, 0, false, thuds: 3);
            try
            {
                int before = r.Hand.Played;
                Assert.That(r.Hand.Knock(FoundKind.Pebble, 1f, true), Is.True);
                Assert.That(r.Hand.Played, Is.EqualTo(before + 1));
                Assert.That(r.Hand.Knock(FoundKind.Pebble, 1f, false), Is.True);
                Assert.That(r.Hand.Played, Is.EqualTo(before + 2));
                Assert.That(r.Hand.Knock(FoundKind.Pebble, HandVoice.MinKnockSpeed * 0.9f, true), Is.False);
                Assert.That(r.Hand.Played, Is.EqualTo(before + 2), "too soft: nothing fired");
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Click_TwiceRunning_NeverTheSameClip()
        {
            var r = new Rig(4, 0, false);
            try
            {
                AudioClip prev = null;
                for (int i = 0; i < 20; i++)
                {
                    int before = r.Hand.Played;
                    r.Hand.Click();
                    Assert.That(r.Hand.Played, Is.EqualTo(before + 1));
                    var clip = r.Hand.LastClip;
                    Assert.That(clip, Is.Not.Null);
                    Assert.That(clip, Is.Not.SameAs(prev));
                    prev = clip;
                }
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void ThirtyClicksAtOnce_StealTheOldestVoice_NoException()
        {
            var r = new Rig(4, 0, false);
            try
            {
                for (int i = 0; i < 30; i++) r.Hand.Click();
                Assert.That(r.Hand.Played, Is.EqualTo(30));
                Assert.That(r.Hand.LastVoice, Is.EqualTo((30 - 1) % HandSounds.Voices));
                Assert.That(r.Hand.VoiceSources.Length, Is.EqualTo(HandSounds.Voices));
                Assert.That(r.Root.GetComponentsInChildren<AudioLowPassFilter>(true).Length, Is.EqualTo(HandSounds.Voices + 1));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void EightClicksAtOnce_LandOnEightVoices_TheNinthTakesTheFirst()
        {
            var r = new Rig(4, 0, false);
            try
            {
                var seen = new System.Collections.Generic.HashSet<int>();
                for (int i = 0; i < 8; i++) { r.Hand.Click(); seen.Add(r.Hand.LastVoice); }
                Assert.That(seen.Count, Is.EqualTo(8));
                r.Hand.Click();
                Assert.That(r.Hand.LastVoice, Is.EqualTo(0));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void AfterTheClipsEnd_EveryVoiceIsFree_TheNextClickTakesVoiceZero()
        {
            var r = new Rig(4, 0, false);
            try
            {
                for (int i = 0; i < 5; i++) r.Hand.Click();
                Assert.That(r.Hand.LastVoice, Is.EqualTo(4));
                r.Hand.Tick(0.5f);
                r.Hand.Click();
                Assert.That(r.Hand.LastVoice, Is.EqualTo(0));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Ensure_AfterTheComponentIsRebuilt_ReusesTheChildren()
        {
            var r = new Rig(0, 0, false);
            try
            {
                var voices = (AudioSource[])r.Hand.VoiceSources.Clone();
                var stroke = r.Hand.StrokeSource;
                Object.DestroyImmediate(r.Hand);
                var again = r.Root.AddComponent<HandSounds>();
                again.Ensure();
                Assert.That(r.Root.transform.childCount, Is.EqualTo(HandSounds.Voices + 1));
                Assert.That(again.VoiceSources, Is.EqualTo(voices));
                Assert.That(again.StrokeSource, Is.SameAs(stroke));
                Assert.That(r.Root.GetComponentsInChildren<AudioLowPassFilter>(true).Length, Is.EqualTo(HandSounds.Voices + 1));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void NullSlots_AreSkipped_AndAnAllNullSetCountsAsEmpty()
        {
            var r = new Rig(0, 0, false);
            try
            {
                var a = Clip("a"); var b = Clip("b");
                r.Bank.Clicks = new[] { null, a, null, b };
                AudioClip prev = null;
                for (int i = 0; i < 20; i++)
                {
                    r.Hand.Click();
                    Assert.That(r.Hand.LastClip, Is.Not.Null);
                    Assert.That(r.Hand.LastClip, Is.Not.SameAs(prev));
                    prev = r.Hand.LastClip;
                }
                Object.DestroyImmediate(a); Object.DestroyImmediate(b);
                r.Bank.Clicks = new AudioClip[3];
                r.Bank.Creaks = new AudioClip[2];
                int played = r.Hand.Played;
                r.Hand.Click(); r.Hand.Creak(); r.Hand.Rattle(4);
                Assert.That(r.Hand.Played, Is.EqualTo(played));
                Assert.That(r.Synth.ClickPending, Is.True);
                Assert.That(r.Synth.CreakPending, Is.True);
                Assert.That(r.Synth.RattleRequested, Is.EqualTo(4));
                Assert.That(r.Hand.PendingClicks, Is.EqualTo(0));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void ASandClick_UsesAThud_OrAMuffledClick()
        {
            var r = new Rig(3, 0, false, 3);
            var q = new Rig(3, 0, false, 0);
            try
            {
                r.Hand.Beach = Beach.GrandePlage;
                r.Hand.Click();
                Assert.That(r.Bank.Thuds, Does.Contain(r.Hand.LastClip));
                q.Hand.Beach = Beach.GrandePlage;
                q.Hand.Click();
                Assert.That(q.Bank.Clicks, Does.Contain(q.Hand.LastClip));
                var v = q.Hand.VoiceSources[q.Hand.LastVoice];
                Assert.That(v.GetComponent<AudioLowPassFilter>().cutoffFrequency, Is.EqualTo(1400f).Within(0.5f));
                Assert.That(v.volume, Is.LessThanOrEqualTo(HandSounds.OneShotGain * AmbientMix.Linear(-9f) + 1e-5f));
            }
            finally { r.Dispose(); q.Dispose(); }
        }

        [Test]
        public void APebbleOnShingle_AndAShell_HaveTheirVolumeAndPitch()
        {
            var r = new Rig(3, 0, false);
            try
            {
                for (int i = 0; i < 20; i++)
                {
                    r.Hand.Click();
                    var v = r.Hand.VoiceSources[r.Hand.LastVoice];
                    Assert.That(v.volume, Is.InRange(HandSounds.OneShotGain * AmbientMix.Linear(-2f) - 1e-5f, HandSounds.OneShotGain + 1e-5f));
                    Assert.That(v.pitch, Is.InRange(0.94f - 1e-4f, 1.06f + 1e-4f));
                    r.Hand.Click(FoundKind.Shell);
                    Assert.That(r.Hand.VoiceSources[r.Hand.LastVoice].pitch, Is.InRange(1.26f * 0.94f - 1e-4f, 1.26f * 1.06f + 1e-4f));
                }
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void ThudsButNoClicks_ThudOnSand_SynthClickOnShingle()
        {
            var r = new Rig(0, 0, false, 3);
            try
            {
                r.Hand.Beach = Beach.GrandePlage;
                r.Hand.Click();
                Assert.That(r.Hand.Played, Is.EqualTo(1));
                Assert.That(r.Synth.ClickPending, Is.False);
                r.Hand.Beach = Beach.GreveDuSoir;
                r.Hand.Click();
                Assert.That(r.Hand.Played, Is.EqualTo(1));
                Assert.That(r.Synth.ClickPending, Is.True);
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Creak_WithCreakClips_PlaysOne_NotTheSynth()
        {
            var r = new Rig(0, 2, false);
            try
            {
                r.Hand.Creak();
                Assert.That(r.Hand.Played, Is.EqualTo(1));
                Assert.That(r.Bank.Creaks, Does.Contain(r.Hand.LastClip));
                Assert.That(r.Synth.CreakPending, Is.False);
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Settle_PlaysAThud_NotACreak_NotTheSynth()
        {
            var r = new Rig(3, 2, false, 3);
            try
            {
                r.Hand.Settle();
                Assert.That(r.Hand.Played, Is.EqualTo(1));
                Assert.That(r.Bank.Thuds, Does.Contain(r.Hand.LastClip));
                var v = r.Hand.VoiceSources[r.Hand.LastVoice];
                Assert.That(v.GetComponent<AudioLowPassFilter>().cutoffFrequency, Is.EqualTo(2500f).Within(0.5f));
                Assert.That(v.volume, Is.LessThanOrEqualTo(HandSounds.OneShotGain * AmbientMix.Linear(-6f) + 1e-5f));
                Assert.That(r.Synth.CreakPending, Is.False);
                Assert.That(r.Synth.ClickPending, Is.False);
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Settle_WithoutThudsOrClicks_IsSilent()
        {
            var r = new Rig(0, 2, false, 0);
            try
            {
                r.Hand.Settle();
                Assert.That(r.Hand.Played, Is.EqualTo(0));
                Assert.That(r.Synth.ClickPending, Is.False);
                Assert.That(r.Synth.CreakPending, Is.False);
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Settle_WithNoBankAndNoSynth_DoesNotThrow()
        {
            var go = new GameObject("Hand");
            try
            {
                var h = go.AddComponent<HandSounds>();
                h.Ensure();
                Assert.DoesNotThrow(() => h.Settle());
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Creak_PlaysAtItsOwnGain()
        {
            var r = new Rig(0, 2, false);
            try
            {
                for (int i = 0; i < 20; i++)
                {
                    r.Hand.Creak();
                    var v = r.Hand.VoiceSources[r.Hand.LastVoice];
                    Assert.That(v.volume, Is.LessThanOrEqualTo(HandSounds.CreakGain + 1e-5f));
                    Assert.That(v.volume, Is.GreaterThanOrEqualTo(HandSounds.CreakGain * AmbientMix.Linear(-2f) - 1e-5f));
                }
                Assert.That(HandSounds.CreakGain, Is.EqualTo(0.5f), "the creak stays where it was, whatever OneShotGain is");
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void NoOneShotVolume_IsWrittenAboveOne_AndAPebbleClickAtZeroDbPeaksAtOneShotGain()
        {
            var r = new Rig(3, 2, false, 3);
            try
            {
                float max = 0f;
                for (int i = 0; i < 40; i++)
                {
                    r.Hand.Click(); max = Mathf.Max(max, r.Hand.VoiceSources[r.Hand.LastVoice].volume);
                    r.Hand.Creak(); max = Mathf.Max(max, r.Hand.VoiceSources[r.Hand.LastVoice].volume);
                    r.Hand.Settle(); max = Mathf.Max(max, r.Hand.VoiceSources[r.Hand.LastVoice].volume);
                }
                Assert.That(max, Is.LessThanOrEqualTo(1f));
                Assert.That(max, Is.LessThanOrEqualTo(HandSounds.OneShotGain + 1e-5f));
                Assert.That(HandSounds.OneShotGain, Is.EqualTo(0.8f));
                Assert.That(HandSounds.StrokeGain, Is.EqualTo(0.8f));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void WithNoBankAndNoSynth_NothingThrows()
        {
            var go = new GameObject("Hand");
            try
            {
                var h = go.AddComponent<HandSounds>();
                h.Ensure();
                Assert.DoesNotThrow(() => { h.Click(); h.Creak(); h.Rattle(3); h.SetStroke(1f); h.Tick(1f); });
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Restart_KeepsTheRubClipAndTheLoop()
        {
            var r = new Rig(0, 0, true);
            try
            {
                r.Hand.SetStroke(0.5f);
                r.Hand.Restart();
                Assert.That(r.Hand.StrokeSource.clip, Is.SameAs(r.Bank.Rub));
                Assert.That(r.Hand.StrokeSource.loop, Is.True);
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Rattle_QueuesOneClickPerPebble_AndTickFiresThem()
        {
            var r = new Rig(4, 0, false);
            try
            {
                r.Hand.Rattle(5);
                Assert.That(r.Hand.PendingClicks + r.Hand.Played, Is.EqualTo(5));
                r.Hand.Tick(2f);
                Assert.That(r.Hand.PendingClicks, Is.EqualTo(0));
                Assert.That(r.Hand.Played, Is.EqualTo(5));
                Assert.That(r.Synth.RattleRequested, Is.EqualTo(0));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Rattle_Twice_KeepsBoth_CappedAtTwelve()
        {
            var r = new Rig(4, 0, false);
            try
            {
                r.Hand.Rattle(5); r.Hand.Rattle(5);
                Assert.That(r.Hand.PendingClicks + r.Hand.Played, Is.EqualTo(10));
                r.Hand.Rattle(30);
                Assert.That(r.Hand.PendingClicks, Is.LessThanOrEqualTo(12));
                Assert.That(r.Hand.PendingClicks + r.Hand.Played, Is.EqualTo(12));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Restart_RestartsTheSynthToo_AndToleratesNone()
        {
            var r = new Rig(0, 0, false);
            try
            {
                r.Hand.Restart();
                Assert.That(r.Synth.Restarts, Is.EqualTo(1));
                r.Hand.Synth = null;
                Assert.DoesNotThrow(() => r.Hand.Restart());
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void EverySourceIsBornSilent_AndTheStrokeLoopIsSetBeforeItFirstPlays()
        {
            var r = new Rig(0, 0, true);
            try
            {
                foreach (var v in r.Hand.VoiceSources) Assert.That(v.volume, Is.EqualTo(0f), "a voice is born at 0, not Unity's 1.0");
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(0f), "the stroke source is born at 0");
                r.Hand.SetStroke(0f);   // the clip is attached (and in play would start): its level must already be 0
                Assert.That(r.Hand.StrokeSource.clip, Is.SameAs(r.Bank.Rub));
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(0f));
                r.Hand.Restart();
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(0f), "and again after an audio reset");
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Stroke_WithARubClip_DrivesTheLoop_NotTheSynth()
        {
            var r = new Rig(0, 0, true);
            try
            {
                r.Hand.SetStroke(1f, 0f);
                r.Hand.Tick(1f);
                Assert.That(r.Hand.StrokeSource.clip, Is.SameAs(r.Bank.Rub));
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(HandSounds.StrokeGain).Within(1e-3f));
                Assert.That(r.Hand.StrokeSource.pitch, Is.EqualTo(1.2f).Within(1e-3f));
                Assert.That(r.Synth.StrokeTarget, Is.EqualTo(0f));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Stroke_WithoutARubClip_TheLoopIsSilent_AndTheSynthFollows()
        {
            var r = new Rig(0, 0, false);
            try
            {
                r.Hand.SetStroke(1f, 0f);
                r.Hand.Tick(1f);
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(0f));
                Assert.That(r.Synth.StrokeTarget, Is.EqualTo(1f));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Stroke_SpeedMovesAtFourPerSecond()
        {
            var r = new Rig(0, 0, true);
            try
            {
                r.Hand.SetStroke(1f, 0f);
                r.Hand.Tick(0.25f);
                float expected = HandSounds.StrokeGain * HandVoice.Stroke(1f, 0f, FoundKind.Pebble).gain;
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(expected).Within(1e-3f));
                r.Hand.Tick(0.125f);
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(HandSounds.StrokeGain * HandVoice.Stroke(1f, 0f, FoundKind.Pebble).gain).Within(1e-3f));
                r.Hand.SetStroke(0f, 0f);
                r.Hand.Tick(0.125f);
                Assert.That(r.Hand.StrokeSource.volume, Is.GreaterThan(0f));
                r.Hand.Tick(1f);
                Assert.That(r.Hand.StrokeSource.volume, Is.EqualTo(0f));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void StrokeSound_Rattle_TwiceBeforeTheAudioThread_AddsUp()
        {
            var go = new GameObject("Synth");
            try
            {
                go.AddComponent<AudioSource>();
                var s = go.AddComponent<StrokeSound>();
                s.Rattle(3); s.Rattle(4);
                Assert.That(s.RattleRequested, Is.EqualTo(7));
                s.Rattle(30);
                Assert.That(s.RattleRequested, Is.EqualTo(12));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Skip_PlaysATickAtTheExactPitch()
        {
            var r = new Rig(0, 0, false, 0, 4, 2);
            try
            {
                for (int k = 0; k < 20; k++)
                {
                    int index = k % 6;
                    r.Hand.Skip(index, 10f);
                    Assert.That(r.Bank.Skips, Does.Contain(r.Hand.LastClip));
                    Assert.That(r.Hand.VoiceSources[r.Hand.LastVoice].pitch, Is.EqualTo(HandVoice.SkipPitch(index)).Within(1e-4f), "no random spread on a skip's pitch");
                }
                Assert.That(r.Hand.Played, Is.EqualTo(20));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Skip_IsQuieterAndDullerFarOut()
        {
            var r = new Rig(0, 0, false, 0, 4, 2);
            try
            {
                r.Hand.Skip(0, 7f);
                var nearVoice = r.Hand.LastVoice;
                float nearVolume = r.Hand.VoiceSources[nearVoice].volume;
                Assert.That(r.Hand.VoiceSources[nearVoice].GetComponent<AudioLowPassFilter>().cutoffFrequency, Is.EqualTo(16000f).Within(1f));
                r.Hand.Skip(0, 25f);
                var far = r.Hand.VoiceSources[r.Hand.LastVoice];
                Assert.That(far.GetComponent<AudioLowPassFilter>().cutoffFrequency, Is.EqualTo(3000f).Within(1f));
                Assert.That(far.volume, Is.LessThan(nearVolume * 0.4f), "18 dB down is a eighth, spread of 2 dB or not");
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Skip_WithoutClips_GoesToTheSynthsClick()
        {
            var r = new Rig(4, 0, false);
            try
            {
                r.Hand.Skip(2, 12f);
                Assert.That(r.Synth.ClickPending, Is.True);
                Assert.That(r.Hand.Played, Is.EqualTo(0));
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Plop_WithoutClips_IsSilent()
        {
            var r = new Rig(4, 0, false, 0, 4, 0);
            try
            {
                r.Hand.Plop(14f);
                Assert.That(r.Hand.Played, Is.EqualTo(0));
                Assert.That(r.Synth.ClickPending, Is.False, "the synth has no plop: nothing");
            }
            finally { r.Dispose(); }
        }

        [Test]
        public void Plop_PlaysAPlop_ThreeDecibelsUnderASkip_AndFades()
        {
            var r = new Rig(0, 0, false, 0, 4, 3);
            try
            {
                for (int k = 0; k < 30; k++)
                {
                    r.Hand.Skip(0, 12f);
                    float skipMin = r.Hand.VoiceSources[r.Hand.LastVoice].volume;
                    r.Hand.Plop(12f);
                    Assert.That(r.Bank.Plops, Does.Contain(r.Hand.LastClip));
                    float plop = r.Hand.VoiceSources[r.Hand.LastVoice].volume;
                    Assert.That(plop, Is.LessThanOrEqualTo(skipMin * AmbientMix.Linear(-1f) + 1e-6f), "under a skip at the same distance, spread of 2 dB included, k=" + k);
                }
                r.Hand.Plop(7f);
                float nearPlop = r.Hand.VoiceSources[r.Hand.LastVoice].volume;
                r.Hand.Plop(25f);
                Assert.That(r.Hand.VoiceSources[r.Hand.LastVoice].volume, Is.LessThan(nearPlop));
                Assert.That(r.Hand.VoiceSources[r.Hand.LastVoice].GetComponent<AudioLowPassFilter>().cutoffFrequency, Is.EqualTo(3000f).Within(1f));
            }
            finally { r.Dispose(); }
        }
    }
}
