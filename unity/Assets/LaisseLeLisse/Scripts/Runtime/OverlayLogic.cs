using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The soft overlay (spec §3.2): Escape (or the pad's Start) or a long right press when nothing is held opens it, and Escape again closes it. It never closes by itself
    /// (plan 26b: one may want to stay on it): one reads the list of the controls at one's own pace. Pure.
    /// </summary>
    public sealed class OverlayLogic
    {
        public float LongPressSeconds = 0.6f, FadeSeconds = 0.3f;

        public bool Open { get; private set; }
        public float Alpha { get; private set; }

        float press;

        /// <summary>Escape: opens or closes. Refused while a pebble is held or during the opening.</summary>
        public bool ToggleRequested(bool holdingNothing, bool openingDone)
        {
            if (!holdingNothing || !openingDone) return false;
            if (Open) Close(); else Open = true;
            return true;
        }

        /// <summary>A right button held LongPressSeconds with nothing in hand opens the overlay (a right drag while holding is a rub).</summary>
        public void RightButton(bool pressed, float dt, bool holdingNothing)
        {
            if (!pressed || !holdingNothing || Open) { press = 0f; return; }
            press += dt;
            if (press >= LongPressSeconds) { Open = true; press = 0f; }
        }

        public void Close() { Open = false; }

        public void Tick(float dt)
        {
            Alpha = Mathf.MoveTowards(Alpha, Open ? 1f : 0f, dt / FadeSeconds);
        }
    }
}
