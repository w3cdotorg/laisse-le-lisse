using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class FlickLogicTests
    {
        const float Dt = 1f / 60f;

        // A flick logic that has seen the button up (as the adapter's every idle frame does): a press can begin.
        static FlickLogic Fresh()
        {
            var f = new FlickLogic();
            Assert.That(f.Step(Vector2.zero, false, Dt, out _), Is.False);
            return f;
        }

        static void Hold(FlickLogic f, int frames, float dx, float dy = 0f)
        {
            for (int i = 0; i < frames; i++) Assert.That(f.Step(new Vector2(dx, dy), true, Dt, out _), Is.False, "no flick while the button is down");
        }

        // The release frame carries its own delta: the mouse moved during that frame too.
        static bool Release(FlickLogic f, float dx, float dy, out Vector2 v) => f.Step(new Vector2(dx, dy), false, Dt, out v);

        [Test]
        public void AFastOneWaySweep_ReleasedMoving_IsAFlick()
        {
            var f = Fresh();
            Hold(f, 10, 60f);
            Assert.That(Release(f, 60f, 0f, out var v), Is.True);
            Assert.That(v.x, Is.EqualTo(3600f).Within(1f));
            Assert.That(v.y, Is.EqualTo(0f).Within(1f));
        }

        [Test]
        public void ASweepReleasedAtRest_IsNot()
        {
            var f = Fresh();
            Hold(f, 10, 60f);
            Hold(f, 5, 0f);
            Assert.That(Release(f, 0f, 0f, out _), Is.False);
        }

        [Test]
        public void ASlowSweep_IsNot()
        {
            var f = Fresh();
            Hold(f, 30, 10f);   // 600 px/s, 300 px travelled
            Assert.That(Release(f, 10f, 0f, out _), Is.False);
        }

        [Test]
        public void AShortSweep_IsNot()
        {
            var f = Fresh();
            Hold(f, 1, 60f);
            Assert.That(Release(f, 60f, 0f, out _), Is.False, "120 px travelled, fast, but short");
        }

        [Test]
        public void AReversal_MakesItAPolish()
        {
            // The return stroke is shorter than the first, and the last frames go the sweep's way again fast:
            // travel (500 px), speed, slope and sign all pass. Only the reversal check rejects it.
            var f = Fresh();
            Hold(f, 7, 50f);            // right 300 px (the press frame's own delta counts for nothing)
            Hold(f, 2, -50f);           // back 100 px
            Hold(f, 4, 60f);            // and right again
            Assert.That(Release(f, 60f, 0f, out _), Is.False);
        }

        [Test]
        public void AClickDuringAFastMove_IsNot()
        {
            var f = Fresh();
            Hold(f, 1, 120f);
            Assert.That(Release(f, 120f, 0f, out _), Is.False, "two frames of 120 px: a click, the motion was there before it");
            f = Fresh();
            Hold(f, 2, 90f);
            Assert.That(Release(f, 90f, 0f, out _), Is.False, "three frames of 90 px: 0.033 s pressed");
        }

        [Test]
        public void ThePressFrameDelta_CountsForNothing()
        {
            var f = Fresh();
            Assert.That(f.Step(new Vector2(5000f, 0f), true, Dt, out _), Is.False);   // the press frame: motion from before the click
            Hold(f, 3, 60f);
            Assert.That(Release(f, 60f, 0f, out var v), Is.True);
            Assert.That(v.x, Is.EqualTo(3600f).Within(1f), "the window held only the sweep's own frames");
        }

        [Test]
        public void AButtonAlreadyDownAfterAReset_ArmsNothing()
        {
            var f = Fresh();
            f.Reset();
            Hold(f, 10, 60f);
            Assert.That(Release(f, 60f, 0f, out _), Is.False, "the button was never seen up: no press began");
            Hold(f, 10, 60f);
            Assert.That(Release(f, 60f, 0f, out var v), Is.True, "the next press is a press");
            Assert.That(v.x, Is.EqualTo(3600f).Within(1f));
            var g = new FlickLogic();   // and at start: down from the first step
            Hold(g, 10, 60f);
            Assert.That(Release(g, 60f, 0f, out _), Is.False);
        }

        [Test]
        public void ASmallBackswing_DoesNotCancelTheThrow()
        {
            var f = Fresh();
            Hold(f, 1, -25f);           // 25 px back
            Hold(f, 4, 60f);            // then the fast sweep the other way
            Assert.That(Release(f, 60f, 0f, out var v), Is.True);
            Assert.That(v.x, Is.EqualTo(3600f).Within(1f), "in the sweep's direction");
        }

        [Test]
        public void APolishStroke_OneWayThenALittleBack_IsNot()
        {
            var f = Fresh();
            Hold(f, 5, 50f);            // right 200 px
            Hold(f, 2, -50f);           // 100 px back
            Hold(f, 4, 60f);            // right again, fast: net travel 340
            Assert.That(Release(f, 60f, 0f, out _), Is.False);
        }

        [Test]
        public void AYankAtTheEnd_IsNot()
        {
            var f = Fresh();
            Hold(f, 11, 100f);          // 1000 px sideways
            Hold(f, 3, 0f, -100f);
            Assert.That(Release(f, 0f, -100f, out _), Is.False, "400 px down in 4 frames: the whole sweep is flat, the end is a yank");
        }

        [Test]
        public void TheSlope_OfTheWindow_Counts()
        {
            Vector2 Sweep(float degrees)
            {
                var f = Fresh();
                var d = new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), -Mathf.Sin(degrees * Mathf.Deg2Rad)) * 60f;
                Hold(f, 10, d.x, d.y);
                return Release(f, d.x, d.y, out var v) ? v : Vector2.zero;
            }
            Assert.That(Sweep(30f), Is.EqualTo(Vector2.zero), "30 degrees down: a lick");
            Assert.That(Sweep(20f).x, Is.GreaterThan(1800f), "20 degrees down: a throw");
        }

        [Test]
        public void AReversal_EvenAtTheEndOfALongSweep_MakesItAPolish()
        {
            var f = Fresh();
            Hold(f, 8, 60f);            // right 480
            Hold(f, 1, -30f);           // a 30 px turn back
            Assert.That(Release(f, 60f, 0f, out _), Is.False, "a polish stroke, never a throw");
        }

        [Test]
        public void AJitterOfAFewPixels_IsNotAReversal()
        {
            var f = Fresh();
            Hold(f, 4, 60f);
            Hold(f, 1, -8f);
            Hold(f, 4, 60f);
            Assert.That(Release(f, 60f, 0f, out _), Is.True);
        }

        [Test]
        public void APullDown_IsNot()
        {
            var f = Fresh();
            Hold(f, 10, 40f, -40f);
            Assert.That(Release(f, 40f, -40f, out _), Is.False, "a pull down is a lick");
        }

        [Test]
        public void ALongPress_IsNot()
        {
            var f = Fresh();
            Hold(f, 48, 60f);           // 0.8 s
            Assert.That(Release(f, 60f, 0f, out _), Is.False);
        }

        [Test]
        public void NoButton_IsNeverAFlick()
        {
            var f = Fresh();
            for (int i = 0; i < 30; i++) Assert.That(f.Step(new Vector2(200f, 0f), false, Dt, out _), Is.False);
            Assert.That(f.LastReleaseSpeedPx, Is.EqualTo(0f));
        }

        [Test]
        public void ToTheLeft_Works_AndCarriesItsSign()
        {
            var f = Fresh();
            Hold(f, 10, -60f);
            Assert.That(Release(f, -60f, 0f, out var v), Is.True);
            Assert.That(v.x, Is.EqualTo(-3600f).Within(1f));
        }

        [Test]
        public void AfterAFlick_TheNextPressStartsClean()
        {
            var f = Fresh();
            Hold(f, 10, 60f);
            Assert.That(Release(f, 60f, 0f, out _), Is.True);
            Hold(f, 1, 60f);            // 120 px: short, if the first sweep's travel were remembered it would pass
            Assert.That(Release(f, 60f, 0f, out _), Is.False);
            Hold(f, 10, -60f);          // and one the other way, no reversal carried over
            Assert.That(Release(f, -60f, 0f, out var v), Is.True);
            Assert.That(v.x, Is.LessThan(0f));
        }

        [Test]
        public void LastReleaseSpeed_IsKeptForTheReadout()
        {
            var f = Fresh();
            Hold(f, 10, 20f);           // 1200 px/s: not a flick
            Assert.That(Release(f, 20f, 0f, out _), Is.False);
            Assert.That(f.LastReleaseSpeedPx, Is.EqualTo(1200f).Within(1f));
            Hold(f, 10, 60f);
            Assert.That(Release(f, 60f, 0f, out _), Is.True);
            Assert.That(f.LastReleaseSpeedPx, Is.EqualTo(3600f).Within(1f));
        }

        [Test]
        public void TheWindow_IsTheLastEightyMilliseconds()
        {
            var f = Fresh();
            Hold(f, 20, 100f);          // a fast start...
            Hold(f, 5, 0f);             // ...then four and a half frames at rest before the release
            Release(f, 0f, 0f, out _);
            Assert.That(f.LastReleaseSpeedPx, Is.EqualTo(0f).Within(1f), "the fast start is older than the window");
        }

        [Test]
        public void Strength01_RunsFromTheThresholdToFull()
        {
            Assert.That(FlickLogic.Strength01(1800f, 1800f, 6000f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(FlickLogic.Strength01(3900f, 1800f, 6000f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(FlickLogic.Strength01(6000f, 1800f, 6000f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(FlickLogic.Strength01(100f, 1800f, 6000f), Is.EqualTo(0f));
            Assert.That(FlickLogic.Strength01(9000f, 1800f, 6000f), Is.EqualTo(1f));
        }

        [Test]
        public void Reset_ForgetsThePress()
        {
            var f = Fresh();
            Hold(f, 10, 60f);
            f.Reset();
            Assert.That(Release(f, 60f, 0f, out _), Is.False);
        }

        [Test]
        public void TheDefaults_AreThePlans()
        {
            var f = Fresh();
            Assert.That(f.MinSpeedPx, Is.EqualTo(1800f));
            Assert.That(f.FullSpeedPx, Is.EqualTo(6000f));
            Assert.That(f.MinTravelPx, Is.EqualTo(180f));
            Assert.That(f.MaxPressSeconds, Is.EqualTo(0.7f));
            Assert.That(f.WindowSeconds, Is.EqualTo(0.08f));
            Assert.That(f.MaxSlope, Is.EqualTo(0.5f));
            Assert.That(f.ReversalPx, Is.EqualTo(20f));
            Assert.That(f.ReversalAfterPx, Is.EqualTo(90f));
            Assert.That(f.MinPressSeconds, Is.EqualTo(0.05f));
        }

        // HoldGestures adapter: Feed is Update without the Input System.
        static HoldGestures MakeHold(out GameObject go, System.Action<Vector2> onFlick)
        {
            go = new GameObject("flick-test");
            var h = go.AddComponent<HoldGestures>();
            h.Enabled = true;
            h.Flicked += onFlick;
            h.Feed(false, false, Vector2.zero, Vector2.zero, Dt);   // one idle frame: the button seen up
            return h;
        }

        static void Press(HoldGestures h, int frames, Vector2 d, bool first)
        {
            for (int i = 0; i < frames; i++) h.Feed(first && i == 0, true, Vector2.zero, d, Dt);
        }

        [Test]
        public void HoldGestures_RaisesFlicked_ForAFlick()
        {
            Vector2? got = null;
            var h = MakeHold(out var go, v => got = v);
            try
            {
                Press(h, 10, new Vector2(60f, 0f), true);
                h.Feed(false, false, Vector2.zero, new Vector2(60f, 0f), Dt);
                Assert.That(got.HasValue, Is.True);
                Assert.That(got.Value.x, Is.EqualTo(3600f).Within(1f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void HoldGestures_NoFlicked_AfterALick()
        {
            int n = 0;
            var h = MakeHold(out var go, v => n++);
            try
            {
                Press(h, 4, new Vector2(0f, -40f), true);   // 120 px pulled from the press's own frame: a lick
                Assert.That(h.Current, Is.EqualTo(GestureLogic.Gesture.Lick));
                Press(h, 10, new Vector2(60f, -10f), false);
                h.Feed(false, false, Vector2.zero, new Vector2(60f, 0f), Dt);
                Assert.That(n, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void HoldGestures_NotEnabled_FeedsNothing()
        {
            int n = 0;
            var h = MakeHold(out var go, v => n++);
            try
            {
                h.Enabled = false;
                Press(h, 10, new Vector2(60f, 0f), true);
                h.Feed(false, false, Vector2.zero, new Vector2(60f, 0f), Dt);
                Assert.That(n, Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
