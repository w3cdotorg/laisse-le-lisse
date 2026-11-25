using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The full-screen render size (plan 7, 2026-11-06; refresh rate added in plan 13, 2026-11-10). The GPU cost of the
    /// scene grows with the pixel count, about 12 ms per million pixels on the reference Mac: 1280x800 holds 60 fps,
    /// 1600x1000 gives 49, 2560x1600 20 and the native 3420x2148 of the panel's scaled mode 11. Full screen therefore
    /// renders MaxLines (800) lines up to 60 Hz and FastDisplayLines (720) above, at the display's aspect, and macOS
    /// scales the image up: 800 lines cost about 13.7 ms a frame, which misses the 13.3 ms budget of a 75 Hz display.
    /// A size given on the command line (measurements) is left alone.
    /// </summary>
    public static class RenderSize
    {
        public const int MaxLines = 800;
        public const int FastDisplayLines = 720;
        /// <summary>Above this rate a display counts as fast; a little over 60 so 59.94 and 60.00 stay at MaxLines.</summary>
        public const double FastDisplayHz = 62.0;
        /// <summary>The bounds of a `-lines` value (plan 26): below, the picture is not one; above, no display here has more.</summary>
        public const int MinForcedLines = 180, MaxForcedLines = 2160;

        /// <summary>The fineness the player can choose in the menu (plan 28), in the order the button cycles them: the handheld is happy at 540, the reference Mac holds 60 fps at 800, a desktop card can afford 1080.</summary>
        public static readonly int[] Levels = { 540, 720, 800, 1080 };

        /// <summary>
        /// The level after <paramref name="current"/>, wrapping to the first; a value that is not a level goes to the first level above it, or to the first of the list.
        /// On a display of <paramref name="displayLines"/> lines (0 = not known: every level) the levels end at the first one that is not below the display: that one IS the display's own size
        /// (<see cref="ForFullScreen"/> leaves such a display alone), and the ones after it would show the same picture under another name.
        /// </summary>
        public static int NextLevel(int current, int displayLines = 0)
        {
            int count = Levels.Length;
            if (displayLines > 0)
                for (int k = 0; k < Levels.Length; k++)
                    if (Levels[k] >= displayLines) { count = k + 1; break; }
            int i = System.Array.IndexOf(Levels, current, 0, count);
            if (i >= 0) return Levels[(i + 1) % count];
            for (int k = 0; k < count; k++) if (Levels[k] > current) return Levels[k];
            return Levels[0];
        }

        /// <summary>The first-launch line count: 720 on a Windows player (any desktop card is happy there, and the handheld's own trial lands near it), else <see cref="LinesFor"/> exactly as before plan 28.</summary>
        public static int DefaultLines(bool windowsPlayer, double refreshHz) => windowsPlayer ? FastDisplayLines : LinesFor(refreshHz);

        /// <summary>
        /// The line count in force: the player's setting when it is one of <see cref="Levels"/>, else the `-lines` flag when it is above 0 (it is only a default now: the menu's choice wins over it),
        /// else <see cref="DefaultLines"/>. A setting that is not a level (a hand-edited file) is ignored.
        /// </summary>
        public static int ChosenLines(int setting, int forcedLines, bool windowsPlayer, double refreshHz)
        {
            if (System.Array.IndexOf(Levels, setting) >= 0) return setting;
            return forcedLines > 0 ? forcedLines : DefaultLines(windowsPlayer, refreshHz);
        }

        /// <summary>The line count to render at: FastDisplayLines above FastDisplayHz, else MaxLines (0, NaN or negative count as 60 Hz).</summary>
        public static int LinesFor(double refreshHz) => refreshHz > FastDisplayHz ? FastDisplayLines : MaxLines;

        /// <summary>
        /// The value of `-lines` (the trial of plan 26 renders the beach at other sizes on the handheld) when it is a whole
        /// number from MinForcedLines to MaxForcedLines, else 0 (not forced). The last `-lines` that has a value wins.
        /// </summary>
        public static int ForcedLines(string[] args)
        {
            if (!LaunchArgs.TryValue(args, "-lines", out var text)) return 0;
            if (!int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int lines)) return 0;
            return lines >= MinForcedLines && lines <= MaxForcedLines ? lines : 0;
        }

        /// <summary>A forced line count (0 = none) replaces LinesFor; a display with no more lines than that is still left alone.</summary>
        public static Vector2Int ForFullScreen(int displayWidth, int displayHeight, double refreshHz = 60.0, int forcedLines = 0)
        {
            int lines = forcedLines > 0 ? forcedLines : LinesFor(refreshHz);
            if (displayHeight <= lines) return new Vector2Int(displayWidth, displayHeight);
            int width = Mathf.RoundToInt(lines * (float)displayWidth / displayHeight / 2f) * 2;
            return new Vector2Int(width, lines);
        }

        /// <summary>
        /// The size to switch to, or null when nothing should change: windowed, a size given on the command line, or
        /// already right. `display` is the usable area of the display hosting the window (Screen.mainWindowDisplayInfo,
        /// below the notch); never Screen.currentResolution, which in a full-screen window is the player's own back
        /// buffer and would lock in any size saved by an earlier launch (review of plan 7).
        /// </summary>
        public static Vector2Int? Target(Vector2Int display, Vector2Int current, bool windowed, bool forced, double refreshHz = 60.0, int forcedLines = 0)
        {
            if (windowed || forced || display.x <= 0 || display.y <= 0) return null;
            var size = ForFullScreen(display.x, display.y, refreshHz, forcedLines);
            return size == current ? (Vector2Int?)null : size;
        }

        public static bool SizeForced(string[] args)
        {
            if (args == null) return false;
            foreach (var a in args) if (a == "-screen-width" || a == "-screen-height") return true;
            return false;
        }
    }

    /// <summary>Applies <see cref="RenderSize"/> at start in a full-screen player, and again whenever the menu changes the fineness.</summary>
    public sealed class FullScreenRenderSize : MonoBehaviour
    {
        /// <summary>The player's choice from the menu (0 = not chosen); the session sets it when it loads the save and whenever the choice changes. Static to avoid wiring.</summary>
        public static int CurrentSetting;

        // Domain reload is off in this Editor: a setting from an earlier Play session would survive.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { CurrentSetting = 0; }

        /// <summary>The refresh rate of the display hosting the window, as <see cref="Apply"/> reads it; 60 in the Editor.</summary>
        public static double DisplayRefreshHz() => Application.isEditor ? 60.0 : Screen.mainWindowDisplayInfo.refreshRate.value;

        /// <summary>The line count of the display hosting the window; 0 (not known) in the Editor.</summary>
        public static int DisplayLines() => Application.isEditor ? 0 : Screen.mainWindowDisplayInfo.height;

        /// <summary>The line count in force now for a player's <paramref name="setting"/>: the menu's choice, else `-lines`, else the platform's default.</summary>
        public static int LinesInForce(int setting) =>
            RenderSize.ChosenLines(setting, RenderSize.ForcedLines(LaunchArgs.All), Application.platform == RuntimePlatform.WindowsPlayer, DisplayRefreshHz());

        void Start() { Apply(CurrentSetting); }

        /// <summary>
        /// Puts the screen at the size the setting asks for. Nothing in the Editor, nothing when windowed, nothing when the size is given on the real command line.
        /// </summary>
        public static void Apply(int setting)
        {
            if (Application.isEditor) return;
            var args = LaunchArgs.All;
            var info = Screen.mainWindowDisplayInfo;   // 3420x2148 on the scaled panel, whatever size the player renders (measured 2026-11-06)
            double hz = info.refreshRate.value;   // 0, NaN or negative: LinesFor counts it as 60 Hz
            int lines = RenderSize.ChosenLines(setting, RenderSize.ForcedLines(args), Application.platform == RuntimePlatform.WindowsPlayer, hz);
            var target = RenderSize.Target(new Vector2Int(info.width, info.height), new Vector2Int(Screen.width, Screen.height),
                Screen.fullScreenMode == FullScreenMode.Windowed, RenderSize.SizeForced(args), hz, lines);
            if (target.HasValue) Screen.SetResolution(target.Value.x, target.Value.y, FullScreenMode.FullScreenWindow);
        }
    }
}
