using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SailCourseTests
    {
        static float Azimuth(Vector3 p) => Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;

        /// <summary>First visible second (1 s steps) at or after <paramref name="from"/>, or -1.</summary>
        static double FirstVisible(SailCourse c, double from, double to, System.Func<double, bool> may = null)
        {
            for (double t = from; t < to; t += 1.0) if (c.At(t, may).Visible) return t;
            return -1;
        }

        [Test]
        public void At_IsDeterministic()
        {
            var a = new SailCourse(77, false); var b = new SailCourse(77, false);
            for (double t = 0; t < 4000; t += 97)
            {
                var x = a.At(t); var y = b.At(t);
                Assert.AreEqual(x.Visible, y.Visible); Assert.AreEqual(x.Position, y.Position);
                Assert.AreEqual(x.HeadingDeg, y.HeadingDeg); Assert.AreEqual(x.Tanned, y.Tanned); Assert.AreEqual(x.Crossing, y.Crossing);
            }
        }

        [Test]
        public void ACrossing_GoesFromEdgeToEdge()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var c = new SailCourse(seed, false);
                double start = FirstVisible(c, 0, 400);
                Assert.Greater(start, 0);
                var first = c.At(start);
                double end = start; while (c.At(end + 1).Visible && c.At(end + 1).Crossing == first.Crossing) end += 1;
                var last = c.At(end);
                float a0 = Azimuth(first.Position), a1 = Azimuth(last.Position);
                Assert.AreEqual(Mathf.Abs(a0), SailCourse.EdgeDeg, 1f, "seed " + seed);
                Assert.AreEqual(Mathf.Abs(a1), SailCourse.EdgeDeg, 1f, "seed " + seed);
                Assert.Less(a0 * a1, 0f, "opposite edges");
                for (double t = start; t <= end; t += 7)
                {
                    var p = c.At(t).Position;
                    float d = new Vector2(p.x, p.z).magnitude;
                    Assert.LessOrEqual(d, SailCourse.MaxDistance / Mathf.Cos(SailCourse.EdgeDeg * Mathf.Deg2Rad) + 0.01f);
                    Assert.GreaterOrEqual(d, SailCourse.MinDistance - 0.01f);
                    Assert.AreEqual(0f, p.y, 1e-4f);
                }
                // a straight chord: z is constant
                Assert.AreEqual(first.Position.z, last.Position.z, 1e-3f);
            }
        }

        [Test]
        public void ACrossing_TakesAQuarterOfAnHour()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var c = new SailCourse(seed, false);
                double start = FirstVisible(c, 0, 400);
                double end = start; while (c.At(end + 1).Visible) end += 1;
                double span = end - start + 1;
                Assert.GreaterOrEqual(span, SailCourse.MinCrossing - 2, "seed " + seed);
                Assert.LessOrEqual(span, SailCourse.MaxCrossing + 2, "seed " + seed);
            }
        }

        [Test]
        public void NotUnderWay_FirstIsLater()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var c = new SailCourse(seed, false);
                Assert.IsFalse(c.At(30).Visible);
                double start = FirstVisible(c, 0, 400);
                Assert.GreaterOrEqual(start, SailCourse.MinFirstDelay, "seed " + seed);
                Assert.LessOrEqual(start, SailCourse.MaxFirstDelay + 1, "seed " + seed);
            }
        }

        [Test]
        public void UnderWay_IsVisibleAtOnce()
        {
            for (int seed = 0; seed < 20; seed++) Assert.IsTrue(new SailCourse(seed, true).At(0).Visible, "seed " + seed);
        }

        [Test]
        public void APause_BetweenCrossings()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                var c = new SailCourse(seed, true);
                double end = 0; while (c.At(end + 1).Visible) end += 1;     // the first crossing ends
                double next = FirstVisible(c, end + 1, 3000);
                Assert.Greater(next, 0, "seed " + seed);
                double gap = next - end;
                Assert.GreaterOrEqual(gap, SailCourse.MinPause - 2, "seed " + seed);
                Assert.LessOrEqual(gap, SailCourse.MaxPause + 2, "seed " + seed);
                Assert.AreEqual(1, c.At(next).Crossing);
            }
        }

        [Test]
        public void TannedIsRare()
        {
            int tanned = 0;
            for (int seed = 0; seed < 500; seed++) if (new SailCourse(seed, true).At(0).Tanned) tanned++;
            Assert.AreEqual(0.2f, tanned / 500f, 0.05f);
        }

        [Test]
        public void MayStart_StopsTheNext_NotTheCurrent()
        {
            System.Func<double, bool> never = s => false;
            var c = new SailCourse(5, true);
            Assert.IsTrue(c.At(0, never).Visible);
            double end = 0; while (c.At(end + 1, never).Visible) end += 1;
            Assert.Greater(end, SailCourse.MinCrossing * 0.1);
            Assert.AreEqual(-1, FirstVisible(c, end + 1, end + 6000, never));
        }

        [Test]
        public void MayStart_AskedWithTheStartSecond_AndNotForTheFirstUnderWay()
        {
            var c = new SailCourse(9, false);
            double asked = double.NaN;
            c.At(1000, s => { asked = s; return true; });
            Assert.IsFalse(double.IsNaN(asked));
            Assert.GreaterOrEqual(asked, SailCourse.MinFirstDelay);
            Assert.LessOrEqual(asked, SailCourse.MaxFirstDelay);
            int calls = 0;
            new SailCourse(9, true).At(10, s => { calls++; return false; });
            Assert.AreEqual(0, calls, "a crossing already under way is not asked");
        }
    }
}
