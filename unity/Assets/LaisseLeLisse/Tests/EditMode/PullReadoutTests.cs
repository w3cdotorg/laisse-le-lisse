using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PullReadoutTests
    {
        const float Dt = 1f / 60f;

        [Test]
        public void Gesture_ExposesPullAndKeepsTheMaxAfterRelease()
        {
            var g = new GestureLogic { LickAllowed = false };
            var pos = new Vector2(600f, 500f);
            for (int i = 0; i < 20; i++) { var d = new Vector2(0f, -6f); pos += d; g.Step(i == 0, true, pos, d, Dt); }
            Assert.That(g.Pull, Is.EqualTo(114f).Within(0.5f), "the press frame moves 6 px before the anchor is taken: 19 x 6");
            for (int i = 0; i < 5; i++) { var d = new Vector2(0f, 6f); pos += d; g.Step(false, true, pos, d, Dt); }
            Assert.That(g.Pull, Is.EqualTo(84f).Within(0.5f));
            Assert.That(g.MaxPull, Is.EqualTo(114f).Within(0.5f));
            g.Step(false, false, pos, Vector2.zero, Dt);
            Assert.That(g.Pull, Is.EqualTo(0f));
            Assert.That(g.MaxPull, Is.EqualTo(114f).Within(0.5f), "the last press's max stays on screen");
            g.Step(true, true, pos, Vector2.zero, Dt);
            Assert.That(g.MaxPull, Is.EqualTo(0f), "a new press starts a new max");
        }

        [Test]
        public void Probe_ComparesDeltaWithPositionWhenTheCursorMoves()
        {
            var p = new DeltaScaleProbe();
            Assert.That(p.HasData, Is.False);
            for (int i = 0; i < 50; i++) p.Feed(new Vector2(3f, 4f), new Vector2(6f, 8f));
            Assert.That(p.HasData, Is.True);
            Assert.That(p.Ratio, Is.EqualTo(0.5f).Within(1e-4f));
            for (int i = 0; i < 50; i++) p.Feed(new Vector2(3f, 4f), Vector2.zero);   // locked cursor: the position never moves
            Assert.That(p.Ratio, Is.EqualTo(0.5f).Within(1e-4f), "frames without a position change are not evidence");
        }

        [Test]
        public void Readout_ArrowsMoveTheThresholdBy20WithinBounds()
        {
            Assert.That(PullReadout.Adjust(160f, up: true, down: false), Is.EqualTo(180f));
            Assert.That(PullReadout.Adjust(160f, up: false, down: true), Is.EqualTo(140f));
            Assert.That(PullReadout.Adjust(PullReadout.MinThreshold, up: false, down: true), Is.EqualTo(PullReadout.MinThreshold));
            Assert.That(PullReadout.Adjust(PullReadout.MaxThreshold, up: true, down: false), Is.EqualTo(PullReadout.MaxThreshold));
        }

        [Test]
        public void Readout_TextNamesTheFiguresReadOnScreen()
        {
            var text = PullReadout.Format(pull: 84f, maxPull: 114f, threshold: 160f, gesture: GestureLogic.Gesture.Polish, locked: true, width: 2560, height: 1600, probe: new DeltaScaleProbe(), lastReleaseSpeedPx: 3250f, flickMinPx: 1800f);
            StringAssert.Contains("84", text);
            StringAssert.Contains("114", text);
            StringAssert.Contains("160", text);
            StringAssert.Contains("2560", text);
            StringAssert.Contains("verrouill", text);
            StringAssert.Contains("Dernier lâcher : 3250 px/s   (lancer à partir de 1800)", text);
        }

        [Test]
        public void Probe_IgnoresWarpsAndFramesWithoutDelta()
        {
            var p = new DeltaScaleProbe();
            for (int i = 0; i < 50; i++) p.Feed(new Vector2(6f, 8f), new Vector2(6f, 8f));
            p.Feed(Vector2.zero, new Vector2(400f, 300f));            // the cursor jumps to the window centre as it locks
            p.Feed(new Vector2(1f, 0f), new Vector2(300f, 0f));        // or the window lost focus: position moves, delta does not
            for (int i = 0; i < 20; i++) p.Feed(Vector2.zero, new Vector2(5f, 0f));
            Assert.That(p.Ratio, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Readout_GestureNamesAreFrench()
        {
            var text = PullReadout.Format(0f, 0f, 160f, GestureLogic.Gesture.Lick, false, 1280, 800, new DeltaScaleProbe(), 0f, 1800f);
            StringAssert.Contains("léchage", text.Split('\n')[2]);
        }

        [Test]
        public void Format_ShowsTheEveningOnlyWhereThereIsOne()
        {
            var without = PullReadout.Format(0f, 0f, 160f, GestureLogic.Gesture.Lick, false, 1280, 800, new DeltaScaleProbe(), 0f, 1800f, float.NaN);
            StringAssert.DoesNotContain("Soir", without);
            var with = PullReadout.Format(0f, 0f, 160f, GestureLogic.Gesture.Lick, false, 1280, 800, new DeltaScaleProbe(), 0f, 1800f, 12.34f);
            StringAssert.Contains("Soir : +12,3 min", with);
            StringAssert.Contains("rayon vert", with);
            StringAssert.Contains("flèches gauche / droite", with);
            StringAssert.DoesNotContain("V :", with);
            StringAssert.DoesNotContain("photo", with);
            var lines = with.Split('\n');
            Assert.That(lines[lines.Length - 1], Is.EqualTo("D : masquer"));
            Assert.That(lines.Length, Is.EqualTo(without.Split('\n').Length + 1));
            StringAssert.Contains("Soir : -9,5 min", PullReadout.Format(0f, 0f, 160f, GestureLogic.Gesture.Lick, false, 1280, 800, new DeltaScaleProbe(), 0f, 1800f, -9.5f));
        }

        [Test]
        public void Format_ShowsTheNightOnlyWhereThereIsOne_TheWayItShowsTheEvening()
        {
            var without = PullReadout.Format(0f, 0f, 160f, GestureLogic.Gesture.Lick, false, 1280, 800, new DeltaScaleProbe(), 0f, 1800f, float.NaN, float.NaN);
            StringAssert.DoesNotContain("Nuit", without);
            var with = PullReadout.Format(0f, 0f, 160f, GestureLogic.Gesture.Lick, false, 1280, 800, new DeltaScaleProbe(), 0f, 1800f, float.NaN, 42.5f);
            StringAssert.Contains("Nuit : +42,5 min", with);
            StringAssert.Contains("±10 min", with);
            StringAssert.DoesNotContain("Soir", with);
            var lines = with.Split('\n');
            Assert.That(lines[lines.Length - 1], Is.EqualTo("D : masquer"));
            Assert.That(lines.Length, Is.EqualTo(without.Split('\n').Length + 1));
            Assert.That(PullReadout.NightStepMinutes * SunPath.DegreesPerMinute, Is.EqualTo(2.5f).Within(1e-4f), "an arrow turns the sky 2.5 degrees");
        }
    }
}
