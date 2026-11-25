using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    /// <summary>Every beach has its own entry in every per-beach table (plan 20: a fourth beach, la mer de lait).</summary>
    public class BeachTablesTests
    {
        [Test]
        public void EveryBeach_HasItsOwnEntryInEveryTable()
        {
            foreach (Beach b in Enum.GetValues(typeof(Beach)))
            {
                Assert.That(BeachPresets.For(b).Beach, Is.EqualTo(b), b.ToString());
                Assert.DoesNotThrow(() => SpawnTable.For(b), b + " spawn");
                Assert.DoesNotThrow(() => BeachMixes.For(b), b + " mix");
                Assert.DoesNotThrow(() => ShellMixes.For(b), b + " shell mix");
                Assert.DoesNotThrow(() => ShellMixes101.For(b), b + " shell mix 101");
                Assert.DoesNotThrow(() => DriftMixes.For(b), b + " drift mix");
                Assert.DoesNotThrow(() => WrackSettings.For(b), b + " wrack");
                Assert.That(Strings.Get("beach.nuit", "fr"), Is.Not.Empty);
                Assert.That(Strings.Get("beach.nuit", "en"), Is.Not.Empty);
            }
            Assert.That(float.IsNegativeInfinity(AmbientRecipes.For(Beach.MerDeLait).WindDb), Is.False, "not la grève's silent wind");
            Assert.That(AmbientRecipes.FallbackGain(Beach.MerDeLait) * BeachPresets.For(Beach.MerDeLait).AmbientVolume, Is.EqualTo(0.25f).Within(1e-4f));
        }

        [Test]
        public void ZenithEv_PerBeach()
        {
            Assert.That(BeachPresets.For(Beach.GrandePlage).Light.ZenithEv, Is.EqualTo(1.5f));
            Assert.That(BeachPresets.For(Beach.CriqueAuMole).Light.ZenithEv, Is.EqualTo(0f));
            Assert.That(BeachPresets.For(Beach.MerDeLait).Light.ZenithEv, Is.EqualTo(0f));
            Assert.That(BeachPresets.For(Beach.GreveDuSoir).Light.ZenithEv, Is.EqualTo(0f), "the grève's evening has its own table");
        }

        [Test]
        public void Clouds_PerBeach()
        {
            Assert.That(BeachPresets.For(Beach.MerDeLait).Light.Clouds.Any, Is.False, "the Milky Way rises over a clear sea");
            // The mixes and the winds are taste values (by eye, in BeachPreset.cs): what is pinned here is what each sky is.
            var grande = BeachPresets.For(Beach.GrandePlage).Light.Clouds;
            Assert.That(grande.Cumulus, Is.GreaterThan(grande.Cirrus), "a summer cumulus first");
            Assert.That(grande.Cumulus + grande.Stratus + grande.Cirrus + grande.Veil, Is.LessThanOrEqualTo(1f), "HDRP divides the four by their sum above 1: keep them what they say");
            Assert.That(grande.Lit, Is.True); Assert.That(grande.Tint, Is.EqualTo(Color.white));
            var crique = BeachPresets.For(Beach.CriqueAuMole).Light.Clouds;
            Assert.That(crique.Stratus, Is.GreaterThan(0f), "an overcast");
            Assert.That(crique.Cirrus, Is.EqualTo(0f));
            Assert.That(crique.Lit, Is.False, "no sun on a lid of cloud");
            Assert.That(crique.Tint.r, Is.LessThan(0.8f), "grey");
            var greve = BeachPresets.GreveClouds();
            Assert.That(greve.Cirrus, Is.GreaterThan(greve.Cumulus), "cirrus for the low sun to set on fire");
            Assert.That(greve.Cumulus + greve.Stratus + greve.Cirrus + greve.Veil, Is.LessThanOrEqualTo(1f));
            Assert.That(greve.Lit, Is.True);
            foreach (var c in new[] { grande, crique, greve })
            {
                Assert.That(c.Any, Is.True);
                Assert.That(c.WindKmh, Is.InRange(5f, 40f), "a drift one sees after a minute, not a slide");
                Assert.That(c.WindTowardDeg, Is.InRange(0f, 360f));
            }
            Assert.That(BeachPresets.For(Beach.GreveDuSoir).Light.Clouds.Any, Is.True, "the preset's own state; the evening's keys are the real ones");
            foreach (var minutes in new[] { -10f, -4f, -1.7f, 0f, 1.7f, 5f, 12f, 25f, 38f })
            {
                var c = EveningSky.At(minutes).Clouds;
                Assert.That(c.Cumulus, Is.EqualTo(greve.Cumulus), "minute " + minutes); Assert.That(c.Cirrus, Is.EqualTo(greve.Cirrus), "minute " + minutes);
                Assert.That(c.WindKmh, Is.EqualTo(greve.WindKmh)); Assert.That(c.WindTowardDeg, Is.EqualTo(greve.WindTowardDeg)); Assert.That(c.Lit, Is.True);
            }
        }

        [Test]
        public void Evening_BetweenKeys_CloudsAreExactlyTheGreves()
        {
            // Nothing may change between two evening writes: a changed opacity makes HDRP bake the cloud lighting again.
            var want = BeachPresets.GreveClouds();
            foreach (var minutes in new[] { 7.3f, 30f })
            {
                var c = EveningSky.At(minutes).Clouds;
                string at = "minute " + minutes;
                Assert.That(c.Cumulus, Is.EqualTo(want.Cumulus), at); Assert.That(c.Stratus, Is.EqualTo(want.Stratus), at);
                Assert.That(c.Cirrus, Is.EqualTo(want.Cirrus), at); Assert.That(c.Veil, Is.EqualTo(want.Veil), at);
                Assert.That(c.Tint, Is.EqualTo(want.Tint), at); Assert.That(c.Ev, Is.EqualTo(want.Ev), at);
                Assert.That(c.WindKmh, Is.EqualTo(want.WindKmh), at); Assert.That(c.WindTowardDeg, Is.EqualTo(want.WindTowardDeg), at);
                Assert.That(c.Lit, Is.EqualTo(want.Lit), at);
            }
        }

        [Test]
        public void TheEnum_OnlyGrowsAtItsEnd()
        {
            Assert.That((int)Beach.GreveDuSoir, Is.EqualTo(0));
            Assert.That((int)Beach.CriqueAuMole, Is.EqualTo(1));
            Assert.That((int)Beach.GrandePlage, Is.EqualTo(2));
            Assert.That((int)Beach.MerDeLait, Is.EqualTo(3));
        }

        [Test]
        public void TheNightsTables_AreCopiesNotReferences_OfLaGrandePlages()
        {
            Assert.That(ShellMixes.For(Beach.MerDeLait), Is.EqualTo(ShellMixes.For(Beach.GrandePlage)));
            Assert.That(ShellMixes.For(Beach.MerDeLait), Is.Not.SameAs(ShellMixes.For(Beach.GrandePlage)));
            Assert.That(ShellMixes101.For(Beach.MerDeLait), Is.Not.SameAs(ShellMixes101.For(Beach.GrandePlage)));
            Assert.That(DriftMixes.For(Beach.MerDeLait), Is.Not.SameAs(DriftMixes.For(Beach.GrandePlage)));
        }

        [Test]
        public void TheNightsMix_IsQuartzAndGranite()
        {
            var mix = BeachMixes.For(Beach.MerDeLait);
            Assert.That(mix.Select(m => m.family), Is.EqualTo(new[] { PebbleFamily.Quartz, PebbleFamily.Quartzite, PebbleFamily.GraniteGris, PebbleFamily.Gres, PebbleFamily.Schiste }));
            Assert.That(mix.Select(m => m.weight), Is.EqualTo(new[] { 0.45f, 0.25f, 0.15f, 0.10f, 0.05f }));
            Assert.That(SpawnTable.For(Beach.MerDeLait).Select(s => s.weight).ToArray(), Is.EqualTo(new[] { 0.80f, 0.17f, 0.03f }), "the night keeps the grève's table");
        }

        [Test]
        public void LineupOffset_CentresTheRows_ForAnyCount()
        {
            Assert.That(PebbleWorkbench.LineupOffset(0, 3), Is.EqualTo(1f));
            Assert.That(PebbleWorkbench.LineupOffset(1, 3), Is.EqualTo(0f));
            Assert.That(PebbleWorkbench.LineupOffset(2, 3), Is.EqualTo(-1f));
            Assert.That(PebbleWorkbench.LineupOffset(0, 4), Is.EqualTo(1.5f));
            Assert.That(PebbleWorkbench.LineupOffset(3, 4), Is.EqualTo(-1.5f));
        }

        [Test]
        public void TheOverlay_HasAnEntryPerBeach_WithItsLabel()
        {
            Assert.That(Overlay.Order.Length, Is.EqualTo(Enum.GetValues(typeof(Beach)).Length));
            Assert.That(Overlay.Order[3], Is.EqualTo(Beach.MerDeLait));
            Assert.That(Overlay.BeachKeys.Length, Is.EqualTo(Overlay.Order.Length));
            Assert.That("4   " + Strings.Get(Overlay.BeachKeys[3], "fr"), Is.EqualTo("4   La mer de lait"));
        }
    }
}
