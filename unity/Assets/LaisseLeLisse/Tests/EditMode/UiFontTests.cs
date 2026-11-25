using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using LaisseLeLisse.Editor;

namespace LaisseLeLisse.Tests
{
    /// <summary>The typeface of the app's words (plan 18c): the two files are there, the right one is chosen, the lines speak in it.</summary>
    public class UiFontTests
    {
        [Test]
        public void TheTwoFiles_AreThere_AndAreNotTheBuiltInFont()
        {
            var builtIn = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var path in new[] { UiFont.LightPath, UiFont.RegularPath })
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(path);
                Assert.That(font, Is.Not.Null, path);
                Assert.That(font.dynamic, Is.True, path + " is imported dynamic: any size, any letter");
                Assert.That(((TrueTypeFontImporter)AssetImporter.GetAtPath(path)).includeFontData, Is.True, path + " carries its data: without it the app looks for the font on the machine and falls back without a word");
            }
            Assert.That(UiFont.Light, Is.Not.SameAs(builtIn));
            Assert.That(UiFont.Regular, Is.Not.SameAs(builtIn));
            Assert.That(UiFont.Light, Is.Not.SameAs(UiFont.Regular));
            // The OFL asks that its text and the copyright notice go with every copy: StreamingAssets is copied into every build.
            string licence = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.streamingAssetsPath, "Licenses", "JosefinSans-OFL.txt"));
            Assert.That(licence, Does.Contain("Copyright 2010 The Josefin Sans Project Authors").And.Contain("SIL OPEN FONT LICENSE Version 1.1"));
        }

        [Test]
        public void SmallPrint_IsRegular_TheRestIsLight()
        {
            Assert.That(UiFont.For(15), Is.SameAs(UiFont.Regular));
            Assert.That(UiFont.For(20), Is.SameAs(UiFont.Regular));
            Assert.That(UiFont.For(26), Is.SameAs(UiFont.Light));
            Assert.That(UiFont.For(56), Is.SameAs(UiFont.Light));
        }

        [Test]
        public void TheSkipLine_SpeaksInTheAppsVoice()
        {
            SkipReadout readout = null;
            try
            {
                readout = BeachSceneBuilder.BuildSkipReadout();
                Assert.That(readout.Label.font, Is.SameAs(UiFont.Light));
                Assert.That(readout.Label.fontSize, Is.EqualTo(28));
                var edge = readout.Label.GetComponent<Outline>();
                Assert.That(edge, Is.Not.Null, "a dark edge: thin white letters are lost on pale sand");
                Assert.That(edge.effectColor.a, Is.EqualTo(BeachSceneBuilder.SandEdgeAlpha));
                Assert.That(edge.useGraphicAlpha, Is.True, "it fades with the word");
            }
            finally { if (readout != null) Object.DestroyImmediate(readout.gameObject); }
        }
    }
}
