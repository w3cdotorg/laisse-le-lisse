using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse.Tests
{
    public class CreditsTests
    {
        [Serializable] class ManifestSource { public string id, author; }
        [Serializable] class ManifestAsset { public string source; }
        [Serializable] class Manifest { public ManifestSource[] sources; public ManifestAsset[] assets; }

        static Manifest ReadManifest()
            => JsonUtility.FromJson<Manifest>(File.ReadAllText(Application.dataPath + "/../../tools/audio/sources.json"));

        [Test]
        public void ShapesCredit_NamesTheAuthorTheLicenceItsAddressAndTheChange()
        {
            foreach (var lang in new[] { "fr", "en" })
            {
                var s = Strings.Get("credits.shapes", lang);
                Assert.That(s, Does.Contain("Loïc Norgeot").And.Contain("Lowpoly Rocks").And.Contain("CC BY 4.0")
                    .And.Contain("creativecommons.org/licenses/by/4.0").And.Contain("sketchfab.com/norgeotloic"), lang);
            }
            Assert.That(Strings.Get("credits.shapes", "fr"), Does.Contain("modifiées"));
            Assert.That(Strings.Get("credits.shapes", "en"), Does.Contain("modified"));
        }

        [Test]
        public void SoundsCredit_NamesEveryAuthorOfAUsedSource()
        {
            var m = ReadManifest();
            var used = m.assets.Select(a => a.source).Distinct().ToList();
            Assert.That(used, Is.Not.Empty);
            foreach (var id in used)
            {
                var src = m.sources.FirstOrDefault(s => s.id == id);
                Assert.That(src, Is.Not.Null, "unknown source " + id);
                foreach (var lang in new[] { "fr", "en" })
                    Assert.That(Strings.Get("credits.sounds", lang), Does.Contain(src.author), id + " " + lang);
            }
        }

        [Test]
        public void FrenchCredits_HaveNoEmDash_AndNoEscape()
        {
            foreach (var key in new[] { "credits.shapes", "credits.sounds", "credits.font" })
                foreach (var lang in new[] { "fr", "en" })
                {
                    var s = Strings.Get(key, lang);
                    Assert.That(s, Does.Not.Contain("—"), key + " " + lang);
                    Assert.That(s, Does.Not.Contain("\\u"), key + " " + lang);
                }
        }

        [Test]
        public void Overlay_SetLabels_WritesTheThreeLines()
        {
            var go = new GameObject("overlay");
            try
            {
                var overlay = go.AddComponent<Overlay>();
                Assert.DoesNotThrow(() => overlay.SetLabels("fr", Handedness.Right, false, PadLabels.Xbox), "Credits null");
                var textGo = new GameObject("credits");
                textGo.transform.SetParent(go.transform);
                overlay.Credits = textGo.AddComponent<Text>();
                overlay.SetLabels("fr", Handedness.Right, false, PadLabels.Xbox);
                Assert.That(overlay.Credits.text, Does.Contain("Loïc Norgeot").And.Contain("\n"));
                Assert.That(overlay.Credits.text, Does.Contain(Strings.Get("credits.sounds", "fr")));
                Assert.That(overlay.Credits.text, Does.EndWith("\n" + Strings.Get("credits.font", "fr")), "the typeface last (plan 18c)");
                Assert.That(overlay.Credits.text.Split('\n').Length, Is.EqualTo(3));
                Assert.That(Strings.Get("credits.font", "fr"), Does.Contain("Josefin Sans").And.Contain("Santiago Orozco").And.Contain("Open Font License").And.Contain("© 2010 The Josefin Sans Project Authors"));
                Assert.That(Strings.Get("credits.font", "en"), Does.Contain("Josefin Sans").And.Contain("Santiago Orozco").And.Contain("Open Font License").And.Contain("© 2010 The Josefin Sans Project Authors"));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
