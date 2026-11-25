using System.Linq;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class StringsTests
    {
        [Test]
        public void Strings_EveryKeyHasBothLanguages()
        {
            var keys = Strings.Keys.ToList();
            Assert.That(keys, Does.Contain("keep").And.Contain("quit").And.Contain("hand.left").And.Contain("beach.crique"));
            foreach (var k in keys)
            {
                Assert.That(Strings.Get(k, "fr"), Is.Not.Empty, k + " fr");
                Assert.That(Strings.Get(k, "en"), Is.Not.Empty, k + " en");
            }
            Assert.That(Strings.Get("language", "fr"), Is.EqualTo("English"), "the switch names the other language");
            Assert.That(Strings.Get("language", "en"), Is.EqualTo("Français"));
        }

        [Test]
        public void Strings_KeptPebbleHints()
        {
            Assert.That(Strings.Keys, Does.Contain("backinbag").And.Contain("ontosand"));
            Assert.That(Strings.Get("backinbag", "fr"), Is.EqualTo("Remettre dans la besace"));
            Assert.That(Strings.Get("backinbag", "en"), Is.EqualTo("Back in the bag"));
            Assert.That(Strings.Get("ontosand", "fr"), Is.EqualTo("Poser sur le sable"));
            Assert.That(Strings.Get("ontosand", "en"), Is.EqualTo("Onto the sand"));
        }

        [Test]
        public void Strings_EmptyBagHint()
        {
            Assert.That(string.Format(Strings.Get("emptybag", "fr"), "B"), Is.EqualTo("Maintenir B : vider la besace"), "a format since plan 26b");
            Assert.That(string.Format(Strings.Get("emptybag", "en"), "B"), Is.EqualTo("Hold B: empty the bag"));
            Assert.That(string.Format(Strings.Get("emptybag", "en"), "East"), Is.EqualTo("Hold East: empty the bag"));
        }

        [Test]
        public void Strings_SkipLineKeys()
        {
            Assert.That(Strings.Keys, Does.Contain("skips.thrown"));
        }
    }
}
