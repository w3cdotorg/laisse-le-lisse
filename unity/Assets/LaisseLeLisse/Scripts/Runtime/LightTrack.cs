using System;

namespace LaisseLeLisse
{
    /// <summary>Keyframes of <see cref="LightState"/> over minutes: clamped outside, linear between neighbours.</summary>
    public sealed class LightTrack
    {
        readonly float[] _minutes;
        readonly LightState[] _states;

        /// <summary>Keys in ascending minutes, at least one.</summary>
        public LightTrack(params (float minutes, LightState state)[] keys)
        {
            if (keys == null || keys.Length == 0) throw new ArgumentException("a track needs at least one key", nameof(keys));
            _minutes = new float[keys.Length]; _states = new LightState[keys.Length];
            for (var i = 0; i < keys.Length; i++)
            {
                if (i > 0 && keys[i].minutes <= keys[i - 1].minutes)
                    throw new ArgumentException("keys must be in strictly ascending minutes", nameof(keys));
                _minutes[i] = keys[i].minutes; _states[i] = keys[i].state;
            }
        }

        public float Start => _minutes[0];
        public float End => _minutes[_minutes.Length - 1];

        /// <summary>The state at a minute: the first or last key outside the track, a linear blend between neighbours.</summary>
        public LightState At(float minutes)
        {
            if (minutes <= Start) return _states[0];
            if (minutes >= End) return _states[_states.Length - 1];
            var i = 1;
            while (_minutes[i] < minutes) i++;
            var t = (minutes - _minutes[i - 1]) / (_minutes[i] - _minutes[i - 1]);
            return LightState.Lerp(_states[i - 1], _states[i], t);
        }
    }
}
