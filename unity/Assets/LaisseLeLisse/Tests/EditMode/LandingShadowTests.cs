using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22b, task 1: the landing shadow's pure law (fade, size) and the component (the quad lies flat at the point, the renderer is off at 0).
    public class LandingShadowTests
    {
        [Test]
        public void Step_FadesInAndOut_InFadeSeconds()
        {
            float a = LandingShadowLogic.Step(0f, true, LandingShadowLogic.FadeSeconds);
            Assert.That(a, Is.EqualTo(LandingShadowLogic.MaxAlpha).Within(1e-5f));
            a = LandingShadowLogic.Step(a, false, LandingShadowLogic.FadeSeconds);
            Assert.That(a, Is.EqualTo(0f).Within(1e-5f));
            float alpha = 0f;
            for (int i = 0; i < 40; i++)
            {
                alpha = LandingShadowLogic.Step(alpha, i % 13 < 7, 0.02f);
                Assert.That(alpha, Is.InRange(0f, LandingShadowLogic.MaxAlpha));
            }
            Assert.That(LandingShadowLogic.Step(0.1f, true, 10f), Is.EqualTo(LandingShadowLogic.MaxAlpha));
            Assert.That(LandingShadowLogic.Step(0.1f, false, 10f), Is.EqualTo(0f));
            Assert.That(LandingShadowLogic.Step(0.2f, true, 0f), Is.EqualTo(0.2f));
        }

        [Test]
        public void Size_FollowsTheThing_AndHasAFloor()
        {
            var s = LandingShadowLogic.Size(new Vector3(0.06f, 0.03f, 0.04f));
            Assert.That(s.x, Is.EqualTo(0.078f).Within(1e-4f));
            Assert.That(s.y, Is.EqualTo(0.052f).Within(1e-4f));
            var tiny = LandingShadowLogic.Size(new Vector3(0.005f, 0.005f, 0.005f));
            Assert.That(tiny.x, Is.EqualTo(LandingShadowLogic.MinSize)); Assert.That(tiny.y, Is.EqualTo(LandingShadowLogic.MinSize));
        }

        static (LandingShadow shadow, GameObject root) Make()
        {
            var root = new GameObject("shadow-test");
            var quad = new GameObject("Quad"); quad.transform.SetParent(root.transform, false);
            quad.AddComponent<MeshFilter>().sharedMesh = LandingShadow.FlatQuad();
            var renderer = quad.AddComponent<MeshRenderer>(); renderer.enabled = false;
            var shadow = root.AddComponent<LandingShadow>(); shadow.Quad = renderer;
            return (shadow, root);
        }

        static void Destroy(GameObject root)
        {
            Object.DestroyImmediate(root.GetComponentInChildren<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(root);
        }

        [Test]
        public void TheRenderer_IsOffAtZero_AndOnWhileShown()
        {
            var (shadow, root) = Make();
            try
            {
                shadow.Show(Vector3.zero, Quaternion.identity, Vector3.one * 0.05f);
                shadow.Tick(0.016f);
                Assert.That(shadow.Quad.enabled, Is.True);
                Assert.That(shadow.Shown, Is.True);
                shadow.Tick(LandingShadowLogic.FadeSeconds);
                shadow.Hide();
                Assert.That(shadow.Shown, Is.False);
                shadow.Tick(LandingShadowLogic.FadeSeconds * 0.5f);
                Assert.That(shadow.Quad.enabled, Is.True, "still fading");
                shadow.Tick(LandingShadowLogic.FadeSeconds * 0.5f + 0.1f);
                Assert.That(shadow.Quad.enabled, Is.False);
                Assert.That(shadow.Alpha, Is.EqualTo(0f));
            }
            finally { Destroy(root); }
        }

        [Test]
        public void Show_LaysTheQuadFlat_AtThePoint()
        {
            var (shadow, root) = Make();
            try
            {
                var size = new Vector3(0.06f, 0.03f, 0.04f);
                shadow.Show(new Vector3(0.3f, 0.12f, 1.1f), Quaternion.Euler(0f, 40f, 0f), size);
                var t = shadow.Quad.transform;
                Assert.That(t.position.x, Is.EqualTo(0.3f).Within(1e-5f));
                Assert.That(t.position.y, Is.EqualTo(0.12f + LandingShadowLogic.Lift).Within(1e-5f));
                Assert.That(t.position.z, Is.EqualTo(1.1f).Within(1e-5f));
                Assert.That(Vector3.Dot(t.up, Vector3.up), Is.EqualTo(1f).Within(1e-5f));
                Assert.That(t.eulerAngles.y, Is.EqualTo(40f).Within(1e-3f));
                var expected = LandingShadowLogic.Size(size);
                Assert.That(t.localScale.x, Is.EqualTo(expected.x).Within(1e-5f));
                Assert.That(t.localScale.z, Is.EqualTo(expected.y).Within(1e-5f));
            }
            finally { Destroy(root); }
        }

        [Test]
        public void TheFalloffMap_IsOpaqueAtTheCentre_AndClearAtTheRim()
        {
            var tex = LandingShadow.FalloffTexture();
            try
            {
                Assert.That(tex.width, Is.EqualTo(64));
                Assert.That(tex.GetPixel(32, 32).a, Is.GreaterThan(0.98f));
                Assert.That(tex.GetPixel(0, 0).a, Is.EqualTo(0f));
                Assert.That(tex.GetPixel(63, 32).a, Is.LessThan(0.05f));
            }
            finally { Object.DestroyImmediate(tex); }
        }
    }
}
