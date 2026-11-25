using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using LaisseLeLisse.Editor;

namespace LaisseLeLisse.Tests
{
    /// <summary>A framed word has its capitals in the middle of its frame (plan 18c).</summary>
    public class CapCentreTests
    {
        [Test]
        public void LowestOf_IsTheLowestVertex()
        {
            var verts = new List<UIVertex>
            {
                new UIVertex { position = new Vector3(0f, -9f, 0f) }, new UIVertex { position = new Vector3(5f, 16f, 0f) },
                new UIVertex { position = new Vector3(5f, -9f, 0f) }, new UIVertex { position = new Vector3(0f, 3f, 0f) },
            };
            Assert.That(CapCentre.LowestOf(verts), Is.EqualTo(-9f));
            Assert.That(CapCentre.LowestOf(new List<UIVertex>()), Is.EqualTo(0f));
            Assert.That(CapCentre.LowestOf(null), Is.EqualTo(0f));
        }

        [Test]
        public void InkMiddle_IsHalfTheCapitalAboveTheBaseline_WhichIsOnePixelOverTheQuadsBottom()
        {
            Assert.That(CapCentre.InkMiddle(-9f, 0.71f, 32f), Is.EqualTo(-9f + 1f + 11.36f).Within(1e-4f));
            Assert.That(CapCentre.InkMiddle(0f, 0.5f, 20f), Is.EqualTo(6f));
        }

        [Test]
        public void TheCapitals_OfThisTypeface_AreSevenTenthsOfItsSize()
        {
            Assert.That(UiFont.CapHeightEm(UiFont.Light), Is.EqualTo(0.71f).Within(0.012f), "the font file says 710 of 1000");
            Assert.That(UiFont.CapHeightEm(UiFont.Regular), Is.EqualTo(0.723f).Within(0.012f), "723 of 1000");
            Assert.That(UiFont.CapHeightEm(null), Is.EqualTo(0.7f));
        }

