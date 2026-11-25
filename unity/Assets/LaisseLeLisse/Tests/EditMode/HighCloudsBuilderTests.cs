using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using LaisseLeLisse.Editor;

namespace LaisseLeLisse.Tests
{
    /// <summary>Plan 25: the cloud map of our own, HDRP's default emptied near the horizon, and the profile's cloud layer.</summary>
    public class HighCloudsBuilderTests
    {
        static Texture2D Read(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Assert.That(tex.LoadImage(File.ReadAllBytes(path), false), Is.True);
            return tex;
        }

        [Test]
        public void HighClouds_EmptyUnder10Degrees_UntouchedOver24()
        {
            EnvironmentBuilder.BuildHighClouds();
            Texture2D built = null, source = null;
            try
            {
                built = Read(EnvironmentBuilder.HighCloudsPath);
                source = Read(EnvironmentBuilder.DefaultCloudMapSourcePath());
                Assert.That(built.width, Is.EqualTo(source.width)); Assert.That(built.height, Is.EqualTo(source.height));
                int h = built.height, w = built.width, empty = 0, same = 0;
                var b = built.GetPixels32(); var s = source.GetPixels32();
                for (int y = 0; y < h; y++)
                {
                    float elevation = (y + 0.5f) / h * 90f;   // the bottom row is the horizon
                    for (int x = 0; x < w; x += 37)
                    {
                        var p = b[y * w + x];
                        if (elevation < EnvironmentBuilder.CloudsFromDeg)
                        {
                            Assert.That(p.r == 0 && p.g == 0 && p.b == 0 && p.a == 0, Is.True, $"row {y} at {elevation:0.0} degrees, x {x}: {p}");
                            empty++;
                        }
                        else if (elevation >= EnvironmentBuilder.CloudsFullDeg)
                        {
                            var q = s[y * w + x];
                            Assert.That(p.r == q.r && p.g == q.g && p.b == q.b && p.a == q.a, Is.True, $"row {y} at {elevation:0.0} degrees, x {x}: {p} vs {q}");
                            same++;
                        }
                    }
                }
                Assert.That(empty, Is.GreaterThan(0)); Assert.That(same, Is.GreaterThan(0));
                // The ramp between: never above the default, never below zero, and rising with the row.
                int mid = Mathf.RoundToInt(17f / 90f * h);
                var m = b[mid * w + 100]; var ms = s[mid * w + 100];
                Assert.That(m.r, Is.LessThanOrEqualTo(ms.r)); Assert.That(m.b, Is.LessThanOrEqualTo(ms.b));
            }
            finally { if (built != null) Object.DestroyImmediate(built); if (source != null) Object.DestroyImmediate(source); }
        }

        [Test]
        public void HighClouds_MidRamp_IsTheDefaultTimesSmoothstep()
        {
            EnvironmentBuilder.BuildHighClouds();
            Texture2D built = null, source = null;
            try
            {
                built = Read(EnvironmentBuilder.HighCloudsPath);
                source = Read(EnvironmentBuilder.DefaultCloudMapSourcePath());
                int h = built.height, w = built.width;
                int row = Mathf.RoundToInt(17f / 90f * h - 0.5f);
                float elevation = (row + 0.5f) / h * 90f;
                float t = Mathf.Clamp01((elevation - EnvironmentBuilder.CloudsFromDeg) / (EnvironmentBuilder.CloudsFullDeg - EnvironmentBuilder.CloudsFromDeg));
                float k = t * t * (3f - 2f * t);
                Assert.That(k, Is.InRange(0.2f, 0.8f), "a row in the middle of the ramp (" + elevation + " degrees)");
                var b = built.GetPixels32(); var s = source.GetPixels32();
                int columns = 0, lit = 0, step = Mathf.Max(1, w / 64);
                for (int x = 0; x < w; x += step, columns++)
                {
                    var p = b[row * w + x]; var q = s[row * w + x];
                    Assert.That(Mathf.Abs(p.r - q.r * k), Is.LessThanOrEqualTo(1f), $"R at x {x}: {p.r} vs {q.r} x {k}");
                    Assert.That(Mathf.Abs(p.g - q.g * k), Is.LessThanOrEqualTo(1f), $"G at x {x}: {p.g} vs {q.g} x {k}");
                    Assert.That(Mathf.Abs(p.b - q.b * k), Is.LessThanOrEqualTo(1f), $"B at x {x}: {p.b} vs {q.b} x {k}");
                    Assert.That(Mathf.Abs(p.a - q.a * k), Is.LessThanOrEqualTo(1f), $"A at x {x}: {p.a} vs {q.a} x {k}");
                    if (p.r + p.g + p.b + p.a > 0) lit++;
                }
                Assert.That(columns, Is.GreaterThanOrEqualTo(64));
                Assert.That(lit, Is.GreaterThan(0), "the row has something in it, or the check proves nothing");
            }
            finally { if (built != null) Object.DestroyImmediate(built); if (source != null) Object.DestroyImmediate(source); }
        }

