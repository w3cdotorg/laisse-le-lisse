using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>Creates the <see cref="SoundBank"/> asset and fills each slot from the files' names (plan 17, Amendment A).</summary>
    public static class SoundBankBuilder
    {
        public const string Folder = "Assets/LaisseLeLisse/Audio", BankPath = Folder + "/SoundBank.asset";
        /// <summary>By (int)Beach.</summary>
        public static readonly string[] BeachSlugs = { "greve", "crique", "grande", "nuit" };

        /// <summary>Creates or loads the asset and fills every slot from the files' names. Writes and saves only when
        /// something differs; a filled slot whose file exists on disk but cannot be loaded yet (before <c>git lfs pull</c>,
        /// an import not finished) is kept, not nulled.</summary>
        public static SoundBank Ensure()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
            bool created = bank == null;
            if (created)
            {
                bank = ScriptableObject.CreateInstance<SoundBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }
            var cur = bank.Seas ?? new SoundBank.Sea[0];
            var seas = new SoundBank.Sea[BeachSlugs.Length];
            for (int i = 0; i < seas.Length; i++)
            {
                var old = i < cur.Length ? cur[i] : default;
                seas[i] = new SoundBank.Sea
                {
                    Waves = Numbered("Beds/" + BeachSlugs[i] + "-wave-", old.Waves),
                    Far = Clip("Beds/" + BeachSlugs[i] + "-far.wav", old.Far),
                };
            }
            var wind = Clip("Beds/wind.wav", bank.Wind);
            var rub = Clip("Hand/rub.wav", bank.Rub);
            var gulls = Numbered("Events/gull-", bank.Gulls);
            var clicks = Numbered("Hand/click-", bank.Clicks);
            var thuds = Numbered("Hand/thud-", bank.Thuds);
            var creaks = Numbered("Hand/creak-", bank.Creaks);
            var skips = Numbered("Hand/skip-", bank.Skips);
            var plops = Numbered("Hand/plop-", bank.Plops);
            var calls = Numbered("Events/sanderling-", bank.SanderlingCalls);   // digits only after the stem: sanderling-flush-NN is not one of them
            var flush = Numbered("Events/sanderling-flush-", bank.SanderlingFlush);

            bool differs = created || !SameSeas(cur, seas) || bank.Wind != wind || bank.Rub != rub
                || !Same(bank.Gulls, gulls) || !Same(bank.Clicks, clicks) || !Same(bank.Thuds, thuds) || !Same(bank.Creaks, creaks)
                || !Same(bank.Skips, skips) || !Same(bank.Plops, plops) || !Same(bank.SanderlingCalls, calls) || !Same(bank.SanderlingFlush, flush);
            if (!differs) return bank;
            bank.Seas = seas; bank.Wind = wind; bank.Rub = rub;
            bank.Gulls = gulls; bank.Clicks = clicks; bank.Thuds = thuds; bank.Creaks = creaks;
            bank.Skips = skips; bank.Plops = plops; bank.SanderlingCalls = calls; bank.SanderlingFlush = flush;
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            return bank;
        }

        static bool Same(AudioClip[] a, AudioClip[] b)
        {
            a = a ?? System.Array.Empty<AudioClip>(); b = b ?? System.Array.Empty<AudioClip>();
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static bool SameSeas(SoundBank.Sea[] a, SoundBank.Sea[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i].Far != b[i].Far || !Same(a[i].Waves, b[i].Waves)) return false;
            return true;
        }

        /// <summary>The bank's own list (<see cref="SoundBank.Missing"/>), kept here for the callers that already ask the builder.</summary>
        public static string[] Missing(SoundBank bank) => bank.Missing();

        static string DiskPath(string assetPath) => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", assetPath));

        /// <summary>The clip of that file; <paramref name="current"/> when the file is on disk but not loadable yet; null when absent.</summary>
        static AudioClip Clip(string rel, AudioClip current)
        {
            string path = Folder + "/" + rel;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null && current != null && System.IO.File.Exists(DiskPath(path))) return current;
            return clip;
        }

        /// <summary>Every clip named <c>prefix + digits + .wav</c> (nothing else), sorted ordinally by name. When one of those
        /// files cannot be loaded yet, the current array is kept.</summary>
        static AudioClip[] Numbered(string prefix, AudioClip[] current)
        {
            string dir = System.IO.Path.GetDirectoryName(prefix).Replace('\\', '/');
            string stem = System.IO.Path.GetFileName(prefix);
            string full = DiskPath(Folder + "/" + dir);
            var names = System.IO.Directory.Exists(full)
                ? System.IO.Directory.GetFiles(full, "*.wav").Select(System.IO.Path.GetFileName).Where(n => IsNumbered(n, stem)).ToList()
                : new List<string>();
            names.Sort(System.StringComparer.Ordinal);
            var clips = new List<AudioClip>();
            foreach (var n in names)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/" + dir + "/" + n);
                if (clip == null)
                    return current != null && current.Length > 0 ? current : System.Array.Empty<AudioClip>();
                clips.Add(clip);
            }
            return clips.ToArray();
        }

        static bool IsNumbered(string name, string stem)
        {
            if (!name.StartsWith(stem, System.StringComparison.Ordinal) || !name.EndsWith(".wav", System.StringComparison.Ordinal)) return false;
            string mid = name.Substring(stem.Length, name.Length - stem.Length - 4);
            return mid.Length > 0 && mid.All(ch => ch >= '0' && ch <= '9');
        }
    }
}
