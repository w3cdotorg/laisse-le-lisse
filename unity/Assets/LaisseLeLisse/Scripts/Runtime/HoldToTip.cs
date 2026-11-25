using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Tells a tap from a long press on one key: a release before TapSeconds is a tap (Tapped, one frame);
    /// holding past TapSeconds fills Progress01 up to TipSeconds, where Fired is raised once; a release in
    /// between does nothing. Pure; the caller feeds it the key state each frame.
    /// </summary>
    public sealed class HoldToTip
    {
        public const float TapSeconds = 0.4f, TipSeconds = 1.5f;   // by eye, 2026-11-10

        public float Progress01 { get; private set; }
        public bool Tapped { get; private set; }
        public bool Fired { get; private set; }

        float heldFor;
        bool wasHeld, firedThisPress;

        public void Step(bool held, float dt)
        {
            Tapped = false; Fired = false;
            if (held)
            {
                if (!wasHeld) { heldFor = 0f; firedThisPress = false; }
                heldFor += dt;
                if (!firedThisPress && heldFor >= TipSeconds) { Fired = true; firedThisPress = true; }
                Progress01 = Mathf.Clamp01((heldFor - TapSeconds) / (TipSeconds - TapSeconds));
            }
            else
            {
                if (wasHeld && !firedThisPress && heldFor < TapSeconds) Tapped = true;
                heldFor = 0f; firedThisPress = false; Progress01 = 0f;
            }
            wasHeld = held;
        }

        public void Reset()
        {
            Progress01 = 0f; Tapped = false; Fired = false;
            heldFor = 0f; wasHeld = false; firedThisPress = false;
        }
    }
}
