using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class RestFrameTests
    {
        // The game's rest pose, measured 2026-11-10: camera at (0, 0.9, 0), 18.97 degrees down, vertical fov 50.
        static RestFrame Game(float aspect = 1.6f) => new RestFrame(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(18.97f, 0f, 0f), 50f, aspect);

        [Test]
        public void Contains_AGroundPointInView() => Assert.That(Game().Contains(new Vector3(0f, 0f, 1.2f), 0.06f), Is.True);

        [Test]
        public void Contains_NotBelowTheFrame() => Assert.That(Game().Contains(new Vector3(0f, 0f, 0.6f), 0.06f), Is.False);

        [Test]
        public void Contains_NotOffTheSide() => Assert.That(Game().Contains(new Vector3(1.4f, 0f, 1.0f), 0.06f), Is.False);

        [Test]
        public void Contains_NotBehindTheCamera()
        {
            Assert.That(Game().Contains(new Vector3(0f, 0.9f, -1f), 0.06f), Is.False);
            Assert.That(Game().Viewport(new Vector3(0f, 0.9f, -1f)), Is.EqualTo(new Vector2(-1f, -1f)));
        }

        [Test]
        public void Of_ACamera_AgreesWithWorldToViewportPoint()
        {
            var go = new GameObject("Cam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.transform.SetPositionAndRotation(new Vector3(0.1f, 0.9f, 0.05f), Quaternion.Euler(18.97f, 4f, 0f));
                cam.fieldOfView = 50f; cam.aspect = 1.7f;
                var frame = RestFrame.Of(cam);
                var points = new[] { new Vector3(0f, 0f, 1.2f), new Vector3(0.4f, 0f, 1.0f), new Vector3(-0.5f, 0.02f, 0.9f), new Vector3(0.2f, 0.3f, 1.5f), new Vector3(-0.1f, 0f, 0.8f) };
                foreach (var p in points)
                {
                    var expected = cam.WorldToViewportPoint(p); var got = frame.Viewport(p);
                    Assert.That(got.x, Is.EqualTo(expected.x).Within(1e-3f), p.ToString());
                    Assert.That(got.y, Is.EqualTo(expected.y).Within(1e-3f), p.ToString());
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
