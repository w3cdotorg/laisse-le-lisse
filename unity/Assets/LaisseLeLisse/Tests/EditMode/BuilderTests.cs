using NUnit.Framework;
using LaisseLeLisse.Editor;

namespace LaisseLeLisse.Tests
{
    public class BuilderTests
    {
        const string AssetPath = "Assets/Settings/HDRPDefaultResources/HDRenderPipelineAsset.asset";

        [Test]
        public void TrialArgs_GivesOnlyLines540()
        {
            // Plan 26b: the diagnostic overlay is no longer on by default (it hid the top of the picture while one plays); -diag is asked for when measuring.
            Assert.That(LaisseLeLisse.LaunchArgs.Tokens(Builder.TrialArgs, "C:\\x"), Is.EqualTo(new[] { "-lines", "540" }));
        }

        [Test]
        public void WindowsOutputPaths_DifferEndInExeAndAreNotMacPaths()
        {
            Assert.That(Builder.WindowsD3D11OutputPath, Is.Not.EqualTo(Builder.WindowsVulkanOutputPath));
            Assert.That(Builder.WindowsD3D11OutputPath, Does.EndWith(".exe"));
            Assert.That(Builder.WindowsVulkanOutputPath, Does.EndWith(".exe"));
            foreach (var mac in new[] { Builder.OutputPath, Builder.NoDisplayLinkOutputPath, Builder.StpOutputPath })
            {
                Assert.That(Builder.WindowsD3D11OutputPath, Is.Not.EqualTo(mac));
                Assert.That(Builder.WindowsVulkanOutputPath, Is.Not.EqualTo(mac));
            }
        }

        [Test]
        public void StpStateProblem_CleanAsset_IsNull()
        {
            Assert.That(Builder.StpStateProblem(false, new string[0], AssetPath), Is.Null);
        }

        [Test]
        public void StpStateProblem_DynamicResolutionOn_NamesItAndTheRecovery()
        {
            var m = Builder.StpStateProblem(true, new string[0], AssetPath);
            Assert.That(m, Is.Not.Null);
            StringAssert.Contains("dynamic resolution", m);
            StringAssert.Contains("git checkout", m);
            StringAssert.Contains(AssetPath, m);
        }

        [Test]
        public void StpStateProblem_StpListed_NamesIt()
        {
            var m = Builder.StpStateProblem(false, new[] { "STP" }, AssetPath);
            Assert.That(m, Is.Not.Null);
            StringAssert.Contains("STP", m);
        }

        [Test]
        public void StpStateProblem_AnotherUpscalerAlone_IsNotSTP()
        {
            Assert.That(Builder.StpStateProblem(false, new[] { "FSR2" }, AssetPath), Is.Null);
        }

        [Test]
        public void ShoreFilm_HasAnAdditiveGlowChild_SharingItsMesh()
        {
            ShoreFilmView view = null;
            try
            {
                view = LaisseLeLisse.Editor.BeachSceneBuilder.AddShoreFilm();
                var glow = view.transform.Find("ShoreGlow");
                Assert.That(glow, Is.Not.Null);
                Assert.That(glow.localPosition, Is.EqualTo(new UnityEngine.Vector3(0f, 0.002f, 0f)));
                var r = glow.GetComponent<UnityEngine.MeshRenderer>();
                Assert.That(view.GlowRenderer, Is.SameAs(r));
                Assert.That(r.enabled, Is.False, "off until the night turns it on");
                Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
                Assert.That(glow.GetComponent<UnityEngine.MeshFilter>().sharedMesh, Is.Null, "no mesh at build time");
                var m = r.sharedMaterial;
                Assert.That(m.shader.name, Is.EqualTo("HDRP/Unlit"));
                Assert.That(m.GetFloat("_BlendMode"), Is.EqualTo(1f), "additive");
                Assert.That(m.GetFloat("_SurfaceType"), Is.EqualTo(1f), "transparent");
                Assert.That(m.GetColor("_UnlitColor"), Is.EqualTo(UnityEngine.Color.black));
                Assert.That(m.GetFloat("_EmissiveExposureWeight"), Is.EqualTo(1f));
                Assert.That(m.GetTexture("_EmissiveColorMap"), Is.Not.Null, "a placeholder keeps the keyword in builds");
                view.Ensure();
                Assert.That(glow.GetComponent<UnityEngine.MeshFilter>().sharedMesh, Is.SameAs(view.GetComponent<UnityEngine.MeshFilter>().sharedMesh));
            }
            finally
            {
                if (view != null)
                {
                    view.GetType().GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                    UnityEngine.Object.DestroyImmediate(view.gameObject);
                }
            }
        }
    }
}
