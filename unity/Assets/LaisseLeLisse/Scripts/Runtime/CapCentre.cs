using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse
{
    /// <summary>
    /// Keeps a framed word's capitals in the middle of its frame (plan 18c; 2026-11-17: the request that a text be well
    /// centred when there are frames). A font's line box is not centred on its letters (Josefin Sans: ascender 750,
    /// descender -250, capitals 710 high: a word sits high), and Unity lays text out on whole pixels of the size the canvas
    /// really draws, so the distance is not the same in a 1280 window and in full screen: it is measured, with the label's
    /// own settings, each time the canvas scale or the type changes, and the label is moved by a whole number of screen pixels
    /// (so the letters keep the frame's own place on the pixel grid, wherever that is).
    /// It follows a change of scale one frame late: the canvas scaler sets the scale after every Update, so the frame of a
    /// resize is drawn with the old shift. The overlay is not what one looks at during a resize.
    /// Costs four comparisons a frame; allocates only when it measures.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class CapCentre : MonoBehaviour
    {
        /// <summary>The height of the font's capitals, as a share of the font size (Josefin Sans Light: 0.71). The builder measures it (<c>UiFont.CapHeightEm</c>).</summary>
        public float CapHeightEm = 0.7f;

        /// <summary>
        /// A capital's quad starts this many pixels under its baseline: the empty margin round a glyph of a dynamic font. Not a
        /// documented fact: observed on Unity 6000.6 (every size from 17 to 200 pixels, smooth rendering), and pinned by
        /// <c>CapCentreTests.AFramedWord_HasItsInkInTheMiddleOfTheFrame</c>, which reads the ink back from the font's texture: with
        /// a margin of 0 or 2 that test is a pixel off and fails.
        /// </summary>
        public const float GlyphMarginPx = 1f;

        Text text;
        TextGenerator generator;
        float lastScale = -1f;
        Font lastFont;
        int lastFontSize;
        Vector2 lastSize;

        void OnEnable() => Apply();

        void Update() => Tick();

        /// <summary>Measures again if the canvas scale, the font, its size or the box changed since the last time; true when it did.</summary>
        public bool Tick()
        {
            if (text == null) text = GetComponent<Text>();
            if (text == null) return false;
            if (text.pixelsPerUnit == lastScale && text.font == lastFont && text.fontSize == lastFontSize && text.rectTransform.rect.size == lastSize) return false;
            Apply();
            return true;
        }

        /// <summary>Measures and moves the label. Safe to call at any time, in the Editor too.</summary>
        public void Apply()
        {
            if (text == null) text = GetComponent<Text>();
            if (text == null) return;
            var box = text.rectTransform;
            float scale = text.pixelsPerUnit;
            lastScale = scale; lastFont = text.font; lastFontSize = text.fontSize; lastSize = box.rect.size;
            if (text.font == null) return;

            var settings = text.GetGenerationSettings(lastSize);
            settings.textAnchor = TextAnchor.MiddleCenter;
            settings.pivot = new Vector2(0.5f, 0.5f);
            settings.richText = false; settings.alignByGeometry = false; settings.generateOutOfBounds = true;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow; settings.verticalOverflow = VerticalWrapMode.Overflow;
            generator ??= new TextGenerator(4);
            generator.Populate("H", settings);

            float y = ShiftFor(InkMiddle(LowestOf(generator.verts), CapHeightEm, DrawnSize(text.fontSize, scale)), scale);
            if (!Mathf.Approximately(box.anchoredPosition.y, y)) box.anchoredPosition = new Vector2(box.anchoredPosition.x, y);
        }

        /// <summary>
        /// The size, in pixels, a dynamic font is really drawn at: the font size times the canvas scale, cut down to a whole number
        /// (observed: 32 at 0.9 is drawn at 28, not 29; the same test pins it, at three scales).
        /// </summary>
        public static float DrawnSize(int fontSize, float scale)
        {
            if (!(scale > 0f) || float.IsInfinity(scale)) return fontSize;
            return Mathf.Floor(fontSize * scale + 1e-3f);
        }

        /// <summary>The lowest vertex; 0 for none.</summary>
        public static float LowestOf(IList<UIVertex> verts)
        {
            if (verts == null || verts.Count == 0) return 0f;
            float lo = float.MaxValue;
            for (int i = 0; i < verts.Count; i++) if (verts[i].position.y < lo) lo = verts[i].position.y;
            return lo;
        }

        /// <summary>
        /// The middle of a capital's ink, in pixels from the middle of the box, from the bottom of its quad. The quad is not the
        /// ink: one empty pixel under the baseline, and above the letter one more and whatever rounding the height up left (at 17
        /// pixels the quad's own middle is half a pixel above the ink's). So: the baseline is <see cref="GlyphMarginPx"/> over the
        /// quad's bottom, and the letter stands <paramref name="capEm"/> of the drawn size tall on it.
        /// </summary>
        public static float InkMiddle(float quadBottomPx, float capEm, float drawnPx) => quadBottomPx + GlyphMarginPx + capEm * drawnPx * 0.5f;

        /// <summary>
        /// Where the label goes, in canvas units, for a capital whose middle is <paramref name="middlePx"/> screen pixels
        /// above the middle of the box at a canvas scale of <paramref name="scale"/> pixels per unit: the opposite, in whole pixels.
        /// 0 for a scale that is not a positive number.
        /// </summary>
        public static float ShiftFor(float middlePx, float scale)
        {
            if (!(scale > 0f) || float.IsNaN(middlePx) || float.IsInfinity(middlePx)) return 0f;
            return -Mathf.Round(middlePx) / scale;
        }
    }
}
