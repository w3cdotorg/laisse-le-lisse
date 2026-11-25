using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The gesture decision while holding (spec §3.4), fed one mouse sample per frame. Pure:
    /// HoldGestures reads the Input System and forwards here. Rub = any movement, polish = a
    /// left drag back and forth, lick = a left drag pulled down past LickPullThresholdPx and held.
    /// The pull is measured from the press, re-anchored only when a polish stroke is recognised
    /// (a reversal), so a wobbly hand pulling straight down still licks.
    /// </summary>
    public sealed class GestureLogic
    {
        public enum Gesture { None, Rub, Polish, Lick }

        public bool PolishAllowed = true, LickAllowed = true;
        public float LickPullThresholdPx = 80f;   // by eye: tried with the D readout (2026-11-06); 160 summed deltas were too far under the locked cursor
        public float RubDegreesPerPixel = 0.5f;   // 0.3 could not turn a pebble round before the cursor met the screen edge (2026-11-06)
        public const float LickMaxLateralPxPerFrame = 40f;
        public const float PolishReanchorPx = 20f;   // a reversal re-anchors the pull only after this much net sideways travel: hand jitter is not a stroke

        public Gesture Current { get; private set; }
        public StrokeTracker Strokes { get; } = new StrokeTracker();
        public float PolishWork { get; private set; }
        public Vector2 Rub { get; private set; }
        public bool LickBegan { get; private set; }
        public bool LickFinished { get; private set; }
        /// <summary>Pixels pulled down from the anchor while the left button is held (0 otherwise), and the largest pull of the current or last press: the readout's figures.</summary>
        public float Pull { get; private set; }
        public float MaxPull { get; private set; }

        Vector2 pressPos, virtualPos;
        bool leftHeld;

        /// <summary>
        /// One mouse sample. `position` is ignored: with the cursor locked (while a pebble is held) macOS
        /// pins it to the window centre, so the pull is measured on a position integrated from the deltas.
        /// </summary>
        public void Step(bool leftPressedThisFrame, bool leftHeld, Vector2 position, Vector2 delta, float dt)
        {
            PolishWork = 0f; Rub = Vector2.zero; LickBegan = false; LickFinished = false;
            virtualPos += delta;
            position = virtualPos;

            if (leftPressedThisFrame) { pressPos = position; this.leftHeld = true; MaxPull = 0f; }
            if (!leftHeld) this.leftHeld = false;
            Pull = this.leftHeld ? pressPos.y - position.y : 0f;   // screen y grows upward: pulling down is positive
            if (Pull > MaxPull) MaxPull = Pull;

            if (this.leftHeld)
            {
                if (Current == Gesture.Lick || (LickAllowed && Pull > LickPullThresholdPx && Mathf.Abs(delta.x) < LickMaxLateralPxPerFrame))
                {
                    if (Current != Gesture.Lick) { Current = Gesture.Lick; LickBegan = true; }
                    return;
                }
                if (PolishAllowed)
                {
                    Current = Gesture.Polish;
                    int before = Strokes.Reversals;
                    Strokes.Feed(delta.x, dt);
                    // A lick is a fresh pull after a stroke, not a drift across it: re-anchor on a recognised reversal
                    // that followed real sideways travel (jitter of a few px flips direction every frame and must not count).
                    if (Strokes.Reversals > before && Mathf.Abs(position.x - pressPos.x) >= PolishReanchorPx) pressPos = position;
                    PolishWork = Strokes.TakeWork();
                    return;
                }
            }
            else
            {
                if (Current == Gesture.Lick) LickFinished = true;
                Strokes.Feed(0f, dt);
            }

            if (delta.sqrMagnitude > 0f)
            {
                Current = Gesture.Rub;
                Rub = new Vector2(-delta.x, delta.y) * RubDegreesPerPixel;
            }
            else Current = Gesture.None;
        }

        /// <summary>Leaves any gesture (LickFinished is raised if a lick was running) and forgets the press.</summary>
        public void Reset()
        {
            LickFinished = Current == Gesture.Lick;
            Current = Gesture.None;
            leftHeld = false; Pull = 0f;
            PolishWork = 0f; Rub = Vector2.zero; LickBegan = false;
        }
    }
}
