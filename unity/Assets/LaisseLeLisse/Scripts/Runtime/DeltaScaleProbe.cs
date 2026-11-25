using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Does the mouse delta share the unit of the mouse position? Sums |delta| and |position change| over frames where
    /// the position moved (a free cursor); a ratio of 0.5 on a Retina screen would mean deltas in points, positions in
    /// pixels. Diagnostic for the lick pull (2026-11-06), which sums deltas while the cursor is locked. Pure.
    /// </summary>
    public sealed class DeltaScaleProbe
    {
        float sumDelta, sumPosition;

        public bool HasData => sumPosition >= 200f;
        public float Ratio => sumPosition > 0f ? sumDelta / sumPosition : 0f;

        public void Feed(Vector2 delta, Vector2 positionChange)
        {
            float p = positionChange.magnitude, d = delta.magnitude;
            if (p <= 0f || d <= 0f) return;   // no evidence: a locked cursor, or a frame without input
            float r = d / p;
            if (r < 0.2f || r > 5f) return;    // a warp (the lock recentring the cursor) or an unfocused window, not a move
            sumDelta += d;
            sumPosition += p;
        }
    }
}
