using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class HoldGesturesTests
    {
        const float Dt = 1f / 60f;

        static StrokeTracker Drive(StrokeTracker s, float seconds, System.Func<float, float> speedAt)
        {
            for (float t = 0f; t < seconds; t += Dt) s.Feed(speedAt(t) * Dt, Dt);
            return s;
        }

        [Test]
        public void Polish_CountsReversalsNotDistance()
        {
            var oneWay = Drive(new StrokeTracker(), 3f, t => 400f);
            Assert.That(oneWay.Work, Is.EqualTo(0f).Within(0.05f), "one long drag is not polishing");

            var backForth = Drive(new StrokeTracker(), 3f, t => ((int)(t / 0.3f)) % 2 == 0 ? 400f : -400f);
            Assert.That(backForth.Reversals, Is.GreaterThanOrEqualTo(8));
            Assert.That(backForth.Work, Is.EqualTo(2.7f).Within(0.35f));
        }

        [Test]
        public void Stroke_ThumbFollowsDirection()
        {
            var s = new StrokeTracker();
            Drive(s, 0.3f, t => 400f);
            Assert.That(s.Thumb, Is.GreaterThan(0.3f));
            Drive(s, 0.3f, t => -400f);
            Assert.That(s.Thumb, Is.LessThan(-0.3f));
        }

        [Test]
        public void Stroke_StopsAfterPause()
        {
            var s = Drive(new StrokeTracker(), 3f, t => ((int)(t / 0.3f)) % 2 == 0 ? 400f : -400f);
            float work = s.Work;
            Drive(s, 2f, t => 0f);
            Assert.That(s.Work, Is.EqualTo(work).Within(1e-4f));
            Drive(s, 3f, t => 400f);   // one direction after the pause: no new reversal, no work
            Assert.That(s.Work, Is.EqualTo(work).Within(0.05f));
        }

        static GestureLogic Pull(GestureLogic g, int frames, float dx, float dy, bool pressFirst = true, float fromY = 500f)
        {
            var pos = new Vector2(600f, fromY);
            for (int i = 0; i < frames; i++)
            {
                var d = new Vector2(dx, dy); pos += d;
                g.Step(pressFirst && i == 0, true, pos, d, Dt);
            }
            return g;
        }

        [Test]
        public void Lick_ThresholdIs80Px()
        {
            Assert.That(new GestureLogic().LickPullThresholdPx, Is.EqualTo(80f), "80 px tested with the readout (2026-11-06): 160 was too far");
        }

        [Test]
        public void Lick_TriggersOnAnObliquePull()
        {
            var g = Pull(new GestureLogic(), 40, 3f, -6f);     // 240 px down, 120 px sideways, 3 px/frame of wobble
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Lick));
        }

        [Test]
        public void Polish_DriftingDownDoesNotLick()
        {
            var g = new GestureLogic();
            var pos = new Vector2(600f, 500f);
            for (int i = 0; i < 120; i++)                       // 2 s of back-and-forth (8 px/frame, reversal every 18 frames) drifting 2 px/frame down = 240 px
            {
                float dx = (i / 18) % 2 == 0 ? 8f : -8f;
                var d = new Vector2(dx, -2f); pos += d;
                g.Step(i == 0, true, pos, d, Dt);
                Assert.That(g.Current, Is.Not.EqualTo(GestureLogic.Gesture.Lick), "frame " + i);
            }
            Assert.That(g.Strokes.Reversals, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void Lick_SurvivesAlternatingWobble()
        {
            var g = new GestureLogic();
            var pos = new Vector2(600f, 500f);
            for (int i = 0; i < 40; i++)                        // a trackpad hand: 3 px left, 3 px right, every frame, 240 px down
            {
                var d = new Vector2(i % 2 == 0 ? 3f : -3f, -6f); pos += d;
                g.Step(i == 0, true, pos, d, Dt);
            }
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Lick));
        }

        [Test]
        public void Lick_NotEnteredDuringAWideSideways()
        {
            var g = Pull(new GestureLogic(), 40, 0f, -6f);      // already past the threshold at frame 27
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Lick));
            var h = new GestureLogic();
            var pos = new Vector2(600f, 500f);
            int n = (int)((h.LickPullThresholdPx - 4f) / 4f) + 2;   // the press frame is not counted: 4 px short of the threshold before the last frame
            for (int i = 0; i < n; i++)
            {
                var d = i < n - 1 ? new Vector2(0f, -4f) : new Vector2(45f, -6f);   // just short of the threshold, then the frame that crosses it moves 45 px sideways
                pos += d;
                h.Step(i == 0, true, pos, d, Dt);
            }
            Assert.That(h.Current, Is.Not.EqualTo(GestureLogic.Gesture.Lick), "a sideways fling is not a lick");
        }

        [Test]
        public void Reset_FinishesOnlyARunningLick()
        {
            var idle = new GestureLogic();
            idle.Reset();
            Assert.That(idle.LickFinished, Is.False);
            var licking = Pull(new GestureLogic(), 40, 0f, -6f);
            licking.Reset();
            Assert.That(licking.LickFinished, Is.True);
            Assert.That(licking.Current, Is.EqualTo(GestureLogic.Gesture.None));
        }

        [Test]
        public void Rub_HalfADegreePerPixel()
        {
            var g = new GestureLogic();
            g.Step(false, false, new Vector2(600f, 500f), new Vector2(100f, 0f), Dt);
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Rub));
            Assert.That(Mathf.Abs(g.Rub.x), Is.EqualTo(50f).Within(1e-3f), "a screen width turns the pebble more than once round");
        }

        [Test]
        public void Lick_WorksWithThePositionPinned()
        {
            var g = new GestureLogic();
            var pinned = new Vector2(640f, 400f);   // a locked cursor reports the window centre every frame
            for (int i = 0; i < 40; i++) g.Step(i == 0, true, pinned, new Vector2(0f, -6f), Dt);
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Lick), "the pull is measured on the deltas, not on the reported position");
        }

        [Test]
        public void Lick_SurvivesAPause()
        {
            var g = new GestureLogic();
            int frames = (int)(0.55f * g.LickPullThresholdPx / 6f) + 1;   // a little over half the threshold (the press frame is not counted)
            Pull(g, frames, 0f, -6f);
            Assert.That(g.Current, Is.Not.EqualTo(GestureLogic.Gesture.Lick), "half a pull is not a lick");
            for (int i = 0; i < 30; i++) g.Step(false, true, new Vector2(600f, 400f), Vector2.zero, Dt);   // hold still 0.5 s
            Pull(g, frames, 0f, -6f, pressFirst: false, fromY: 400f);   // as much again from where it paused: past the threshold
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Lick));
        }

        [Test]
        public void Lick_EndsOnRelease()
        {
            var g = Pull(new GestureLogic(), 40, 0f, -6f);
            Assert.That(g.Current, Is.EqualTo(GestureLogic.Gesture.Lick));
            g.Step(false, false, new Vector2(600f, 260f), Vector2.zero, Dt);
            Assert.That(g.LickFinished, Is.True);
            Assert.That(g.Current, Is.Not.EqualTo(GestureLogic.Gesture.Lick));
        }

    }
}
