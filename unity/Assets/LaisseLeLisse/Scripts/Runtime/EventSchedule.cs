namespace LaisseLeLisse
{
    /// <summary>Draws the next one-off event (a gull): when, which recording, and how it is heard. Never the same variant twice
    /// in a row when there is a choice.</summary>
    public sealed class EventSchedule
    {
        public struct Shot { public float Delay; public int Variant; public float Pan, GainDb, CutoffHz, Pitch; }

        readonly System.Random _rng;
        int _previous = -1;

        public EventSchedule(int seed)
        {
            _rng = new System.Random(seed);
        }

        float Range(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        public Shot Next(float minSeconds, float maxSeconds, int variants)
        {
            var shot = new Shot
            {
                Delay = Range(minSeconds, maxSeconds),
                Variant = 0,
                Pan = Range(-0.7f, 0.7f),
                GainDb = Range(-8f, 0f),
                CutoffHz = Range(2500f, 9000f),
                Pitch = Range(0.94f, 1.06f),
            };
            if (variants > 1)
            {
                int v = _rng.Next(variants - 1);   // skip the previous one
                if (_previous >= 0 && v >= _previous) v++;
                shot.Variant = v;
            }
            _previous = shot.Variant;
            return shot;
        }
    }
}
