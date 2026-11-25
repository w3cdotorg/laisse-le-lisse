using System;
using System.IO;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The pure part of the postcard (plan 24): where the file goes, what it is called, when one may be taken, how the white flash goes.</summary>
    public static class PostcardLogic
    {
        public const float VeilPeak = 0.16f, VeilRise = 0.05f, VeilEnd = 0.35f;

        /// <summary>home/Pictures/Laisse-le lisse</summary>
        public static string Folder(string home) => Path.Combine(home, "Pictures", "Laisse-le lisse");

        /// <summary>The full path of the file for this local time: "Laisse-le lisse 2026-11-23 09.20.14.png", then " (2)", " (3)"... while <paramref name="exists"/> says the name is taken.</summary>
        public static string FileName(DateTime local, Func<string, bool> exists, string folder)
        {
            string stem = "Laisse-le lisse " + local.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture);
            string path = Path.Combine(folder, stem + ".png");
            for (int n = 2; n < 10000 && exists(path); n++) path = Path.Combine(folder, stem + " (" + n + ").png");   // bounded
            return path;
        }

        /// <summary>A beach on screen, not the black: the opening is over and no switch is running.</summary>
        public static bool Allowed(bool openingDone, BeachSwitchLogic.Phase phase) => openingDone && phase == BeachSwitchLogic.Phase.Idle;

        /// <summary>The white veil's alpha, <paramref name="secondsSince"/> the capture: 0 up to 0.16 in 0.05 s, then softly back to 0 at 0.35 s.</summary>
        public static float VeilAlpha(float secondsSince)
        {
            if (secondsSince <= 0f || secondsSince >= VeilEnd) return 0f;
            if (secondsSince <= VeilRise) return VeilPeak * (secondsSince / VeilRise);
            float k = (secondsSince - VeilRise) / (VeilEnd - VeilRise);
            return VeilPeak * (1f - k * k * (3f - 2f * k));
        }
    }
}
