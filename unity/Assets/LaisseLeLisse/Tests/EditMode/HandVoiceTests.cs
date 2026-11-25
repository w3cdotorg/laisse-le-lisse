using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HandVoiceTests
    {
        [Test]
        public void SeatSpeed_IsAboutSevenDbUnderTheFullKnock()
        {
            Assert.That(HandVoice.SeatSpeed, Is.EqualTo(1.0f), "2026-11-20: a stone seated on a stone is not far quieter than one put back on sand");
            Assert.That(HandVoice.KnockFor(FoundKind.Pebble, Beach.GreveDuSoir, true, HandVoice.SeatSpeed, true, out var seat), Is.True);
            Assert.That(HandVoice.KnockFor(FoundKind.Pebble, Beach.GreveDuSoir, true, HandVoice.FullKnockSpeed, true, out var full), Is.True);
            Assert.That(full.GainDb - seat.GainDb, Is.InRange(5f, 9f));
        }

        [Test]
        public void TouchFor_ShingleClicks_SandThuds_OrMufflesAClick()
        {
            foreach (bool thuds in new[] { false, true })
            {
                var t = HandVoice.TouchFor(FoundKind.Pebble, Beach.GreveDuSoir, thuds);
                Assert.That(t.Set, Is.EqualTo(TouchSet.Click));
                Assert.That(t.GainDb, Is.EqualTo(0f));
            }
            Assert.That(HandVoice.TouchFor(FoundKind.Pebble, Beach.GrandePlage, true).Set, Is.EqualTo(TouchSet.Thud));
            Assert.That(HandVoice.TouchFor(FoundKind.Pebble, Beach.CriqueAuMole, true).Set, Is.EqualTo(TouchSet.Thud));
            Assert.That(HandVoice.TouchFor(FoundKind.Pebble, Beach.MerDeLait, true).Set, Is.EqualTo(TouchSet.Thud), "the night's ground is sand");
            var muffled = HandVoice.TouchFor(FoundKind.Pebble, Beach.GrandePlage, false);
            Assert.That(muffled.Set, Is.EqualTo(TouchSet.Click));
            Assert.That(muffled.GainDb, Is.EqualTo(-9f));
            Assert.That(muffled.CutoffHz, Is.EqualTo(1400f));
        }

        [Test]
        public void SettleFor_IsAMuffledThud_OrAMuffledClick()
        {
            var thud = HandVoice.SettleFor(FoundKind.Pebble, true);
            Assert.That(thud.Set, Is.EqualTo(TouchSet.Thud));
            Assert.That(thud.GainDb, Is.EqualTo(-6f));
            Assert.That(thud.CutoffHz, Is.EqualTo(2500f));
            var click = HandVoice.SettleFor(FoundKind.Pebble, false);
            Assert.That(click.Set, Is.EqualTo(TouchSet.Click));
            Assert.That(click.GainDb, Is.EqualTo(-6f));
            Assert.That(click.CutoffHz, Is.EqualTo(1400f));
        }

        [Test]
        public void SettleFor_AShellIsLighter_ADriftThingNearlySilent()
        {
            var shell = HandVoice.SettleFor(FoundKind.Shell, true);
            Assert.That(shell.GainDb, Is.EqualTo(-12f));
            Assert.That(shell.Pitch, Is.EqualTo(1.26f).Within(1e-4f));
            var drift = HandVoice.SettleFor(FoundKind.Drift, true);
            Assert.That(drift.GainDb, Is.EqualTo(-20f));
            Assert.That(drift.Pitch, Is.EqualTo(1.12f).Within(1e-4f));
        }

        [Test]
        public void Glass_TicksHigherAndSofter()
        {
            foreach (var beach in new[] { Beach.GreveDuSoir, Beach.GrandePlage })
                foreach (bool thuds in new[] { false, true })
                {
                    var pebble = HandVoice.TouchFor(FoundKind.Pebble, beach, thuds);
                    var shell = HandVoice.TouchFor(FoundKind.Shell, beach, thuds);
                    var glass = HandVoice.TouchFor(FoundKind.Glass, beach, thuds);
                    Assert.That(glass.Pitch, Is.GreaterThan(shell.Pitch).And.EqualTo(1.6f).Within(1e-4f));
                    Assert.That(glass.GainDb, Is.EqualTo(pebble.GainDb - 5f).Within(1e-4f));
                    Assert.That(glass.GainDb, Is.LessThan(pebble.GainDb));
                    Assert.That(glass.CutoffHz, Is.EqualTo(pebble.CutoffHz));
                    Assert.That(glass.Set, Is.EqualTo(pebble.Set));
                }
            var settlePebble = HandVoice.SettleFor(FoundKind.Pebble, true);
            var settleGlass = HandVoice.SettleFor(FoundKind.Glass, true);
            Assert.That(settleGlass.Pitch, Is.EqualTo(1.6f).Within(1e-4f));
            Assert.That(settleGlass.GainDb, Is.EqualTo(settlePebble.GainDb - 5f).Within(1e-4f));
            Assert.That(settleGlass.CutoffHz, Is.EqualTo(settlePebble.CutoffHz));
            var rough = HandVoice.Stroke(1f, 0.5f, FoundKind.Pebble);
            var stroke = HandVoice.Stroke(1f, 0.5f, FoundKind.Glass);
            Assert.That(stroke.gain, Is.EqualTo(rough.gain * AmbientMix.Linear(-8f)).Within(1e-5f));
            Assert.That(stroke.cutoffHz, Is.EqualTo(rough.cutoffHz));
            Assert.That(stroke.pitch, Is.EqualTo(rough.pitch));
        }

        [Test]
        public void TouchFor_AShellIsLighterAndHigher_ADriftThingNearlySilent()
        {
            var shell = HandVoice.TouchFor(FoundKind.Shell, Beach.GreveDuSoir, false);
            Assert.That(shell.GainDb, Is.EqualTo(-6f));
            Assert.That(shell.Pitch, Is.EqualTo(1.26f).Within(1e-4f));
            var drift = HandVoice.TouchFor(FoundKind.Drift, Beach.GreveDuSoir, false);
            Assert.That(drift.GainDb, Is.EqualTo(-14f));
            Assert.That(drift.CutoffHz, Is.LessThanOrEqualTo(3000f));
        }

        [Test]
        public void Stroke_AtRest_IsSilent_AndGrowsWithSpeed()
        {
            Assert.That(HandVoice.Stroke(0f, 0f, FoundKind.Pebble).gain, Is.EqualTo(0f));
            float g1 = HandVoice.Stroke(1f, 0f, FoundKind.Pebble).gain, g5 = HandVoice.Stroke(0.5f, 0f, FoundKind.Pebble).gain;
            Assert.That(g1, Is.GreaterThan(g5));
            Assert.That(g5, Is.GreaterThan(0f));
            Assert.That(HandVoice.Stroke(0f, 0f, FoundKind.Pebble).pitch, Is.EqualTo(0.85f).Within(1e-5f));
            Assert.That(HandVoice.Stroke(1f, 0f, FoundKind.Pebble).pitch, Is.EqualTo(1.2f).Within(1e-5f));
        }

        [Test]
        public void Stroke_ASmoothPebble_IsQuieterAndFiner()
        {
            var rough = HandVoice.Stroke(1f, 0f, FoundKind.Pebble);
            var smooth = HandVoice.Stroke(1f, 1f, FoundKind.Pebble);
            Assert.That(smooth.gain / rough.gain, Is.EqualTo(AmbientMix.Linear(-7f)).Within(AmbientMix.Linear(-7f) * 0.01f));
            Assert.That(smooth.cutoffHz, Is.GreaterThan(rough.cutoffHz));
            Assert.That(smooth.cutoffHz, Is.LessThanOrEqualTo(16000f));
            Assert.That(HandVoice.Stroke(1f, 1f, FoundKind.Shell).gain, Is.LessThan(smooth.gain));
            Assert.That(HandVoice.Stroke(1f, 0f, FoundKind.Drift).cutoffHz, Is.LessThan(rough.cutoffHz));
        }

        [Test]
        public void RattleTimes_CapAtTwelve_RiseAndEndWithinTheRattle()
        {
            var t = HandVoice.RattleTimes(30, new System.Random(3));
            Assert.That(t.Length, Is.EqualTo(12));
            Assert.That(t[0], Is.EqualTo(0f));
            for (int i = 1; i < t.Length; i++) Assert.That(t[i], Is.GreaterThan(t[i - 1]));
            Assert.That(t[t.Length - 1], Is.LessThanOrEqualTo(1.5f * 0.9f));
            Assert.That(HandVoice.RattleTimes(0, new System.Random(1)), Is.Empty);
            Assert.That(HandVoice.RattleTimes(1, new System.Random(1)), Is.EqualTo(new[] { 0f }));
        }

        [Test]
        public void PickVariant_NeverRepeats()
        {
            var rng = new System.Random(5);
            int prev = -1;
            for (int i = 0; i < 200; i++)
            {
                int v = HandVoice.PickVariant(4, prev, rng);
                Assert.That(v, Is.InRange(0, 3));
                Assert.That(v, Is.Not.EqualTo(prev));
                prev = v;
            }
            Assert.That(HandVoice.PickVariant(1, 0, rng), Is.EqualTo(0));
            Assert.That(HandVoice.PickVariant(0, -1, rng), Is.EqualTo(-1));
        }

        [Test]
        public void SkipPitch_RisesTwoSemitonesABounce_ThenStays()
        {
            Assert.That(HandVoice.SkipPitch(0), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(HandVoice.SkipPitch(1), Is.EqualTo(1.1225f).Within(1e-3f));
            Assert.That(HandVoice.SkipPitch(7), Is.EqualTo(2.2449f).Within(1e-3f));
            Assert.That(HandVoice.SkipPitch(12), Is.EqualTo(2.2449f).Within(1e-3f), "fourteen semitones at most");
            Assert.That(HandVoice.SkipPitch(-3), Is.EqualTo(1f).Within(1e-4f), "never under the first");
            Assert.That(HandVoice.SemitonesPerSkip, Is.EqualTo(2f));
            Assert.That(HandVoice.MaxSkipSemitones, Is.EqualTo(14f));
        }

        [Test]
        public void AtDistance_IsQuieterAndDullerFarOut()
        {
            var near = HandVoice.AtDistance(7f);
            Assert.That(near.gainDb, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(near.cutoffHz, Is.EqualTo(16000f).Within(1e-2f));
            Assert.That(HandVoice.AtDistance(2f).gainDb, Is.EqualTo(0f).Within(1e-4f), "nothing louder than at 7 m");
            Assert.That(HandVoice.AtDistance(2f).cutoffHz, Is.EqualTo(16000f).Within(1e-2f));
            Assert.That(HandVoice.AtDistance(16f).gainDb, Is.EqualTo(-9f).Within(1e-4f), "a decibel a metre");
            var far = HandVoice.AtDistance(30f);
            Assert.That(far.gainDb, Is.EqualTo(-18f).Within(1e-4f), "and no further than 25 m");
            Assert.That(far.cutoffHz, Is.EqualTo(3000f).Within(1e-2f));
            Assert.That(HandVoice.AtDistance(25f).cutoffHz, Is.EqualTo(3000f).Within(1e-2f));
            float prev = 17000f;
            for (float d = 7f; d <= 25f; d += 1f)
            {
                float c = HandVoice.AtDistance(d).cutoffHz;
                Assert.That(c, Is.LessThan(prev), "duller with every metre at " + d);
                prev = c;
            }
        }

        [Test]
        public void KnockFor_NothingUnderTheMinimum()
        {
            Assert.That(HandVoice.KnockFor(FoundKind.Pebble, Beach.GreveDuSoir, true, 0.14f, false, out _), Is.False);
            Assert.That(HandVoice.KnockFor(FoundKind.Pebble, Beach.GreveDuSoir, true, 0f, true, out _), Is.False);
            Assert.That(HandVoice.KnockFor(FoundKind.Pebble, Beach.GreveDuSoir, true, HandVoice.MinKnockSpeed, false, out _), Is.True);
        }

        [Test]
        public void KnockFor_LouderWhenFaster()
        {
            var own = HandVoice.TouchFor(FoundKind.Shell, Beach.GrandePlage, true);
            Assert.That(HandVoice.KnockFor(FoundKind.Shell, Beach.GrandePlage, true, HandVoice.FullKnockSpeed, false, out var full), Is.True);
            Assert.That(full.GainDb, Is.EqualTo(own.GainDb).Within(1e-4f));
            Assert.That(HandVoice.KnockFor(FoundKind.Shell, Beach.GrandePlage, true, 5f, false, out var fast), Is.True);
            Assert.That(fast.GainDb, Is.EqualTo(own.GainDb).Within(1e-4f), "no louder than the touch itself");
            Assert.That(HandVoice.KnockFor(FoundKind.Shell, Beach.GrandePlage, true, HandVoice.MinKnockSpeed, false, out var soft), Is.True);
            Assert.That(soft.GainDb, Is.EqualTo(own.GainDb - 20f).Within(1e-4f));
            float prev = soft.GainDb;
            for (float v = 0.2f; v <= 1.5f; v += 0.1f)
            {
                HandVoice.KnockFor(FoundKind.Shell, Beach.GrandePlage, true, v, false, out var t);
                Assert.That(t.GainDb, Is.GreaterThan(prev), "louder at " + v);
                prev = t.GainDb;
            }
        }

        [Test]
        public void KnockFor_StoneOnStoneIsTheShinglesClick_OnEveryBeach()
        {
            foreach (Beach beach in System.Enum.GetValues(typeof(Beach)))
                foreach (bool thuds in new[] { false, true })
                {
                    Assert.That(HandVoice.KnockFor(FoundKind.Pebble, beach, thuds, 1.5f, true, out var t), Is.True);
                    Assert.That(t.Set, Is.EqualTo(TouchSet.Click), beach.ToString());
                    Assert.That(t.GainDb, Is.EqualTo(0f).Within(1e-4f), "the shingle's click, not the muffled one");
                    Assert.That(t.CutoffHz, Is.EqualTo(22000f));
                }
        }

        [Test]
        public void KnockFor_OnTheSandIsTheBeachsOwnTouch()
        {
            HandVoice.KnockFor(FoundKind.Pebble, Beach.GrandePlage, true, 1.5f, false, out var thud);
            Assert.That(thud.Set, Is.EqualTo(TouchSet.Thud));
            HandVoice.KnockFor(FoundKind.Pebble, Beach.GrandePlage, false, 1.5f, false, out var muffled);
            Assert.That(muffled.Set, Is.EqualTo(TouchSet.Click));
            Assert.That(muffled.CutoffHz, Is.EqualTo(1400f));
            HandVoice.KnockFor(FoundKind.Pebble, Beach.GreveDuSoir, true, 1.5f, false, out var shingle);
            Assert.That(shingle.Set, Is.EqualTo(TouchSet.Click));
        }

        [Test]
        public void KnockFor_KeepsTheKindsVoice()
        {
            HandVoice.KnockFor(FoundKind.Shell, Beach.GreveDuSoir, true, 1.5f, true, out var shell);
            Assert.That(shell.Pitch, Is.EqualTo(1.26f).Within(1e-4f));
            Assert.That(shell.GainDb, Is.EqualTo(-6f).Within(1e-4f));
            HandVoice.KnockFor(FoundKind.Glass, Beach.GreveDuSoir, true, 1.5f, true, out var glass);
            Assert.That(glass.Pitch, Is.EqualTo(1.6f).Within(1e-4f));
            HandVoice.KnockFor(FoundKind.Drift, Beach.GreveDuSoir, true, 1.5f, true, out var drift);
            Assert.That(drift.CutoffHz, Is.EqualTo(3000f).Within(1e-4f));
        }

        [Test]
        public void KnockGate_OnePerBodyInEightHundredths()
        {
            var g = new KnockGate();
            Assert.That(g.Allow(1, 10f), Is.True);
            Assert.That(g.Allow(1, 10.05f), Is.False);
            Assert.That(g.Allow(2, 10.05f), Is.True, "another body");
            Assert.That(g.Allow(1, 10.081f), Is.True);
        }

        [Test]
        public void KnockGate_SixteenASecond()
        {
            var g = new KnockGate();
            for (int i = 0; i < 16; i++) Assert.That(g.Allow(i, 5f + i * 0.01f), Is.True, "knock " + i);
            Assert.That(g.Allow(99, 5.5f), Is.False, "the seventeenth in the second");
            Assert.That(g.Allow(99, 6.2f), Is.True, "a new second");
        }

        [Test]
        public void KnockGate_ClearForgets()
        {
            var g = new KnockGate();
            Assert.That(g.Allow(1, 3f), Is.True);
            Assert.That(g.Allow(1, 3.01f), Is.False);
            g.Clear();
            Assert.That(g.Allow(1, 3.02f), Is.True);
            for (int i = 0; i < 15; i++) g.Allow(10 + i, 3.03f);
            g.Clear();
            Assert.That(g.Allow(50, 3.04f), Is.True, "the window is forgotten too");
        }
    }
}
