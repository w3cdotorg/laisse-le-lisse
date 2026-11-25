using UnityEngine;
using UnityEngine.InputSystem;

namespace LaisseLeLisse
{
    /// <summary>
    /// Turns horizontal drag into polishing work. A stroke is a back-and-forth: work accumulates
    /// only after a reversal of direction, and only while reversals keep coming (within
    /// ReversalWindow). A long drag one way is just a drag. Pure, testable.
    /// </summary>
    public sealed class StrokeTracker
    {
        public const float MovingSpeedPx = 150f;
        public const float ReversalWindow = 1.5f;
        public const float ThumbPxPerUnit = 40f;   // the thumb reaches the end of its sweep in 40 px: it visibly follows the mouse (2026-11-06)

        public float Work { get; private set; }
        public float Speed { get; private set; }
        public int Reversals { get; private set; }
        public float Thumb { get; private set; }

        float now, lastMoving = -10f, lastReversal = -10f;
        int direction;
        bool alive;

        public void Feed(float dx, float dt)
        {
            if (dt <= 0f) return;
            now += dt;
            Speed = dx / dt;
            bool moving = Mathf.Abs(Speed) > MovingSpeedPx;
            if (moving)
            {
                int dir = Speed > 0f ? 1 : -1;
                if (direction != 0 && dir != direction)
                {
                    if (now - lastMoving > ReversalWindow) { Reversals = 0; alive = false; }   // a new stroke after a pause, not a reversal
                    else { Reversals++; alive = true; lastReversal = now; }
                }
                direction = dir;
                lastMoving = now;
                Thumb = Mathf.Clamp(Thumb + dx / ThumbPxPerUnit, -1f, 1f);
            }
            else
            {
                Thumb = Mathf.MoveTowards(Thumb, 0f, 0.5f * dt);
            }
            if (alive && now - lastReversal > ReversalWindow) alive = false;
            if (alive && moving) Work += dt;
        }

        public float TakeWork()
        {
            float w = Work; Work = 0f; return w;
        }
    }

    /// <summary>
    /// Input System adapter for GestureLogic: reads the mouse each frame, feeds one sample, and
    /// raises the events the session listens to. Mouse first; a trackpad click-drag is a left drag.
    /// </summary>
    public sealed class HoldGestures : MonoBehaviour
    {
        public bool Enabled;
        public GestureLogic Logic { get; } = new GestureLogic();
        public FlickLogic Flick { get; } = new FlickLogic();

        public GestureLogic.Gesture Current => Logic.Current;
        public bool PolishAllowed { get => Logic.PolishAllowed; set => Logic.PolishAllowed = value; }
        public bool LickAllowed { get => Logic.LickAllowed; set => Logic.LickAllowed = value; }
        public float LickPullThresholdPx { get => Logic.LickPullThresholdPx; set => Logic.LickPullThresholdPx = value; }
        public float RubDegreesPerPixel { get => Logic.RubDegreesPerPixel; set => Logic.RubDegreesPerPixel = value; }
        public StrokeTracker Strokes => Logic.Strokes;
        public float Thumb => Logic.Strokes.Thumb;
        public float StrokeSpeed01 => Mathf.Clamp01(Mathf.Abs(Logic.Strokes.Speed) / 1500f);
        public bool MouseMovedThisFrame { get; private set; }

        public event System.Action<float> Polished;       // seconds of work this frame
        public event System.Action<Vector2> RubbedBy;      // degrees (yaw, pitch)
        public event System.Action LickStarted, LickEnded;
        public event System.Action<Vector2> Flicked;       // pixels per second: one fast sideways sweep released on the move (plan 18)

        void Update()
        {
            var ctl = Controls.Current;
            if (!Enabled || !ctl.HasPointer) { End(); return; }
            var delta = ctl.DragDelta;
            MouseMovedThisFrame = delta.sqrMagnitude > 0.25f || ctl.PrimaryPressed;

            Feed(ctl.PrimaryPressed, ctl.PrimaryHeld, ctl.Pointer, delta, Time.deltaTime);
        }

        /// <summary>One mouse sample (Update without the Input System): the gesture logic, the flick beside it, the events.</summary>
        public void Feed(bool leftPressedThisFrame, bool leftHeld, Vector2 position, Vector2 delta, float dt)
        {
            if (!Enabled) { End(); return; }
            Logic.Step(leftPressedThisFrame, leftHeld, position, delta, dt);
            bool flicked = Flick.Step(delta, leftHeld, dt, out var velocity);
            Raise();
            if (flicked && !Logic.LickFinished) Flicked?.Invoke(velocity);
        }

        void Raise()
        {
            if (Logic.LickBegan) LickStarted?.Invoke();
            if (Logic.LickFinished) LickEnded?.Invoke();
            if (Logic.PolishWork > 0f) Polished?.Invoke(Logic.PolishWork);
            if (Logic.Rub != Vector2.zero) RubbedBy?.Invoke(Logic.Rub);
        }

        void End()
        {
            Logic.Reset();
            Flick.Reset();
            Raise();
        }

        void OnDisable() => End();
    }
}
