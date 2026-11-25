using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class DiagOverlayTests
    {
        [Test]
        public void FpsMeter_EmptyGivesZero()
        {
            var m = new FpsMeter();
            Assert.That(m.AverageFps, Is.EqualTo(0f));
            Assert.That(m.WorstMs, Is.EqualTo(0f));
        }

        [Test]
        public void FpsMeter_SixtyFramesOf16_7()
        {
            var m = new FpsMeter();
            for (int i = 0; i < 60; i++) m.Add(16.7f);
            Assert.That(m.AverageFps, Is.EqualTo(59.9f).Within(0.3f));
            Assert.That(m.WorstMs, Is.EqualTo(16.7f).Within(0.01f));
        }

        [Test]
        public void FpsMeter_ASlowFrameLeavesTheWorstAfterTwoSeconds()
        {
            var m = new FpsMeter();
            m.Add(100f);
            for (int i = 0; i < 250; i++) m.Add(10f);   // 2.5 s
            Assert.That(m.WorstMs, Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void FpsMeter_AverageLooksAtTheLastHalfSecondOnly()
        {
            var m = new FpsMeter();
            for (int i = 0; i < 100; i++) m.Add(100f);   // 10 s at 10 fps
            for (int i = 0; i < 60; i++) m.Add(10f);     // 0.6 s at 100 fps
            Assert.That(m.AverageFps, Is.EqualTo(100f).Within(0.5f));
            m.Reset();
            Assert.That(m.AverageFps, Is.EqualTo(0f));
        }

        [Test]
        public void Lines_HoldTheSizesAndOneDecimalWithADotInAnyCulture()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var t = DiagText.Lines("gpu=X", 960, 540, 1920, 1080, 31.24f, 55f, "Sea", false, "none");
                Assert.That(t, Does.Contain("gpu=X"));
                Assert.That(t, Does.Contain("screen 960x540 display 1920x1080"));
                Assert.That(t, Does.Contain("fps 31.2  worst 55.0 ms"));
                Assert.That(t, Does.Contain("switch: Sea (on)"));
                Assert.That(t, Does.Contain("off: none"));
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [Test]
        public void Lines_SaysOffWhenTheSelectedSwitchIsOff()
        {
            var t = DiagText.Lines("d", 1, 1, 1, 1, 0f, 0f, "Bloom", true, "Sea,Bloom");
            Assert.That(t, Does.Contain("Bloom (off)"));
            Assert.That(t, Does.Contain("off: Sea,Bloom"));
        }

        [Test]
        public void DiagFolder_FlagThenExeFolderThenNothing()
        {
            Assert.That(DiagText.DiagFolder(new[] { "app", "-diag", "-diagOut", "/x/out" }, "C:\\game"), Is.EqualTo("/x/out"));
            Assert.That(DiagText.DiagFolder(new[] { "app", "-diag" }, "C:\\game"), Is.EqualTo("C:\\game"));
            Assert.That(DiagText.DiagFolder(new[] { "app", "-diag" }, ""), Is.EqualTo(""));
        }

        [Test]
        public void TrialLogFormat_PlainLogIsOneLine_ExceptionCarriesItsStack()
        {
            Assert.That(TrialLog.Format(LogType.Log, "hello", "at Foo()"), Is.EqualTo("[Log] hello"));
            var e = TrialLog.Format(LogType.Exception, "boom", "at A()\nat B()\n");
            Assert.That(e, Is.EqualTo("[Exception] boom\nat A()\nat B()"));
        }
    
        [Test]
        public void Format_CutsAMessageThatIsTooLong()
        {
            // Review of plan 26: the log's cap counts lines; one message of a megabyte on one line went through whole.
            string line = TrialLog.Format(LogType.Log, new string('x', TrialLog.MaxMessageChars + 500), "");
            Assert.That(line.Length, Is.LessThan(TrialLog.MaxMessageChars + 40));
            Assert.That(line, Does.EndWith("[cut]"));
            Assert.That(TrialLog.Format(LogType.Log, "short", ""), Is.EqualTo("[Log] short"));
        }
    
        [Test]
        public void Pad_SaysNoneOrTheControllerAsThePlayerSeesIt()
        {
            // Plan 26b: on the handheld the snapshot is how one learns, without anyone's thumbs, whether a controller is seen and what it calls its buttons.
            Assert.That(DiagText.Pad(null, null, PadLabels.Xbox, 0, 1, false, false), Is.EqualTo("pad=none gamepads=0 joysticks=1"));
            string line = DiagText.Pad("Xbox Controller", "XInputControllerWindows", PadLabels.Xbox, 1, 0, true, true);
            Assert.That(line, Does.StartWith("pad=Xbox Controller layout=XInputControllerWindows gamepads=1 joysticks=0 south=A east=B north=Y west=X"));
            Assert.That(line, Does.EndWith("leads=True help=True"));
        }
    }
}
