using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What makes a thing able to fall (plan 22): its mesh collider made convex and a Rigidbody, for as long as it falls.
    /// StackPhysics owns the bodies and steps them; a thing at rest has none.
    /// </summary>
    public sealed class FoundBody : MonoBehaviour
    {
        Rigidbody rb;
        bool falling;

        public FoundView View { get; private set; }
        public bool Falling => falling;
        /// <summary>Seconds this fall has been simulated.</summary>
        public float AwakeSeconds { get; internal set; }
        internal Rigidbody Body => rb;

        /// <summary>Relative speed in m/s of an impact, and the other collider.</summary>
        internal event Action<FoundBody, float, Collider> Knocked;

        /// <summary>
        /// A no-op, kept for its callers. The convex hull used to be cooked on a pool thread, which raced the main thread's change of the
        /// same collider (an Editor crash). The cook takes about 2 ms (measured: ten pebbles, 1.95 to 2.79 ms), so <see cref="Fall"/> and
        /// <see cref="StackSeat.SweepDown"/> make the collider convex on the main thread when they need it: no thread, nothing to wait for.
        /// </summary>
        public static void Prepare(FoundView view) { }

        /// <summary>Null for a view that is not Ready.</summary>
        public static FoundBody Fall(FoundView view, Vector3 impulse = default)
        {
            if (view == null || !view.Ready) return null;
            var collider = view.GetComponent<MeshCollider>();
            if (collider == null || collider.sharedMesh == null) return null;

            var body = view.GetComponent<FoundBody>();
            if (body == null) body = view.gameObject.AddComponent<FoundBody>();
            if (body.falling) return body;

            collider.convex = true;
            collider.enabled = true;
            collider.sharedMaterial = StackSettings.Stone;

            var rb = view.gameObject.GetComponent<Rigidbody>();
            if (rb == null) rb = view.gameObject.AddComponent<Rigidbody>();
            rb.mass = StackSettings.Mass(view.Size);
            rb.linearDamping = StackSettings.LinearDamping;
            rb.angularDamping = StackSettings.AngularDamping;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.useGravity = true;
            rb.isKinematic = false;
            if (impulse != Vector3.zero) rb.AddForce(impulse, ForceMode.Impulse);

            body.View = view;
            body.rb = rb;
            body.falling = true;
            body.AwakeSeconds = 0f;
            return body;
        }

        /// <summary>The Rigidbody goes at once; the collider stays convex and enabled, the pose stays.</summary>
        public void Rest()
        {
            falling = false;
            if (rb != null) DestroyImmediate(rb);
            rb = null;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (falling) Knocked?.Invoke(this, collision.relativeVelocity.magnitude, collision.collider);
        }
    }
}
