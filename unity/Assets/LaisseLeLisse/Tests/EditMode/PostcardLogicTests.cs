using System;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class PostcardLogicTests
    {
        [Test]
        public void Folder_IsInPictures()
        {
            Assert.That(PostcardLogic.Folder("/Users/someone"), Is.EqualTo("/Users/someone/Pictures/Laisse-le lisse"));
        }

        [Test]
        public void FileName_FromLocalTime()
        {
            var path = PostcardLogic.FileName(new DateTime(2026, 11, 23, 9, 20, 14), p => false, "/f");
            Assert.That(path, Is.EqualTo("/f/Laisse-le lisse 2026-11-23 09.20.14.png"));
        }

        [Test]
        public void FileName_NeverOverwrites()
        {
            int asked = 0;
            var path = PostcardLogic.FileName(new DateTime(2026, 11, 23, 9, 20, 14), p => ++asked <= 2, "/f");
            Assert.That(path, Is.EqualTo("/f/Laisse-le lisse 2026-11-23 09.20.14 (3).png"));
            Assert.That(asked, Is.EqualTo(3));
        }

        [Test]
        public void Allowed_OnlyOnABeach()
        {
            Assert.That(PostcardLogic.Allowed(true, BeachSwitchLogic.Phase.Idle), Is.True);
            Assert.That(PostcardLogic.Allowed(false, BeachSwitchLogic.Phase.Idle), Is.False, "the opening's black");
            foreach (var phase in new[] { BeachSwitchLogic.Phase.FadingOut, BeachSwitchLogic.Phase.Dressing, BeachSwitchLogic.Phase.FadingIn })
                Assert.That(PostcardLogic.Allowed(true, phase), Is.False, phase.ToString());
        }

        [Test]
        public void VeilAlpha_Shape()
        {
            Assert.That(PostcardLogic.VeilAlpha(0f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(PostcardLogic.VeilAlpha(0.05f), Is.EqualTo(0.16f).Within(1e-5f));
            Assert.That(PostcardLogic.VeilAlpha(0.35f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(PostcardLogic.VeilAlpha(1f), Is.EqualTo(0f));
            Assert.That(PostcardLogic.VeilAlpha(-1f), Is.EqualTo(0f));
            float last = 0.16f;
            for (int i = 0; i <= 30; i++)   // falls, never rises again, after the peak
            {
                float a = PostcardLogic.VeilAlpha(0.05f + i * 0.01f);
                Assert.That(a, Is.LessThanOrEqualTo(last + 1e-6f)); last = a;
            }
        }
    }
}
