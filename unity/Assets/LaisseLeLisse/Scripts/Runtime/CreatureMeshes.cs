using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Hand-made meshes of the small lives (plan 23), one pure builder per part: each returns a NEW <see cref="Mesh"/> with normals
    /// and bounds, which the caller owns and destroys. Every size is a first guess for the look pass.
    /// </summary>
    public static class CreatureMeshes
    {
        public const int HopperSegments = 10, HopperSides = 10;
        public const float HopperWidth = 0.22f, HopperHeight = 0.28f, HopperBendDegrees = 35f, AntennaLength = 0.5f;

        /// <summary>
        /// A sandhopper of unit length along +z (head at +z, centred on the origin): a curved body of ten segments, an elliptic section
        /// widest <see cref="HopperWidth"/> and <see cref="HopperHeight"/> high, tapering to both ends and bent
        /// <see cref="HopperBendDegrees"/> down at the tail, plus two antennae <see cref="AntennaLength"/> long.
        /// </summary>
        public static Mesh Sandhopper()
        {
            var v = new List<Vector3>(); var tri = new List<int>();
            // Spine: z runs from the tail (-0.5) to the head (+0.5); the bend grows over the tail half.
            int rings = HopperSegments + 1;
            var spine = new Vector3[rings]; var up = new Vector3[rings];
            var p = new Vector3(0f, 0f, 0.5f);
            for (int i = 0; i < rings; i++)
            {
                float s = i / (float)HopperSegments;                 // 0 at the head, 1 at the tail
                float a = HopperBendDegrees * Mathf.Deg2Rad * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, s));
                spine[i] = p; up[i] = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                p += new Vector3(0f, -Mathf.Sin(a), -Mathf.Cos(a)) / HopperSegments;
            }
            var centre = Vector3.zero;
            for (int i = 0; i < rings; i++) centre += spine[i];
            centre /= rings; centre.x = 0f;
            for (int i = 0; i < rings; i++)
            {
                float s = i / (float)HopperSegments;
                float k = Mathf.Max(0.12f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.96f, s)));  // 0.12 at each end, 1 amidships
                for (int j = 0; j < HopperSides; j++)
                {
                    float th = j / (float)HopperSides * Mathf.PI * 2f;
                    v.Add(spine[i] - centre + Vector3.right * (Mathf.Cos(th) * HopperWidth * 0.5f * k) + up[i] * (Mathf.Sin(th) * HopperHeight * 0.5f * k));
                }
            }
            for (int i = 0; i < HopperSegments; i++)
                for (int j = 0; j < HopperSides; j++)
                {
                    int a = i * HopperSides + j, b = i * HopperSides + (j + 1) % HopperSides, c = a + HopperSides, d = b + HopperSides;
                    tri.Add(a); tri.Add(c); tri.Add(b);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            Cap(v, tri, 0, spine[0] - centre + new Vector3(0f, 0f, 0.01f), false);
            Cap(v, tri, HopperSegments * HopperSides, spine[HopperSegments] - centre + new Vector3(0f, -0.01f, -0.01f), true);
            // Antennae from the head, spread outward, rising a little.
            var head = spine[0] - centre;
            for (int side = -1; side <= 1; side += 2)
                Tube(v, tri, head + new Vector3(side * 0.02f, 0.02f, 0.01f), new Vector3(side * 0.35f, 0.2f, 0.9f).normalized * AntennaLength, 0.012f);
            var m = new Mesh { name = "Sandhopper" };
            m.SetVertices(v); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ---- The sanderling (metres, facing +z, feet at y = 0) ----
        public const float BirdLength = 0.15f, BirdWidth = 0.055f, BirdDepth = 0.05f, BirdBelly = 0.035f;
        public const float BirdLegLength = 0.035f, BirdLegThick = 0.002f, BirdWingLength = 0.17f, BirdWingWidth = 0.05f;
        // By eye (2026-11-20, plan 23 look pass): the head is a 2.5 cm ball (it was a 5.6 cm one: a radius read as a diameter) sitting on
        // the front of the back, and the body is a plump teardrop, not a cone.
        public const float HeadRadius = 0.0125f, BillLength = 0.024f, BillRadius = 0.0028f;
        /// <summary>The head's centre: over the front of the body, a little higher than the back.</summary>
        public static readonly Vector3 BirdHeadCentre = new Vector3(0f, BirdBelly + 0.92f * BirdDepth + 0.004f, 0.5f * BirdLength - 0.012f);

        // The body's half-girth along its length, 0 at the breast's tip to 1 at the tail's (by eye): round breast, widest a third of the way back,
        // a long taper to a narrow tail that the folded wings' tips cross.
        static readonly float[] BodyProfile = { 0f, 0.55f, 0.78f, 0.91f, 0.98f, 1f, 0.99f, 0.95f, 0.89f, 0.81f, 0.72f, 0.62f, 0.52f, 0.42f, 0.33f, 0.25f, 0.18f, 0.12f, 0.07f };

        static float Profile(float s)
        {
            float f = Mathf.Clamp01(s) * (BodyProfile.Length - 1);
            int i = Mathf.Min((int)f, BodyProfile.Length - 2);
            return Mathf.Lerp(BodyProfile[i], BodyProfile[i + 1], Mathf.SmoothStep(0f, 1f, f - i));
        }

        /// <summary>
        /// The body: a lathe along z from the breast (+z) to the tail tip (-z), 0.15 long, 0.055 wide, 0.05 deep, its underside 0.035 above
        /// the ground; the belly rounder than the back, the tail lifted a little. uv.y runs 0 at the belly to 1 at the back.
        /// </summary>
        public static Mesh BirdBody()
        {
            const int rings = 24, sides = 16;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float cy = BirdBelly + 0.58f * BirdDepth;            // the deeper belly (0.58 of the depth) still ends at BirdBelly
            for (int i = 0; i <= rings; i++)
            {
                float s = i / (float)rings;                      // 0 breast, 1 tail tip
                float z = 0.5f * BirdLength - s * BirdLength;
                float k = Profile(s);
                float cyRing = cy + 0.18f * BirdDepth * Mathf.SmoothStep(0f, 1f, (s - 0.45f) / 0.55f);   // the tail lifts a little
                for (int j = 0; j <= sides; j++)
                {
                    float th = j / (float)sides * Mathf.PI * 2f;
                    float sn = Mathf.Sin(th), cs = Mathf.Cos(th);
                    float up = sn > 0f ? 0.42f : 0.58f;          // a flatter back, a deeper belly
                    v.Add(new Vector3(cs * 0.5f * BirdWidth * k, cyRing + sn * 2f * up * 0.5f * BirdDepth * k, z));
                    uv.Add(new Vector2(j / (float)sides, 0.5f + 0.5f * sn));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                    tri.Add(a); tri.Add(b); tri.Add(c);
                    tri.Add(b); tri.Add(d); tri.Add(c);
                }
            var m = new Mesh { name = "BirdBody" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            if (!FacesOutward(m)) Flip(m);
            return m;
        }

        /// <summary>The head (submesh 0: a 0.025 ball at <see cref="BirdHeadCentre"/>, pale grey above, white below) and the bill (submesh 1: a thin cone, 0.024 long, a little down-curved).</summary>
        public static Mesh BirdHead()
        {
            const int rings = 10, sides = 14;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); var bill = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float la = Mathf.PI * (i / (float)rings - 0.5f);
                for (int j = 0; j <= sides; j++)
                {
                    float th = j / (float)sides * Mathf.PI * 2f;
                    v.Add(BirdHeadCentre + new Vector3(Mathf.Cos(la) * Mathf.Cos(th), Mathf.Sin(la), 1.08f * Mathf.Cos(la) * Mathf.Sin(th)) * HeadRadius);
                    uv.Add(new Vector2(j / (float)sides, Mathf.Lerp(0.1f, 0.64f, i / (float)rings)));   // the body's gradient: white throat, grey crown
                }
            }
            int row = sides + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                    tri.Add(a); tri.Add(c); tri.Add(b);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            // The bill: from inside the face, ahead and a little down, in two segments for the droop.
            var root = BirdHeadCentre + new Vector3(0f, -0.002f, HeadRadius * 0.85f);
            var mid = root + new Vector3(0f, -0.0015f, 0.55f * BillLength);
            var tip = mid + new Vector3(0f, -0.003f, 0.45f * BillLength);
            int b0 = v.Count;
            for (int j = 0; j < 5; j++)
            {
                float th = j / 5f * Mathf.PI * 2f;
                v.Add(root + new Vector3(Mathf.Cos(th), 0.8f * Mathf.Sin(th), 0f) * BillRadius); uv.Add(Vector2.zero);
            }
            for (int j = 0; j < 5; j++)
            {
                float th = j / 5f * Mathf.PI * 2f;
                v.Add(mid + new Vector3(Mathf.Cos(th), 0.8f * Mathf.Sin(th), 0f) * (0.5f * BillRadius)); uv.Add(Vector2.zero);
            }
            v.Add(tip); uv.Add(Vector2.zero);
            for (int j = 0; j < 5; j++)
            {
                int a = b0 + j, b = b0 + (j + 1) % 5, c = a + 5, d = b + 5;
                bill.Add(a); bill.Add(b); bill.Add(c); bill.Add(b); bill.Add(d); bill.Add(c);
                bill.Add(c); bill.Add(d); bill.Add(b0 + 10);
            }
            var m = new Mesh { name = "BirdHead", subMeshCount = 2 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.SetTriangles(bill, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>A leg: a thin four-sided tube 0.035 long, 0.002 thick, its pivot at the hip, hanging along -y.</summary>
        public static Mesh BirdLeg()
        {
            var v = new List<Vector3>(); var tri = new List<int>();
            float h = 0.5f * BirdLegThick;
            for (int k = 0; k < 2; k++)
                for (int j = 0; j < 4; j++)
                {
                    float th = j / 4f * Mathf.PI * 2f + Mathf.PI * 0.25f;
                    float r = k == 0 ? h * 1.2f : h;
                    v.Add(new Vector3(Mathf.Cos(th) * r * 1.4142f, -k * BirdLegLength, Mathf.Sin(th) * r * 1.4142f));
                }
            for (int j = 0; j < 4; j++)
            {
                int a = j, b = (j + 1) % 4, c = a + 4, d = b + 4;
                tri.Add(a); tri.Add(b); tri.Add(c);
                tri.Add(b); tri.Add(d); tri.Add(c);
            }
            tri.Add(0); tri.Add(2); tri.Add(1); tri.Add(0); tri.Add(3); tri.Add(2);
            tri.Add(4); tri.Add(5); tri.Add(6); tri.Add(4); tri.Add(6); tri.Add(7);
            var m = new Mesh { name = "BirdLeg" };
            m.SetVertices(v); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            if (!FacesOutward(m)) Flip(m);
            return m;
        }

        /// <summary>A wing: a flat pointed blade 0.17 long along +x, 0.05 wide at the root (pivot), two-sided.</summary>
        public static Mesh BirdWing()
        {
            float hw = 0.5f * BirdWingWidth;
            var outline = new[]
            {
                new Vector3(0f, 0f, hw), new Vector3(0.07f, 0f, 0.75f * hw), new Vector3(BirdWingLength, 0f, -0.3f * hw),
                new Vector3(0.09f, 0f, -0.6f * hw), new Vector3(0f, 0f, -hw),
            };
            var v = new List<Vector3>(); var tri = new List<int>();
            foreach (var p in outline) v.Add(p + Vector3.up * 0.001f);
            foreach (var p in outline) v.Add(p - Vector3.up * 0.001f);
            for (int i = 1; i < 4; i++) { tri.Add(0); tri.Add(i); tri.Add(i + 1); }          // top, seen from +y
            for (int i = 1; i < 4; i++) { tri.Add(5); tri.Add(5 + i + 1); tri.Add(5 + i); }  // underside
            var uv = new List<Vector2>(); for (int i = 0; i < v.Count; i++) uv.Add(new Vector2(0.5f, 0.9f));   // the back's grey (no UV read the belly's white)
            var m = new Mesh { name = "BirdWing" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ---- The gull (plan 25; metres, facing +z, centred on the wings' root; wingspan 1.48 m; by eye, 2026-11-23) ----
        // By eye, 2026-11-23, seen from below at 60 to 90 pixels: what reads is the planform. The arm goes a little forward to the wrist and the
        // hand sweeps back from it; the body shows a head before the wings and a tail behind. As two straight plates in line it was a spindle.
        public const float GullBodyLength = 0.5f, GullBodyRadius = 0.06f, GullTailRadius = 0.03f;
        public const float GullInnerLength = 0.30f, GullOuterLength = 0.40f, GullRootChord = 0.22f, GullElbowChord = 0.17f, GullTipChord = 0.03f, GullWingThickness = 0.006f;
        public const float GullInnerSweep = -0.04f, GullOuterSweep = 0.16f;   // metres the tip's chord sits behind the root's: the arm forward, the hand back
        /// <summary>Where the wings' roots sit on the body, from the chest's centre: a little forward and half a body width out.</summary>
        public static readonly Vector3 GullShoulder = new Vector3(0.04f, 0.02f, 0.05f);

        /// <summary>A gull's body, 0.5 m: a capsule thick at the breast (+z) and thin at the tail, centred on the origin along z.</summary>
        public static Mesh GullBody()
        {
            var m = TaperedCapsule(GullBodyLength - GullTailRadius - GullBodyRadius, GullTailRadius, GullBodyRadius);
            var v = m.vertices;
            float shift = 0.5f * (GullBodyLength - GullTailRadius - GullBodyRadius) + 0.5f * (GullBodyRadius - GullTailRadius);
            for (int i = 0; i < v.Length; i++) { v[i].z -= shift; v[i].y *= 0.9f; }
            m.vertices = v;
            m.name = "GullBody";
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>The inner wing: a thin tapered plate 0.30 m along +x from its root (the pivot), the leading edge forward (+z), 0.2 m of chord at the root, 0.15 m at the tip. Two faces, 4 triangles.</summary>
        public static Mesh GullWingInner() => WingPlate("GullWingInner", GullInnerLength, GullRootChord, GullElbowChord, GullInnerSweep);

        /// <summary>The outer wing: 0.35 m along +x from the elbow (the pivot), 0.15 m of chord narrowing to 0.04 m, the tip swept back a little. Two faces, 4 triangles.</summary>
        public static Mesh GullWingOuter() => WingPlate("GullWingOuter", GullOuterLength, GullElbowChord, GullTipChord, GullOuterSweep);

        static Mesh WingPlate(string name, float length, float rootChord, float tipChord, float sweep)
        {
            float t = 0.5f * GullWingThickness;
            // Leading edge at z = +chord/2 (swept back by `sweep` at the tip), trailing edge at -chord/2.
            var top = new[]
            {
                new Vector3(0f, t, 0.5f * rootChord), new Vector3(length, t, 0.5f * tipChord - sweep),
                new Vector3(length, t, -0.5f * tipChord - sweep), new Vector3(0f, t, -0.5f * rootChord),
            };
            var v = new List<Vector3>();
            foreach (var p in top) v.Add(p);
            foreach (var p in top) v.Add(new Vector3(p.x, -t, p.z));
            var tri = new List<int> { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 };
            var uv = new List<Vector2>(); for (int i = 0; i < v.Count; i++) uv.Add(new Vector2(0.5f, 0.5f));
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ---- The hermit crab's segments (metres; the caller multiplies the units of the mouth's radius by it) ----
        public const int CapsuleSides = 8, CapsuleDomeRings = 3;

        /// <summary>
        /// A tapered capsule along +z: the joint at the origin, <paramref name="length"/> to the far end, <paramref name="baseRadius"/> at the
        /// joint and <paramref name="tipRadius"/> at the far end, each end closed by a dome of its own radius (so a chain's joints are round).
        /// uv.x runs round, uv.y from the joint's dome (0) to the far end's (1): the leg material's bands lie along it.
        /// </summary>
        public static Mesh TaperedCapsule(float length, float baseRadius, float tipRadius)
        {
            int profile = 2 * (CapsuleDomeRings + 1);
            var prof = new Vector2[profile];                 // (z, radius) from the base pole to the tip pole
            int n = 0;
            for (int i = 0; i <= CapsuleDomeRings; i++)
            {
                float a = 0.5f * Mathf.PI * i / CapsuleDomeRings;
                prof[n++] = new Vector2(-baseRadius * Mathf.Cos(a), baseRadius * Mathf.Sin(a));
            }
            for (int i = 0; i <= CapsuleDomeRings; i++)
            {
                float a = 0.5f * Mathf.PI * i / CapsuleDomeRings;
                prof[n++] = new Vector2(length + tipRadius * Mathf.Sin(a), tipRadius * Mathf.Cos(a));
            }
            float zLo = prof[0].x, zHi = prof[profile - 1].x;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < profile; i++)
                for (int j = 0; j <= CapsuleSides; j++)
                {
                    float th = j / (float)CapsuleSides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(th) * prof[i].y, Mathf.Sin(th) * prof[i].y, prof[i].x));
                    uv.Add(new Vector2(j / (float)CapsuleSides, Mathf.InverseLerp(zLo, zHi, prof[i].x)));
                }
            int row = CapsuleSides + 1;
            for (int i = 0; i < profile - 1; i++)
                for (int j = 0; j < CapsuleSides; j++)
                {
                    int a = i * row + j, b = a + 1, c = a + row, d = c + 1;
                    tri.Add(a); tri.Add(b); tri.Add(c);
                    tri.Add(b); tri.Add(d); tri.Add(c);
                }
            var m = new Mesh { name = "Segment" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            if (!FacesOutward(m)) Flip(m);
            return m;
        }

        // Closed lathes are built either way round; the normal of the first vertex says which, so flip when it points inward.
        static bool FacesOutward(Mesh m)
        {
            var vs = m.vertices; var ns = m.normals;
            var c = m.bounds.center;
            int n = 0, good = 0;
            for (int i = 0; i < vs.Length; i += 3)
            {
                var d = vs[i] - c; if (d.sqrMagnitude < 1e-10f) continue;
                n++; if (Vector3.Dot(d, ns[i]) > 0f) good++;
            }
            return n == 0 || good * 2 >= n;
        }

        static void Flip(Mesh m)
        {
            var t = m.triangles;
            for (int i = 0; i < t.Length; i += 3) { int a = t[i]; t[i] = t[i + 1]; t[i + 1] = a; }
            m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
        }

        // A fan closing the ring that starts at `first` onto `apexAt`; `flip` for the tail end, whose ring faces the other way.
        static void Cap(List<Vector3> v, List<int> tri, int first, Vector3 apexAt, bool flip)
        {
            int apex = v.Count; v.Add(apexAt);
            for (int j = 0; j < HopperSides; j++)
            {
                int a = first + j, b = first + (j + 1) % HopperSides;
                if (flip) { tri.Add(b); tri.Add(a); tri.Add(apex); } else { tri.Add(a); tri.Add(b); tri.Add(apex); }
            }
        }

        // A three-sided spike from `from` along `along`, `radius` at the root and a point at the end.
        static void Tube(List<Vector3> v, List<int> tri, Vector3 from, Vector3 along, float radius)
        {
            var d = along.normalized;
            var side = Vector3.Cross(d, Vector3.up).normalized; var upv = Vector3.Cross(side, d);
            int b = v.Count;
            for (int j = 0; j < 3; j++)
            {
                float th = j / 3f * Mathf.PI * 2f;
                v.Add(from + (side * Mathf.Cos(th) + upv * Mathf.Sin(th)) * radius);
            }
            v.Add(from + along);
            for (int j = 0; j < 3; j++) { tri.Add(b + (j + 1) % 3); tri.Add(b + j); tri.Add(b + 3); }
            tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
        }
    }
}
