using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse.Tests
{
    public class CameraBuilderTests
    {
        [Test]
        public void TheCamera_RejectsItsHistoryWhereThingsMoveFast()
        {
            GameObject go = null;
            try
            {
                go = LaisseLeLisse.Editor.EnvironmentBuilder.AddCamera();
                var hd = go.GetComponent<HDAdditionalCameraData>();
                Assert.That(hd.antialiasing, Is.EqualTo(HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing));
                Assert.That(hd.TAAQuality, Is.EqualTo(HDAdditionalCameraData.TAAQualityLevel.High), "anti-ringing and the blend factor only exist at High");
                Assert.That(hd.taaMotionVectorRejection, Is.EqualTo(1f), "no trail behind the arm (by eye, 2026-11-16)");
                Assert.That(hd.taaAntiHistoryRinging, Is.True);
                Assert.That(hd.taaBaseBlendFactor, Is.EqualTo(0.8f).Within(1e-4f));
            }
            finally { if (go != null) Object.DestroyImmediate(go); }
        }
    }
}
