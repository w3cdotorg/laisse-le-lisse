using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Steps PhysX by script, and only while something falls (plan 22): the project's simulation mode is Script, so
    /// nothing else steps. A thing that came to rest is static again.
    /// </summary>
    public sealed class StackPhysics : MonoBehaviour
    {
        readonly List<FoundBody> bodies = new List<FoundBody>();
        readonly List<FoundBody> rested = new List<FoundBody>();
        float accumulated;

        /// <summary>The view is falling now (it has a body here).</summary>
        public bool IsFalling(FoundView view) { if (view == null) return false; Purge(); for (int i = 0; i < bodies.Count; i++) if (bodies[i].View == view) return true; return false; }

        public int Falling { get { Purge(); return bodies.Count; } }

        /// <summary>After Rest(), once per fall.</summary>
        public event Action<FoundView> CameToRest;
        public event Action<FoundView, float, Collider> Knocked;

        /// <summary>FoundBody.Fall, listed; a view already falling is returned as it is. Null for a view that is not Ready.</summary>
        public FoundBody Drop(FoundView view, Vector3 impulse = default)
        {
            if (view == null) return null;
            Purge();
            var existing = bodies.Find(b => b.View == view);
            if (existing != null) return existing;
            var body = FoundBody.Fall(view, impulse);
            if (body == null) return null;
            body.Knocked += OnKnocked;
            bodies.Add(body);
            return body;
        }

        /// <summary>Rest() and unlisted, WITHOUT CameToRest (picked, kept, thrown).</summary>
        public void Release(FoundView view)
        {
            if (view == null) return;
            var body = bodies.Find(b => b != null && b.View == view);
            if (body == null) { Purge(); return; }
            Forget(body);
            body.Rest();
            Purge();
        }

        /// <summary>From the session's Update, with its clamped dt (this component has no Update of its own).</summary>
        public void Tick(float dt)
        {
            Purge();
            if (bodies.Count == 0) { accumulated = 0f; return; }
            accumulated += dt;
            int steps = 0;
            while (accumulated >= StackSettings.Step && steps < StackSettings.MaxStepsPerTick && bodies.Count > 0)
            {
                accumulated -= StackSettings.Step;
                StepOnce();
                steps++;
            }
            if (accumulated > StackSettings.Step) accumulated = 0f;   // behind: do not spiral
            if (bodies.Count == 0) accumulated = 0f;
        }

        /// <summary>Synchronous: steps until nothing falls or maxSeconds of simulation went by. Returns the steps taken.</summary>
        public int Settle(float maxSeconds)
        {
            int steps = 0;
            Purge();
            while (bodies.Count > 0 && steps * StackSettings.Step < maxSeconds)
            {
                StepOnce();
                steps++;
            }
            accumulated = 0f;
            return steps;
        }

        /// <summary>A new tide: every body Released.</summary>
        public void Clear()
        {
            var all = bodies.ToArray();
            bodies.Clear();
            accumulated = 0f;
            foreach (var b in all)
            {
                if (b == null) continue;
                b.Knocked -= OnKnocked;
                b.Rest();
            }
        }

        void StepOnce()
        {
            Physics.Simulate(StackSettings.Step);
            rested.Clear();
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                var b = bodies[i];
                if (b == null || b.View == null || b.Body == null) { bodies.RemoveAt(i); continue; }
                b.AwakeSeconds += StackSettings.Step;
                var rb = b.Body;
                if (rb.position.y < -1f || StackSettings.ShouldRest(rb.IsSleeping(), b.AwakeSeconds, rb.linearVelocity.magnitude))
                {
                    bodies.RemoveAt(i);
                    rested.Add(b);
                }
            }
            foreach (var b in rested)
            {
                var view = b.View;
                b.Knocked -= OnKnocked;
                b.Rest();
                CameToRest?.Invoke(view);
            }
            rested.Clear();
        }

        void Forget(FoundBody body)
        {
            body.Knocked -= OnKnocked;
            bodies.Remove(body);
        }

        void Purge()
        {
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                var b = bodies[i];
                if (b == null || b.View == null) bodies.RemoveAt(i);
            }
        }

        void OnKnocked(FoundBody body, float speed, Collider other)
        {
            if (body != null) RaiseKnocked(body.View, speed, other);
        }

        /// <summary>What FoundBody's forwarding calls; OnCollisionEnter is not delivered in EditMode, so the tests call it too.</summary>
        internal void RaiseKnocked(FoundView view, float speed, Collider other)
        {
            if (view != null) Knocked?.Invoke(view, speed, other);
        }
    }
}
