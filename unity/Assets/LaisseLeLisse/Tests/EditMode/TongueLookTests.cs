using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class TongueLookTests
    {
        [Test]
        public void EveryPropertyItWrites_ExistsOnTheLitShader()
        {
            var shader = Shader.Find("HDRP/Lit");
            Assert.That(shader, Is.Not.Null);
            var m = new Material(shader);
            try { foreach (var p in TongueLook.Properties) Assert.That(m.HasProperty(p), Is.True, p); }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Write_PutsTheLookOnAMaterial_WhateverItHeld()
        {
            var m = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                m.SetColor("_BaseColor", Color.black); m.SetFloat("_CoatMask", 0f); m.SetFloat("_SmoothnessRemapMax", 0.1f);
                TongueLook.Write(m);
                Assert.That(m.GetColor("_BaseColor"), Is.EqualTo(TongueLook.Tint));
                Assert.That(m.GetFloat("_CoatMask"), Is.EqualTo(TongueLook.Coat));
                Assert.That(m.GetFloat("_SmoothnessRemapMin"), Is.EqualTo(TongueLook.SmoothnessMin));
                Assert.That(m.GetFloat("_SmoothnessRemapMax"), Is.EqualTo(TongueLook.SmoothnessMax));
                Assert.That(m.GetFloat("_Metallic"), Is.EqualTo(0f));
            }
            finally { Object.DestroyImmediate(m); }
            Assert.DoesNotThrow(() => TongueLook.Write(null));
        }

        [Test]
        public void TheLook_IsASkins_NotAMirrors_NorChalk()
        {
            Assert.That(TongueLook.SmoothnessMax, Is.InRange(0.8f, 0.97f), "wet, not chrome");
            Assert.That(TongueLook.SmoothnessMin, Is.InRange(0.15f, 0.5f), "the pile is matt, not dry");
            Assert.That(TongueLook.Coat, Is.InRange(0.2f, 1f));
        }
    }
}
