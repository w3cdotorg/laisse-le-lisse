using UnityEngine;

namespace LaisseLeLisse
{
    public enum TouchSet { Click, Thud }

    public readonly struct Touch
    {
        public readonly TouchSet Set;
        public readonly float GainDb, Pitch, CutoffHz;
        public Touch(TouchSet set, float gainDb, float pitch, float cutoffHz) { Set = set; GainDb = gainDb; Pitch = pitch; CutoffHz = cutoffHz; }
    }

    /// <summary>The laws of the hand's sounds (plan 17, Task 7): what is set down, where, and how the stroke sounds.
    /// Pure; every number is a first guess, unheard.</summary>
    public static class HandVoice
    {
        public const float RattleSeconds = 0.9f;   // StrokeSound's own
        public const int RattleMaxClicks = 12;

        /// <summary>The ground decides the set (shingle clicks, sand thuds, or a muffled click when there is no thud);
        /// the thing decides gain, pitch and a ceiling for the cutoff.</summary>
        public static Touch TouchFor(FoundKind kind, Beach beach, bool thudsAvailable)
        {
            TouchSet set; float db, cutoff;
            if (beach == Beach.GreveDuSoir) { set = TouchSet.Click; db = 0f; cutoff = 22000f; }
            else if (thudsAvailable) { set = TouchSet.Thud; db = 0f; cutoff = 22000f; }
            else { set = TouchSet.Click; db = -9f; cutoff = 1400f; }
            float pitch = 1f;
            switch (kind)
            {
                case FoundKind.Shell: db -= 6f; pitch = 1.26f; break;
                case FoundKind.Glass: db -= 5f; pitch = 1.6f; break;   // a small clear tick (first values, plan 21: not heard yet)
                case FoundKind.Drift: db -= 14f; pitch = 1.12f; cutoff = Mathf.Min(cutoff, 3000f); break;
            }
            return new Touch(set, db, pitch, cutoff);
        }

        public const float MinKnockSpeed = 0.15f, FullKnockSpeed = 1.5f, QuietestKnockDb = -20f, SeatSpeed = 1.0f;   // 2026-11-20: was 0.4 (-16 dB, far under a stone put back on the sand); 1.0 is about -7 dB (first value, not heard yet)

        /// <summary>The knock of a stone that falls (plan 22): nothing under <see cref="MinKnockSpeed"/>; on a stone the shingle click
        /// whatever the beach, else the beach's own touch; louder as it strikes faster (20 dB under at the minimum, the touch's own
        /// level from <see cref="FullKnockSpeed"/>); the kind's gain, pitch and cutoff kept.</summary>
        public static bool KnockFor(FoundKind kind, Beach beach, bool thudsAvailable, float speed, bool onStone, out Touch touch)
        {
            touch = default;
            if (!(speed >= MinKnockSpeed)) return false;
            var t = onStone ? TouchFor(kind, Beach.GreveDuSoir, thudsAvailable) : TouchFor(kind, beach, thudsAvailable);
            float db = Mathf.Lerp(QuietestKnockDb, 0f, Mathf.InverseLerp(MinKnockSpeed, FullKnockSpeed, speed));
            touch = new Touch(t.Set, t.GainDb + db, t.Pitch, t.CutoffHz);
            return true;
        }

        public const float SettleDb = -6f, SettleCutoffHz = 2500f;

        /// <summary>A kept thing put back into the open bag: it settles on the lining among the others, a soft muffled set-down
        /// (a thud, or a muffled click when there is none), no leather. The kind lightens it as <see cref="TouchFor"/> does.</summary>
        public static Touch SettleFor(FoundKind kind, bool thudsAvailable)
        {
            float db = SettleDb, pitch = 1f;
            switch (kind)
            {
                case FoundKind.Shell: db -= 6f; pitch = 1.26f; break;
                case FoundKind.Glass: db -= 5f; pitch = 1.6f; break;
                case FoundKind.Drift: db -= 14f; pitch = 1.12f; break;
            }
            return thudsAvailable
                ? new Touch(TouchSet.Thud, db, pitch, SettleCutoffHz)
                : new Touch(TouchSet.Click, db, pitch, 1400f);
        }

        static float KindDb(FoundKind kind)
        {
            return kind == FoundKind.Shell ? -3f : kind == FoundKind.Glass ? -8f : kind == FoundKind.Drift ? -12f : 0f;
        }

