using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class AppIconTests
    {
        // 2026-11-06: an icon, a sunset over the beach, half and half, a distinctive pebble in front
        // (tools/icon/: the pebble rendered in Blender, the scene painted and composed in Python).

        [Test]
        public void Build_SetsTheAppIcon()
        {
            LaisseLeLisse.Editor.Builder.ApplyIcon();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(LaisseLeLisse.Editor.Builder.IconPath);
            Assert.That(icon, Is.Not.Null);
            Assert.That(icon.width, Is.EqualTo(1024));
            var icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Application);
            Assert.That(icons.Length, Is.GreaterThan(0)); Assert.That(icons[0], Is.SameAs(icon), "the default icon, from which Unity makes the macOS .icns");
            var importer = (TextureImporter)AssetImporter.GetAtPath(LaisseLeLisse.Editor.Builder.IconPath);
            Assert.That(importer.alphaIsTransparency, Is.True, "the rounded corners stay clean");
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
        }
    }
}
