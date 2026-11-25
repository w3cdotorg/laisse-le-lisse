using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class AmbientLawsTests
    {
        [Test]
        public void Linear_OfMinusInfinity_IsSilence()
        {
            Assert.That(AmbientMix.Linear(float.NegativeInfinity), Is.EqualTo(0f));
            Assert.That(AmbientMix.Linear(0f), Is.EqualTo(1f));
            Assert.That(AmbientMix.Linear(-6.0206f), Is.EqualTo(0.5f).Within(1e-3f));
        }

        [Test]
        public void WaveStart_PutsThePeakHalfASecondBeforeTheWaterIsAtItsTop()
        {
            foreach (int k in new[] { 0, 1, 7 })
                Assert.That(AmbientMix.WaveStart(k) + AmbientMix.WavePeakSeconds, Is.EqualTo(k * 9f + 2.2f).Within(1e-4f));
            Assert.That(AmbientMix.WaveOffsetInCycle, Is.EqualTo(-1f).Within(1e-4f));
        }

        [Test]
        public void NextWaveTop_IsTheFirstTopAtOrAfterNow()
        {
            Assert.That(AmbientMix.NextWaveTop(0f), Is.EqualTo(2.2f).Within(1e-4f));
            Assert.That(AmbientMix.NextWaveTop(2.2f), Is.EqualTo(2.2f).Within(1e-4f));
            Assert.That(AmbientMix.NextWaveTop(2.3f), Is.EqualTo(11.2f).Within(1e-4f));
            Assert.That(AmbientMix.NextWaveTop(-50f), Is.GreaterThanOrEqualTo(-50f).And.LessThan(-50f + 9f));
        }

        [Test]
        public void FallbackGain_GivesTheBrownNoiseItsOldLevelWhateverTheMaster()
        {
            Assert.That(AmbientRecipes.FallbackGain(Beach.GreveDuSoir) * BeachPresets.For(Beach.GreveDuSoir).AmbientVolume, Is.EqualTo(0.2f).Within(1e-4f));
            Assert.That(AmbientRecipes.FallbackGain(Beach.CriqueAuMole) * BeachPresets.For(Beach.CriqueAuMole).AmbientVolume, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(AmbientRecipes.FallbackGain(Beach.GrandePlage) * BeachPresets.For(Beach.GrandePlage).AmbientVolume, Is.EqualTo(0.35f).Within(1e-4f));
            Assert.That(AmbientRecipes.FallbackGain(Beach.MerDeLait) * BeachPresets.For(Beach.MerDeLait).AmbientVolume, Is.EqualTo(0.25f).Within(1e-4f));
        }

        [Test]
        public void Recipes_TheNight_HasItsOwnQuietMix_AndNoGulls()
        {
            var n = AmbientRecipes.For(Beach.MerDeLait);
            Assert.That(n.WaveDb, Is.EqualTo(-4f));
            Assert.That(n.FarDb, Is.EqualTo(-10f));
            Assert.That(n.WindDb, Is.EqualTo(-18f));
            Assert.That(n.WanderDb, Is.EqualTo(1.5f));
            Assert.That(n.HasGulls, Is.False);
        }

        [Test]
        public void WaveIndexAt_IsTheLastWaveWhoseStartHasPassed()
        {
            Assert.That(AmbientMix.WaveIndexAt(AmbientMix.WaveStart(3)), Is.EqualTo(3));
            Assert.That(AmbientMix.WaveIndexAt(AmbientMix.WaveStart(3) - 0.01f), Is.EqualTo(2));
            Assert.That(AmbientMix.WaveIndexAt(0f), Is.EqualTo(0));
        }

        [Test]
        public void Recipes_GullsOnTheCoveOnly_WindOffOnTheGreve()
        {
            Assert.That(AmbientRecipes.For(Beach.CriqueAuMole).HasGulls, Is.True);
            Assert.That(AmbientRecipes.For(Beach.GreveDuSoir).HasGulls, Is.False);
            Assert.That(AmbientRecipes.For(Beach.GrandePlage).HasGulls, Is.False);
            Assert.That(float.IsNegativeInfinity(AmbientRecipes.For(Beach.GreveDuSoir).WindDb), Is.True);

            var c = AmbientRecipes.For(Beach.CriqueAuMole);
            Assert.That(c.WaveDb, Is.EqualTo(-3f));
            Assert.That(c.FarDb, Is.EqualTo(-10f));
            Assert.That(c.WindDb, Is.EqualTo(-14f));
            Assert.That(c.GullMinSeconds, Is.EqualTo(20f));
            Assert.That(c.GullMaxSeconds, Is.EqualTo(75f));
            Assert.That(c.GullDb, Is.EqualTo(-12f));
            var g = AmbientRecipes.For(Beach.GrandePlage);
            Assert.That(g.FarDb, Is.EqualTo(-5f));
            Assert.That(g.WindDb, Is.EqualTo(-9f));
            Assert.That(g.WanderDb, Is.EqualTo(2f));
            var v = AmbientRecipes.For(Beach.GreveDuSoir);
            Assert.That(v.FarDb, Is.EqualTo(-8f));
            Assert.That(v.WaveDb, Is.EqualTo(0f));
            Assert.That(g.WaveDb, Is.EqualTo(0f));
            foreach (Beach b in new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait })
                Assert.That(AmbientRecipes.For(b).WaveJitterDb, Is.EqualTo(1.5f));
            Assert.That(v.WanderDb, Is.EqualTo(1.5f));
        }

        [Test]
        public void SlowWander_StaysInRange_MovesSlowly_AndDiffersByLayer()
        {
            var w = new SlowWander(7, 0);
            for (float t = 0f; t <= 3600f; t += 0.5f)
            {
                Assert.That(System.Math.Abs(w.At(t)), Is.LessThanOrEqualTo(1f));
                Assert.That(System.Math.Abs(w.At(t + 1f) - w.At(t)), Is.LessThanOrEqualTo(0.21f));
            }
            Assert.That(new SlowWander(7, 1).At(100f), Is.Not.EqualTo(w.At(100f)));
            var other = new SlowWander(7, 1);
            bool differs = false;
            foreach (float t in new[] { 50f, 100f, 150f, 200f })
                if (System.Math.Abs(other.At(t) - w.At(t)) > 0.05f) differs = true;
            Assert.That(differs, Is.True);

            float steepest = 0f;
            for (int seed = 1; seed <= 50; seed++)
            {
                var sw = new SlowWander(seed, 0);
                for (int t = 0; t <= 600; t++)
                    steepest = System.Math.Max(steepest, System.Math.Abs(sw.At(t + 1f) - sw.At(t)));
            }
            Assert.That(steepest, Is.LessThanOrEqualTo(0.16f));
            Assert.That(new SlowWander(7, 0).At(100f), Is.EqualTo(w.At(100f)));
        }

        [Test]
        public void SlowWander_AtAnHourOfPlay_StillMoves()
        {
            var w = new SlowWander(3, 2);
            Assert.That(w.At(3600f), Is.Not.EqualTo(w.At(3610f)));
        }

        [Test]
        public void EventSchedule_NeverRepeatsAVariant_AndStaysInItsRanges()
        {
            var s = new EventSchedule(11);
            int previous = -1;
            var seen = new bool[4];
            for (int i = 0; i < 500; i++)
            {
                var shot = s.Next(20f, 75f, 4);
                seen[shot.Variant] = true;
                Assert.That(shot.Delay, Is.InRange(20f, 75f));
                Assert.That(shot.Variant, Is.InRange(0, 3));
                Assert.That(shot.Variant, Is.Not.EqualTo(previous));
                Assert.That(shot.Pan, Is.InRange(-0.7f, 0.7f));
                Assert.That(shot.GainDb, Is.InRange(-8f, 0f));
                Assert.That(shot.CutoffHz, Is.InRange(2500f, 9000f));
                Assert.That(shot.Pitch, Is.InRange(0.94f, 1.06f));
                previous = shot.Variant;
            }
            Assert.That(seen, Is.All.True);
        }

        [Test]
        public void EventSchedule_WithNoVariant_DoesNotThrow()
        {
            var s = new EventSchedule(5);
            EventSchedule.Shot shot = default;
            Assert.DoesNotThrow(() => shot = s.Next(1f, 2f, 0));
            Assert.That(shot.Variant, Is.EqualTo(0));
            Assert.That(shot.Delay, Is.InRange(1f, 2f));
        }

        [Test]
        public void EventSchedule_WithOneVariant_ReturnsIt()
        {
            var s = new EventSchedule(5);
            for (int i = 0; i < 20; i++) Assert.That(s.Next(1f, 2f, 1).Variant, Is.EqualTo(0));
        }
    }
}
