using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class MotionVectorsTests
    {
        // 2026-11-06: the hand left a trail when it moved. HDRP's material validation disables the MotionVectors pass
        // on opaque materials, so TAA saw no motion on the hand and blended it with the previous frames.

        [Test]
        public void Pass_SurvivesHdrpValidation()
        {
            var m = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m);
                Assert.That(m.GetShaderPassEnabled(WritesMotionVectors.PassName), Is.False, "HDRP's default, the cause of the trail");
                WritesMotionVectors.Enable(m);
                Assert.That(m.GetShaderPassEnabled(WritesMotionVectors.PassName), Is.True);
            }
            finally { Object.DestroyImmediate(m); }
        }

        [Test]
        public void Component_GivesTheRendererItsOwnMaterialsWithThePass()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var shared = new Material(Shader.Find("HDRP/Lit"));
            UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(shared);
            try
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = shared;
                go.AddComponent<WritesMotionVectors>().Apply();
                Assert.That(r.sharedMaterial, Is.Not.SameAs(shared), "a vendor asset is never edited");
                Assert.That(shared.GetShaderPassEnabled(WritesMotionVectors.PassName), Is.False);
                Assert.That(r.sharedMaterial.GetShaderPassEnabled(WritesMotionVectors.PassName), Is.True);
                Assert.That(r.motionVectorGenerationMode, Is.EqualTo(MotionVectorGenerationMode.Object));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(shared); }
        }

        [Test]
        public void WritesMotionVectors_DestroysItsClones()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var shared = new Material(Shader.Find("HDRP/Lit"));
            try
            {
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = shared;
                var component = go.AddComponent<WritesMotionVectors>();
                component.Apply();
                var clone = r.sharedMaterial;
                Assert.That(clone, Is.Not.SameAs(shared));
                // Edit mode runs no OnDestroy for plain MonoBehaviours, so the test calls it as the player's destroy would.
                typeof(WritesMotionVectors).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(component, null);
                Assert.That(clone == null, Is.True, "the clone made for the renderer is destroyed with the component");
                Assert.That(r.sharedMaterial, Is.SameAs(shared), "the renderer has its original shared material back");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(shared); }
        }

        [Test]
        public void Pebble_MaterialWritesMotionVectors()
        {
            var go = new GameObject("View");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var view = go.AddComponent<FoundView>();
                view.Materials = go.AddComponent<FoundMaterials>(); view.Materials.Stone = template; view.Materials.Reveal = template; view.Materials.Glass = template; view.TextureSize = 64;
                view.Show(new FoundKey(3, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
                Assert.That(view.Material.GetShaderPassEnabled(WritesMotionVectors.PassName), Is.True, "the held pebble moves with the hand");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }
    }
}
