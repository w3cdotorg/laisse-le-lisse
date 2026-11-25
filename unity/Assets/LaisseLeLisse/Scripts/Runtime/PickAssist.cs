using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// A cowrie is 1.6 cm: the cursor's ray rarely hits its collider. When the ray lands on the sand instead, the picker takes
    /// the thing whose footprint is nearest the hit point, within a small slop. Pure, so it is tested without physics.
    /// </summary>
    public static class PickAssist
    {
        /// <summary>How far past a thing's footprint (horizontally) a click still picks it.</summary>
        public const float SlopMetres = 0.012f;

        /// <summary>
        /// The horizontal distance from <paramref name="hitPoint"/> (world) to a thing's box (its mesh bounds, in its own space),
        /// 0 inside its footprint. The box turns with the thing: a razor shell 7 cm by 1 cm is reached 1 cm from its side and
        /// from its tips alike, whichever way it lies (a circle round its longest side reached 4 cm from its side: review of task 6).
        /// </summary>
        public static float Gap(Vector3 hitPoint, Matrix4x4 localToWorld, Bounds localBounds)
        {
            Vector3 local = localToWorld.inverse.MultiplyPoint3x4(hitPoint);
            Vector3 nearest = localToWorld.MultiplyPoint3x4(localBounds.ClosestPoint(local));
            float dx = nearest.x - hitPoint.x, dz = nearest.z - hitPoint.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Index of the candidate with the smallest gap at most <paramref name="slop"/>, else -1. Equal gaps (a click inside two
        /// footprints: both 0) go to the nearer centre.
        /// </summary>
        public static int Nearest(IReadOnlyList<float> gaps, IReadOnlyList<float> centreDistances, float slop)
        {
            int best = -1;
            for (int i = 0; i < gaps.Count; i++)
            {
                if (!(gaps[i] <= slop)) continue;   // also refuses NaN
                if (best < 0 || gaps[i] < gaps[best] || (gaps[i] == gaps[best] && centreDistances[i] < centreDistances[best])) best = i;
            }
            return best;
        }
    }
}
