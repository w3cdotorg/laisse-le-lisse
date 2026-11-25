using UnityEditor;
using UnityEngine;

namespace LaisseLeLisse.Editor
{
    /// <summary>
    /// The typeface of every word the app shows (plan 18c; chosen 2026-11-17): Josefin Sans, the upstream static
    /// files, unmodified (SIL OFL 1.1; its text is Assets/StreamingAssets/Licenses/JosefinSans-OFL.txt, which every build carries). Light is the app's voice; Regular carries the two small texts, where
    /// Light is too thin to read. The diagnostic readout (D) keeps the system font. A framed word is centred by <see cref="CapCentre"/>.
    /// </summary>
    public static class UiFont
    {
        public const string LightPath = "Assets/LaisseLeLisse/Fonts/JosefinSans-Light.ttf";
        public const string RegularPath = "Assets/LaisseLeLisse/Fonts/JosefinSans-Regular.ttf";
        /// <summary>At this size and under, Regular.</summary>
        public const int SmallSize = 20;

        public static Font Light => Load(LightPath);
        public static Font Regular => Load(RegularPath);

        public static Font For(int fontSize) => fontSize <= SmallSize ? Regular : Light;

        static Font Load(string path)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (font != null) return font;
            Debug.LogWarning("UiFont: " + path + " is missing; the built-in font is used instead.");
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>
        /// The height of a font's capitals as a share of its size, measured on an "H" laid out very large by Unity's own text
        /// generator (its quad is the ink and a pixel of margin on each side, rounded up: under 1 % off at 200). 0.7 for a null font.
        /// </summary>
        public static float CapHeightEm(Font font)
        {
            if (font == null) return 0.7f;
            const int size = 200;
            var settings = new TextGenerationSettings
            {
                font = font, fontSize = size, fontStyle = FontStyle.Normal, textAnchor = TextAnchor.MiddleCenter,
                generationExtents = new Vector2(600f, 600f), pivot = new Vector2(0.5f, 0.5f), scaleFactor = 1f,
                color = Color.white, lineSpacing = 1f, richText = false, alignByGeometry = false, generateOutOfBounds = true,
                horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow,
            };
            var generator = new TextGenerator();
            generator.Populate("H", settings);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var v in generator.verts) { if (v.position.y < lo) lo = v.position.y; if (v.position.y > hi) hi = v.position.y; }
            if (hi <= lo) return 0.7f;
            return (hi - lo - 2f * CapCentre.GlyphMarginPx) / size;
        }
    }
}
