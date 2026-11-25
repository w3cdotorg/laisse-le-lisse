namespace LaisseLeLisse
{
    /// <summary>
    /// What a game controller calls its buttons (plan 26b): the Input System's short display name, so an Xbox layout says A, B, X, Y and a DualSense says Cross, Circle, Square, Triangle.
    /// Words, not pictures: the typeface has letters, and a name the pad itself prints cannot be wrong for a layout. A struct of strings: copying it allocates nothing.
    /// </summary>
    public struct PadLabels
    {
        public string South, East, North, West, Start, Select, LeftShoulder, RightShoulder;

        /// <summary>A name longer than this counts as none: an odd device must not push the menu's columns around.</summary>
        public const int MaxLength = 12;

        /// <summary>The names of an Xbox layout: what is shown with no controller, and for any name a device does not give.</summary>
        public static PadLabels Xbox => new PadLabels { South = "A", East = "B", North = "Y", West = "X", Start = "Menu", Select = "View", LeftShoulder = "LB", RightShoulder = "RB" };

        /// <summary>Each name trimmed; null, blank or longer than <see cref="MaxLength"/> becomes the Xbox name.</summary>
        public static PadLabels From(string south, string east, string north, string west, string start, string select, string leftShoulder, string rightShoulder)
        {
            var x = Xbox;
            return new PadLabels
            {
                South = Clean(south, x.South), East = Clean(east, x.East), North = Clean(north, x.North), West = Clean(west, x.West),
                Start = Clean(start, x.Start), Select = Clean(select, x.Select), LeftShoulder = Clean(leftShoulder, x.LeftShoulder), RightShoulder = Clean(rightShoulder, x.RightShoulder),
            };
        }

        static string Clean(string s, string fallback)
        {
            if (s == null) return fallback;
            s = s.Trim();
            return s.Length == 0 || s.Length > MaxLength ? fallback : s;
        }

        /// <summary>The same names with the Xbox ones where a field is empty (a <c>default</c> struct is a legitimate argument).</summary>
        public PadLabels Resolved()
        {
            var x = Xbox;
            return new PadLabels
            {
                South = Or(South, x.South), East = Or(East, x.East), North = Or(North, x.North), West = Or(West, x.West),
                Start = Or(Start, x.Start), Select = Or(Select, x.Select), LeftShoulder = Or(LeftShoulder, x.LeftShoulder), RightShoulder = Or(RightShoulder, x.RightShoulder),
            };
        }

        static string Or(string s, string fallback) => string.IsNullOrEmpty(s) ? fallback : s;

        /// <summary>Same eight names (by value).</summary>
        public bool Same(in PadLabels o) =>
            South == o.South && East == o.East && North == o.North && West == o.West
            && Start == o.Start && Select == o.Select && LeftShoulder == o.LeftShoulder && RightShoulder == o.RightShoulder;
    }

    /// <summary>
    /// The words that name a key or a button (plan 26b): "K" or the controller's west button, and the list of the menu. Pure. What a button DOES is
    /// <see cref="PadMapping"/>'s and <see cref="Controls.FromMouseAndKeyboard"/>'s; this only says it, and each row of <see cref="Help"/> was written from them.
    /// </summary>
    public static class ControlWords
    {
        /// <summary>The key or button of Keep (K; the pad's X since plan 26d, its Y before).</summary>
        public static string Keep(bool pad, in PadLabels l) => pad ? Name(l.West, "X") : "K";

        /// <summary>The key or button of Put back, and of the carry when held (R; the pad's A since plan 26d: the button that took the thing puts it down).</summary>
        public static string PutBack(bool pad, in PadLabels l) => pad ? Name(l.South, "A") : "R";

        /// <summary>The pad's button that throws (Y, plan 26d); the mouse throws by a sweep, which has no name.</summary>
        public static string Throw(in PadLabels l) => Name(l.North, "Y");

        /// <summary>The key or button of the bag, and of emptying it when held (B; the pad's B).</summary>
        public static string Bag(bool pad, in PadLabels l) => pad ? Name(l.East, "B") : "B";

        /// <summary>The key or button that opens and closes the menu (Escape; the pad's Start).</summary>
        public static string Menu(bool pad, in PadLabels l, string lang) => pad ? Name(l.Start, "Menu") : Strings.Get("key.escape", lang);

        static string Name(string s, string fallback) => string.IsNullOrEmpty(s) ? fallback : s;

        // The rows, in the order they are read. A row's key is "help.X" (what one does) and "help.X.kb" or "help.X.pad" (with what); see Strings.
        static readonly string[] KeyboardRows = { "pick", "turn", "polish", "lick", "throw", "keep", "putback", "carry", "bag", "tip", "lie", "postcard", "beach", "menu" };
        static readonly string[] PadRows = { "point", "pick", "turn", "polish", "lick", "throw", "keep", "putback", "carry", "bag", "tip", "lie", "postcard", "beach", "menu" };

        /// <summary>
        /// The menu's list: rows of (what one does, with what), for the device in use, in the language. A pad's rows name its own buttons through <paramref name="l"/>.
        /// Allocates, so it is read when the language or the device changes, never per frame.
        /// </summary>
        public static (string what, string with)[] Help(bool pad, in PadLabels l, string lang)
        {
            var x = l.Resolved();
            var keys = pad ? PadRows : KeyboardRows;
            var rows = new (string what, string with)[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                string does = Strings.Get("help." + keys[i], lang);
                string by = Strings.Get("help." + keys[i] + (pad ? ".pad" : ".kb"), lang);
                if (pad) by = string.Format(by, x.South, x.East, x.North, x.West, x.Start, x.Select, x.LeftShoulder, x.RightShoulder);
                rows[i] = (does, by);
            }
            return rows;
        }
    }
}
