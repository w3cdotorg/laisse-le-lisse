using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class BeachSwitchTests
    {
        [Test]
        public void Switch_OnlyFromTheBeachState()
        {
            var s = new BeachSwitchLogic { OpeningDone = true };
            Assert.That(s.Request(Beach.GrandePlage, holdingNothing: false), Is.False);
            Assert.That(s.Request(Beach.GreveDuSoir, holdingNothing: true), Is.False, "same beach");
            Assert.That(s.Request(Beach.GrandePlage, holdingNothing: true), Is.True);
            Assert.That(s.Request(Beach.CriqueAuMole, holdingNothing: true), Is.False, "a switch is running");
        }

        [Test]
        public void Switch_FadesOutDressesFadesIn()
        {
            var s = new BeachSwitchLogic { OpeningDone = true, FadeSeconds = 0.5f };
            s.Request(Beach.GrandePlage, true);
            bool dressed = false; float peak = 0f;
            for (int i = 0; i < 120; i++)
            {
                if (s.Tick(1f / 60f)) { dressed = true; Assert.That(s.Alpha, Is.EqualTo(1f).Within(0.05f), "dress behind black"); }
                peak = Mathf.Max(peak, s.Alpha);
            }
            Assert.That(dressed, Is.True);
            Assert.That(s.Current, Is.EqualTo(Beach.GrandePlage));
            Assert.That(s.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.Idle));
            Assert.That(s.Alpha, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(peak, Is.EqualTo(1f).Within(0.05f));
        }

        [Test]
        public void Switch_WaitsForTheOpening()
        {
            var s = new BeachSwitchLogic();
            Assert.That(s.Request(Beach.GrandePlage, true), Is.False);
            s.OpeningDone = true;
            Assert.That(s.Request(Beach.GrandePlage, true), Is.True);
        }

        [Test]
        public void Dressing_HoldsWhileNotDressed()
        {
            var s = new BeachSwitchLogic { OpeningDone = true, FadeSeconds = 0.5f };
            s.Request(Beach.GrandePlage, true);
            for (int i = 0; i < 120 && s.CurrentPhase != BeachSwitchLogic.Phase.Dressing; i++) s.Tick(1f / 60f);
            Assert.That(s.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.Dressing));
            for (int i = 0; i < 10; i++)
            {
                Assert.That(s.Tick(1f / 60f, dressed: false), Is.False);
                Assert.That(s.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.Dressing));
                Assert.That(s.Alpha, Is.EqualTo(1f), "still black");
            }
            s.Tick(1f / 60f, dressed: true);
            Assert.That(s.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.FadingIn));
        }

        [Test]
        public void Tick_DefaultsToDressed()
        {
            var s = new BeachSwitchLogic { OpeningDone = true, FadeSeconds = 0.5f };
            s.Request(Beach.GrandePlage, true);
            for (int i = 0; i < 120 && s.CurrentPhase != BeachSwitchLogic.Phase.Dressing; i++) s.Tick(1f / 60f);
            s.Tick(1f / 60f);
            Assert.That(s.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.FadingIn));
        }
    }
}
