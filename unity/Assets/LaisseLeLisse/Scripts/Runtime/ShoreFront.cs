using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Where the surge tops the sand, computed from the sand and the sea's level alone (no film needed). Pure.</summary>
    public static class ShoreFront
    {
        /// <summary>The same allowance as <c>ShoreWetnessUpdater.SurgeAllowance</c>.</summary>
        public const float Allowance = 0.005f;
        const float MinZ = 1.5f, MaxZ = 9f, Step = 0.1f;

        /// <summary>The landward-most z in [1.5, 9] where the sand is at or under the sea's level plus the allowance; 9 when nothing is wet.</summary>
        public static float Z(float x, float time, float peak)
        {
            float level = SeaSurge.Level(time, peak) + Allowance;
            if (SandRelief.Height(x, MinZ) <= level) return MinZ;
            float prev = MinZ;
            for (float z = MinZ + Step; z <= MaxZ + 1e-4f; z += Step)
            {
                if (SandRelief.Height(x, z) <= level)
                {
                    float dry = prev, wet = z;
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = 0.5f * (dry + wet);
                        if (SandRelief.Height(x, mid) <= level) wet = mid; else dry = mid;
                    }
                    return wet;
                }
                prev = z;
            }
            return MaxZ;
        }
    }
}
