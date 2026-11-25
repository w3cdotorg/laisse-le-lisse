using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The one reader of the command line (plan 26, 2026-11-25). A Windows player started by GameNative on an Android handheld
    /// cannot be handed a command line freely, but a text file beside the exe can be pushed by adb at any time, so on a
    /// Windows player only the tokens of <see cref="FileName"/> are merged in before what was typed. Nowhere else is the
    /// file read: a file inside a signed Mac .app is not a place to put things. Every other reader of the arguments goes
    /// through <see cref="All"/>, so that a switch works the same from either source.
    /// The pure functions (Tokens, Merge, Has, TryValue) call no UnityEngine API, so the tests can run them directly.
    /// </summary>
    public static class LaunchArgs
    {
        public const string FileName = "lll-args.txt", ExeToken = "%EXE%";

        static string[] cached;
        static string[] overridden;

        // Domain reload is off in this Editor: statics would survive a Play session, a test override included.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cached = null; overridden = null; }

        /// <summary>
        /// Whitespace separates; double quotes keep spaces (and are removed); a line whose first non-blank character is #
        /// is skipped; %EXE% anywhere in a token becomes exeFolder. Null or empty text gives an empty list.
        /// </summary>
        public static List<string> Tokens(string fileText, string exeFolder)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(fileText)) return result;
            var sb = new StringBuilder();
            bool inQuotes = false, quoted = false, lineStart = true;
            void Flush()
            {
                if (sb.Length > 0 || quoted) result.Add(sb.ToString().Replace(ExeToken, exeFolder ?? ""));
                sb.Length = 0;
                quoted = false;
            }
            for (int i = 0; i < fileText.Length; i++)
            {
                char c = fileText[i];
                if (inQuotes)
                {
                    if (c == '"') inQuotes = false; else sb.Append(c);
                    continue;
                }
                if (c == '\n' || c == '\r') { Flush(); lineStart = true; continue; }
                if (char.IsWhiteSpace(c)) { Flush(); continue; }
                if (c == '#' && lineStart && sb.Length == 0 && !quoted)
                {
                    while (i + 1 < fileText.Length && fileText[i + 1] != '\n' && fileText[i + 1] != '\r') i++;
                    continue;
                }
                lineStart = false;
                if (c == '"') { inQuotes = true; quoted = true; continue; }
                sb.Append(c);
            }
            Flush();
            return result;
        }

        /// <summary>
        /// commandLine[0] (the program), then the file's tokens, then the rest of the command line: what is typed comes
        /// last and wins in SmokeTest.Parse.
        /// </summary>
        public static string[] Merge(string[] commandLine, string fileText, string exeFolder)
        {
            var result = new List<string>();
            result.Add(commandLine != null && commandLine.Length > 0 ? commandLine[0] : "");
            result.AddRange(Tokens(fileText, exeFolder));
            if (commandLine != null) for (int i = 1; i < commandLine.Length; i++) result.Add(commandLine[i]);
            return result.ToArray();
        }

        /// <summary>
        /// The process's arguments; on a Windows player, merged with the file beside the exe. Read once. Never throws:
        /// any failure reading the file gives the plain command line.
        /// </summary>
        public static string[] All
        {
            get
            {
                if (overridden != null) return overridden;
                if (cached != null) return cached;
                string[] line;
                try { line = Environment.GetCommandLineArgs(); } catch (Exception) { line = new string[0]; }
                string[] merged = line;
                try
                {
                    if (Application.platform == RuntimePlatform.WindowsPlayer)
                    {
                        string folder = ExeFolder;
                        string path = Path.Combine(folder, FileName);
                        if (File.Exists(path)) merged = Merge(line, File.ReadAllText(path), folder);
                    }
                }
                catch (Exception) { merged = line; }
                cached = merged;
                return cached;
            }
        }

        /// <summary>The folder of the exe on a Windows player (the file's place), "" anywhere else.</summary>
        public static string ExeFolder
        {
            get
            {
                try
                {
                    if (Application.platform != RuntimePlatform.WindowsPlayer) return "";
                    return Path.GetDirectoryName(Application.dataPath) ?? "";
                }
                catch (Exception) { return ""; }
            }
        }

        public static bool Has(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (var a in args) if (a == flag) return true;
            return false;
        }

        /// <summary>The value after the LAST occurrence of flag that has one; a flag at the very end has none.</summary>
        public static bool TryValue(string[] args, string flag, out string value)
        {
            value = null;
            if (args == null) return false;
            for (int i = args.Length - 2; i >= 0; i--)
            {
                if (args[i] != flag) continue;
                value = args[i + 1];
                return true;
            }
            return false;
        }

        /// <summary>Replaces what <see cref="All"/> returns, for tests; null clears the override and the cache.</summary>
        public static void Override(string[] args)
        {
            overridden = args;
            if (args == null) cached = null;
        }
    }
}
