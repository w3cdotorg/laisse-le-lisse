using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class AppSettingsTests
    {
        [Test]
        public void Handedness_ParsesAndDefaultsRight()
        {
            Assert.That(AppSettings.ParseHandedness("left"), Is.EqualTo(Handedness.Left));
            Assert.That(AppSettings.ParseHandedness("Left"), Is.EqualTo(Handedness.Left));
            Assert.That(AppSettings.ParseHandedness(""), Is.EqualTo(Handedness.Right));
            Assert.That(AppSettings.ParseHandedness(null), Is.EqualTo(Handedness.Right));
            Assert.That(AppSettings.ParseHandedness("bogus"), Is.EqualTo(Handedness.Right));
        }

        [Test]
        public void Language_FileWinsThenSystem()
        {
            Assert.That(AppSettings.Language(new SatchelData { language = "en" }, SystemLanguage.French), Is.EqualTo("en"));
            Assert.That(AppSettings.Language(new SatchelData { language = "" }, SystemLanguage.French), Is.EqualTo("fr"));
            Assert.That(AppSettings.Language(new SatchelData { language = "" }, SystemLanguage.German), Is.EqualTo("en"));
            Assert.That(AppSettings.Language(new SatchelData { language = "fr" }, SystemLanguage.English), Is.EqualTo("fr"));
            Assert.That(AppSettings.Language(new SatchelData { language = "xx" }, SystemLanguage.English), Is.EqualTo("en"));
        }

        [Test]
        public void Satchel_RoundTripsHandedness()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lll-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var path = Path.Combine(dir, Satchel.FileName);
                var data = new SatchelData { handedness = "left" };
                Satchel.Save(path, data);
                Assert.That(Satchel.Load(path).handedness, Is.EqualTo("left"));
                File.WriteAllText(path, "{\"schemaVersion\":1,\"language\":\"\",\"kept\":[]}");
                Assert.That(Satchel.Load(path).handedness, Is.EqualTo("right"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void Language_SavedBeforeApplied()
        {
            var data = new SatchelData { language = "fr" };
            string savedAs = null;
            string applied = AppSettings.ChangeLanguage(data, "en", d => savedAs = d.language);
            Assert.That(savedAs, Is.EqualTo("en"), "the save sees the new language");
            Assert.That(applied, Is.EqualTo("en"));
            Assert.That(data.language, Is.EqualTo("en"));
            var failing = new SatchelData { language = "fr" };
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Settings save failed"));
            Assert.That(AppSettings.ChangeLanguage(failing, "en", d => throw new System.IO.IOException("disk")), Is.EqualTo("en"), "a failed save still applies the language in memory");
        }

        [Test]
        public void Handedness_ToggledAndSavedFirst()
        {
            var data = new SatchelData { handedness = AppSettings.RightHanded };
            string savedAs = null;
            var hand = AppSettings.ToggleHandedness(data, d => savedAs = d.handedness);
            Assert.That(hand, Is.EqualTo(Handedness.Left));
            Assert.That(savedAs, Is.EqualTo(AppSettings.LeftHanded));
            Assert.That(AppSettings.ToggleHandedness(data, d => { }), Is.EqualTo(Handedness.Right));
        }

        [Test]
        public void ChangeLines_CyclesFromWhatIsInForce_Saves_AndReturnsTheNewLevel()
        {
            var data = new SatchelData();
            int savedAs = -1;
            Assert.That(AppSettings.ChangeLines(data, 800, d => savedAs = d.lines), Is.EqualTo(1080), "from the default the caller passes");
            Assert.That(savedAs, Is.EqualTo(1080), "the save sees the new value");
            Assert.That(data.lines, Is.EqualTo(1080));
            Assert.That(AppSettings.ChangeLines(data, data.lines, null), Is.EqualTo(540), "the wrap");
            Assert.That(AppSettings.ChangeLines(data, 720, null), Is.EqualTo(800));
        }

        [Test]
        public void ChangeLines_OnASmallDisplay_SkipsTheLevelsAboveIt()
        {
            var data = new SatchelData();
            Assert.That(AppSettings.ChangeLines(data, 800, null, displayLines: 800), Is.EqualTo(540));
            Assert.That(data.lines, Is.EqualTo(540));
        }

        [Test]
        public void ChangeLines_AFailedSave_StillAppliesInMemory()
        {
            var data = new SatchelData();
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("Settings save failed"));
            Assert.That(AppSettings.ChangeLines(data, 540, d => throw new IOException("disk")), Is.EqualTo(720));
            Assert.That(data.lines, Is.EqualTo(720));
        }

        [Test]
        public void Satchel_RoundTripsLines_AndAnOlderFileHasNone()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lll-settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var path = Path.Combine(dir, Satchel.FileName);
                Satchel.Save(path, new SatchelData { lines = 1080 });
                Assert.That(Satchel.Load(path).lines, Is.EqualTo(1080));
                File.WriteAllText(path, "{\"schemaVersion\":2,\"language\":\"\",\"kept\":[]}");
                Assert.That(Satchel.Load(path).lines, Is.EqualTo(0), "not chosen");
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