        /// <summary>The rows of an "H" that carry ink, read back from the font's own texture: (first, last) counted from the bottom of its quad, and the quad's height.</summary>
        static (int first, int last, int height) InkRows(Font font, int size)
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null), "reads the font's texture back: needs a graphics device (not -nographics)");
            font.RequestCharactersInTexture("H", size, FontStyle.Normal);
            Assert.That(font.GetCharacterInfo('H', out var ci, size, FontStyle.Normal), Is.True);
            var tex = font.material.mainTexture;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            var read = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            var before = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                read.Apply();
                int h = ci.maxY - ci.minY, w = ci.maxX - ci.minX, first = -1, last = -1;
                for (int r = 0; r < h; r++)
                {
                    float v = (r + 0.5f) / h, best = 0f;
                    for (int c = 0; c < w; c++)
                    {
                        float u = (c + 0.5f) / w;   // through the four corners: the glyph may lie turned in the atlas
                        var uv = Vector2.Lerp(Vector2.Lerp(ci.uvBottomLeft, ci.uvBottomRight, u), Vector2.Lerp(ci.uvTopLeft, ci.uvTopRight, u), v);
                        var p = read.GetPixel((int)(uv.x * tex.width), (int)(uv.y * tex.height));
                        best = Mathf.Max(best, Mathf.Max(p.a, p.r));
                    }
                    if (best > 0.3f) { if (first < 0) first = r; last = r; }
                }
                return (first, last, h);
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(read);
            }
        }

        [Test]
        public void ShiftFor_IsTheOpposite_InWholeScreenPixels_SaidInCanvasUnits()
        {
            Assert.That(CapCentre.ShiftFor(3f, 1f), Is.EqualTo(-3f));
            Assert.That(CapCentre.ShiftFor(-2f, 1f), Is.EqualTo(2f));
            Assert.That(CapCentre.ShiftFor(1.4f, 1f), Is.EqualTo(-1f), "a whole pixel: a fraction would blur the letters");
            Assert.That(CapCentre.ShiftFor(2f, 0.5f), Is.EqualTo(-4f), "two screen pixels are four units of a canvas drawn at half size");
            Assert.That(CapCentre.ShiftFor(1f, 2f / 3f), Is.EqualTo(-1.5f).Within(1e-4f));
            Assert.That(CapCentre.ShiftFor(0f, 1f), Is.EqualTo(0f));
            Assert.That(CapCentre.ShiftFor(3f, 0f), Is.EqualTo(0f));
            Assert.That(CapCentre.ShiftFor(3f, -1f), Is.EqualTo(0f));
            Assert.That(CapCentre.ShiftFor(3f, float.NaN), Is.EqualTo(0f));
            Assert.That(CapCentre.ShiftFor(float.NaN, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void ThisTypeface_SetsItsCapitalsOffTheMiddle_WhichIsWhyItIsMeasured()
        {
            // Not a property we want: the reason the component exists. If a later font measures 0 here, this test goes.
            var go = new GameObject("label", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                text.font = UiFont.Light; text.fontSize = 32; text.alignment = TextAnchor.MiddleCenter;
                text.rectTransform.sizeDelta = new Vector2(380f, 48f);
                var generator = new TextGenerator();
                generator.Populate("H", text.GetGenerationSettings(text.rectTransform.rect.size));
                float inkMiddle = CapCentre.InkMiddle(CapCentre.LowestOf(generator.verts), UiFont.CapHeightEm(UiFont.Light), 32f);
                Assert.That(inkMiddle, Is.GreaterThan(2f), "the letters sit high in their line");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // The sizes the overlay uses, at the scales the canvas really takes: 1; two thirds (a 1280 window, where a frame is 32 pixels
        // and the first, fixed correction left the words a pixel low); 0.9 and 0.74 (where cutting the size down and rounding it
        // differ: 32 is drawn at 28 and 23); 1.78125 (full screen at 3420).
        static readonly float[] Scales = { 1f, 2f / 3f, 0.9f, 0.74f, 1.78125f };

        [Test]
        public void AFramedWord_HasItsInkInTheMiddleOfTheFrame([Values(26, 32)] int fontSize, [ValueSource(nameof(Scales))] float scale)
        {
            var root = new GameObject("canvas", typeof(RectTransform));
            try
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.scaleFactor = scale;
                var button = BeachSceneBuilder.MakeButton(root.transform, "B", Vector2.zero, fontSize);
                var label = button.GetComponentInChildren<Text>();
                Assert.That(label.pixelsPerUnit, Is.EqualTo(scale).Within(1e-4f), "the label draws at the canvas's scale");
                Assert.That(label.font, Is.SameAs(UiFont.Light));
                Assert.That(label.fontSize, Is.EqualTo(fontSize));
                Assert.That(label.alignment, Is.EqualTo(TextAnchor.MiddleCenter));
                var centre = label.GetComponent<CapCentre>();
                Assert.That(centre, Is.Not.Null);
                Assert.That(centre.CapHeightEm, Is.EqualTo(UiFont.CapHeightEm(label.font)));
                var frame = (RectTransform)button.transform;
                var box = label.rectTransform;
                Assert.That(box.sizeDelta, Is.EqualTo(frame.sizeDelta), "the label's box is the frame's size: its middle is the frame's, but for the shift");
                Assert.That(box.anchoredPosition, Is.EqualTo(Vector2.zero), "the builder bakes no shift: it depends on the scale");

                centre.Apply();
                float shiftPx = box.anchoredPosition.y * scale;
                Assert.That(shiftPx, Is.EqualTo(Mathf.Round(shiftPx)).Within(1e-3f), "a whole number of screen pixels");
                Assert.That(box.anchoredPosition.x, Is.EqualTo(0f));

                // The truth is the ink: where the label's own layout puts the quad (screen pixels), and which of its rows are lit in the
                // font's texture at the size it is really drawn.
                var generator = new TextGenerator();
                generator.Populate("H", label.GetGenerationSettings(box.rect.size));
                float lowest = CapCentre.LowestOf(generator.verts), highest = float.MinValue;
                foreach (var v in generator.verts) highest = Mathf.Max(highest, v.position.y);
                int drawn = (int)CapCentre.DrawnSize(fontSize, scale);
                var (first, last, height) = InkRows(label.font, drawn);
                Assert.That(height, Is.EqualTo(Mathf.RoundToInt(highest - lowest)), "the quad laid out is the glyph of " + drawn + " pixels: DrawnSize is the size Unity draws");
                Assert.That(first, Is.EqualTo((int)CapCentre.GlyphMarginPx), "the ink starts one row over the quad's bottom: the margin CapCentre counts on");
                float inkMiddle = lowest + shiftPx + (first + last + 1) * 0.5f;   // from the frame's middle
                Assert.That(inkMiddle, Is.EqualTo(0f).Within(0.76f), "the ink's middle from the frame's, in screen pixels (whole pixels and one soft row: three quarters of a pixel is the best there is); rows " + first + ".." + last + " of " + height);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void DrawnSize_IsCutDown_NotRounded()
        {
            Assert.That(CapCentre.DrawnSize(32, 0.9f), Is.EqualTo(28f), "28.8");
            Assert.That(CapCentre.DrawnSize(26, 2f / 3f), Is.EqualTo(17f), "17.33");
            Assert.That(CapCentre.DrawnSize(32, 1.78125f), Is.EqualTo(57f), "57 exactly: not 56 by a float's breadth");
            Assert.That(CapCentre.DrawnSize(32, 1f), Is.EqualTo(32f));
            Assert.That(CapCentre.DrawnSize(32, 0f), Is.EqualTo(32f));
            Assert.That(CapCentre.DrawnSize(32, float.NaN), Is.EqualTo(32f));
        }

        [Test]
        public void Tick_MeasuresOnlyWhenTheScaleOrTheTypeChanges()
        {
            var root = new GameObject("canvas", typeof(RectTransform));
            try
            {
                var canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.scaleFactor = 1f;
                var button = BeachSceneBuilder.MakeButton(root.transform, "B", Vector2.zero, 32);
                var label = button.GetComponentInChildren<Text>();
                var centre = label.GetComponent<CapCentre>();
                Assert.That(centre.Tick(), Is.True, "the first time");
                float atOne = label.rectTransform.anchoredPosition.y;
                Assert.That(atOne, Is.LessThan(0f), "this typeface sits high: the label goes down");
                Assert.That(centre.Tick(), Is.False, "nothing changed, and moving the label is not a change");
                Assert.That(centre.Tick(), Is.False);

                canvas.scaleFactor = 2f / 3f;
                Assert.That(centre.Tick(), Is.True, "the window was resized");
                float atTwoThirds = label.rectTransform.anchoredPosition.y;
                Assert.That(atTwoThirds * (2f / 3f), Is.EqualTo(Mathf.Round(atTwoThirds * (2f / 3f))).Within(1e-3f), "whole pixels of the new scale");
                Assert.That(centre.Tick(), Is.False);

                label.fontSize = 26;
                Assert.That(centre.Tick(), Is.True, "the type changed");
                Assert.That(centre.Tick(), Is.False);
                label.rectTransform.sizeDelta = new Vector2(380f, 60f);
                Assert.That(centre.Tick(), Is.True, "the box changed");
                Assert.That(centre.Tick(), Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void Apply_FollowsTheType_AndIsStable()
        {
            var go = new GameObject("label", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                text.font = UiFont.Light; text.fontSize = 32; text.alignment = TextAnchor.MiddleCenter;
                text.rectTransform.sizeDelta = new Vector2(380f, 48f);
                var centre = go.AddComponent<CapCentre>();
                centre.Apply();
                float at32 = text.rectTransform.anchoredPosition.y;
                centre.Apply();
                Assert.That(text.rectTransform.anchoredPosition.y, Is.EqualTo(at32), "measuring does not depend on where the label already is");
                text.fontSize = 64;
                centre.Apply();
                Assert.That(Mathf.Abs(text.rectTransform.anchoredPosition.y), Is.GreaterThan(Mathf.Abs(at32)), "twice the size, further off the middle");
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = 32;
                centre.Apply();
                Assert.That(Mathf.Abs(text.rectTransform.anchoredPosition.y), Is.LessThan(Mathf.Abs(at32)), "the built-in font sits nearer its middle: the shift is the font's, not a constant");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void WithoutAFont_NothingMoves_NothingThrows()
        {
            var go = new GameObject("label", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                text.font = null;
                var centre = go.AddComponent<CapCentre>();
                Assert.DoesNotThrow(() => centre.Apply());
                Assert.That(text.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
