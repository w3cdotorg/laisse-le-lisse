using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Is this release a throw (plan 18)? Pure. Fed one mouse delta per frame while a thing is held, beside
    /// GestureLogic. A flick is one sweep with the left button, mostly sideways, released while still moving fast;
    /// a reversal since the press is a polish, a pull down is a lick, neither ever throws. The release frame's own
    /// delta counts as a frame of the sweep. The thresholds are first guesses: hands-on testing changes them.
    /// </summary>
    public sealed class FlickLogic
    {
        public float MinSpeedPx = 1800f;      // px/s at the release, the mean over the last WindowSeconds (first guess)
        public float FullSpeedPx = 6000f;     // the sweep that throws hardest
        public float MinTravelPx = 180f;      // |sum of dx| since the press
        public float MaxPressSeconds = 0.7f;
        public float WindowSeconds = 0.08f;
        public float MaxSlope = 0.5f;         // |sum dy| <= MaxSlope * |sum dx|: a pull down is a lick, not a throw
        public float ReversalPx = 20f;        // dx going the other way by this much since the press: a polish...
        public float ReversalAfterPx = 90f;   // ...but only from a peak that was itself this far from the press (half the travel a flick needs): a small backswing is not a stroke
        public float MinPressSeconds = 0.05f; // a click made while the mouse already moves is not a throw

        /// <summary>The speed of the last release (a press let go), flick or not: the readout's figure.</summary>
        public float LastReleaseSpeedPx { get; private set; }

        const int Ring = 32;                  // 0.08 s at 400 fps; older frames are overwritten, never allocated
        readonly Vector2[] deltas = new Vector2[Ring];
        readonly float[] dts = new float[Ring];
        int head, count;                      // head: the next slot to write
        bool pressing;                        // a press this logic has seen begin (not-held to held)
        bool seenUp;                          // the button has been seen up since the start or the last Reset
        float pressSeconds;
        Vector2 sum;                          // the sweep so far, since the press
        float maxX, minX;                     // the sweep's extremes along x
        bool reversed;

        /// <summary>True on the frame the button is let go in a flick; velocityPx is the mean velocity over the window.
        /// A press begins only on a not-held to held transition seen here, and its own frame's delta is motion from before
        /// the click: it counts for nothing.</summary>
        public bool Step(Vector2 deltaPx, bool leftHeld, float dt, out Vector2 velocityPx)
        {
            velocityPx = Vector2.zero;
            if (dt <= 0f) return false;
            if (!leftHeld && !pressing) { seenUp = true; return false; }
            if (leftHeld && !pressing)
            {
                if (!seenUp) return false;    // down since before we looked (a Reset, the start): not a press of ours
                pressing = true;
                Clear();
                return false;                 // the press frame
            }

            deltas[head] = deltaPx; dts[head] = dt;
            head = (head + 1) % Ring;
            if (count < Ring) count++;
            pressSeconds += dt;
            sum += deltaPx;
            if (sum.x > maxX) maxX = sum.x;
            if (sum.x < minX) minX = sum.x;
            if ((maxX >= ReversalAfterPx && maxX - sum.x >= ReversalPx) || (minX <= -ReversalAfterPx && sum.x - minX >= ReversalPx)) reversed = true;
            if (leftHeld) return false;

            // The release: the mean velocity over the frames that fall in the last WindowSeconds.
            Vector2 d = Vector2.zero; float t = 0f;
            for (int i = 1; i <= count && t < WindowSeconds; i++)
            {
                int k = (head - i + Ring) % Ring;
                d += deltas[k]; t += dts[k];
            }
            var v = t > 0f ? d / t : Vector2.zero;
            LastReleaseSpeedPx = v.magnitude;
            bool flick = !reversed
                         && pressSeconds >= MinPressSeconds
                         && pressSeconds <= MaxPressSeconds
                         && Mathf.Abs(sum.x) >= MinTravelPx
                         && Mathf.Abs(sum.y) <= MaxSlope * Mathf.Abs(sum.x)
                         && Mathf.Abs(v.y) <= MaxSlope * Mathf.Abs(v.x)
                         && v.magnitude >= MinSpeedPx
                         && Mathf.Sign(v.x) == Mathf.Sign(sum.x);
            Clear();
            pressing = false; seenUp = true;
            if (flick) velocityPx = v;
            return flick;
        }

        /// <summary>Forgets the press. A button already down afterwards arms nothing until it has been seen up.</summary>
        public void Reset() { Clear(); pressing = false; seenUp = false; }

        void Clear()
        {
            head = 0; count = 0;
            pressSeconds = 0f; sum = Vector2.zero; maxX = 0f; minX = 0f; reversed = false;
        }

        /// <summary>0 at the threshold, 1 at the full sweep, clamped.</summary>
        public static float Strength01(float speedPx, float minPx, float fullPx)
        {
            return Mathf.Clamp01(Mathf.InverseLerp(minPx, fullPx, speedPx));
        }
    }
}
