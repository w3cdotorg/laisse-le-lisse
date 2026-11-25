using System;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    [TestFixture]
    public class TonguePoseTests
    {
        // Plan 27. An analytic stone (a sphere of 3 cm at the origin, then an ellipsoid 3 x 1.75 x 2.25 cm), the eye at (0, 0.05, -0.30)
        // looking toward +z, the mouth at (0, -0.12, -0.20): below the stone and toward the eye, the tongue arrives roughly head-on from below.
        const float Radius = 0.03f, EllipsoidB = 0.0175f, EllipsoidC = 0.0225f;
        const int N = TongueShape.Bones;
        const float Spacing = TongueShape.Length / TongueShape.Bones;
        static readonly Vector3 Eye = new Vector3(0f, 0.05f, -0.30f);
        static readonly Vector3 Mouth = new Vector3(0f, -0.12f, -0.20f);
        static readonly float[] Elevations = { -20f, 10f, 40f };   // degrees from the -z axis toward +y

        // ---- helpers

        static void Stone(bool ellipsoid, float phiDeg, out Vector3 contact, out Vector3 normal, out Vector3[] below)
        {
            below = new Vector3[8];
            float a = phiDeg * Mathf.Deg2Rad;
            Point(ellipsoid, a, out contact, out normal);
            for (int k = 0; k < below.Length; k++)
            {
                // 5 mm of arc further down: step the angle by 5 mm over the local speed of the curve
                Point(ellipsoid, a, out var p, out _);
                float speed = ellipsoid ? Mathf.Sqrt(EllipsoidB * EllipsoidB * Mathf.Cos(a) * Mathf.Cos(a) + EllipsoidC * EllipsoidC * Mathf.Sin(a) * Mathf.Sin(a)) : Radius;
                a -= 0.005f / speed;
                Point(ellipsoid, a, out below[k], out _);
            }
        }

        static void Point(bool ellipsoid, float a, out Vector3 p, out Vector3 n)
        {
            if (ellipsoid)
            {
                p = new Vector3(0f, EllipsoidB * Mathf.Sin(a), -EllipsoidC * Mathf.Cos(a));
                n = new Vector3(0f, Mathf.Sin(a) / EllipsoidB, -Mathf.Cos(a) / EllipsoidC).normalized;
            }
            else
            {
                p = Radius * new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a));
                n = p.normalized;
            }
        }

        // Positive outside, negative inside. Sphere: metres from the surface. Ellipsoid: the implicit value, (x/a)^2 + (y/b)^2 + (z/c)^2 - 1.
        static float Outside(bool ellipsoid, Vector3 p)
        {
            if (!ellipsoid) return p.magnitude - Radius;
            return (p.x / Radius) * (p.x / Radius) + (p.y / EllipsoidB) * (p.y / EllipsoidB) + (p.z / EllipsoidC) * (p.z / EllipsoidC) - 1f;
        }

        static float Sigma(int i, float laid) => (TongueShape.Length - i * Spacing) - laid;
        static float TOf(int i) => (float)i / TongueShape.Bones;
        static Vector3 Top(Quaternion q) => q * Vector3.up;
        static Vector3 Fwd(Quaternion q) => q * Vector3.forward;
        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        static bool Finite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);

        static Vector3 Mx(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        static void Run(Vector3 anchor, Vector3 contact, Vector3 normal, Vector3[] below, float bend, float laid, float press, out Vector3[] pts, out Quaternion[] turns, out float[] spreads)
        {
            pts = new Vector3[N]; turns = new Quaternion[N]; spreads = new float[N];
            TonguePose.Solve(anchor, contact, normal, Vector3.up, below, bend, laid, press, pts, turns, spreads);
        }

        static float Hq(float laid) => TongueShape.HalfThickness(1f - laid / TongueShape.Length);

        // ---- tests

        [Test]
        public void Constants_AreThePlansOnes()
        {
            Assert.That(TonguePose.BendRadius, Is.EqualTo(0.009f));
            Assert.That(TonguePose.MaxSpread, Is.EqualTo(1.2f));
            Assert.That(TonguePose.MaxLaid, Is.EqualTo(0.03f));
        }

        [Test]
        public void Solve_SpineKeepsTheTonguesLength()
        {
            Stone(false, 10f, out var c, out var n, out var below);
            Run(Mouth, c, n, below, 0f, 0f, 0f, out var p, out _, out _);
            float sum = Spacing;
            for (int i = 1; i < N; i++) sum += Vector3.Distance(p[i], p[i - 1]);
            Assert.That(sum, Is.EqualTo(TongueShape.Length).Within(0.02f * TongueShape.Length), "straight");
            foreach (float phi in Elevations)
            {
                Stone(false, phi, out c, out n, out below);
                Run(Mouth, c, n, below, 1f, 0.025f, 0f, out p, out _, out _);
                sum = Spacing;
                for (int i = 1; i < N; i++) sum += Vector3.Distance(p[i], p[i - 1]);
                Assert.That(sum, Is.EqualTo(TongueShape.Length).Within(0.04f * TongueShape.Length), "bent, phi " + phi);
            }
        }

        [Test]
        public void Solve_Straight_TheTipTouchesTheContact_TheTopFacesTheEye()
        {
            foreach (float phi in Elevations)
            {
                Stone(false, phi, out var c, out var n, out var below);
                Run(Mouth, c, n, below, 0f, 0f, 0f, out var p, out var q, out _);
                float hq = Hq(0f);
                var tip = p[N - 1] + Fwd(q[N - 1]) * Spacing;
                Assert.That(Vector3.Distance(tip, c), Is.LessThan(hq + 0.001f), "tip near the contact, phi " + phi);
                var Q = c + n * hq;
                Assert.That(Vector3.Distance(tip, Q), Is.LessThan(0.001f));
                var dir = (Mouth - Q).normalized;
                for (int i = 0; i < N; i++)
                {
                    Assert.That(Vector3.Cross(p[i] - Q, dir).magnitude, Is.LessThan(1e-4f), "bone " + i + " on the line toward the mouth");
                    Assert.That(Vector3.Dot(Top(q[i]), (Eye - p[i]).normalized), Is.GreaterThan(0f), "top faces the eye, bone " + i + " phi " + phi);
                }
            }
        }

        [Test]
        public void Solve_Laid_TheFrontLiesOnTheStone_TopAgainstIt()
        {
            const float laid = 0.025f;
            foreach (bool ell in new[] { false, true })
                foreach (float phi in Elevations)
                {
                    Stone(ell, phi, out var c, out var n, out var below);
                    Run(Mouth, c, n, below, 1f, laid, 0f, out var p, out var q, out _);
                    int count = 0;
                    for (int i = 0; i < N; i++)
                    {
                        if (Sigma(i, laid) >= -0.002f) continue;
                        count++;
                        float want = TongueShape.HalfThickness(TOf(i));
                        if (!ell)
                        {
                            Assert.That(Outside(false, p[i]), Is.EqualTo(want).Within(0.001f), "bone " + i + " phi " + phi);
                            Assert.That(Vector3.Dot(Top(q[i]), p[i].normalized), Is.LessThan(-0.7f), "top against the stone, bone " + i + " phi " + phi);
                        }
                        else
                        {
                            // distance to the ellipsoid, by its gradient: (implicit) / |grad|
                            var g = new Vector3(0f, 2f * p[i].y / (EllipsoidB * EllipsoidB), 2f * p[i].z / (EllipsoidC * EllipsoidC));
                            float dist = Outside(true, p[i]) / g.magnitude;
                            Assert.That(dist, Is.EqualTo(want).Within(0.0015f), "ellipsoid bone " + i + " phi " + phi);
                            Assert.That(Vector3.Dot(Top(q[i]), g.normalized), Is.LessThan(-0.7f), "ellipsoid top against the stone, bone " + i);
                        }
                    }
                    Assert.That(count, Is.GreaterThan(2));
                    Assert.That(p[N - 1].y, Is.LessThan(c.y), "the tip-most bone is below the contact");
                }
        }

        [Test]
        public void Solve_NoBoneInsideTheStone()
        {
            foreach (bool ell in new[] { false, true })
                foreach (float phi in Elevations)
                    foreach (float bend in new[] { 0f, 0.5f, 1f })
                        foreach (float laid in new[] { 0f, 0.015f, 0.03f })
                        {
                            Stone(ell, phi, out var c, out var n, out var below);
                            Run(Mouth, c, n, below, bend, laid, 0.5f, out var p, out _, out _);
                            // the ends of the bend are strict; in between, the blend of the straight and the surface versions may dip 2 mm
                            // (sphere, metres) or 0.25 (ellipsoid, implicit value: about 2 mm on its smallest axis)
                            float slack = bend > 0f && bend < 1f ? (ell ? -0.25f : -0.002f) : 0f;
                            for (int i = 0; i < N; i++)
                                Assert.That(Outside(ell, p[i]), Is.GreaterThanOrEqualTo(slack), $"ellipsoid {ell} phi {phi} bend {bend} laid {laid} bone {i}");
                        }
        }

        [Test]
        public void Solve_TheFreePart_TopFacesTheEye_HeadingToTheMouth()
        {
            const float laid = 0.025f;
            foreach (bool ell in new[] { false, true })
                foreach (float phi in Elevations)
                {
                    Stone(ell, phi, out var c, out var n, out var below);
                    Run(Mouth, c, n, below, 1f, laid, 0f, out var p, out var q, out _);
                    var tUp = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
                    float hq = Hq(laid);
                    var Q = c + n * hq;
                    float arc = Mathf.Max(TonguePose.BendRadius, hq) * Vector3.Angle((Mouth - Q).normalized, tUp) * Mathf.Deg2Rad;
                    int count = 0;
                    for (int i = 0; i < N; i++)
                    {
                        if (Sigma(i, laid) <= arc + Spacing) continue;
                        count++;
                        Assert.That(Vector3.Dot(Top(q[i]), (Eye - p[i]).normalized), Is.GreaterThan(0f), "top, bone " + i + " phi " + phi);
                        // The free part is straight and parallel to the line from the bend to the mouth (built from the tip backward, it
                        // passes beside the mouth by the bend's width: the bone-to-mouth direction is not the measure).
                        Assert.That(Vector3.Dot(Fwd(q[i]), (Mouth - Q).normalized), Is.LessThan(-0.9999f), "heading, bone " + i + " phi " + phi);
                    }
                    Assert.That(count, Is.GreaterThan(3));
                }
        }

        // The play's own geometry (review, 2026-11-24): the mouth 3.5 cm under the stone and 16 cm toward the eye, a front of 1.2 cm.
        // The front lies down as the bend goes from 0 to 1: a bone that passes from behind the bend to in front of it must not turn
        // in one step (the review found 25 degrees in a frame at half the bend), and nothing of the laid front may sink into the stone.
        [Test]
        public void Solve_AsTheFrontLiesDown_NoBoneJumps_AndNoneSinksIntoTheStone()
        {
            var mouth = new Vector3(0f, -0.035f, -0.16f);
            const float laid = 0.012f;
            foreach (float phi in new[] { -15f, 10f })
            {
                Stone(false, phi, out var c, out var n, out var below);
                Vector3[] lastP = null; Quaternion[] lastQ = null;
                for (int step = 0; step <= 100; step++)
                {
                    float bend = step / 100f;
                    Run(mouth, c, n, below, bend, laid, bend, out var p, out var q, out var s);
                    for (int i = 0; i < N; i++)
                    {
                        Assert.That(Outside(false, p[i]), Is.GreaterThan(-0.0003f), "inside the stone: bone " + i + " at bend " + bend + " phi " + phi);
                        if (lastP != null)
                        {
                            Assert.That(Quaternion.Angle(lastQ[i], q[i]), Is.LessThan(6f), "a turn in one step: bone " + i + " at bend " + bend + " phi " + phi);
                            Assert.That((lastP[i] - p[i]).magnitude, Is.LessThan(0.0015f), "a move in one step: bone " + i + " at bend " + bend + " phi " + phi);
                        }
                    }
                    lastP = p; lastQ = q;
                }
            }
        }

        [Test]
        public void Solve_HalfBent_TheSpineStillTurnsSmoothlyAlongItsLength()
        {
            foreach (float bend in new[] { 0.25f, 0.5f, 0.75f })
                foreach (float phi in Elevations)
                {
                    Stone(false, phi, out var c, out var n, out var below);
                    Run(Mouth, c, n, below, bend, 0.025f, 0f, out _, out var q, out _);
                    for (int i = 1; i < N; i++) Assert.That(Quaternion.Angle(q[i - 1], q[i]), Is.LessThan(45f), "bones " + (i - 1) + " and " + i + " at bend " + bend + " phi " + phi);
                }
        }

        [Test]
        public void Solve_TheBendTurnsSmoothly()
        {
            foreach (bool ell in new[] { false, true })
                foreach (float phi in Elevations)
                {
                    Stone(ell, phi, out var c, out var n, out var below);
                    Run(Mouth, c, n, below, 1f, 0.025f, 0f, out _, out var q, out _);
                    for (int i = 1; i < N; i++)
                        Assert.That(Quaternion.Angle(q[i - 1], q[i]), Is.LessThanOrEqualTo(45f), $"ellipsoid {ell} phi {phi} between bones {i - 1} and {i}");
                }
        }

        [Test]
        public void Solve_Press_SpreadsTheLaidPartOnly()
        {
            const float laid = 0.025f;
            Stone(false, 10f, out var c, out var n, out var below);
            Run(Mouth, c, n, below, 1f, laid, 1f, out _, out _, out var s);
            int laidCount = 0;
            for (int i = 0; i < N; i++)
                if (Sigma(i, laid) < 0f) { laidCount++; Assert.That(s[i], Is.EqualTo(TonguePose.MaxSpread).Within(1e-4f), "laid bone " + i); }
            Assert.That(laidCount, Is.GreaterThan(2));
            Assert.That(s[0], Is.EqualTo(1f).Within(1e-6f), "the root");
            for (int i = 1; i < N; i++) Assert.That(s[i - 1], Is.LessThanOrEqualTo(s[i] + 1e-6f), "non-increasing from the bend toward the root, bone " + i);
            Assert.That(s[N - 1], Is.EqualTo(TonguePose.MaxSpread).Within(1e-4f));
            Run(Mouth, c, n, below, 1f, laid, 0f, out _, out _, out s);
            for (int i = 0; i < N; i++) Assert.That(s[i], Is.EqualTo(1f).Within(1e-6f), "press 0, bone " + i);
            Run(Mouth, c, n, below, 0f, laid, 1f, out _, out _, out s);
            for (int i = 0; i < N; i++) Assert.That(s[i], Is.EqualTo(1f).Within(1e-6f), "bend 0 spreads nothing, bone " + i);
        }

        [Test]
        public void Solve_Mirrored_GivesTheMirror()
        {
            var anchor = new Vector3(0.02f, -0.12f, -0.20f);
            Stone(false, 15f, out var c, out var n, out var below);
            var rot = Quaternion.AngleAxis(15f, Vector3.up);
            c = rot * c; n = rot * n;
            for (int k = 0; k < below.Length; k++) below[k] = rot * below[k];
            var mb = new Vector3[below.Length];
            for (int k = 0; k < below.Length; k++) mb[k] = Mx(below[k]);
            foreach (float bend in new[] { 0.4f, 1f })
            {
                Run(anchor, c, n, below, bend, 0.025f, 0.7f, out var p, out var q, out var s);
                Run(Mx(anchor), Mx(c), Mx(n), mb, bend, 0.025f, 0.7f, out var mp, out var mq, out var ms);
                for (int i = 0; i < N; i++)
                {
                    Assert.That(Vector3.Distance(mp[i], Mx(p[i])), Is.LessThan(1e-5f), "point " + i + " bend " + bend);
                    Assert.That(Vector3.Distance(Fwd(mq[i]), Mx(Fwd(q[i]))), Is.LessThan(1e-4f), "forward " + i);
                    Assert.That(Vector3.Distance(Top(mq[i]), Mx(Top(q[i]))), Is.LessThan(1e-4f), "top " + i);
                    Assert.That(ms[i], Is.EqualTo(s[i]).Within(1e-6f));
                }
            }
        }

        [Test]
        public void Solve_BelowShorterThanLaid_ContinuesStraight_AndStaysFinite()
        {
            foreach (float phi in Elevations)
            {
                Stone(false, phi, out var c, out var n, out var all);
                var below = new[] { all[0], all[1] };   // 10 mm of surface, 30 mm laid
                Run(Mouth, c, n, below, 1f, 0.03f, 0.5f, out var p, out var q, out var s);
                for (int i = 0; i < N; i++)
                {
                    Assert.That(Finite(p[i]) && Finite(q[i]) && float.IsFinite(s[i]), Is.True, "bone " + i);
                    Assert.That(Outside(false, p[i]), Is.GreaterThanOrEqualTo(-0.001f), "bone " + i + " phi " + phi);
                }
            }
        }

        [Test]
        public void Solve_EmptyBelow_IsTheStraightVersion()
        {
            const float laid = 0.02f;
            Stone(false, 10f, out var c, out var n, out _);
            Run(Mouth, c, n, new Vector3[0], 1f, laid, 0.5f, out var p, out var q, out var s);
            var tUp = Vector3.ProjectOnPlane(Vector3.up, n).normalized;   // bend 1: the heading at the bend is up the face
            var Q = c + n * Hq(laid);
            int count = 0;
            for (int i = 0; i < N; i++)
            {
                Assert.That(Finite(p[i]) && Finite(q[i]) && float.IsFinite(s[i]), Is.True);
                float sigma = Sigma(i, laid);
                if (sigma >= 0f) continue;
                count++;
                Assert.That(Vector3.Distance(p[i], Q - tUp * (-sigma)), Is.LessThan(1e-4f), "laid bone " + i + " on the line Q - g d");
                Assert.That(Vector3.Dot(Fwd(q[i]), -tUp), Is.GreaterThan(0.999f), "pointing down the face, bone " + i);
            }
            Assert.That(count, Is.GreaterThan(2));
        }

        [Test]
        public void Solve_DegenerateInputs_StayFinite()
        {
            Stone(false, 10f, out var c, out var n, out var below);
            void Check(Vector3 anchor, Vector3 contact, Vector3 normal, Vector3 up, string what)
            {
                var p = new Vector3[N]; var q = new Quaternion[N]; var s = new float[N];
                foreach (float bend in new[] { 0f, 0.5f, 1f })
                {
                    TonguePose.Solve(anchor, contact, normal, up, below, bend, 0.025f, 1f, p, q, s);
                    for (int i = 0; i < N; i++) Assert.That(Finite(p[i]) && Finite(q[i]) && float.IsFinite(s[i]), Is.True, what + " bone " + i + " bend " + bend);
                }
            }
            Check(c, c, n, Vector3.up, "anchor == contact");
            Check(Mouth, c, Vector3.zero, Vector3.up, "normal zero");
            Check(Mouth, c, n, n, "up parallel to normal");
            Check(Mouth, c, n, Vector3.zero, "up zero");
            Check(c + n * Hq(0.025f), c, n, Vector3.up, "anchor on Q");
            Check(c + Vector3.up * 0.5f, c, n, Vector3.up, "anchor straight up the face");
            // out-of-range scalars are clamped
            var pp = new Vector3[N]; var qq = new Quaternion[N]; var ss = new float[N];
            TonguePose.Solve(Mouth, c, n, Vector3.up, below, -3f, 7f, 9f, pp, qq, ss);
            for (int i = 0; i < N; i++) Assert.That(Finite(pp[i]) && Finite(qq[i]) && float.IsFinite(ss[i]), Is.True);
        }

        [Test]
        public void Solve_OutputsTooShort_Throws()
        {
            Stone(false, 10f, out var c, out var n, out var below);
            var p = new Vector3[N]; var q = new Quaternion[N]; var s = new float[N];
            Assert.Throws<ArgumentException>(() => TonguePose.Solve(Mouth, c, n, Vector3.up, below, 1f, 0.02f, 0f, new Vector3[N - 1], q, s));
            Assert.Throws<ArgumentException>(() => TonguePose.Solve(Mouth, c, n, Vector3.up, below, 1f, 0.02f, 0f, p, new Quaternion[N - 1], s));
            Assert.Throws<ArgumentException>(() => TonguePose.Solve(Mouth, c, n, Vector3.up, below, 1f, 0.02f, 0f, p, q, new float[N - 1]));
        }

        // The meter of SeaGazeTests, with its control: nothing allocates in Solve.
        const long MeterNoise = 16384;
        static byte[][] keep;
        static long Meter() => UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
        static long Grew(Action work)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int collections = GC.CollectionCount(0);
                long before = Meter();
                work();
                long after = Meter();
                if (GC.CollectionCount(0) == collections) return after - before;
            }
            return long.MinValue;
        }
        static bool MeterWorks() => Grew(() => { keep = new byte[256][]; for (int i = 0; i < keep.Length; i++) keep[i] = new byte[256]; }) >= 32768;

        [Test]
        public void Solve_AllocatesNothing()
        {
            if (!MeterWorks()) Assert.Ignore("the Mono heap meter does not move in this runtime: the measure would prove nothing");
            Stone(false, 10f, out var c, out var n, out var below);
            var p = new Vector3[N]; var q = new Quaternion[N]; var s = new float[N];
            var up = Vector3.up;
            for (int i = 0; i < 100; i++) TonguePose.Solve(Mouth, c, n, up, below, 0.7f, 0.02f, 0.5f, p, q, s);
            long grew = Grew(() => { for (int i = 0; i < 25000; i++) TonguePose.Solve(Mouth, c, n, up, below, 0.7f, 0.02f, 0.5f, p, q, s); });
            Assert.That(grew, Is.Not.EqualTo(long.MinValue), "a window without a collection");
            Assert.That(grew, Is.LessThan(MeterNoise));
        }
    }
}
