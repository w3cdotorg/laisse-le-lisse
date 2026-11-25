using UnityEngine;

namespace LaisseLeLisse
{
    public enum Handedness { Right, Left }

    /// <summary>The two user settings, stored in the satchel file next to the kept pebbles (spec §5).</summary>
    public static class AppSettings
    {
        public const string RightHanded = "right", LeftHanded = "left";

        public static Handedness ParseHandedness(string s) =>
            string.Equals(s, LeftHanded, System.StringComparison.OrdinalIgnoreCase) ? Handedness.Left : Handedness.Right;

        /// <summary>"fr" or "en": the file wins when it says one of the two, otherwise the system language, French or not.</summary>
        public static string Language(SatchelData data, SystemLanguage system)
        {
            string file = data?.language ?? "";
            if (file == "fr" || file == "en") return file;
            return system == SystemLanguage.French ? "fr" : "en";
        }

        /// <summary>Writes the language to the data, saves, then returns it to apply: a crash between the two loses nothing, a failed save still applies in memory.</summary>
        public static string ChangeLanguage(SatchelData data, string lang, System.Action<SatchelData> save)
        {
            data.language = lang;
            try { save?.Invoke(data); }
            catch (System.Exception e) { Debug.LogError("Settings save failed, the language stays in memory until the next save: " + e.Message); }
            return lang;
        }

        /// <summary>
        /// Moves the picture's fineness to the next level after <paramref name="inForce"/> (what the picture has now: the saved choice, else the default the caller computes), saves, then returns the new level to apply.
        /// A failed save still applies in memory. <paramref name="displayLines"/>: the display's own line count (0 = not known), so the levels above it are skipped.
        /// </summary>
        public static int ChangeLines(SatchelData data, int inForce, System.Action<SatchelData> save, int displayLines = 0)
        {
            data.lines = RenderSize.NextLevel(inForce, displayLines);
            try { save?.Invoke(data); }
            catch (System.Exception e) { Debug.LogError("Settings save failed, the picture's fineness stays in memory until the next save: " + e.Message); }
            return data.lines;
        }

        /// <summary>Flips the handedness in the data, saves, then returns the new value to apply (at the next pick).</summary>
        public static Handedness ToggleHandedness(SatchelData data, System.Action<SatchelData> save)
        {
            var hand = ParseHandedness(data.handedness) == Handedness.Left ? Handedness.Right : Handedness.Left;
            data.handedness = hand == Handedness.Left ? LeftHanded : RightHanded;
            try { save?.Invoke(data); }
            catch (System.Exception e) { Debug.LogError("Settings save failed, the handedness stays in memory until the next save: " + e.Message); }
            return hand;
        }
    }
}
