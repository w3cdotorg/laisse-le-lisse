using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Brown (random-walk) noise samples in [-1, 1], deterministic per seed. The sea's ambient sound.</summary>
    public static class BrownNoise
    {
        public static float[] Generate(int samples, int seed)
        {
            var rng = new System.Random(seed);
            var data = new float[samples];
            float value = 0f;
            for (int i = 0; i < samples; i++)
            {
                value += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.02f;
                value *= 0.998f; // leak toward zero so the walk never drifts away
                if (value > 1f) value = 1f;
                else if (value < -1f) value = -1f;
                data[i] = value;
            }
            float peak = 0f;
            for (int i = 0; i < samples; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            if (peak > 0f)
            {
                float gain = 0.9f / peak;
                for (int i = 0; i < samples; i++) data[i] *= gain;
            }
            return data;
        }
    }
}
