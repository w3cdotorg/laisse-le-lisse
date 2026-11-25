using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>What a beach's bed is made of: three layers under the master (the near sea is single recorded waves), how much
    /// each layer wanders, and the gulls. Numbers are a first guess, unheard (plan 17, Task 4).</summary>
    public readonly struct AmbientRecipe
    {
        /// <summary>Each layer under the master; float.NegativeInfinity: the layer is off.</summary>
        public readonly float WaveDb, FarDb, WindDb;
        /// <summary>Each layer wanders by +- this.</summary>
        public readonly float WanderDb;
        /// <summary>Each wave's level is drawn within +- this.</summary>
        public readonly float WaveJitterDb;
        /// <summary>0, 0: no gulls.</summary>
        public readonly float GullMinSeconds, GullMaxSeconds, GullDb;
        public bool HasGulls => GullMaxSeconds > 0f;

        public AmbientRecipe(float waveDb, float farDb, float windDb, float wanderDb, float waveJitterDb,
            float gullMinSeconds, float gullMaxSeconds, float gullDb)
        {
            WaveDb = waveDb; FarDb = farDb; WindDb = windDb; WanderDb = wanderDb; WaveJitterDb = waveJitterDb;
            GullMinSeconds = gullMinSeconds; GullMaxSeconds = gullMaxSeconds; GullDb = gullDb;
        }
    }

    public static class AmbientRecipes
    {
        /// <summary>The brown noise's level before plan 17, by (int)Beach: what the fallback must sound like, as the master changes.</summary>
        static readonly float[] BrownLevelBeforePlan17 = { 0.2f, 0.3f, 0.35f, 0.25f };

        /// <summary>The fallback layer's gain under the master: the old level divided by the beach's master, so that the brown noise plays at the old
        /// level whatever the presets' <c>AmbientVolume</c> becomes.</summary>
        public static float FallbackGain(Beach beach)
        {
            int i = (int)beach;
            float old = i >= 0 && i < BrownLevelBeforePlan17.Length ? BrownLevelBeforePlan17[i] : BrownLevelBeforePlan17[0];
            float master = BeachPresets.For(beach).AmbientVolume;
            return master > 0f ? old / master : old;
        }

        public static AmbientRecipe For(Beach beach)
        {
            switch (beach)
            {
                case Beach.CriqueAuMole:
                    return new AmbientRecipe(-3f, -10f, -14f, 1.5f, 1.5f, 20f, 75f, -12f);
                case Beach.GrandePlage:
                    return new AmbientRecipe(0f, -5f, -9f, 2f, 1.5f, 0f, 0f, 0f);
                case Beach.MerDeLait:
                    return new AmbientRecipe(-4f, -10f, -18f, 1.5f, 1.5f, 0f, 0f, 0f);
                default: // GreveDuSoir
                    return new AmbientRecipe(0f, -8f, float.NegativeInfinity, 1.5f, 1.5f, 0f, 0f, 0f);
            }
        }
    }

    /// <summary>The bed's pure laws: dB to gain, and when each recorded wave starts so that it peaks with the visible sea.</summary>
    public static class AmbientMix
    {
        public const float WavePeakSeconds = 3.2f, WaveSeconds = 10f, WaveLeadSeconds = 0.5f;
        /// <summary>-1.0: a wave starts a second before its cycle.</summary>
        public const float WaveOffsetInCycle = SeaSurge.RiseFraction * SeaSurge.PeriodSeconds - WaveLeadSeconds - WavePeakSeconds;

        public static float Linear(float db)
        {
            return float.IsNegativeInfinity(db) ? 0f : Mathf.Pow(10f, db / 20f);
        }

        public static float WaveStart(int index)
        {
            return index * SeaSurge.PeriodSeconds + WaveOffsetInCycle;
        }

        /// <summary>The last wave whose start has passed.</summary>
        public static int WaveIndexAt(float time)
        {
            return Mathf.FloorToInt((time - WaveOffsetInCycle) / SeaSurge.PeriodSeconds);
        }

        /// <summary>The first moment at or after <paramref name="time"/> when a wave peaks (<c>WaveStart(k) + WavePeakSeconds</c>, the water's top less the lead).</summary>
        public static float NextWaveTop(float time)
        {
            float first = WaveStart(0) + WavePeakSeconds;
            int k = Mathf.CeilToInt((time - first) / SeaSurge.PeriodSeconds);
            if (WaveStart(k - 1) + WavePeakSeconds >= time) k--;   // float rounding: never skip a top that is not yet past
            return WaveStart(k) + WavePeakSeconds;
        }

        public static float LayerGain(float baseDb, float wanderDb, float wander)
        {
            return Linear(baseDb + wanderDb * wander);
        }
    }
}
