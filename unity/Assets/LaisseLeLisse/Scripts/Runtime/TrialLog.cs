using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Unity's log mirrored into lll-log.txt beside the exe (plan 26), with -diag only. Player.log of a Windows player
    /// run under GameNative lies inside the Wine prefix; this file is where adb can fetch it. Every message is flushed
    /// at once so that a crash leaves the lines on disk, the file stops at <see cref="MaxLines"/>, and the callback
    /// swallows everything: it runs on any thread and must never throw.
    /// </summary>
    public static class TrialLog
    {
        public const string FileName = "lll-log.txt";
        public const int MaxLines = 4000;

        static readonly object gate = new object();
        static StreamWriter writer;
        static int lines;
        static bool cut, subscribed;

        /// <summary>One message as written: "[Log] text"; for Error, Exception and Assert the stack follows on the next lines.</summary>
        public const int MaxMessageChars = 4000;

        public static string Format(LogType type, string message, string stackTrace)
        {
            if (message != null && message.Length > MaxMessageChars) message = message.Substring(0, MaxMessageChars) + " [cut]";   // the cap is on lines: one huge message must not get round it
            var text = "[" + type + "] " + message;
            bool withStack = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
            if (withStack && !string.IsNullOrEmpty(stackTrace)) text += "\n" + stackTrace.TrimEnd('\n', '\r');
            return text;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is off: a second play session must not stack a second handler on the first.
            Stop();
            lock (gate) { lines = 0; cut = false; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start()
        {
            try
            {
                if (!LaunchArgs.Has(LaunchArgs.All, "-diag")) return;
                var folder = DiagText.DiagFolder(LaunchArgs.All, LaunchArgs.ExeFolder);
                if (string.IsNullOrEmpty(folder)) return;
                Directory.CreateDirectory(folder);
                var stream = new FileStream(Path.Combine(folder, FileName), FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                lock (gate)
                {
                    writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    lines = 0; cut = false;
                    writer.WriteLine(DiagText.Device());
                    lines++;
                }
                Application.logMessageReceivedThreaded += OnLog;
                Application.quitting += Stop;
                subscribed = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("TrialLog: cannot start: " + e.Message);
            }
        }

        static void OnLog(string message, string stackTrace, LogType type)
        {
            try
            {
                lock (gate)
                {
                    if (writer == null || cut) return;
                    if (lines >= MaxLines)
                    {
                        writer.WriteLine("[log cut at " + MaxLines + " lines]");
                        cut = true;
                        return;
                    }
                    var text = Format(type, message, stackTrace);
                    writer.WriteLine(text);
                    lines++;
                    for (int i = 0; i < text.Length; i++) if (text[i] == '\n') lines++;
                }
            }
            catch
            {
                // never throw from a log callback
            }
        }

        static void Stop()
        {
            try
            {
                if (subscribed)
                {
                    Application.logMessageReceivedThreaded -= OnLog;
                    Application.quitting -= Stop;
                    subscribed = false;
                }
                lock (gate)
                {
                    writer?.Dispose();
                    writer = null;
                }
            }
            catch
            {
                // closing a file at quit is best effort
            }
        }
    }
}
