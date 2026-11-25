using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Where a sail is, second by second (plan 23): crossings of the horizon chained forever, each one a straight chord between
    /// the two edge azimuths at a drawn distance, each followed by a pause. Pure, deterministic, drawn from its own
    /// <see cref="System.Random"/>; nothing here touches the layout's streams.
    /// </summary>
    public sealed class SailCourse
    {
        public const float EdgeDeg = 42f;
        public const float MinDistance = 320f, MaxDistance = 420f;   // by eye (2026-11-20): at 450 to 600 m the sail was a smudge of ten pixels, lost in the far blur
        public const float MinCrossing = 840f, MaxCrossing = 1020f, MinPause = 240f, MaxPause = 720f, MinFirstDelay = 60f, MaxFirstDelay = 300f;

        public readonly struct State
        {
            public readonly bool Visible;
            public readonly Vector3 Position;
            public readonly float HeadingDeg;
            public readonly bool Tanned;
            public readonly int Crossing;
            public State(bool visible, Vector3 position, float headingDeg, bool tanned, int crossing)
            { Visible = visible; Position = position; HeadingDeg = headingDeg; Tanned = tanned; Crossing = crossing; }
        }

        struct Cycle
        {
            public double Start, Duration, End;   // End = Start + Duration + the pause after it
            public bool LeftToRight, Tanned;
            public float Distance;
        }

        readonly System.Random rng;
        readonly System.Random firstRng;
        readonly bool underWay;
        readonly List<Cycle> cycles = new List<Cycle>();
        int approved = -1;       // crossings up to this index have been allowed to start
        int denied = int.MaxValue;   // this crossing and every later one never shows
        int cursor;

        public SailCourse(int seed, bool underWay)
        {
            this.underWay = underWay;
            rng = new System.Random(seed);
            firstRng = new System.Random(unchecked(seed ^ 0x6A09E667));   // the first start has a stream of its own: the crossings' order of draws stays as specified
        }

        Cycle Draw(double start)
        {
            var c = new Cycle { Start = start };
            c.LeftToRight = rng.NextDouble() < 0.5;
            c.Distance = Mathf.Lerp(MinDistance, MaxDistance, (float)rng.NextDouble());
            c.Duration = MinCrossing + rng.NextDouble() * (MaxCrossing - MinCrossing);
            c.Tanned = rng.NextDouble() < 0.2;
            double pause = MinPause + rng.NextDouble() * (MaxPause - MinPause);
            c.End = start + c.Duration + pause;
            return c;
        }

        void Extend(int index)
        {
            while (cycles.Count <= index)
            {
                if (cycles.Count == 0)
                {
                    // the duration is needed to place an under-way start, so draw with a provisional start then move it
                    var c = Draw(0);
                    double first = underWay
                        ? -(0.1 + 0.8 * firstRng.NextDouble()) * c.Duration
                        : MinFirstDelay + firstRng.NextDouble() * (MaxFirstDelay - MinFirstDelay);
                    double pause = c.End - c.Duration;
                    c.Start = first; c.End = first + c.Duration + pause;
                    cycles.Add(c);
                }
                else cycles.Add(Draw(cycles[cycles.Count - 1].End));
            }
        }

        /// <summary>The second, since the visit began, at which the first crossing is half over (smoke only).</summary>
        public double FirstCrossingMid()
        {
            Extend(0);
            return cycles[0].Start + 0.5 * cycles[0].Duration;
        }

        /// <param name="seconds">Since the visit began.</param>
        /// <param name="mayStart">Asked with the start second of a crossing that has not yet begun when it does; false stops it and all later ones. A crossing under way is never asked.</param>
        public State At(double seconds, Func<double, bool> mayStart = null)
        {
            if (seconds < 0) seconds = 0;
            if (cursor > 0 && cycles[cursor].Start > seconds) cursor = 0;
            while (true)
            {
                Extend(cursor);
                if (cycles[cursor].End > seconds) break;
                cursor++;
            }
            var cy = cycles[cursor];
            if (seconds < cy.Start || seconds >= cy.Start + cy.Duration) return new State(false, default, 0f, cy.Tanned, cursor);

            // a crossing that has begun: every one up to it must have been allowed
            for (int k = approved + 1; k <= cursor && cursor < denied; k++)
            {
                Extend(k);
                if (cycles[k].Start > 0 && mayStart != null && !mayStart(cycles[k].Start)) { denied = k; break; }
                approved = k;
            }
            if (cursor >= denied) return new State(false, default, 0f, cy.Tanned, cursor);

            double u = (seconds - cy.Start) / cy.Duration;
            float az = (float)((cy.LeftToRight ? -1 : 1) * EdgeDeg * (1 - 2 * u));
            float a = az * Mathf.Deg2Rad;
            var p = new Vector3(Mathf.Tan(a) * cy.Distance, 0f, cy.Distance);
            return new State(true, p, cy.LeftToRight ? 90f : -90f, cy.Tanned, cursor);
        }
    }
}
