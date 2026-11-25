using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The tongue's spine on a stone (plan 27), a pure solve in world space: from the mouth to a bend at the contact, then the front laid on
    /// the surface. Built from the tip backward, so the root falls on the straight line toward the mouth wherever the length runs out.
    /// Rootward arc length sigma is measured from the start of the bend; the tip is at sigma = -laid.
    /// </summary>
    public static class TonguePose
    {
        public const float BendRadius = 0.009f;      // by eye, 2026-11-24
        public const float MaxSpread = 1.2f;         // by eye, 2026-11-24
        public const float MaxLaid = 0.03f;

        const float Tiny = 1e-12f;

        static Vector3 Norm(Vector3 v, Vector3 fallback)
        {
            float m2 = v.sqrMagnitude;
            return m2 > Tiny ? v / Mathf.Sqrt(m2) : fallback;
        }

        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        static float Finite(float v, float fallback) => float.IsNaN(v) ? fallback : v;

        /// <summary>
        /// Writes <see cref="TongueShape.Bones"/> bone origins, rotations (+z along the spine toward the tip, +y the top) and spreads
        /// (1 = rest). <paramref name="contact"/> and <paramref name="normal"/>: a point on the stone and its outward normal, the upper end
        /// of the laid part; <paramref name="up"/>: roughly up the stone's face; <paramref name="below"/>: surface points going down the
        /// face from the contact (may be empty); <paramref name="bend"/> 0 straight to 1 folded onto the surface; <paramref name="laid"/>:
        /// the length in front of the bend; <paramref name="press"/>: how much the laid part spreads.
        /// </summary>
        public static void Solve(Vector3 anchor, Vector3 contact, Vector3 normal, Vector3 up,
            ReadOnlySpan<Vector3> below, float bend, float laid, float press,
            Span<Vector3> points, Span<Quaternion> turns, Span<float> spreads)
        {
            int count = TongueShape.Bones;
            if (points.Length < count) throw new ArgumentException("points is shorter than TongueShape.Bones", nameof(points));
            if (turns.Length < count) throw new ArgumentException("turns is shorter than TongueShape.Bones", nameof(turns));
            if (spreads.Length < count) throw new ArgumentException("spreads is shorter than TongueShape.Bones", nameof(spreads));

            bend = Mathf.Clamp01(Finite(bend, 0f));
            laid = Mathf.Clamp(Finite(laid, 0f), 0f, MaxLaid);
            press = Mathf.Clamp01(Finite(press, 0f));
            // Nothing lies on the stone before the tongue bends onto it: at bend 0 the tip is at the contact whatever `laid` says (a straight
            // tongue laid "in front of" a bend that is not there would run into the stone), and the laid length grows with the bend.
            laid *= bend;
            float spacing = TongueShape.Length / TongueShape.Bones;

            // 1. The surface's frame at the contact.
            Vector3 n = Norm(normal, Norm(anchor - contact, Vector3.up));
            Vector3 tUp = Vector3.ProjectOnPlane(up, n);
            if (tUp.sqrMagnitude < 1e-8f) tUp = Vector3.ProjectOnPlane(Vector3.right, n);
            if (tUp.sqrMagnitude < 1e-8f) tUp = Vector3.ProjectOnPlane(Vector3.up, n);
            tUp = Norm(tUp, Vector3.up);
            float hq = TongueShape.HalfThickness(1f - laid / TongueShape.Length);   // the centreline rides half a thickness off the surface
            Vector3 q0 = contact + n * hq;

            // 2. The free part's heading (rootward) and the bend's axis.
            Vector3 f = Norm(anchor - q0, -tUp);
            Vector3 wRaw = Vector3.Cross(tUp, f);
            Vector3 w = wRaw.sqrMagnitude > 1e-8f ? wRaw / Mathf.Sqrt(wRaw.sqrMagnitude) : Norm(Vector3.Cross(tUp, n), Vector3.right);

            // 3. The heading at the start of the bend: f turned toward tUp by bend times the angle between them.
            float a0 = Vector3.SignedAngle(f, tUp, w);
            Vector3 g = Norm(Quaternion.AngleAxis(a0 * bend, w) * f, f);

            // 4. The arc.
            float r = Mathf.Max(BendRadius, hq);
            float theta = Mathf.Abs(a0 * bend) * Mathf.Deg2Rad;
            bool arced = theta > 1e-4f;
            float arc = arced ? r * theta : 0f;
            Vector3 m = Vector3.zero;                  // the direction the heading turns toward, perpendicular to g
            Vector3 arcEnd = q0;
            if (arced)
            {
                m = Norm(f - Vector3.Dot(f, g) * g, Vector3.Cross(w, g));
                arcEnd = q0 + (Mathf.Sin(theta) * g + (1f - Mathf.Cos(theta)) * m) * r;
            }

            // 6 first (the laid bones' offsets use it): spreads.
            float laidSpread = 1f + (MaxSpread - 1f) * press * bend;
            float easeLength = arc + 2f * spacing;
            for (int i = 0; i < count; i++)
            {
                float sigma = (TongueShape.Length - i * spacing) - laid;
                spreads[i] = sigma < 0f ? laidSpread : 1f + (laidSpread - 1f) * (1f - Smooth(sigma / easeLength));
            }

            for (int i = 0; i < count; i++)
            {
                float sigma = (TongueShape.Length - i * spacing) - laid;
                if (sigma >= 0f)
                {
                    Vector3 heading, pos;
                    if (arced && sigma < arc)
                    {
                        float phi = sigma / r;
                        pos = q0 + (Mathf.Sin(phi) * g + (1f - Mathf.Cos(phi)) * m) * r;
                        heading = Mathf.Cos(phi) * g + Mathf.Sin(phi) * m;
                    }
                    else { pos = arcEnd + f * (sigma - arc); heading = f; }
                    heading = Norm(heading, f);
                    points[i] = pos;
                    turns[i] = Look(heading, Vector3.Cross(heading, w), n);
                    continue;
                }

                // 5. The laid part, d in front of the bend.
                float d = -sigma;
                Vector3 straightPos = q0 - g * d;
                Quaternion straightTurn = Look(g, Vector3.Cross(g, w), n);
                if (below.Length == 0 || bend <= 0f)
                {
                    points[i] = straightPos; turns[i] = straightTurn;
                    continue;
                }
                Surface(contact, below, w, n, tUp, d, out Vector3 sp, out Vector3 sn, out Vector3 dir);
                float off = TongueShape.HalfThickness((float)i / TongueShape.Bones) / spreads[i];   // the centreline rides half a thickness off the face
                Vector3 surfacePos = sp + sn * off;
                Quaternion surfaceTurn = Look(-dir, -sn, n);
                // Right at the bend the laid part is the straight one, whatever the bend: a bone that passes from behind the bend to in
                // front of it keeps its place and its turn (blended by the bend alone it turned 20 degrees in one step at half the bend:
                // review, 2026-11-24). A bone's length further, it is on the face as far as the bend says.
                float onFace = bend * Smooth(d / spacing);
                Vector3 laidPos = Vector3.Lerp(straightPos, surfacePos, onFace);
                float clear = Vector3.Dot(laidPos - sp, sn);
                if (clear < off) laidPos += sn * (off - clear);        // never nearer the face than half its own thickness
                points[i] = laidPos;
                turns[i] = Quaternion.Slerp(straightTurn, surfaceTurn, onFace);
            }
        }

        // The rotation of a bone whose rootward heading is `heading`: +z toward the tip (-heading), +y the top.
        static Quaternion Look(Vector3 heading, Vector3 top, Vector3 fallbackTop)
        {
            Vector3 fwd = -heading;
            if (fwd.sqrMagnitude < Tiny) return Quaternion.identity;
            top = Norm(top, fallbackTop);
            return Quaternion.LookRotation(fwd, top);
        }

        // Walks [contact, below...] by arc length d (beyond its end, straight along its last segment): the point, the direction of
        // travel there (down the face) and the surface's outward normal. The direction turns evenly along each segment, from the
        // mean of it and the one before to the mean of it and the next: taken per segment it jumped at every point of the path, and
        // a bone sliding past one turned by the whole angle between two segments in a step (8 degrees on a 3 cm stone; 2026-11-24).
        static void Surface(Vector3 contact, ReadOnlySpan<Vector3> below, Vector3 w, Vector3 n, Vector3 tUp, float d,
            out Vector3 point, out Vector3 normal, out Vector3 dir)
        {
            Vector3 a = contact, prevDir = Vector3.zero, lastB = contact, lastDir = -tUp;
            bool any = false;
            float left = d;
            for (int k = 0; k < below.Length; k++)
            {
                Vector3 b = below[k];
                Vector3 seg = b - a;
                float len = seg.magnitude;
                if (len < 1e-7f) continue;                       // a repeated point: skip
                Vector3 sd = seg / len, next = sd;
                for (int j = k + 1; j < below.Length; j++)
                {
                    Vector3 s2 = below[j] - b;
                    if (s2.sqrMagnitude > 1e-14f) { next = s2.normalized; break; }
                }
                Vector3 atA = any ? Norm(prevDir + sd, sd) : sd, atB = Norm(sd + next, sd);
                if (left <= len)
                {
                    point = a + sd * left;
                    dir = Norm(Vector3.Lerp(atA, atB, left / len), sd);
                    normal = Outward(w, dir, n);
                    return;
                }
                left -= len;
                a = b; prevDir = sd; lastB = b; lastDir = atB; any = true;
            }
            if (!any) { point = contact - tUp * d; normal = n; dir = -tUp; return; }
            point = lastB + lastDir * left; dir = lastDir; normal = Outward(w, lastDir, n);
        }

        // The surface's normal where the path runs along dir: square to it and to the fold's axis, on the side the contact's normal is.
        static Vector3 Outward(Vector3 w, Vector3 dir, Vector3 n)
        {
            Vector3 v = Norm(Vector3.Cross(w, dir), n);
            return Vector3.Dot(v, n) < 0f ? -v : v;
        }
    }
}
