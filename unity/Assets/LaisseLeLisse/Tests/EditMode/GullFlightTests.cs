using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class GullFlightTests
    {
        [Test]
        public void Path_PassesNearTheEye_AtHeight()
        {
            // the gaze straight up: the point the eye looks at, at the gull's height, is over the eye itself
            var eye = new Vector3(3f, 0.4f, -0.5f);
            for (int seed = 0; seed < 200; seed++)
            {
                var p = GullPath.Draw(new System.Random(seed), eye, Vector3.up);
                var span = p.To - p.From;
                var d = new Vector3(span.x, 0f, span.z).normalized;
                var toEye = new Vector3(eye.x - p.From.x, 0f, eye.z - p.From.z);
                float approach = Mathf.Abs(d.x * toEye.z - d.z * toEye.x);
                Assert.That(approach, Is.LessThanOrEqualTo(GullPath.MaxOffset + 1e-3f), "seed " + seed);
                Assert.That(p.From.y - eye.y, Is.InRange(GullPath.MinHeight, GullPath.MaxHeight), "seed " + seed);
                Assert.That(p.To.y - eye.y, Is.InRange(GullPath.MinHeight, GullPath.MaxHeight), "seed " + seed);
                Assert.That(span.magnitude, Is.EqualTo(GullPath.Length).Within(0.01f), "seed " + seed);
                Assert.That(p.Speed, Is.InRange(GullPath.MinSpeed, GullPath.MaxSpeed), "seed " + seed);
                Assert.That(Mathf.Abs(d.x), Is.GreaterThanOrEqualTo(Mathf.Cos(30f * Mathf.Deg2Rad) - 1e-3f), "seed " + seed);
                Assert.That(p.Seconds, Is.EqualTo(GullPath.Length / p.Speed).Within(1e-3f));
                Assert.That((p.At(0f) - p.From).magnitude, Is.LessThan(1e-3f));
                Assert.That((p.At(p.Seconds) - p.To).magnitude, Is.LessThan(0.01f));
            }
        }

        [Test]
        public void Path_CrossesWhatTheEyeLooksAt()
        {
            // Lying on la grande plage the gaze goes back over the zenith (pitch 108); on la greve 78 toward the sea; the mouse leans it
            // 42 degrees to a side. A gull drawn over the eye's vertical was out of the picture four times in five (seen 2026-11-23):
            // it is drawn where the eye looks. The picture is 25 degrees high either side of the gaze.
            var eye = new Vector3(0f, 0.4f, -0.5f);
            var gazes = new[] { LiePose.Direction(78f, 0f), LiePose.Direction(108f, 0f), LiePose.Direction(90f, 42f), LiePose.Direction(58f, -42f), LiePose.Direction(118f, 30f) };
            foreach (var gaze in gazes)
                for (int seed = 0; seed < 100; seed++)
                {
                    var p = GullPath.Draw(new System.Random(seed), eye, gaze);
                    float best = 180f;
                    for (float t = 0f; t <= p.Seconds; t += 0.05f) best = Mathf.Min(best, Vector3.Angle(p.At(t) - eye, gaze));
                    Assert.That(best, Is.LessThan(20f), "gaze " + gaze + " seed " + seed);
                    Assert.That(p.From.y - eye.y, Is.InRange(GullPath.MinHeight, GullPath.MaxHeight));
                }
        }

        [Test]
        public void Path_ALowOrBrokenGaze_StillFliesOverhead()
        {
            var eye = new Vector3(0f, 0.9f, 0f);
            foreach (var gaze in new[] { Vector3.forward, new Vector3(0f, -1f, 0f), Vector3.zero, new Vector3(float.NaN, 0f, 0f) })
            {
                var p = GullPath.Draw(new System.Random(7), eye, gaze);
                Assert.That(float.IsNaN(p.From.x) || float.IsNaN(p.To.z), Is.False, "gaze " + gaze);
                var mid = p.At(p.Seconds * 0.5f);
                Assert.That(new Vector2(mid.x - eye.x, mid.z - eye.z).magnitude, Is.LessThan(GullPath.MaxHeight * 2f + GullPath.MaxOffset + 1f), "never a gull sent to the horizon: gaze " + gaze);
            }
        }

        [Test]
        public void Path_GoesEitherWay()
        {
            int east = 0, west = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var p = GullPath.Draw(new System.Random(seed), Vector3.zero, Vector3.up);
                if (p.To.x > p.From.x) east++; else west++;
            }
            Assert.That(east, Is.GreaterThan(30)); Assert.That(west, Is.GreaterThan(30));
        }

        [Test]
        public void Glide_IsTheM()
        {
            bool found = false;
            for (int i = 0; i < 6000 && !found; i++)
            {
                float t = i / 100f;
                if (GullFlight.Flap01(t, 9) != 0f) continue;
                GullFlight.Wings(t, 9, out float inner, out float outer);
                Assert.That(inner, Is.EqualTo(8f).Within(1e-4f));
                Assert.That(outer, Is.EqualTo(-14f).Within(1e-4f));
                found = true;
            }
            Assert.That(found, Is.True, "a gull glides at some time in a minute");
        }

        [Test]
        public void Flaps_ComeInBursts()
        {
            for (int seed = 0; seed < 5; seed++)
            {
                int flapping = 0, total = 3600, bursts = 0;
                bool was = false;
                for (int i = 0; i < total; i++)
                {
                    float t = i / 60f;
                    float f = GullFlight.Flap01(t, seed);
                    Assert.That(float.IsNaN(f), Is.False);
                    Assert.That(f, Is.InRange(0f, 1f));
                    GullFlight.Wings(t, seed, out float inner, out float outer);
                    Assert.That(float.IsNaN(inner) || float.IsNaN(outer), Is.False);
                    Assert.That(inner, Is.InRange(8f - 28f - 1e-3f, 8f + 28f + 1e-3f));
                    bool on = f > 0f;
                    if (on) flapping++;
                    if (on && !was) bursts++;
                    was = on;
                }
                float share = flapping / (float)total;
                Assert.That(share, Is.InRange(0.20f, 0.60f), "seed " + seed);
                Assert.That(bursts, Is.InRange(6, 16), "seed " + seed + ": bursts, not a steady beat");
            }
        }
    }
}
