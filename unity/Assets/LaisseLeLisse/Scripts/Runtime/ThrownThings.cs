using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Whatever the hand has let go of (plan 18). Each body follows its precomputed <see cref="SkimPath"/>, says where it
    /// touched the water, goes under or comes down on the sand. No rigidbody, no physics step: a flight is a path.
    /// It never destroys a body: it raises <see cref="Gone"/> and the caller does. Flight records live in a pool that
    /// grows only at <see cref="Launch"/>; <see cref="Tick"/> allocates nothing.
    /// </summary>
    public sealed class ThrownThings : MonoBehaviour
    {
        public const float SpinTurnsPerSecond = 9f, SinkSeconds = 0.35f, LevelSeconds = 0.12f;
        const float TumbleShare = 0.5f;        // a tumbling thing turns at half the spin of a flat one
        const float SinkDepth = 0.06f;

        sealed class Flight
        {
            public Transform Body;
            public SkimPath Path;
            public bool Flat;
            public float T;
            public int NextTouch;
            public Quaternion StartRotation;
            public float StartYaw;
            public Vector3 TumbleAxis;
            public int Generation;      // bumped when the record is recycled: a stepping Advance sees its flight was ended under it
            public int LaunchTick;
        }

        readonly List<Flight> active = new List<Flight>(8);
        readonly Stack<Flight> free = new Stack<Flight>(8);
        int tick;       // counts Ticks: a flight launched by a handler during one is stepped from the next

        /// <summary>Where, which bounce (0 the first), horizontal speed arriving.</summary>
        public event System.Action<Vector3, int, float> Skipped;
        /// <summary>Where, how many skips came before (0 for a stone that sinks at its first touch), horizontal speed arriving.</summary>
        public event System.Action<Vector3, int, float> Sank;
        /// <summary>On the sand (OnSand or Fluttered): the body is the caller's again.</summary>
        public event System.Action<Transform, Vector3, SkimEnd> Landed;
        /// <summary>Sunk and out of sight: the caller destroys it.</summary>
        public event System.Action<Transform> Gone;

        public int InFlight => active.Count;

        /// <summary>Flights that reach the water: every flight whose path does not end <see cref="SkimEnd.Fluttered"/> (a feather fluttering
        /// down two metres away is not at sea). <see cref="SeaGaze"/> looks out to sea for these only.</summary>
        public int AtSea
        {
            get
            {
                int n = 0;
                for (int i = 0; i < active.Count; i++) if (active[i].Path != null && active[i].Path.End != SkimEnd.Fluttered) n++;
                return n;
            }
        }

        /// <summary>flat: it spins level about the vertical; else it tumbles.</summary>
        /// <summary>False for a null body or path and for a body that is already flying.</summary>
        public bool Launch(Transform body, SkimPath path, bool flat)
        {
            if (body == null || path == null) return false;
            for (int i = 0; i < active.Count; i++) if (active[i].Body == body) return false;
            var f = free.Count > 0 ? free.Pop() : new Flight();
            f.Body = body; f.Path = path; f.Flat = flat;
            f.T = 0f; f.NextTouch = 0; f.LaunchTick = tick;
            f.StartRotation = body.rotation;
            f.StartYaw = body.eulerAngles.y;
            f.TumbleAxis = new Vector3(0.62f, 0.48f, 0.61f).normalized;
            active.Add(f);
            body.position = path.PositionAt(0f);
            return true;
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (dt < 0f) dt = 0f;
            tick++;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (i >= active.Count) continue;      // a handler cleared the list under us
                var f = active[i];
                if (f.LaunchTick == tick) continue;   // launched by a handler during this very Tick
                if (f.Body == null) { active.RemoveAt(i); Recycle(f); continue; }   // destroyed from outside: nothing more to say
                Advance(f, i, dt);
            }
        }

        void Advance(Flight f, int index, float dt)
        {
            int generation = f.Generation;
            f.T += dt;
            var path = f.Path;
            var body = f.Body;
            float tf = Mathf.Min(f.T, path.Duration);

            body.position = path.PositionAt(tf);
            body.rotation = RotationAt(f, tf);

            // Every touch the clock has passed, once, in order, even when a long frame passes several.
            var touches = path.Touches;
            while (f.NextTouch < touches.Count && path.TouchTimes[f.NextTouch] <= f.T)
            {
                int i = f.NextTouch++;
                bool last = i == touches.Count - 1 && path.End == SkimEnd.Sank;
                if (last) Sank?.Invoke(touches[i], touches.Count - 1, path.TouchSpeeds[i]);
                else Skipped?.Invoke(touches[i], i, path.TouchSpeeds[i]);
                if (f.Generation != generation) return;   // a handler ended this flight (Clear): the record may already fly again
            }

            if (f.T < path.Duration) return;

            if (path.End == SkimEnd.Sank)
            {
                float s = Mathf.Clamp01((f.T - path.Duration) / SinkSeconds);
                body.position = path.EndPoint + Vector3.down * (SinkDepth * (s * s * (3f - 2f * s)));
                if (s < 1f) return;
                Remove(f, index);
                Gone?.Invoke(body);
            }
            else
            {
                body.position = path.EndPoint;
                var end = path.End; var at = path.EndPoint;
                Remove(f, index);
                Landed?.Invoke(body, at, end);
            }
        }

        void Remove(Flight f, int hint)
        {
            if (hint < active.Count && active[hint] == f) active.RemoveAt(hint);
            else active.Remove(f);
            Recycle(f);
        }

        void Recycle(Flight f) { f.Generation++; f.Body = null; f.Path = null; free.Push(f); }

        static Quaternion RotationAt(Flight f, float t)
        {
            float level = Mathf.Clamp01(t / LevelSeconds);
            level = level * level * (3f - 2f * level);
            if (f.Path.End == SkimEnd.Fluttered)
            {
                // a feather or a moult sways down: level, rocking about two axes
                var flat = Quaternion.Slerp(f.StartRotation, Quaternion.Euler(0f, f.StartYaw, 0f), level);
                return flat * Quaternion.Euler(22f * Mathf.Sin(t * 6.3f), 0f, 28f * Mathf.Sin(t * 4.1f + 1f));
            }
            if (f.Flat)
            {
                var target = Quaternion.Euler(0f, f.StartYaw + 360f * SpinTurnsPerSecond * t, 0f);
                return Quaternion.Slerp(f.StartRotation, target, level);
            }
            return Quaternion.AngleAxis(360f * SpinTurnsPerSecond * TumbleShare * t, f.TumbleAxis) * f.StartRotation;
        }

        /// <summary>A new tide: Gone for everything still flying, at once.</summary>
        public void Clear()
        {
            while (active.Count > 0)
            {
                int last = active.Count - 1;
                var f = active[last];
                var body = f.Body;
                active.RemoveAt(last);
                Recycle(f);
                if (body != null) Gone?.Invoke(body);
            }
        }
    }
}
