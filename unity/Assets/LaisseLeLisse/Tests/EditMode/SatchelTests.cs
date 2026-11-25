using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class SatchelTests
    {
        string dir, path;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "lll-satchel-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, Satchel.FileName);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(dir, true);

        [Test]
        public void Satchel_MissingFileIsEmpty()
        {
            var data = Satchel.Load(path);
            Assert.That(data.kept, Is.Empty);
            Assert.That(data.language, Is.EqualTo(""));
            Assert.That(data.schemaVersion, Is.EqualTo(Satchel.CurrentSchema));
        }

        [Test]
        public void Satchel_RoundTripKeepsOrderAndValues()
        {
            var data = new SatchelData();
            var when = new DateTime(2026, 11, 5, 19, 12, 3, DateTimeKind.Utc);
            Satchel.Keep(data, new FoundKey(5, 3, Beach.GreveDuSoir), 0.25f, when);
            Satchel.Keep(data, new FoundKey(9, 3, Beach.CriqueAuMole), 0.25f, when);
            Satchel.Keep(data, new FoundKey(2, 3, Beach.GrandePlage), 0.25f, when);
            Satchel.Save(path, data);

            var text = File.ReadAllText(path);
            Assert.That(text, Does.Contain("\"beach\": \"CriqueAuMole\""));

            var loaded = Satchel.Load(path);
            Assert.That(loaded.kept.Select(r => r.seed), Is.EqualTo(new[] { 5, 9, 2 }));
            Assert.That(loaded.kept[0].keptAt, Is.EqualTo("2026-11-05T19:12:03Z"));
            Assert.That(loaded.kept[1].smoothness, Is.EqualTo(0.25f));
            Assert.That(loaded.kept[1].TryGetKey(out var key), Is.True);
            Assert.That(key, Is.EqualTo(new FoundKey(9, 3, Beach.CriqueAuMole)));
        }

        [Test]
        public void ANightPebble_IsKeptAndReadBack()
        {
            var data = new SatchelData();
            var key = new FoundKey(77, 3, Beach.MerDeLait);
            Satchel.Keep(data, key, 0.5f, new DateTime(2026, 11, 18, 22, 0, 0, DateTimeKind.Utc));
            Satchel.Save(path, data);
            var loaded = Satchel.Load(path);
            Assert.That(loaded.kept[0].beach, Is.EqualTo("MerDeLait"));
            Assert.That(loaded.kept[0].TryGetKey(out var back), Is.True);
            Assert.That(back, Is.EqualTo(key));
        }

        [Test]
        public void AKeptShell_ComesBackTheSame()
        {
            var data = new SatchelData();
            var key = new FoundKey(4242, 100, Beach.CriqueAuMole);
            Satchel.Keep(data, key, 0.6f, new DateTime(2026, 11, 10, 18, 0, 0, DateTimeKind.Utc));
            Satchel.Save(path, data);

            var loaded = Satchel.Load(path);
            Assert.That(loaded.kept.Count, Is.EqualTo(1));
            Assert.That(loaded.kept[0].generatorVersion, Is.EqualTo(100));
            Assert.That(loaded.kept[0].TryGetKey(out var back), Is.True, "this build knows version 100");
            Assert.That(back, Is.EqualTo(key));
            var gen = FoundGenerators.Get(back.Version);
            var a = gen.Build(back).Shape; var b = gen.Build(back).Shape;
            Assert.That(a.Vertices, Is.EqualTo(b.Vertices));
            Assert.That(a.Normals, Is.EqualTo(b.Normals));
            Assert.That(a.Triangles, Is.EqualTo(b.Triangles));
            Assert.That(a.Vertices, Is.EqualTo(new ShellGeneratorV100().Build(key).Shape.Vertices), "the same arrays as the key gave when it was kept");
        }

        [Test]
        public void Satchel_PreservesUnknownRecords()
        {
            File.WriteAllText(path, "{\"schemaVersion\":1,\"language\":\"fr\",\"kept\":[" +
                "{\"seed\":1,\"generatorVersion\":99,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"2026-11-05T10:00:00Z\"}," +
                "{\"seed\":2,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"Mars\",\"keptAt\":\"2026-11-05T10:00:01Z\"}]}");
            var data = Satchel.Load(path);
            Assert.That(data.kept.Count, Is.EqualTo(2));
            Assert.That(data.kept[0].TryGetKey(out _), Is.False);
            Assert.That(data.kept[1].TryGetKey(out _), Is.False);
            Assert.That(data.language, Is.EqualTo("fr"));

            Satchel.Save(path, data);
            var again = Satchel.Load(path);
            Assert.That(again.kept.Select(r => (r.seed, r.generatorVersion, r.beach)),
                Is.EqualTo(new[] { (1, 99, "GreveDuSoir"), (2, 3, "Mars") }));
        }

        [Test]
        public void OldGeneratorRecords_AreKeptNotShown()
        {
            File.WriteAllText(path, "{\"schemaVersion\":1,\"language\":\"fr\",\"kept\":[" +
                "{\"seed\":11,\"generatorVersion\":1,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"2026-11-05T10:00:00Z\"}," +
                "{\"seed\":12,\"generatorVersion\":2,\"smoothness\":0.25,\"beach\":\"CriqueAuMole\",\"keptAt\":\"2026-11-05T10:00:01Z\"}," +
                "{\"seed\":13,\"generatorVersion\":3,\"smoothness\":0.75,\"beach\":\"GrandePlage\",\"keptAt\":\"2026-11-05T10:00:02Z\"}]}");
            var data = Satchel.Load(path);
            Assert.That(data.kept.Count, Is.EqualTo(3));
            Assert.That(data.kept[0].TryGetKey(out _), Is.False, "version 1 is gone");
            Assert.That(data.kept[1].TryGetKey(out _), Is.False, "version 2 is gone");
            Assert.That(data.kept[2].TryGetKey(out var key), Is.True);
            Assert.That(key, Is.EqualTo(new FoundKey(13, 3, Beach.GrandePlage)));

            Satchel.Save(path, data);
            var again = Satchel.Load(path);
            Assert.That(again.kept.Select(r => (r.seed, r.generatorVersion, r.beach)),
                Is.EqualTo(new[] { (11, 1, "GreveDuSoir"), (12, 2, "CriqueAuMole"), (13, 3, "GrandePlage") }));
        }

        [Test]
        public void Satchel_CorruptFileIsBackedUpNotLost()
        {
            File.WriteAllText(path, "{not json");
            var data = Satchel.Load(path);
            Assert.That(data.kept, Is.Empty);
            var backups = Directory.GetFiles(dir, Satchel.FileName + ".corrupt-*");
            Assert.That(backups.Length, Is.EqualTo(1));
            Assert.That(File.ReadAllText(backups[0]), Is.EqualTo("{not json"));
        }

        [Test]
        public void Satchel_ClampsSmoothness()
        {
            File.WriteAllText(path, "{\"schemaVersion\":1,\"language\":\"\",\"kept\":[" +
                "{\"seed\":1,\"generatorVersion\":1,\"smoothness\":7,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}," +
                "{\"seed\":2,\"generatorVersion\":1,\"smoothness\":-1,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}]}");
            var data = Satchel.Load(path);
            Assert.That(data.kept[0].smoothness, Is.EqualTo(1f));
            Assert.That(data.kept[1].smoothness, Is.EqualTo(0f));
        }

        [Test]
        public void Satchel_SaveIsAtomic()
        {
            var data = new SatchelData();
            Satchel.Keep(data, new FoundKey(1, 1, Beach.GrandePlage), 0f, DateTime.UtcNow);
            Satchel.Save(path, data);
            Assert.That(File.Exists(path + ".tmp"), Is.False);
            Assert.That(Satchel.Load(path).kept.Count, Is.EqualTo(1));
        }

        const string V1Text = "{\"schemaVersion\":1,\"language\":\"fr\",\"kept\":[" +
            "{\"seed\":5,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"2026-11-05T10:00:00Z\"}," +
            "{\"seed\":9,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"CriqueAuMole\",\"keptAt\":\"2026-11-05T10:00:01Z\"}," +
            "{\"seed\":2,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GrandePlage\",\"keptAt\":\"2026-11-05T10:00:02Z\"}]}";

        [Test]
        public void Load_V1_AssignsIdsKeepsOrderAndBacksUp()
        {
            File.WriteAllText(path, V1Text);
            var data = Satchel.Load(path);
            Assert.That(data.kept.Select(r => r.seed), Is.EqualTo(new[] { 5, 9, 2 }));
            Assert.That(data.kept.Select(r => r.id).Distinct().Count(), Is.EqualTo(3));
            Assert.That(data.kept.All(r => !string.IsNullOrEmpty(r.id)), Is.True);
            Assert.That(data.released, Is.Not.Null.And.Empty);
            Assert.That(data.schemaVersion, Is.EqualTo(2));
            Assert.That(File.ReadAllText(path + ".v1"), Is.EqualTo(V1Text));

            Satchel.Save(path, data);
            Satchel.Load(path);
            Assert.That(File.ReadAllText(path + ".v1"), Is.EqualTo(V1Text), "the copy is made once");
        }

        [Test]
        public void Load_Newer_IsReadOnly()
        {
            const string text = "{\"schemaVersion\":3,\"language\":\"fr\",\"somethingNew\":42,\"kept\":[]}";
            File.WriteAllText(path, text);
            var before = File.ReadAllBytes(path);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("newer version"));
            var data = Satchel.Load(path);
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(Satchel.Save(path, data), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }

        [Test]
        public void Release_MovesTheRecord()
        {
            var data = new SatchelData();
            var when = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
            var a = Satchel.Keep(data, new FoundKey(1, 3, Beach.GrandePlage), 0.5f, when);
            var b = Satchel.Keep(data, new FoundKey(2, 3, Beach.GrandePlage), 0.5f, when);
            var c = Satchel.Keep(data, new FoundKey(3, 3, Beach.GrandePlage), 0.5f, when);
            int rev = data.Revision;

            Assert.That(Satchel.Release(data, b.id, when), Is.True);
            Assert.That(data.kept.Select(r => r.id), Is.EqualTo(new[] { a.id, c.id }));
            Assert.That(data.released.Count, Is.EqualTo(1));
            Assert.That(data.released[0].id, Is.EqualTo(b.id));
            Assert.That(data.released[0].releasedAt, Is.EqualTo("2026-11-10T08:00:00Z"));
            Assert.That(data.Revision, Is.EqualTo(rev + 1));

            Assert.That(Satchel.Release(data, "nope", when), Is.False);
            Assert.That(data.kept.Count, Is.EqualTo(2));
            Assert.That(data.released.Count, Is.EqualTo(1));
            Assert.That(data.Revision, Is.EqualTo(rev + 1));
        }

        [Test]
        public void ReleaseAll_EmptiesKeptInOrder()
        {
            var data = new SatchelData();
            var when = DateTime.UtcNow;
            var ids = new[] { 1, 2, 3 }.Select(s => Satchel.Keep(data, new FoundKey(s, 3, Beach.GrandePlage), 0.5f, when).id).ToArray();
            Assert.That(Satchel.ReleaseAll(data, when), Is.EqualTo(3));
            Assert.That(data.kept, Is.Empty);
            Assert.That(data.released.Select(r => r.id), Is.EqualTo(ids));

            int rev = data.Revision;
            var empty = new SatchelData();
            Assert.That(Satchel.ReleaseAll(empty, when), Is.EqualTo(0));
            Assert.That(empty.Revision, Is.EqualTo(0));
            Assert.That(data.Revision, Is.EqualTo(rev));
        }

        [Test]
        public void Roundtrip_KeepsReleased()
        {
            var data = new SatchelData();
            var when = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
            var a = Satchel.Keep(data, new FoundKey(1, 3, Beach.GrandePlage), 0.5f, when);
            Satchel.Keep(data, new FoundKey(2, 3, Beach.GrandePlage), 0.5f, when);
            Satchel.Release(data, a.id, when.AddHours(1));
            Assert.That(Satchel.Save(path, data), Is.True);

            var loaded = Satchel.Load(path);
            Assert.That(loaded.released.Count, Is.EqualTo(1));
            Assert.That(loaded.released[0].id, Is.EqualTo(a.id));
            Assert.That(loaded.released[0].releasedAt, Is.EqualTo("2026-11-10T09:00:00Z"));
            Assert.That(loaded.kept.Count, Is.EqualTo(1));
            Assert.That(File.Exists(path + ".v1"), Is.False);
        }

        [Test]
        public void Load_V1_BackupFails_IsReadOnly()
        {
            File.WriteAllText(path, V1Text);
            Directory.CreateDirectory(path + ".v1");   // makes the backup write throw
            var before = File.ReadAllBytes(path);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("backup"));
            SatchelData data = null;
            Assert.DoesNotThrow(() => data = Satchel.Load(path));
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(data.kept.Count, Is.EqualTo(3));
            Assert.That(data.kept.All(r => !string.IsNullOrEmpty(r.id)), Is.True);
            Assert.That(data.released, Is.Empty);
            Assert.That(Satchel.Save(path, data), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
            Assert.That(File.Exists(path + ".v1.tmp"), Is.False, "the atomic write leaves no temp file behind when it fails");
        }

        [Test]
        public void Load_V1_BackupIsWrittenThroughATempFile()
        {
            // A crash mid-write must never leave a truncated .v1 that is then never rewritten: the backup goes through AtomicFile.
            File.WriteAllText(path, V1Text);
            Directory.CreateDirectory(path + ".v1.tmp");   // the temp name AtomicFile uses: only an atomic write trips on it
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("backup"));
            var data = Satchel.Load(path);
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(File.Exists(path + ".v1"), Is.False, "no half backup");
        }

        [Test]
        public void Load_V1_BackupHoldsTheOriginalText()
        {
            File.WriteAllText(path, V1Text);
            Satchel.Load(path);
            Assert.That(File.ReadAllText(path + ".v1"), Is.EqualTo(V1Text));
            Assert.That(File.Exists(path + ".v1.tmp"), Is.False);
        }

        [Test]
        public void Load_UnreadableFile_IsReadOnly()
        {
            File.WriteAllText(path, V1Text);
            var before = File.ReadAllBytes(path);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("could not be read"));
            SatchelData data = null;
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))   // an exclusive lock: ReadAllText cannot open it
            {
                Assert.DoesNotThrow(() => data = Satchel.Load(path));
            }
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(data.kept, Is.Empty);
            Assert.That(Satchel.Save(path, data), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before), "the file is untouched");
            Assert.That(Directory.GetFileSystemEntries(dir).Select(Path.GetFileName), Is.EquivalentTo(new[] { Satchel.FileName }), "nothing written, nothing renamed");
        }

        [Test]
        public void Load_CorruptAndBackupFails_IsReadOnly()
        {
            File.WriteAllText(path, "{not json");
            var before = File.ReadAllBytes(path);
            // The copy is named after the second: occupy the names of the next few seconds with directories, so writing it throws.
            var now = DateTime.UtcNow;
            for (int s = -1; s <= 4; s++)
                Directory.CreateDirectory(path + ".corrupt-" + now.AddSeconds(s).ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture));
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("could not be read"));
            SatchelData data = null;
            Assert.DoesNotThrow(() => data = Satchel.Load(path));
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(data.kept, Is.Empty);
            Assert.That(Satchel.Save(path, data), Is.False, "the corrupt original is never overwritten");
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(dir, "*.corrupt-*"), Is.Empty, "no copy was written");
        }

        [Test]
        public void Load_NewerButUnparseable_IsReadOnlyNotCorrupt()
        {
            const string text = "{ \"schemaVersion\": 3, \"kept\": [ {\"seed\": 1, \"gener";   // truncated
            File.WriteAllText(path, text);
            var before = File.ReadAllBytes(path);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("newer version"));
            var data = Satchel.Load(path);
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(data.kept, Is.Empty);
            Assert.That(Satchel.Save(path, data), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
            Assert.That(Directory.GetFiles(dir, "*.corrupt-*"), Is.Empty);
        }

        [Test]
        public void Load_NoSchemaKey_IsMigratedAsV1()
        {
            const string text = "{\"language\":\"fr\",\"kept\":[{\"seed\":5,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}]}";
            File.WriteAllText(path, text);
            var data = Satchel.Load(path);
            Assert.That(data.kept[0].id, Is.Not.Empty);
            Assert.That(File.ReadAllText(path + ".v1"), Is.EqualTo(text));
        }

        [Test]
        public void Load_V1_KeepsAnExistingBackup()
        {
            File.WriteAllText(path, V1Text);
            File.WriteAllText(path + ".v1", "older backup");
            Satchel.Load(path);
            Assert.That(File.ReadAllText(path + ".v1"), Is.EqualTo("older backup"));
        }

        [Test]
        public void Load_KeepsExistingIds()
        {
            File.WriteAllText(path, "{\"schemaVersion\":1,\"kept\":[" +
                "{\"id\":\"abc123\",\"seed\":5,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}," +
                "{\"seed\":6,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}," +
                "{\"seed\":7,\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}]}");
            var data = Satchel.Load(path);
            Assert.That(data.kept[0].id, Is.EqualTo("abc123"));
            Assert.That(data.kept.Select(r => r.id).Distinct().Count(), Is.EqualTo(3));
            Assert.That(data.kept[1].id, Is.Not.Empty);
        }

        [Test]
        public void Load_DuplicateIds_GivesTheSecondAFreshOne()
        {
            string rec(string id, int seed) => "{\"id\":\"" + id + "\",\"seed\":" + seed + ",\"generatorVersion\":3,\"smoothness\":0.5,\"beach\":\"GreveDuSoir\",\"keptAt\":\"\"}";
            File.WriteAllText(path, "{\"schemaVersion\":2,\"kept\":[" + rec("dup", 1) + "," + rec("dup", 2) + "," + rec("solo", 3) + "],\"released\":[" + rec("solo", 4) + "," + rec("dup", 5) + "]}");
            var data = Satchel.Load(path);
            Assert.That(data.kept[0].id, Is.EqualTo("dup"), "the first in file order keeps its id");
            Assert.That(data.kept[2].id, Is.EqualTo("solo"));
            var all = data.kept.Concat(data.released).Select(r => r.id).ToList();
            Assert.That(all.Distinct().Count(), Is.EqualTo(5), "every record has its own id, released ones included");
            Assert.That(data.kept[1].id, Is.Not.EqualTo("dup").And.Not.Empty, "the later duplicate in kept");
            Assert.That(data.released[0].id, Is.Not.EqualTo("solo"), "a released record sharing a kept id");
            Assert.That(data.released[1].id, Is.Not.EqualTo("dup"));
            Assert.That(data.ReadOnly, Is.False, "a hand-edited file is not read-only");
            Assert.That(Satchel.Save(path, data), Is.True, "and is saved normally at the next save");
            var again = Satchel.Load(path);
            Assert.That(again.kept.Concat(again.released).Select(r => r.id), Is.EqualTo(all), "the fresh ids were written");
        }

        [Test]
        public void Load_ADirectoryAtThePath_IsReadOnly()
        {
            Directory.CreateDirectory(path);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("could not be read"));
            SatchelData data = null;
            Assert.DoesNotThrow(() => data = Satchel.Load(path));
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(data.kept, Is.Empty);
            bool saved = true;
            Assert.DoesNotThrow(() => saved = Satchel.Save(path, data));
            Assert.That(saved, Is.False);
            Assert.That(Directory.Exists(path), Is.True, "left as it is");
        }

        [Test]
        public void Load_SanitisesReleased()
        {
            File.WriteAllText(path, "{\"schemaVersion\":2,\"kept\":[],\"released\":[null," +
                "{\"id\":\"a\",\"seed\":1,\"generatorVersion\":3,\"smoothness\":7},{\"id\":\"b\",\"seed\":2,\"generatorVersion\":3,\"smoothness\":-2}]}");
            var data = Satchel.Load(path);
            // JsonUtility turns a JSON null entry into an empty record, never into null: it must not stay null.
            Assert.That(data.released.All(r => r != null), Is.True);
            var a = data.released.Single(r => r.id == "a");
            var b = data.released.Single(r => r.id == "b");
            Assert.That(a.smoothness, Is.EqualTo(1f));
            Assert.That(b.smoothness, Is.EqualTo(0f));
            Assert.That(data.released.All(r => r.beach == "" && r.keptAt == "" && r.releasedAt == ""), Is.True);
        }

        [Test]
        public void Release_OnReadOnlyData_MovesInMemory()
        {
            var data = new SatchelData();
            var when = DateTime.UtcNow;
            var a = Satchel.Keep(data, new FoundKey(1, 3, Beach.GrandePlage), 0.5f, when);
            Satchel.Save(path, data);
            var before = File.ReadAllBytes(path);
            data.ReadOnly = true;
            Assert.That(Satchel.Release(data, a.id, when), Is.True);
            Assert.That(data.kept, Is.Empty);
            Assert.That(data.released.Count, Is.EqualTo(1));
            Assert.That(Satchel.Save(path, data), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }

        [Test]
        public void Flag_TitleCardShownRoundTrips()
        {
            var data = new SatchelData { titleCardShown = true };
            Satchel.Save(path, data);
            Assert.That(Satchel.Load(path).titleCardShown, Is.True);
            File.WriteAllText(path, "{\"schemaVersion\":1,\"language\":\"fr\",\"kept\":[]}");   // a file from before the flag
            Assert.That(Satchel.Load(path).titleCardShown, Is.False);
        }

        [Test]
        public void BestSkips_RoundTrips()
        {
            var data = new SatchelData { bestSkips = 7 };
            Satchel.Save(path, data);
            Assert.That(Satchel.Load(path).bestSkips, Is.EqualTo(7));
        }

        [Test]
        public void AFileWithoutBestSkips_LoadsZero()
        {
            File.WriteAllText(path, "{\"schemaVersion\":2,\"language\":\"fr\",\"kept\":[],\"released\":[]}");
            var data = Satchel.Load(path);
            Assert.That(data.bestSkips, Is.EqualTo(0));
            Assert.That(data.ReadOnly, Is.False);
        }

        [Test]
        public void BestSkips_OutOfRange_IsRepaired()
        {
            File.WriteAllText(path, "{\"schemaVersion\":2,\"bestSkips\":-3,\"kept\":[],\"released\":[]}");
            Assert.That(Satchel.Load(path).bestSkips, Is.EqualTo(0));
            File.WriteAllText(path, "{\"schemaVersion\":2,\"bestSkips\":99,\"kept\":[],\"released\":[]}");
            Assert.That(Satchel.Load(path).bestSkips, Is.EqualTo(SkimLaw.MaxSkips));
        }

        [Test]
        public void TheSchemaIsStillTwo() => Assert.That(Satchel.CurrentSchema, Is.EqualTo(2));

        [Test]
        public void ANewerFile_KeepsItsBestSkips_AndIsNeverSaved()
        {
            File.WriteAllText(path, "{\"schemaVersion\":3,\"bestSkips\":4,\"kept\":[],\"released\":[]}");
            var data = Satchel.Load(path);
            Assert.That(data.bestSkips, Is.EqualTo(4));
            Assert.That(data.ReadOnly, Is.True);
            Assert.That(Satchel.Save(path, data), Is.False);
        }
    }
}
