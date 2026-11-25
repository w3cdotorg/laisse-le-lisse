using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class RenderSizeTests
    {
        // Plan 7 (2026-11-06): the scene costs about 12 ms per million pixels on the reference Mac; 1280x800 holds 60 fps,
        // 1600x1000 gives 49, the native 3420x2148 gives 11. Full screen renders at 800 lines, scaled by macOS.

        [Test]
        public void FullScreen_RendersAt800LinesWithTheDisplayAspect()
        {
            var s = RenderSize.ForFullScreen(3420, 2148);
            Assert.That(s.y, Is.EqualTo(RenderSize.MaxLines));
            Assert.That(s.x, Is.EqualTo(1274));   // 800 x 3420 / 2148, rounded to an even width
            Assert.That(RenderSize.ForFullScreen(2560, 1606), Is.EqualTo(new UnityEngine.Vector2Int(1276, 800)));
        }

        [Test]
        public void FullScreen_LeavesASmallDisplayAlone()
        {
            Assert.That(RenderSize.ForFullScreen(1280, 720), Is.EqualTo(new UnityEngine.Vector2Int(1280, 720)));
        }

        [Test]
        public void ASizeGivenOnTheCommandLineWins()
        {
            Assert.That(RenderSize.SizeForced(new[] { "/app", "-smoke", "fps", "-screen-height", "1000" }), Is.True);
            Assert.That(RenderSize.SizeForced(new[] { "/app", "-screen-fullscreen", "1" }), Is.False);
        }

        [Test]
        public void Target_ComesFromTheDisplayNotFromTheSavedSize()
        {
            // Review of plan 7: Screen.currentResolution is the player's own back buffer in a full-screen window, so a size
            // saved by an earlier launch (1280x800 windowed, another display) must not be taken for the display.
            var display = new UnityEngine.Vector2Int(3420, 2148);
            Assert.That(RenderSize.Target(display, new UnityEngine.Vector2Int(1280, 800), windowed: false, forced: false), Is.EqualTo(new UnityEngine.Vector2Int(1274, 800)));
            Assert.That(RenderSize.Target(new UnityEngine.Vector2Int(2560, 1440), new UnityEngine.Vector2Int(1274, 800), windowed: false, forced: false), Is.EqualTo(new UnityEngine.Vector2Int(1422, 800)), "a 16:9 external display");
            Assert.That(RenderSize.Target(display, new UnityEngine.Vector2Int(1274, 800), windowed: false, forced: false), Is.Null, "already right: nothing to do");
            Assert.That(RenderSize.Target(display, new UnityEngine.Vector2Int(1280, 800), windowed: true, forced: false), Is.Null);
            Assert.That(RenderSize.Target(display, new UnityEngine.Vector2Int(3420, 2148), windowed: false, forced: true), Is.Null);
        }

        [Test]
        public void FullScreen_Renders720LinesOnAFasterDisplay()
        {
            // Plan 13 task 7 (2026-11-10): 800 lines cost about 13.7 ms a frame on the reference Mac, over the 13.3 ms budget of a 75 Hz display.
            Assert.That(RenderSize.ForFullScreen(2560, 1440, 75.0), Is.EqualTo(new UnityEngine.Vector2Int(1280, 720)));
            Assert.That(RenderSize.ForFullScreen(2560, 1440, 60.0), Is.EqualTo(new UnityEngine.Vector2Int(1422, 800)));
            Assert.That(RenderSize.ForFullScreen(2560, 1440, 0.0), Is.EqualTo(new UnityEngine.Vector2Int(1422, 800)), "an unknown rate counts as 60 Hz");
            Assert.That(RenderSize.ForFullScreen(1280, 720, 120.0), Is.EqualTo(new UnityEngine.Vector2Int(1280, 720)), "a display of 720 lines or fewer is left alone");
            Assert.That(RenderSize.LinesFor(59.94), Is.EqualTo(800));
            Assert.That(RenderSize.LinesFor(120.0), Is.EqualTo(720));
            Assert.That(RenderSize.LinesFor(double.NaN), Is.EqualTo(800));
            Assert.That(RenderSize.LinesFor(-1.0), Is.EqualTo(800));
        }

        [Test]
        public void Target_UsesTheRefreshRate()
        {
            var display = new UnityEngine.Vector2Int(2560, 1440);
            Assert.That(RenderSize.Target(display, new UnityEngine.Vector2Int(1422, 800), windowed: false, forced: false, 75.0), Is.EqualTo(new UnityEngine.Vector2Int(1280, 720)));
            Assert.That(RenderSize.Target(display, new UnityEngine.Vector2Int(1280, 720), windowed: false, forced: false, 75.0), Is.Null, "already right");
        }

        [Test]
        public void ForcedLines_ReadsTheLinesFlag()
        {
            Assert.That(RenderSize.ForcedLines(null), Is.EqualTo(0));
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-smoke", "fps" }), Is.EqualTo(0), "absent");
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "540" }), Is.EqualTo(540));
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "abc" }), Is.EqualTo(0));
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "100" }), Is.EqualTo(0), "below MinForcedLines");
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "5000" }), Is.EqualTo(0), "above MaxForcedLines");
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "180" }), Is.EqualTo(RenderSize.MinForcedLines));
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "2160" }), Is.EqualTo(RenderSize.MaxForcedLines));
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines" }), Is.EqualTo(0), "-lines last has no value");
            Assert.That(RenderSize.ForcedLines(new[] { "/app", "-lines", "540", "-lines", "720" }), Is.EqualTo(720), "the last one wins");
        }

        [Test]
        public void FullScreen_AForcedLineCountReplacesTheDefault()
        {
            Assert.That(RenderSize.ForFullScreen(1280, 720, 60, 540), Is.EqualTo(new UnityEngine.Vector2Int(960, 540)));
            Assert.That(RenderSize.ForFullScreen(960, 540, 60, 720), Is.EqualTo(new UnityEngine.Vector2Int(960, 540)), "a display with fewer lines is left alone");
            Assert.That(RenderSize.Target(new UnityEngine.Vector2Int(1280, 720), new UnityEngine.Vector2Int(1280, 720), windowed: false, forced: false, 60.0, 540), Is.EqualTo(new UnityEngine.Vector2Int(960, 540)));
        }

        [Test]
        public void NextLevel_CyclesTheLevels_AndWraps()
        {
            Assert.That(RenderSize.Levels, Is.EqualTo(new[] { 540, 720, 800, 1080 }));
            Assert.That(RenderSize.NextLevel(540), Is.EqualTo(720));
            Assert.That(RenderSize.NextLevel(720), Is.EqualTo(800));
            Assert.That(RenderSize.NextLevel(800), Is.EqualTo(1080));
            Assert.That(RenderSize.NextLevel(1080), Is.EqualTo(540), "the wrap");
        }

        [Test]
        public void NextLevel_OnASmallDisplay_StopsAtTheFirstLevelThatIsTheDisplayItself()
        {
            // 1280x800: 800 is the screen's own size, 1080 would show the same picture under another name
            Assert.That(RenderSize.NextLevel(720, 800), Is.EqualTo(800));
            Assert.That(RenderSize.NextLevel(800, 800), Is.EqualTo(540), "1080 is skipped");
            // 1366x768: 800 stands for the screen's own 768 lines
            Assert.That(RenderSize.NextLevel(720, 768), Is.EqualTo(800));
            Assert.That(RenderSize.NextLevel(800, 768), Is.EqualTo(540));
            // 960x540: one level only
            Assert.That(RenderSize.NextLevel(540, 540), Is.EqualTo(540));
            Assert.That(RenderSize.NextLevel(800, 540), Is.EqualTo(540), "a level kept from a larger screen");
            // a large or unknown display: every level
            Assert.That(RenderSize.NextLevel(800, 2148), Is.EqualTo(1080));
            Assert.That(RenderSize.NextLevel(800, 1080), Is.EqualTo(1080));
            Assert.That(RenderSize.NextLevel(800, 0), Is.EqualTo(1080));
            Assert.That(RenderSize.NextLevel(1080, 4000), Is.EqualTo(540));
        }

        [Test]
        public void NextLevel_AStrayValue_GoesToTheFirstLevelAboveIt_OrToTheFirst()
        {
            Assert.That(RenderSize.NextLevel(600), Is.EqualTo(720));
            Assert.That(RenderSize.NextLevel(2000), Is.EqualTo(540));
            Assert.That(RenderSize.NextLevel(0), Is.EqualTo(540));
            Assert.That(RenderSize.NextLevel(-5), Is.EqualTo(540));
        }

        [Test]
        public void DefaultLines_720OnWindows_TheRefreshRateRuleElsewhere()
        {
            Assert.That(RenderSize.DefaultLines(true, 60.0), Is.EqualTo(720));
            Assert.That(RenderSize.DefaultLines(true, 144.0), Is.EqualTo(720));
            Assert.That(RenderSize.DefaultLines(false, 60.0), Is.EqualTo(800));
            Assert.That(RenderSize.DefaultLines(false, 75.0), Is.EqualTo(720));
        }

        [Test]
        public void ChosenLines_TheSettingWins_ThenTheFlag_ThenTheDefault()
        {
            Assert.That(RenderSize.ChosenLines(1080, 540, false, 60.0), Is.EqualTo(1080), "the menu's choice wins over -lines");
            Assert.That(RenderSize.ChosenLines(0, 540, false, 60.0), Is.EqualTo(540), "-lines wins over the default");
            Assert.That(RenderSize.ChosenLines(0, 0, false, 60.0), Is.EqualTo(800), "a Mac at 60 Hz");
            Assert.That(RenderSize.ChosenLines(0, 0, false, 75.0), Is.EqualTo(720), "a Mac at 75 Hz");
            Assert.That(RenderSize.ChosenLines(0, 0, true, 60.0), Is.EqualTo(720), "a Windows player");
            Assert.That(RenderSize.ChosenLines(600, 0, false, 60.0), Is.EqualTo(800), "a setting that is not a level is ignored");
            Assert.That(RenderSize.ChosenLines(600, 540, true, 60.0), Is.EqualTo(540), "ignored, so the flag answers");
        }
    }
}
