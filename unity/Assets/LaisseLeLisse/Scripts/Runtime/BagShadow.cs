using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>Where the bag hides the sand from the camera at rest (plan 14): pure, so a tide can keep its pebbles out of the bag's shadow.</summary>
    public static class BagShadow
    {
        /// <summary>True when the segment from <paramref name="eye"/> to <paramref name="point"/> passes through <paramref name="bag"/>; a point inside it is hidden.</summary>
        public static bool Hides(Bounds bag, Vector3 eye, Vector3 point)
        {
            if (bag.Contains(point)) return true;
            var along = point - eye; float distance = along.magnitude;
            if (distance < 1e-5f) return false;
            return bag.IntersectRay(new Ray(eye, along / distance), out float hit) && hit < distance;
        }
    }
}
