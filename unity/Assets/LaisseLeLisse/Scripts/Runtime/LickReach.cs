using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The held thing's way to the mouth and back (plan 27). Nobody licks a stone at reading distance: for the lick the hand
    /// brings it nearer, lower and toward the middle, where a tongue reaches it, then takes it back. Eased both ways: before
    /// this plan the thing dropped 4.5 cm in one frame when a lick began.
    /// </summary>
    public sealed class LickReach
    {
        public const float InSeconds = 0.35f, OutSeconds = 0.45f;   // by eye, 2026-11-24: there before the tongue is, back without hurry

        float raw;

        /// <summary>0 where the hand holds the thing, 1 at the mouth.</summary>
        public float Blend => Mathf.SmoothStep(0f, 1f, raw);

        public void Tick(float dt, bool licking) => raw = Mathf.Clamp01(raw + (licking ? dt / InSeconds : -dt / OutSeconds));

        public void Reset() => raw = 0f;

        /// <summary>The thing's place in the camera's space, between where it is held and where it is licked; the left hand's is the mirror.</summary>
        public static Vector3 Offset(Vector3 hold, Vector3 lick, float blend, bool left)
        {
            var o = Vector3.Lerp(hold, lick, blend);
            if (left) o.x = -o.x;
            return o;
        }
    }
}
