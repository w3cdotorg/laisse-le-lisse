using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Where a thing set down stays (plan 22): sweep it down, flat, onto what is under it, and say whether its centre
    /// lies over the seat of a support that lies flat. Things are seated by this rule and fall by physics.
    /// </summary>
    public static class StackSeat
    {
        /// <summary>Of the support's half size, the ellipse inside which a centre is seated.</summary>
        public const float SeatFraction = 0.45f;
        /// <summary>Of the support's half size, the wider ellipse inside which the hand seats a thing set down (spec §2: no precision asked).</summary>
        public const float ReachFraction = 0.8f;
        public const float MaxSupportTiltDegrees = 20f;
        /// <summary>Metres: what a thing lifted off its support is held clear by.</summary>
        public const float ReleaseGap = 0.004f;

        /// <summary>Y: the world height of the thing's origin when it touches. Support is null on the sand or on anything that is not a FoundView.</summary>
        public readonly struct Probe
        {
            public readonly bool Hit;
            public readonly float Y;
            public readonly FoundView Support;
            public Probe(bool hit, float y, FoundView support) { Hit = hit; Y = y; Support = support; }
        }

        /// <summary>
        /// The thing is posed at (at.x, the higher of at.y and the sand, + fromHeight, at.z) with <paramref name="flat"/>, given a convex
        /// enabled collider and a temporary kinematic Rigidbody, swept straight down, then put back exactly as it was
        /// (pose, collider.enabled, no Rigidbody). Its collider may stay convex.
        /// </summary>
        public static Probe SweepDown(FoundView thing, Vector3 at, Quaternion flat, float fromHeight = 0.4f)
        {
            if (thing == null || !thing.Ready) return default;
            var collider = thing.GetComponent<MeshCollider>();
            if (collider == null || collider.sharedMesh == null) return default;

            var tr = thing.transform;
            var position = tr.position; var rotation = tr.rotation;
            var wasEnabled = collider.enabled;
            var ownBody = tr.GetComponent<Rigidbody>();
            Rigidbody rb = ownBody;
            Probe result = default;
            try
            {
                var startY = Mathf.Max(at.y, SandRelief.Height(at.x, at.z)) + fromHeight;
                tr.SetPositionAndRotation(new Vector3(at.x, startY, at.z), flat);
                collider.convex = true;
                collider.enabled = true;
                if (rb == null) rb = tr.gameObject.AddComponent<Rigidbody>();
                var wasKinematic = rb.isKinematic;
                rb.isKinematic = true;
                Physics.SyncTransforms();
                if (rb.SweepTest(Vector3.down, out var hit, startY + 1f, QueryTriggerInteraction.Ignore))
                {
                    var support = hit.collider != null ? hit.collider.GetComponent<FoundView>() : null;
                    result = new Probe(true, startY - hit.distance, support);
                }
                if (ownBody != null) rb.isKinematic = wasKinematic;
            }
            finally
            {
                if (ownBody == null && rb != null) Object.DestroyImmediate(rb);
                tr.SetPositionAndRotation(position, rotation);
                collider.enabled = wasEnabled;
                Physics.SyncTransforms();
            }
            return result;
        }

        /// <summary>
        /// The highest point met by five rays cast down from just above <paramref name="at"/>: the middle and 0.7 of each half extent along x
        /// and along z. The sand counts (its collider, and its height where the scene has no collider). The thing in hand has its collider off.
        /// </summary>
        public static float TopUnder(Vector3 at, Vector2 halfExtents)
        {
            float top = SandRelief.Height(at.x, at.z);
            Physics.SyncTransforms();
            float height = 0.5f;
            var origin = Mathf.Max(at.y, top) + height;
            for (int i = 0; i < 5; i++)
            {
                float dx = i == 1 ? 0.7f * halfExtents.x : i == 2 ? -0.7f * halfExtents.x : 0f;
                float dz = i == 3 ? 0.7f * halfExtents.y : i == 4 ? -0.7f * halfExtents.y : 0f;
                var from = new Vector3(at.x + dx, origin, at.z + dz);
                top = Mathf.Max(top, SandRelief.Height(from.x, from.z));
                if (Physics.Raycast(from, Vector3.down, out var hit, height + 1f, ~0, QueryTriggerInteraction.Ignore)) top = Mathf.Max(top, hit.point.y);
            }
            return top;
        }

        /// <summary>The support lies flat enough, and the centre lies over its seat (xz, in the support's own yawed axes).</summary>
        public static bool Seats(Vector3 centre, Vector3 supportCentre, Quaternion supportRotation, Vector3 supportSize)
            => Inside(SeatFraction, centre, supportCentre, supportRotation, supportSize);

        /// <summary>Like <see cref="Seats"/> with <see cref="ReachFraction"/>: the hand moves a centre that reaches onto the seat (<see cref="IntoSeat"/>).</summary>
        public static bool Reaches(Vector3 centre, Vector3 supportCentre, Quaternion supportRotation, Vector3 supportSize)
            => Inside(ReachFraction, centre, supportCentre, supportRotation, supportSize);

        static bool Inside(float fraction, Vector3 centre, Vector3 supportCentre, Quaternion supportRotation, Vector3 supportSize)
        {
            if (Vector3.Angle(supportRotation * Vector3.up, Vector3.up) > MaxSupportTiltDegrees) return false;
            var local = Quaternion.Inverse(Flat(supportRotation)) * (centre - supportCentre);
            var hx = fraction * supportSize.x * 0.5f;
            var hz = fraction * supportSize.z * 0.5f;
            if (hx <= 0f || hz <= 0f) return false;
            return (local.x * local.x) / (hx * hx) + (local.z * local.z) / (hz * hz) <= 1f;
        }

        /// <summary>
        /// The centre moved (xz only, y kept) along the line to the support's centre until it lies on 0.98 of the <see cref="SeatFraction"/> ellipse,
        /// so that <see cref="Seats"/> is true of the result; unchanged when it already lies inside.
        /// </summary>
        public static Vector3 IntoSeat(Vector3 centre, Vector3 supportCentre, Quaternion supportRotation, Vector3 supportSize)
        {
            var yaw = Flat(supportRotation);
            var local = Quaternion.Inverse(yaw) * (centre - supportCentre);
            var hx = SeatFraction * supportSize.x * 0.5f;
            var hz = SeatFraction * supportSize.z * 0.5f;
            if (hx <= 0f || hz <= 0f) return centre;
            var q = (local.x * local.x) / (hx * hx) + (local.z * local.z) / (hz * hz);
            if (q <= 1f) return centre;
            var k = 0.98f / Mathf.Sqrt(q);
            var movedLocal = new Vector3(local.x * k, local.y, local.z * k);
            return supportCentre + yaw * movedLocal;
        }

        /// <summary>Euler(0, yaw, 0) of a rotation.</summary>
        public static Quaternion Flat(Quaternion rotation) => Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);

        /// <summary>
        /// The gap between two colliders in metres: negative (minus the depth) when they overlap, else the distance between their closest
        /// points. A mesh collider that is not convex is made convex for the measure and put back (ComputePenetration and ClosestPoint
        /// need convex or primitive colliders): the hull of a hollow shell is then the measured shape.
        /// </summary>
        public static float Gap(Collider a, Collider b)
        {
            if (a == null || b == null) return float.MaxValue;
            var ma = a as MeshCollider; var mb = b as MeshCollider;
            bool madeA = ma != null && !ma.convex, madeB = mb != null && !mb.convex;
            try
            {
                if (madeA) ma.convex = true;
                if (madeB) mb.convex = true;
                Physics.SyncTransforms();
                if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out var depth)) return -depth;
                var p = a.ClosestPoint(b.bounds.center); var q = b.ClosestPoint(p);
                p = a.ClosestPoint(q); q = b.ClosestPoint(p);
                return Vector3.Distance(p, q);
            }
            finally
            {
                if (madeA) ma.convex = false;
                if (madeB) mb.convex = false;
            }
        }

        /// <summary>Metres: a thing closer than this to another is touching it.</summary>
        public const float TouchGap = 0.002f;

        /// <summary>
        /// The highest thing (by its bounds centre) that the thing touches: found by an overlap of its bounds grown by 3 mm, kept where the
        /// colliders overlap or lie within <see cref="TouchGap"/>. Null when it touches no other thing (the sand does not count).
        /// </summary>
        public static FoundView Touching(FoundView thing)
        {
            if (thing == null) return null;
            var collider = thing.GetComponent<Collider>();
            if (collider == null || !collider.enabled) return null;
            Physics.SyncTransforms();
            var bounds = collider.bounds;
            var near = Physics.OverlapBox(bounds.center, bounds.extents + Vector3.one * 0.003f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            FoundView best = null; var bestY = float.MinValue;
            foreach (var other in near)
            {
                if (other == collider) continue;
                var view = other.GetComponent<FoundView>();
                if (view == null || view == thing) continue;
                if (Gap(collider, other) > TouchGap) continue;
                if (other.bounds.center.y > bestY) { bestY = other.bounds.center.y; best = view; }
            }
            return best;
        }

        /// <summary>The thing whose collider a ray down from the thing's bounds centre meets first within its own height plus 5 mm; null for the sand, nothing, or anything else.</summary>
        public static FoundView Under(FoundView thing)
        {
            if (thing == null) return null;
            var collider = thing.GetComponent<Collider>();
            if (collider == null) return null;
            Physics.SyncTransforms();
            var bounds = collider.bounds;
            var hits = Physics.RaycastAll(bounds.center, Vector3.down, bounds.size.y + 0.005f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            var found = false;
            foreach (var h in hits)
            {
                if (h.collider == collider) continue;
                if (!found || h.distance < best.distance) { best = h; found = true; }
            }
            return found ? best.collider.GetComponent<FoundView>() : null;
        }
    }
}
