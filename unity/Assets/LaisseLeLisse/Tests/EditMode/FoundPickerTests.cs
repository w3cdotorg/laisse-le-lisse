using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FoundPickerTests
    {
        [Test]
        public void Hovered_GlowFollowsGlowScale_WithoutLeavingThePebble()
        {
            var go = new GameObject("picker");
            var viewGo = new GameObject("View");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var view = viewGo.AddComponent<FoundView>();
                view.Materials = viewGo.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template;
                view.TextureSize = 64;
                view.Show(new FoundKey(3, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
                var p = go.AddComponent<FoundPicker>();
                Assert.That(p.GlowScale, Is.EqualTo(1f));
                p.SetHovered(view);
                float full = p.Glow.r * p.GlowIntensity;
                Assert.That(view.Material.GetColor("_EmissiveColor").r, Is.EqualTo(full).Within(1e-3f));
                p.GlowScale = 0.25f;
                p.RefreshGlow();
                Assert.That(view.Material.GetColor("_EmissiveColor").r, Is.EqualTo(full * 0.25f).Within(1e-3f));
                p.RefreshGlow();
                Assert.That(view.Material.GetColor("_EmissiveColor").r, Is.EqualTo(full * 0.25f).Within(1e-3f));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(viewGo); Object.DestroyImmediate(template); }
        }
    }
}
