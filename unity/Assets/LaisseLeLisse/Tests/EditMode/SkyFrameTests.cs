using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SkyFrameTests
    {
        const float Lat = 47.7f;
        static readonly float[] Lsts = { 0f, 7.3f, 20.3f };
        static readonly float[] Views = { 180f, 227f, 250f };

        static void Near(Vector3 a, Vector3 b, float deg = 0.01f, string why = "")
            => Assert.That(Vector3.Angle(a, b), Is.LessThan(deg), why + " " + a + " vs " + b);

        [Test]
        public void Equatorial_Axes()
        {
            Near(SkyFrame.Equatorial(0f, 0f), Vector3.right);
            Near(SkyFrame.Equatorial(6f, 0f), Vector3.forward);
            Near(SkyFrame.Equatorial(3.3f, 90f), Vector3.up);
            Assert.That(SkyFrame.Equatorial(6f, -30f).y, Is.EqualTo(-0.5f).Within(1e-5f));
            Assert.That(SkyFrame.Equatorial(11f, 20f).magnitude, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void Horizontal_Axes()
        {
            Near(SkyFrame.Horizontal(0f, 250f, 250f), Vector3.forward);
            Near(SkyFrame.Horizontal(0f, 340f, 250f), Vector3.right);
            Near(SkyFrame.Horizontal(90f, 12f, 77f), Vector3.up);
        }

        [Test]
        public void Pole_IsTheSunPathPole()
        {
            var p = SkyFrame.Pole(Lat, SunPath.SunsetAzimuthDeg);
            Assert.That((p - SunPath.Pole).magnitude, Is.LessThan(1e-5f));
        }

        [Test]
        public void ToWorld_PutsTheSiderealPointOnTheMeridian_AndTurnsTheSkyWest()
        {
            foreach (var lst in Lsts)
                foreach (var view in Views)
                {
                    var q = SkyFrame.ToWorld(lst, Lat, view);
                    var why = "lst " + lst + " view " + view;
                    Near(q * SkyFrame.Equatorial(lst, 0f), SkyFrame.Horizontal(90f - Lat, 180f, view), 0.01f, why + " meridian");
                    Near(q * SkyFrame.Equatorial(lst - 6f, 0f), SkyFrame.Horizontal(0f, 270f, view), 0.01f, why + " west");
                    Near(q * SkyFrame.Equatorial(lst + 6f, 0f), SkyFrame.Horizontal(0f, 90f, view), 0.01f, why + " east");
                    Near(q * Vector3.up, SkyFrame.Pole(Lat, view), 0.01f, why + " pole");
                    Near(q * SkyFrame.Equatorial(2.53f, 89.26f), SkyFrame.Pole(Lat, view), 1f, why + " pole star");
                }
        }

        [Test]
        public void VegaAndTheGalacticCentre_AreWhereTheyShouldBeAtLst20h18()
        {
            const float view = 227f;
            var q = SkyFrame.ToWorld(20.3f, Lat, view);
            var vega = q * SkyFrame.Equatorial(18.615f, 38.78f);
            var alt = Mathf.Asin(vega.y) * Mathf.Rad2Deg;
            Assert.That(alt, Is.InRange(62f, 72f));
            Assert.That(Vector3.Dot(vega, SkyFrame.Horizontal(0f, 270f, view)), Is.GreaterThan(0f), "west of the meridian");
            var gc = q * SkyFrame.Equatorial(17.76f, -29f);
            Assert.That(Mathf.Asin(gc.y) * Mathf.Rad2Deg, Is.InRange(3f, 9f));
        }

        [Test]
        public void Greve_FollowsTheSun()
        {
            Assert.That(SkyFrame.GreveSunDecDeg, Is.InRange(-13.6f, -13.0f));
            foreach (var m in new[] { -10f, 0f, 20f, 40f })
            {
                var q = SkyFrame.Greve(m);
                Near(q * SkyFrame.Equatorial(SkyFrame.GreveSunRaHours, SkyFrame.GreveSunDecDeg), SunPath.SunDirection(m), 0.01f, "sun m " + m);
                Near(q * Vector3.up, SunPath.Pole, 0.01f, "pole m " + m);
            }
        }

        [Test]
        public void Night_StartsAtToWorld_AndTurnsAboutThePole()
        {
            var start = SkyFrame.ToWorld(SkyFrame.NightLstHours, Lat, SkyFrame.NightViewAzimuthDeg);
            Assert.That(Quaternion.Angle(SkyFrame.Night(0f), start), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(SkyFrame.Night(0f), SkyFrame.Night(20f)), Is.EqualTo(5f).Within(0.01f));
            var star = SkyFrame.Night(20f) * SkyFrame.Equatorial(SkyFrame.NightLstHours, 0f);
            Assert.That(Vector3.Dot(star, SkyFrame.Horizontal(0f, 270f, SkyFrame.NightViewAzimuthDeg)), Is.GreaterThan(0f), "gone west");
            var pole = SkyFrame.Pole(Lat, SkyFrame.NightViewAzimuthDeg);
            foreach (var m in new[] { 0f, 20f, 180f }) Near(SkyFrame.Night(m) * Vector3.up, pole, 0.01f, "pole m " + m);
        }

        [Test]
        public void TheEveningStar_StandsWhereItWasPlaced()
            => Near(SkyFrame.Greve(20f) * SkyFrame.EveningStar, SkyFrame.Horizontal(5.5f, 236f, 250f));

        [Test]
        public void EveryRotation_IsNormalised()
        {
            foreach (var m in new[] { -10f, 0f, 180f, 10000f })
            {
                foreach (var q in new[] { SkyFrame.Greve(m), SkyFrame.Night(m) })
                {
                    var n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                    Assert.That(n, Is.EqualTo(1f).Within(1e-5f), "m " + m);
                }
            }
            var t = SkyFrame.ToWorld(7.3f, Lat, 227f);
            Assert.That(Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z + t.w * t.w), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void MapToCube_IsTheMapsOwnFrame()
        {
            // Unity imports the plate carree (right ascension 0 h in the middle, growing to the left) as a cube whose direction for
            // (ra, dec) is (-cos dec sin ra, sin dec, cos dec cos ra): read back from the imported asset, 2026-11-24.
            foreach (var (ra, dec) in new[] { (0f, 0f), (6f, 0f), (18.28f, -18.5f), (5.392f, -69.75f), (20f, 36f) })
            {
                float a = ra * 15f * Mathf.Deg2Rad, d = dec * Mathf.Deg2Rad;
                var cube = new Vector3(-Mathf.Cos(d) * Mathf.Sin(a), Mathf.Sin(d), Mathf.Cos(d) * Mathf.Cos(a));
                Assert.That(Vector3.Angle(SkyFrame.MapToCube * SkyFrame.Equatorial(ra, dec), cube), Is.LessThan(0.01f), ra + " h " + dec);
            }
        }

        [Test]
        public void CubeRotation_PutsTheMapWhereTheStarsAre()
        {
            // HDRP reads the cube at inverse(spaceRotation) * world: a star's world direction must read the map at the star's own place.
            foreach (var sky in new[] { SkyFrame.Night(0f), SkyFrame.Night(95f), SkyFrame.Greve(38f) })
            {
                var star = SkyFrame.Equatorial(18.615f, 38.78f);
                var read = Quaternion.Inverse(SkyFrame.CubeRotation(sky)) * (sky * star);
                Assert.That(Vector3.Angle(read, SkyFrame.MapToCube * star), Is.LessThan(0.01f));
            }
        }
    }
}
