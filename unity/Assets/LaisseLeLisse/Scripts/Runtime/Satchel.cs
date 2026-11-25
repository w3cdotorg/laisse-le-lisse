using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>One kept pebble. Field names are the JSON keys; beach is the enum name so the file stays readable.</summary>
    [Serializable]
    public sealed class FoundRecord
    {
        public int seed;
        public int generatorVersion;
        public float smoothness;
        public string beach;
        public string keptAt;
        public string id = "";          // 32 hex chars, stable identity; assigned by Keep or, for older files, by Load
        public string releasedAt = "";  // empty while kept

        /// <summary>False when this app cannot rebuild the pebble (unknown generator version or beach): keep the record, do not show it.</summary>
        public bool TryGetKey(out FoundKey key)
        {
            key = default;
            if (!FoundGenerators.TryGet(generatorVersion, out _)) return false;
            if (!Enum.TryParse(beach, false, out Beach b) || !Enum.IsDefined(typeof(Beach), b)) return false;
            key = new FoundKey(seed, generatorVersion, b);
            return true;
        }
    }

    [Serializable]
    public sealed class SatchelData
    {
        public int schemaVersion = Satchel.CurrentSchema;
        public string language = "";
        public string handedness = AppSettings.RightHanded;
        public bool titleCardShown;   // the title card shows once ever (spec §3.1)
        public int bestSkips;         // the most skips a stone ever did (plan 18b); no schema bump: an older build may drop it, the count restarts at 0 and nothing the hand made is lost
        public int lines;             // the picture's fineness chosen in the menu (plan 28): one of RenderSize.Levels, 0 = not chosen; no schema bump: an older build drops it and the default comes back
        public List<FoundRecord> kept = new List<FoundRecord>();
        public List<FoundRecord> released = new List<FoundRecord>();

        /// <summary>True when the file was written by a newer build: it is shown but never saved (it would lose the fields this build does not know).</summary>
        [NonSerialized] public bool ReadOnly;
        /// <summary>Bumped by every change to kept or released, so a view can tell when to rebuild.</summary>
        [NonSerialized] public int Revision;
    }

    /// <summary>
    /// The satchel file: every pebble ever kept, in order, plus the language setting (spec §3.6, §5).
    /// Nothing here ever discards data: unknown records are preserved and a corrupt file is renamed, not overwritten.
    /// </summary>
    public static class Satchel
    {
        public const string FileName = "satchel.json";
        public const int CurrentSchema = 2;
        const string KeptAtFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

        public static SatchelData Load(string path)
        {
            if (Directory.Exists(path)) return Unreadable(path, new IOException("a folder lies at the path of the file"));
            if (!File.Exists(path)) return new SatchelData();
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception e) { return Unreadable(path, e); }
            SatchelData data = null;
            try { data = JsonUtility.FromJson<SatchelData>(text); }
            catch (Exception) { data = null; }
            int? declared = PeekSchema(text);
            if (data == null || data.kept == null)
            {
                if (declared > CurrentSchema) return NewerFile(declared.Value, new SatchelData());
                try { BackUpCorrupt(path, text); }
                catch (Exception e) { return Unreadable(path, e); }   // no copy, no overwrite: the file stays as it is
                return new SatchelData();
            }
            if (data.language == null) data.language = "";
            if (string.IsNullOrEmpty(data.handedness)) data.handedness = AppSettings.RightHanded;
            data.released ??= new List<FoundRecord>();
            data.bestSkips = Mathf.Clamp(data.bestSkips, 0, SkimLaw.MaxSkips);
            var ids = new HashSet<string>();
            Sanitize(data.kept, ids);
            Sanitize(data.released, ids);
            if (data.schemaVersion > CurrentSchema) return NewerFile(data.schemaVersion, data);
            if (declared == null || data.schemaVersion < CurrentSchema)
            {
                // Never write schema 2 over a schema 1 file that has no copy: if the copy fails, stay read-only this session.
                string v1 = path + ".v1";
                if (!File.Exists(v1))
                {
                    try { AtomicFile.Write(v1, text); }   // a crash mid-write must not leave a truncated copy that is never rewritten
                    catch (Exception e)
                    {
                        data.ReadOnly = true;
                        Debug.LogWarning("Satchel backup could not be written (" + e.Message + "); opened read-only, the file will not be overwritten.");
                    }
                }
                data.schemaVersion = CurrentSchema;
            }
            return data;
        }

        static readonly Regex SchemaKey = new Regex("\"schemaVersion\"\\s*:\\s*(\\d+)");

        /// <summary>The schemaVersion written in the raw text, or null when the key is absent. Works on text JsonUtility cannot parse.</summary>
        static int? PeekSchema(string text)
        {
            var m = SchemaKey.Match(text);
            return m.Success && int.TryParse(m.Groups[1].Value, out int v) ? v : (int?)null;
        }

        /// <summary>The file cannot be read, or is corrupt and its copy cannot be written: empty and read-only, one warning, nothing written, the file untouched.</summary>
        static SatchelData Unreadable(string path, Exception e)
        {
            Debug.LogWarning("Satchel file could not be read or kept safe (" + e.Message + "); opened empty and read-only, " + path + " is left as it is.");
            return new SatchelData { ReadOnly = true };
        }

        static SatchelData NewerFile(int schema, SatchelData data)
        {
            data.ReadOnly = true;
            Debug.LogWarning("Satchel file was written by a newer version (schema " + schema + "); opened read-only, it will not be overwritten.");
            return data;
        }

        /// <summary>Fixes what a hand-edited file may hold; <paramref name="ids"/> collects the ids seen so far (kept first, then released): the first record keeps its id, a later one with the same id gets a fresh one.</summary>
        static void Sanitize(List<FoundRecord> records, HashSet<string> ids)
        {
            records.RemoveAll(r => r == null);
            foreach (var r in records)
            {
                r.smoothness = float.IsNaN(r.smoothness) ? 0f : Mathf.Clamp01(r.smoothness);
                r.beach ??= "";
                r.keptAt ??= "";
                r.releasedAt ??= "";
                if (string.IsNullOrEmpty(r.id) || !ids.Add(r.id)) { r.id = NewId(); ids.Add(r.id); }
            }
        }

        static string NewId() => Guid.NewGuid().ToString("N");

        /// <summary>False, and nothing written, when the data came from a newer build.</summary>
        public static bool Save(string path, SatchelData data)
        {
            if (data.ReadOnly) return false;
            AtomicFile.Write(path, JsonUtility.ToJson(data, true));
            return true;
        }

        public static FoundRecord Keep(SatchelData data, FoundKey key, float smoothness, DateTime utcNow)
        {
            var record = new FoundRecord
            {
                seed = key.Seed,
                generatorVersion = key.Version,
                id = NewId(),
                smoothness = Mathf.Clamp01(smoothness),
                beach = key.Beach.ToString(),
                keptAt = FormatTime(utcNow),
            };
            data.kept.Add(record);
            data.Revision++;
            return record;
        }

        /// <summary>Moves a kept record to the end of released; the record is never deleted. False when the id is unknown.</summary>
        public static bool Release(SatchelData data, string id, DateTime utcNow)
        {
            int i = data.kept.FindIndex(r => r.id == id);
            if (i < 0) return false;
            MoveToReleased(data, i, FormatTime(utcNow));
            data.Revision++;
            return true;
        }

        /// <summary>Releases every kept record, in order; returns how many.</summary>
        public static int ReleaseAll(SatchelData data, DateTime utcNow)
        {
            int n = data.kept.Count;
            if (n == 0) return 0;
            string stamp = FormatTime(utcNow);
            while (data.kept.Count > 0) MoveToReleased(data, 0, stamp);
            data.Revision++;
            return n;
        }

        static void MoveToReleased(SatchelData data, int index, string stamp)
        {
            var record = data.kept[index];
            data.kept.RemoveAt(index);
            record.releasedAt = stamp;
            data.released.Add(record);
        }

        static string FormatTime(DateTime utcNow) =>
            utcNow.ToUniversalTime().ToString(KeptAtFormat, System.Globalization.CultureInfo.InvariantCulture);

        static void BackUpCorrupt(string path, string text)
        {
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string backup = path + ".corrupt-" + stamp;
            int n = 1;
            while (File.Exists(backup)) backup = path + ".corrupt-" + stamp + "-" + (n++);
            File.WriteAllText(backup, text);
            Debug.LogWarning("Satchel file could not be read; kept a copy at " + backup);
        }
    }
}
