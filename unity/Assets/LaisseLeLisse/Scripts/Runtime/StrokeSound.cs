using System.Threading;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Procedural placeholders for the spec's one-shots (§3.7): a raspy stroke noise whose
    /// brightness and level follow the polishing speed, a leather creak, a shingle click, and a
    /// rattle of clicks for the pebbles poured out of the bag. Generated in the audio thread from
    /// brown noise and a one-pole filter. CC0 samples may replace them later behind the same calls.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class StrokeSound : MonoBehaviour
    {
        public float StrokeGain = 0.25f;
        public float CutoffRestHz = 400f, CutoffFullHz = 2500f;

        volatile float targetSpeed01;
        float speed01;
        float lowpass, highpassPrev, highpassOut;
        uint rng = 2463534242u;
        int sampleRate = 48000;
        volatile float creakLeft, clickLeft;
        float creakPhase;
        int rattleRequested;                        // handed to the audio thread, which takes it (Interlocked.Exchange) and zeroes it
        int rattleLeft;                             // audio thread only from here on
        float rattleWait, rattleGap, rattleClickLeft, rattleClickLength, rattleGain;
        public const int RattleMaxClicks = 12;
        public const float RattleSeconds = 0.9f;   // by eye, 2026-11-10

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            src.loop = true;
            src.spatialBlend = 0f;
            if (!src.isPlaying) src.Play();
        }

        /// <summary>Calls of <see cref="Restart"/>.</summary>
        public int Restarts { get; private set; }

        /// <summary>After an audio reset (headphones plugged in): Unity has stopped every source and the output rate may have changed.</summary>
        public void Restart()
        {
            Restarts++;
            sampleRate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            if (src != null && Application.isPlaying && !src.isPlaying) src.Play();
        }

        public void SetStroke(float speed01) => targetSpeed01 = Mathf.Clamp01(speed01);
        public void Creak() { creakLeft = 0.4f; creakPhase = 0f; }
        public void Click() { clickLeft = 0.04f; }
        /// <summary>Pebbles pouring onto shingle: <paramref name="count"/> clicks (at most 12) spread over 0.9 s with random gaps. Plan 17 replaces it with a recording.</summary>
        public void Rattle(int count)
        {
            if (count <= 0) return;
            count = Mathf.Min(count, RattleMaxClicks);
            int seen, next;
            do { seen = Volatile.Read(ref rattleRequested); next = Mathf.Min(seen + count, RattleMaxClicks); }   // a second rattle before the audio thread took the first adds to it
            while (Interlocked.CompareExchange(ref rattleRequested, next, seen) != seen);
        }

        internal bool ClickPending => clickLeft > 0f;
        internal bool CreakPending => creakLeft > 0f;
        internal int RattleRequested => Volatile.Read(ref rattleRequested);
        internal float StrokeTarget => targetSpeed01;

        float White()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng / 4294967295f) * 2f - 1f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / sampleRate;
            float creakTotal = 0.4f;
            int requested = Interlocked.Exchange(ref rattleRequested, 0);
            if (requested > 0)
            {
                rattleLeft = requested; rattleWait = 0f;
                rattleGap = RattleSeconds / requested;   // the mean gap; each one drawn between half and one and a half of it
            }
            for (int i = 0; i < data.Length; i += channels)
            {
                speed01 = Mathf.MoveTowards(speed01, targetSpeed01, 4f * dt);
                // White noise -> one-pole low-pass whose cutoff follows the speed (brightness), then a ~200 Hz high-pass to drop the rumble.
                float cutoff = Mathf.Lerp(CutoffRestHz, CutoffFullHz, speed01);
                float a = Mathf.Clamp01(2f * Mathf.PI * cutoff * dt);
                float white = White();
                lowpass += a * (white - lowpass);
                float hp = 1f / (1f + 2f * Mathf.PI * 200f * dt);
                highpassOut = hp * (highpassOut + lowpass - highpassPrev);
                highpassPrev = lowpass;
                float grit = highpassOut * 3f * (0.6f + 0.4f * Mathf.Abs(White()));   // the rasp: amplitude-modulated by white noise
                float s = grit * speed01 * StrokeGain;

                if (creakLeft > 0f)
                {
                    float p = 1f - creakLeft / creakTotal;
                    float freq = Mathf.Lerp(220f, 90f, p);
                    creakPhase += freq * dt;
                    float env = Mathf.Sin(p * Mathf.PI);
                    s += (Mathf.Sign(Mathf.Sin(creakPhase * 2f * Mathf.PI)) * 0.5f + 0.5f * White()) * env * 0.12f;
                    creakLeft -= dt;
                }
                if (clickLeft > 0f)
                {
                    float env = clickLeft / 0.04f;
                    s += White() * env * env * 0.3f;
                    clickLeft -= dt;
                }
                if (rattleLeft > 0)
                {
                    rattleWait -= dt;
                    if (rattleWait <= 0f)
                    {
                        rattleLeft--;
                        rattleClickLength = 0.02f + 0.025f * Mathf.Abs(White());   // stones of different sizes: 20 to 45 ms, quieter and louder (by ear, unheard here: muted; 2026-11-10)
                        rattleClickLeft = rattleClickLength;
                        rattleGain = 0.15f + 0.15f * Mathf.Abs(White());
                        rattleWait = rattleGap * (0.5f + Mathf.Abs(White()));
                    }
                }
                if (rattleClickLeft > 0f)
                {
                    float env = rattleClickLeft / rattleClickLength;
                    s += White() * env * env * rattleGain;
                    rattleClickLeft -= dt;
                }
                s = s / (1f + Mathf.Abs(s));   // soft limiter
                for (int c = 0; c < channels; c++) data[i + c] = s;
            }
        }
    }
}
