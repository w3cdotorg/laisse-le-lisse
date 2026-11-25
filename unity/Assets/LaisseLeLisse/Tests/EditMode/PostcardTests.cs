using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PostcardTests
    {
        static void Open(BeachSession s)
        {
            for (int i = 0; i < 400 && !s.Opening.Done; i++) s.Opening.Tick(0.05f, true);   // bounded
            Assert.That(s.Opening.Done, Is.True);
            s.Switch.OpeningDone = true;
        }

        [Test]
        public void Take_WhileBusy_False()
        {
            var go = new GameObject("postcard-test");
            try
            {
                var p = go.AddComponent<Postcard>();
                p.FolderOverride = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lll-postcard-never");
                Assert.That(p.Take(), Is.True);
                Assert.That(p.Busy, Is.True);
                Assert.That(p.Take(), Is.False, "a second P during a capture is ignored");
                Assert.That(p.LastPath, Is.Null, "nothing written yet");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Postcard_RefusedInTheBlack()
        {
            var go = new GameObject("postcard-session-test");
            try
            {
                var s = go.AddComponent<BeachSession>();
                var p = go.AddComponent<Postcard>();
                s.Postcard = p;
                s.PostcardPressed();
                Assert.That(p.Busy, Is.False, "the opening's black");
                Open(s);
                Assert.That(s.Switch.Request(Beach.CriqueAuMole, true), Is.True);
                Assert.That(s.Switch.CurrentPhase, Is.EqualTo(BeachSwitchLogic.Phase.FadingOut));
                s.PostcardPressed();
                Assert.That(p.Busy, Is.False, "a switch fading");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Postcard_TakenOnABeach()
        {
            var go = new GameObject("postcard-session-test2");
            try
            {
                var s = go.AddComponent<BeachSession>();
                var p = go.AddComponent<Postcard>();
                p.FolderOverride = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lll-postcard-never");
                s.Postcard = p;
                Open(s);
                s.PostcardPressed();
                Assert.That(p.Busy, Is.True, "a beach on screen: the capture starts");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Postcard_RestoresCanvasesWhenDestroyedMidCapture()
        {
            var root = new GameObject("canvas-root");
            var c1 = new GameObject("c1").AddComponent<Canvas>(); c1.transform.SetParent(root.transform);
            var c2 = new GameObject("c2").AddComponent<Canvas>(); c2.transform.SetParent(root.transform); c2.enabled = false;
            var go = new GameObject("postcard-canvases");
            try
            {
                var p = go.AddComponent<Postcard>();
                typeof(Postcard).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, null);
                Assert.That(p.Take(), Is.True);
                Assert.That(c1.enabled, Is.False, "hidden for the captured frame");
                typeof(Postcard).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(p, null);   // edit mode does not call it on a plain component
                Assert.That(c1.enabled, Is.True, "back as it was");
                Assert.That(c2.enabled, Is.False, "a canvas that was off stays off");
            }
            finally { if (go != null) Object.DestroyImmediate(go); Object.DestroyImmediate(root); }
        }
    }
}
