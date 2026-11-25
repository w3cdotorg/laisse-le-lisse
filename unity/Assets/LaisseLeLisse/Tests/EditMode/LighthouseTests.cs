using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class LighthouseTests
    {
        [Test]
        public void Brightness_PeaksOncePerPeriod()
        {
            Assert.That(LighthouseLaw.Brightness(0f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(LighthouseLaw.Brightness(5f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(LighthouseLaw.Brightness(10f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(LighthouseLaw.Brightness(2.5f), Is.EqualTo(LighthouseLaw.Loom).Within(1e-6f));
        }

        [Test]
        public void Brightness_FlashIsAsWideAsItSays()
        {
            var half = LighthouseLaw.FlashSeconds * 0.5f;
            Assert.That(LighthouseLaw.Brightness(half), Is.EqualTo(LighthouseLaw.Loom).Within(1e-4f), "the edge of the flash is back at the loom");
            Assert.That(LighthouseLaw.Brightness(half + 0.01f), Is.EqualTo(LighthouseLaw.Loom).Within(1e-6f));
            Assert.That(LighthouseLaw.Brightness(half - 0.05f), Is.GreaterThan(LighthouseLaw.Loom + 0.001f), "inside the flash");
            Assert.That(LighthouseLaw.Brightness(-0.1f), Is.EqualTo(LighthouseLaw.Brightness(0.1f)).Within(1e-5f), "symmetric about the peak");
            Assert.That(LighthouseLaw.Brightness(5f - 0.1f), Is.EqualTo(LighthouseLaw.Brightness(0.1f)).Within(1e-4f));
            Assert.That(LighthouseLaw.Brightness(LighthouseLaw.FlashSeconds * 0.25f), Is.EqualTo(LighthouseLaw.Loom + (1f - LighthouseLaw.Loom) * 0.5f).Within(1e-4f), "half way up at a quarter of the width");
        }

        [Test]
        public void Brightness_NeverLeavesZeroToOne()
        {
            for (var t = -50f; t < 50f; t += 0.0317f)
                Assert.That(LighthouseLaw.Brightness(t), Is.InRange(LighthouseLaw.Loom - 1e-5f, 1f + 1e-5f));
            Assert.That(LighthouseLaw.Brightness(1e7f + 2.5f), Is.InRange(0f, 1f));
            Assert.That(LighthouseLaw.Brightness(-1e7f), Is.InRange(0f, 1f));
        }

        static Lighthouse Make(out GameObject go, out Material material, bool withRenderer = true)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            material = new Material(Shader.Find("HDRP/Unlit"));
            var lamp = go.GetComponent<Renderer>(); lamp.sharedMaterial = material;
            var l = go.AddComponent<Lighthouse>();
            l.Lamp = withRenderer ? lamp : null;
            l.Ensure();
            return l;
        }

        [Test]
        public void Tick_DarkLamp_HidesTheRenderer()
        {
            var l = Make(out var go, out var m);
            try
            {
                l.Lit01 = 0f; l.Tick(0f);
                Assert.That(l.Lamp.enabled, Is.False);
                l.Lit01 = 0.5f; l.Tick(0f);
                Assert.That(l.Lamp.enabled, Is.True);
                l.Lit01 = 0f; l.Tick(0f);
                Assert.That(l.Lamp.enabled, Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(m); }
        }

        [Test]
        public void Tick_WritesThroughABlock_NotTheMaterial()
        {
            var l = Make(out var go, out var m);
            try
            {
                var before = m.GetColor("_EmissiveColor");
                l.Lit01 = 0.5f; l.Tick(0f);
                Assert.That(m.GetColor("_EmissiveColor"), Is.EqualTo(before), "the shared material is untouched");
                var block = new MaterialPropertyBlock();
                l.Lamp.GetPropertyBlock(block);
                var c = block.GetColor("_EmissiveColor");
                var k = l.PeakNits * 0.5f * 1f;
                Assert.That(c.r, Is.EqualTo(l.Colour.r * k).Within(1f));
                Assert.That(c.g, Is.EqualTo(l.Colour.g * k).Within(1f));
                Assert.That(c.b, Is.EqualTo(l.Colour.b * k).Within(1f));
                Assert.That(c.a, Is.EqualTo(1f));
                l.Tick(2.5f);
                l.Lamp.GetPropertyBlock(block);
                Assert.That(block.GetColor("_EmissiveColor").r, Is.EqualTo(l.Colour.r * l.PeakNits * 0.5f * LighthouseLaw.Loom).Within(1f), "between flashes");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(m); }
        }

        [Test]
        public void Tick_WithoutARenderer_IsHarmless()
        {
            var l = Make(out var go, out var m, withRenderer: false);
            try { Assert.DoesNotThrow(() => { l.Lit01 = 1f; l.Tick(1f); }); }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(m); }
        }
    }
}
