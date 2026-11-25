using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace LaisseLeLisse.Tests
{
    public class SkipReadoutBuilderTests
    {
        [Test]
        public void TheSkipLine_HasItsOwnCanvas_AGroupAtZero_AndALabelBottomCentre()
        {
            SkipReadout readout = null;
            try
            {
                readout = LaisseLeLisse.Editor.BeachSceneBuilder.BuildSkipReadout();
                var go = readout.gameObject;
                Assert.That(go.name, Is.EqualTo("SkipLine"));
                var canvas = go.GetComponent<Canvas>();
                Assert.That(canvas, Is.Not.Null, "its own canvas: the hints' group is faded by Hints");
                Assert.That(canvas.renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
                var scaler = go.GetComponent<CanvasScaler>();
                Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
                Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1920f, 1080f)));
                Assert.That(readout.Group, Is.Not.Null);
                Assert.That(readout.Group.gameObject, Is.SameAs(go));
                Assert.That(readout.Group.alpha, Is.EqualTo(0f));
                Assert.That(readout.Group.interactable, Is.False);
                Assert.That(readout.Group.blocksRaycasts, Is.False);
                Assert.That(readout.Label, Is.Not.Null);
                var rt = (RectTransform)readout.Label.transform;
                Assert.That(rt.anchorMin, Is.EqualTo(new Vector2(0.5f, 0f)));
                Assert.That(rt.anchorMax, Is.EqualTo(new Vector2(0.5f, 0f)));
                Assert.That(rt.anchoredPosition, Is.EqualTo(new Vector2(0f, 50f)));
                Assert.That(rt.sizeDelta, Is.EqualTo(new Vector2(900f, 60f)));
                Assert.That(readout.Label.alignment, Is.EqualTo(TextAnchor.LowerCenter));
                Assert.That(readout.Label.text, Is.EqualTo(""));
                Assert.That(readout.Shown, Is.EqualTo(0));
            }
            finally { if (readout != null) Object.DestroyImmediate(readout.gameObject); }
        }
    }
}
