using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// When and how the flock is heard (plan 23b). Pure: it reads the birds' acts and positions each step and says which calls fall due; it plays nothing.
    /// On the ground, one call every 2.5 to 8 s from a random grounded bird, one time in four a second from another bird 0.15 to 0.35 s later; when two or
    /// more birds take wing in one step, the flush clip at once, one or two single calls 0.1 to 0.4 s after it, and a quiet ground for 6 s. The eye is at the
    /// origin looking along +z. Its own <see cref="System.Random"/>: no draw from the layout's streams. No allocation in <see cref="Step"/> once the first step has
    /// seen the flock.
    /// </summary>
    public sealed class FlockVoice
    {
        public readonly struct Call
        {
            public readonly bool Flush;
            public readonly int Clip, Bird;
            public readonly float GainDb, Pan, CutoffHz, Pitch;

            public Call(bool flush, int clip, int bird, float gainDb, float pan, float cutoffHz, float pitch)
            { Flush = flush; Clip = clip; Bird = bird; GainDb = gainDb; Pan = pan; CutoffHz = cutoffHz; Pitch = pitch; }
        }

        public const float NearDb = -20f, NearMetres = 4f, MaxPan = 0.8f, HalfFovDegrees = 36.8f;
        public const float CutoffTopHz = 9000f, CutoffPerMetreHz = 400f, CutoffFloorHz = 3000f;
        public const float MinGap = 2.5f, MaxGap = 8f, PairChance = 0.25f, PairMin = 0.15f, PairMax = 0.35f;
        public const float FlushSinglesMin = 0.1f, FlushSinglesMax = 0.4f, QuietAfterFlush = 6f, MaxExtraFade = 4f;
        const int Capacity = 4;

        struct Pending { public float Due; public int Bird, Clip; }

        readonly System.Random rng;
        readonly int calls, flushes;
        readonly Pending[] pending = new Pending[Capacity];
        int pendingCount;
        FlockLogic.Act[] previous = System.Array.Empty<FlockLogic.Act>();
        bool seen;
        float time, groundIn, quietLeft;
        int lastClip = -1, lastFlush = -1;
        static readonly float TanHalfFov = Mathf.Tan(HalfFovDegrees * Mathf.Deg2Rad);

        public FlockVoice(int seed, int calls, int flushes)
        {
            rng = new System.Random(seed);
            this.calls = Mathf.Max(0, calls);
            this.flushes = Mathf.Max(0, flushes);
            groundIn = Range(MinGap, MaxGap);
        }

        float Next() => (float)rng.NextDouble();
        float Range(float a, float b) => a + (b - a) * Next();

        /// <summary>-20 dB at 4 m (and nearer), minus 20 log10(d / 4) beyond.</summary>
        public static float GainDbAt(float distance)
            => distance <= NearMetres ? NearDb : NearDb - 20f * Mathf.Log10(distance / NearMetres);

        /// <summary>The eye at the origin looking along +z with a half field of 36.8 degrees: the screen's edge is 0.8.</summary>
        public static float PanOf(Vector3 position)
        {
            float z = Mathf.Max(position.z, 0.01f);
            return Mathf.Clamp(position.x / (z * TanHalfFov), -1f, 1f) * MaxPan;
        }

        public static float CutoffAt(float distance) => Mathf.Max(CutoffFloorHz, CutoffTopHz - CutoffPerMetreHz * distance);

        static bool OnGround(FlockLogic.Act a) => a == FlockLogic.Act.Run || a == FlockLogic.Act.Probe;

        /// <summary>The calls due this step, written into <paramref name="into"/> (up to its length, 4 expected); the count.</summary>
        public int Step(float dt, IReadOnlyList<FlockLogic.Bird> birds, Call[] into)
        {
            if (!(dt > 0f) || birds == null) return 0;
            int n = 0;
            time += dt;
            int count = birds.Count;
            if (previous.Length != count)
            {
                var old = previous;
                previous = new FlockLogic.Act[count];
                for (int i = 0; i < count; i++) previous[i] = i < old.Length ? old[i] : birds[i].Act;   // a bird seen for the first time has not taken off
            }
            int tookOff = 0, firstTaker = -1, grounded = 0;
            for (int i = 0; i < count; i++)
            {
                var act = birds[i].Act;
                if (act == FlockLogic.Act.Fly && OnGround(previous[i]) && seen) { tookOff++; if (firstTaker < 0) firstTaker = i; }
                previous[i] = act;
                if (OnGround(act)) grounded++;
            }
            seen = true;

            if (quietLeft > 0f) quietLeft = Mathf.Max(0f, quietLeft - dt);
            if (tookOff >= 2) Flush(birds, firstTaker, into, ref n);

            // what was scheduled: write out what is due
            for (int k = 0; k < pendingCount;)
            {
                if (time >= pending[k].Due)
                {
                    if (n < into.Length && pending[k].Bird < count && birds[pending[k].Bird].Act != FlockLogic.Act.Gone) into[n++] = Make(false, pending[k].Clip, pending[k].Bird, birds[pending[k].Bird].Position);
                    pending[k] = pending[--pendingCount];
                }
                else k++;
            }

            // the ground: while a bird stands or runs, and not just after a flush
            if (calls > 0 && grounded > 0 && quietLeft <= 0f)
            {
                groundIn -= dt;
                if (groundIn <= 0f)
                {
                    int bird = Grounded(birds, grounded, -1);
                    int clip = PickClip(calls, ref lastClip);
                    if (n < into.Length) into[n++] = Make(false, clip, bird, birds[bird].Position);
                    if (grounded >= 2 && Next() < PairChance && pendingCount < Capacity)
                    {
                        int other = Grounded(birds, grounded, bird);
                        pending[pendingCount++] = new Pending { Due = time + Range(PairMin, PairMax), Bird = other, Clip = PickClip(calls, ref lastClip) };
                    }
                    groundIn = Range(MinGap, MaxGap);
                }
            }
            return n;
        }

        void Flush(IReadOnlyList<FlockLogic.Bird> birds, int taker, Call[] into, ref int n)
        {
            quietLeft = QuietAfterFlush;
            pendingCount = 0;
            groundIn = Range(MinGap, MaxGap);   // the ground starts again after the quiet, from a fresh draw
            if (flushes > 0 && n < into.Length)
            {
                int clip = PickClip(flushes, ref lastFlush);
                into[n++] = Make(true, clip, taker, birds[taker].Position);
            }
            if (calls <= 0) return;
            int flying = 0;
            for (int i = 0; i < birds.Count; i++) if (birds[i].Act == FlockLogic.Act.Fly) flying++;
            int singles = 1 + (Next() < 0.5f ? 1 : 0);
            float at = time + Range(FlushSinglesMin, 0.25f);
            for (int s = 0; s < singles && pendingCount < Capacity; s++)
            {
                // from a bird that is flying now, the later one after the earlier
                int pick = Mathf.Min((int)(Next() * Mathf.Max(1, flying)), Mathf.Max(0, flying - 1)), bird = taker;
                for (int i = 0; i < birds.Count; i++)
                    if (birds[i].Act == FlockLogic.Act.Fly) { bird = i; if (pick-- == 0) break; }
                pending[pendingCount++] = new Pending { Due = at, Bird = bird, Clip = PickClip(calls, ref lastClip) };
                at = Range(at - time + 0.05f, FlushSinglesMax) + time;
            }
        }

        /// <summary>A random grounded bird other than <paramref name="not"/>.</summary>
        int Grounded(IReadOnlyList<FlockLogic.Bird> birds, int grounded, int not)
        {
            int pool = not >= 0 && OnGround(birds[not].Act) ? grounded - 1 : grounded;
            int pick = Mathf.Min((int)(Next() * pool), pool - 1);
            for (int i = 0; i < birds.Count; i++)
            {
                if (i == not || !OnGround(birds[i].Act)) continue;
                if (pick-- == 0) return i;
            }
            return Mathf.Max(0, not);
        }

        /// <summary>Never the same clip twice in a row when there is a choice.</summary>
        int PickClip(int total, ref int last)
        {
            int clip;
            if (total <= 1) clip = 0;
            else
            {
                clip = Mathf.Min((int)(Next() * (total - 1)), total - 2);
                if (last >= 0 && clip >= last) clip++;
            }
            last = clip;
            return clip;
        }

        Call Make(bool flush, int clip, int bird, Vector3 at)
        {
            float d = at.magnitude;
            return new Call(flush, clip, bird, GainDbAt(d) - Range(0f, MaxExtraFade), PanOf(at), CutoffAt(d), Range(0.95f, 1.05f));
        }
    }
}
