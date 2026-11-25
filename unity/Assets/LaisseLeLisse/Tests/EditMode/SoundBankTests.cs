using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using LaisseLeLisse.Editor;
using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SoundBankTests
    {
        [Test]
        public void For_OnAFreshBank_IsEmptyNotAnException()
        {
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            try
            {
                Assert.That(bank.For(Beach.GrandePlage).Far == null);
                Assert.That(bank.For(Beach.GrandePlage).Waves, Is.Not.Null.And.Empty, "Waves is never null");
                bank.Seas = new SoundBank.Sea[1];
                Assert.That(bank.For(Beach.GrandePlage).Waves, Is.Not.Null.And.Empty, "a short array is an empty sea, not an exception");
                Assert.That(bank.For(Beach.GreveDuSoir).Waves, Is.Not.Null.And.Empty, "a default struct has no array: For fills it");
                bank.Seas = null;
                Assert.That(bank.For(Beach.GreveDuSoir).Waves, Is.Not.Null.And.Empty);
            }
            finally { UnityEngine.Object.DestroyImmediate(bank); }
        }

        /// <summary>Counts reimports of the bank asset: a save that changed nothing still reimports it.</summary>
        sealed class BankImports : AssetPostprocessor
        {
            public static int Count;
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (var p in imported) if (p == SoundBankBuilder.BankPath) Count++;
            }
        }

        [Serializable] class ManifestSource { public string id, page, licence; }
        [Serializable] class ManifestAsset { public string @out, source; }
        [Serializable] class Manifest { public ManifestSource[] sources; public ManifestAsset[] assets; }

        static Manifest ReadManifest()
            => JsonUtility.FromJson<Manifest>(File.ReadAllText(Application.dataPath + "/../../tools/audio/sources.json"));

        [Test]
        public void Ensure_FillsEverySlotThatHasAFile()
        {
            var bank = SoundBankBuilder.Ensure();
            var missing = SoundBankBuilder.Missing(bank);
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
            Assert.That(bank.Seas[1].Far.name, Is.EqualTo("crique-far"));
            Assert.That(bank.Seas[2].Waves[0].name, Is.EqualTo("grande-wave-01"));
            Assert.That(bank.Seas.Length, Is.EqualTo(4), "one sea per beach");
            Assert.That(bank.Seas[3].Far.name, Is.EqualTo("nuit-far"));
            Assert.That(bank.Seas[3].Waves[0].name, Is.EqualTo("nuit-wave-01"));
            Assert.That(bank.Clicks[0].name, Is.EqualTo("click-01"));
            Assert.That(bank.Skips.Length, Is.GreaterThanOrEqualTo(3), "ticks of a skim: three or more");
            Assert.That(bank.Skips[0].name, Is.EqualTo("skip-01"));
            Assert.That(bank.Plops.Length, Is.GreaterThanOrEqualTo(2), "plops: two or more");
            Assert.That(bank.Plops[0].name, Is.EqualTo("plop-01"));
            Assert.That(bank.SanderlingCalls.Select(c => c.name), Is.EqualTo(new[] { "sanderling-01", "sanderling-02", "sanderling-03", "sanderling-04", "sanderling-05", "sanderling-06" }), "the plain prefix does not swallow the flush");
            Assert.That(bank.SanderlingFlush.Select(c => c.name), Is.EqualTo(new[] { "sanderling-flush-01" }));
        }

        [Test]
        public void Ensure_WritesNothingWhenNothingChanged()
        {
            var bank = SoundBankBuilder.Ensure();
            string file = Application.dataPath + "/../" + SoundBankBuilder.BankPath;
            var before = File.GetLastWriteTimeUtc(file);
            System.Threading.Thread.Sleep(1100);
            BankImports.Count = 0;
            var again = SoundBankBuilder.Ensure();
            Assert.That(again, Is.SameAs(bank));
            Assert.That(BankImports.Count, Is.Zero, "the bank was saved and reimported");
            Assert.That(EditorUtility.IsDirty(again), Is.False);
            Assert.That(File.GetLastWriteTimeUtc(file), Is.EqualTo(before), "the asset file was rewritten");
        }

        [Test]
        public void Missing_NamesWhatABankLacks()
        {
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            try
            {
                var missing = SoundBankBuilder.Missing(bank);
                Assert.That(missing, Does.Contain("Seas[0].Waves (0 of 6)"));
                Assert.That(missing, Does.Contain("Seas[0].Far"));
                Assert.That(missing, Does.Contain("Seas[3].Waves (0 of 6)"));
                Assert.That(missing, Does.Contain("Seas[3].Far"));
                Assert.That(missing, Does.Contain("Wind"));
                Assert.That(missing, Does.Contain("Rub"));
                Assert.That(missing, Does.Contain("Gulls (0 of 4)"));
                Assert.That(missing, Does.Contain("Clicks (0 of 4)"));
                Assert.That(missing, Does.Contain("Creaks (0 of 3)"));
                Assert.That(missing.Any(m => m.StartsWith("Thuds")), Is.False, "thuds are optional");
                Assert.That(missing.Any(m => m.StartsWith("Skips")), Is.False, "skips are optional: the synth's click stands in");
                Assert.That(missing.Any(m => m.StartsWith("Plops")), Is.False, "plops are optional: silence stands in");
                Assert.That(missing.Any(m => m.StartsWith("Sanderling")), Is.False, "the sanderlings' calls are optional");
            }
            finally { UnityEngine.Object.DestroyImmediate(bank); }
        }

        [Test]
        public void Missing_IsOnTheBankItself_ForThePlayerToReport()
        {
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            try
            {
                Assert.That(bank.Missing(), Is.EqualTo(SoundBankBuilder.Missing(bank)), "one wording, one place");
                Assert.That(bank.Missing(), Does.Contain("Seas[1].Waves (0 of 6)"));
                bank.Clicks = new AudioClip[4];
                Assert.That(bank.Missing(), Does.Contain("Clicks (0 of 4)"), "null slots do not count");
            }
            finally { UnityEngine.Object.DestroyImmediate(bank); }
        }

        [Test]
        public void EveryAudioFile_IsAnOutputOfTheManifest_AndEveryOutputExists()
        {
            var outs = new HashSet<string>(ReadManifest().assets.Select(a => "Audio/" + a.@out));
            string root = Application.dataPath + "/LaisseLeLisse";
            var files = Directory.GetFiles(root + "/Audio", "*", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/').Substring(root.Length + 1))
                .Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase) && f != "Audio/SoundBank.asset").ToList();
            Assert.That(files, Is.Not.Empty);
            foreach (var f in files) Assert.That(outs.Contains(f), "not an output of sources.json: " + f);
            foreach (var o in outs) Assert.That(File.Exists(root + "/" + o), "listed in sources.json but absent: " + o);
        }

        [Test]
        public void EveryUsedSource_IsPublicDomain()
        {
            var m = ReadManifest();
            var ok = new[] { "CC0-1.0", "PDM-1.0", "US-Gov-PD" };
            foreach (var id in m.assets.Select(a => a.source).Distinct())
            {
                var src = m.sources.FirstOrDefault(s => s.id == id);
                Assert.That(src, Is.Not.Null, "unknown source " + id);
                Assert.That(ok, Does.Contain(src.licence), id + " licence");
                Assert.That(string.IsNullOrWhiteSpace(src.page), Is.False, id + " page");
            }
        }

        [Test]
        public void ImportRules_StreamTheBedsAndDecompressTheRest()
        {
            string d = SoundBankBuilder.Folder + "/";
            var far = (AudioImporter)AssetImporter.GetAtPath(d + "Beds/greve-far.wav");
            Assert.That(far.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(far.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
            Assert.That(far.defaultSampleSettings.quality, Is.EqualTo(0.6f).Within(0.01f));
            var wave = (AudioImporter)AssetImporter.GetAtPath(d + "Beds/greve-wave-01.wav");
            Assert.That(wave.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.CompressedInMemory));
            Assert.That(wave.defaultSampleSettings.preloadAudioData, Is.True);
            Assert.That(wave.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
            Assert.That(wave.defaultSampleSettings.quality, Is.EqualTo(0.6f).Within(0.01f));
            var gull = (AudioImporter)AssetImporter.GetAtPath(d + "Events/gull-01.wav");
            Assert.That(gull.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.Vorbis));
            Assert.That(gull.defaultSampleSettings.quality, Is.EqualTo(0.8f).Within(0.01f));
            Assert.That(gull.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(gull.forceToMono, Is.True);
            var click = (AudioImporter)AssetImporter.GetAtPath(d + "Hand/click-01.wav");
            Assert.That(click.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(click.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM));
            Assert.That(click.forceToMono, Is.True);
        }
    }
}