        /// <summary>The stroke loop: quieter and finer as the thing gets smooth.</summary>
        public static (float gain, float pitch, float cutoffHz) Stroke(float speed01, float smoothness01, FoundKind kind)
        {
            speed01 = Mathf.Clamp01(speed01);
            smoothness01 = Mathf.Clamp01(smoothness01);
            float gain = Mathf.Pow(speed01, 1.5f) * AmbientMix.Linear(Mathf.Lerp(0f, -7f, smoothness01) + KindDb(kind));
            float pitch = Mathf.Lerp(0.85f, 1.2f, speed01) * Mathf.Lerp(1f, 1.12f, smoothness01);
            float cutoff = Mathf.Min(16000f, Mathf.Lerp(1800f, 9000f, speed01) * Mathf.Lerp(1f, 1.5f, smoothness01)
                * (kind == FoundKind.Drift ? 0.4f : 1f));
            return (gain, pitch, cutoff);
        }

        /// <summary>min(count, 12) rising times in seconds from 0; each gap between 0.5 and 1.5 times RattleSeconds / n.</summary>
        public static float[] RattleTimes(int count, System.Random rng)
        {
            int n = Mathf.Min(count, RattleMaxClicks);
            if (n <= 0) return new float[0];
            var times = new float[n];
            float gap = RattleSeconds / n, t = 0f;
            for (int i = 1; i < n; i++)
            {
                t += gap * (0.5f + (float)rng.NextDouble());
                times[i] = t;
            }
            return times;
        }

        public const float SemitonesPerSkip = 2f, MaxSkipSemitones = 14f;
        public const float NearMetres = 7f, FarMetres = 25f, NearCutoffHz = 16000f, FarCutoffHz = 3000f, DbPerMetre = -1f;

        /// <summary>The tick of a bounce, two semitones higher each time up to fourteen: 2^(min(index * 2, 14) / 12). Exact, never spread.</summary>
        public static float SkipPitch(int index)
            => Mathf.Pow(2f, Mathf.Min(Mathf.Max(0, index) * SemitonesPerSkip, MaxSkipSemitones) / 12f);

        /// <summary>A bounce heard from afar: 0 dB and 16 000 Hz at 7 m (and nearer), a decibel quieter a metre, the cutoff falling
        /// (by octaves, as the ear hears it) to 3 000 Hz at 25 m, where both stop. First guesses, unheard.</summary>
        public static (float gainDb, float cutoffHz) AtDistance(float metres)
        {
            float d = Mathf.Clamp(metres, NearMetres, FarMetres);
            float t = (d - NearMetres) / (FarMetres - NearMetres);
            return ((d - NearMetres) * DbPerMetre, NearCutoffHz * Mathf.Pow(FarCutoffHz / NearCutoffHz, t));
        }

        /// <summary>A variant other than <paramref name="previous"/> when there are several; 0 for one; -1 for none.</summary>
        public static int PickVariant(int variants, int previous, System.Random rng)
        {
            if (variants <= 0) return -1;
            if (variants == 1) return 0;
            if (previous < 0 || previous >= variants) return rng.Next(variants);
            int v = rng.Next(variants - 1);
            return v >= previous ? v + 1 : v;
        }
    }

    /// <summary>At most one knock per body in 0.08 s and sixteen in any second (plan 22). Pure: time is a parameter.</summary>
    public sealed class KnockGate
    {
        public const float PerBodySeconds = 0.08f, WindowSeconds = 1f;
        public const int PerWindow = 16;
        readonly System.Collections.Generic.Dictionary<int, float> last = new System.Collections.Generic.Dictionary<int, float>();
        readonly System.Collections.Generic.Queue<float> recent = new System.Collections.Generic.Queue<float>();

        public bool Allow(int bodyId, float now)
        {
            while (recent.Count > 0 && now - recent.Peek() >= WindowSeconds) recent.Dequeue();
            if (last.TryGetValue(bodyId, out var t) && now - t < PerBodySeconds) return false;
            if (recent.Count >= PerWindow) return false;
            last[bodyId] = now;
            recent.Enqueue(now);
            return true;
        }

        public void Clear() { last.Clear(); recent.Clear(); }
    }
}