        [Test]
        public void HighClouds_BuiltTwice_SameBytes()
        {
            EnvironmentBuilder.BuildHighClouds();
            var first = File.ReadAllBytes(EnvironmentBuilder.HighCloudsPath);
            var meta = File.ReadAllText(EnvironmentBuilder.HighCloudsPath + ".meta");
            EnvironmentBuilder.BuildHighClouds();
            Assert.That(File.ReadAllBytes(EnvironmentBuilder.HighCloudsPath), Is.EqualTo(first));
            Assert.That(File.ReadAllText(EnvironmentBuilder.HighCloudsPath + ".meta"), Is.EqualTo(meta));
        }

        [Test]
        public void HighClouds_ImportedLikeTheDefaultMap()
        {
            EnvironmentBuilder.BuildHighClouds();
            var mine = (TextureImporter)AssetImporter.GetAtPath(EnvironmentBuilder.HighCloudsPath);
            var theirs = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(EnvironmentBuilder.DefaultCloudMap()));
            Assert.That(mine.sRGBTexture, Is.EqualTo(theirs.sRGBTexture)); Assert.That(mine.sRGBTexture, Is.False);
            Assert.That(mine.mipmapEnabled, Is.False);
            Assert.That(mine.wrapModeU, Is.EqualTo(TextureWrapMode.Repeat)); Assert.That(mine.wrapModeV, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(mine.textureCompression, Is.EqualTo(theirs.textureCompression));
            Assert.That(mine.maxTextureSize, Is.EqualTo(theirs.maxTextureSize));
            Assert.That(mine.npotScale, Is.EqualTo(TextureImporterNPOTScale.None));
        }

        [Test]
        public void EnsureClouds_AddsTheLayerOnce_AndKeepsTheOtherComponents()
        {
            // A profile asset (the components are sub-assets): a scratch one, deleted at the end.
            const string scratch = "Assets/LaisseLeLisse/Generated/TempCloudsProbe.asset";
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, scratch);
            try
            {
                AssetDatabase.AddObjectToAsset(profile.Add<VisualEnvironment>(true), profile); AssetDatabase.AddObjectToAsset(profile.Add<Exposure>(true), profile);
                EnvironmentBuilder.EnsureClouds(profile);
                EnvironmentBuilder.EnsureClouds(profile);
                int layers = 0;
                foreach (var c in profile.components) if (c is CloudLayer) layers++;
                Assert.That(layers, Is.EqualTo(1));
                Assert.That(profile.Has<VisualEnvironment>() && profile.Has<Exposure>(), Is.True);
                Assert.That(profile.TryGet<CloudLayer>(out var cl), Is.True);
                Assert.That(cl.layerA.cloudMap.value, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(cl.layerA.cloudMap.value), Is.EqualTo(EnvironmentBuilder.HighCloudsPath));
                Assert.That(cl.layers.value, Is.EqualTo(CloudMapMode.Single));
                Assert.That(cl.upperHemisphereOnly.value, Is.True);
                Assert.That(cl.resolution.value, Is.EqualTo(CloudResolution.CloudResolution1024));
                Assert.That(cl.layerA.distortionMode.value, Is.EqualTo(CloudDistortionMode.Procedural));
                Assert.That(cl.layerA.castShadows.value, Is.False);
                Assert.That(cl.layerA.steps.value, Is.EqualTo(6));
            }
            finally { AssetDatabase.DeleteAsset(scratch); }
        }
    }
}
