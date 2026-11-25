using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A slow drift in [-1, 1]: the mean of two sines of long, drawn periods, so a layer's level never settles
    /// into a loop the ear could learn.</summary>
    public sealed class SlowWander
    {
        readonly float _w1, _w2, _p1, _p2;

        public SlowWander(int seed, int layer)
        {
            var rng = new System.Random(seed * 31 + layer);
            float period1 = 31f + (float)rng.NextDouble() * 16f;   // [31, 47] s
            float period2 = 61f + (float)rng.NextDouble() * 36f;   // [61, 97] s
            _w1 = 2f * Mathf.PI / period1;
            _w2 = 2f * Mathf.PI / period2;
            _p1 = (float)rng.NextDouble() * 2f * Mathf.PI;
            _p2 = (float)rng.NextDouble() * 2f * Mathf.PI;
        }

        public float At(float seconds)
        {
            // Double arithmetic: float sines lose their phase after an hour of seconds.
            double a = Math.Sin((double)_w1 * seconds + _p1);
            double b = Math.Sin((double)_w2 * seconds + _p2);
            return (float)((a + b) * 0.5);
        }
    }
}
