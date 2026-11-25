using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class StarCatalogTests
    {
        static byte[] Make(int version, int count, params float[][] recs)
        {
            using var ms = new System.IO.MemoryStream();
            using var w = new System.IO.BinaryWriter(ms);
            w.Write(new[] { (byte)'L', (byte)'L', (byte)'L', (byte)'S' });
            w.Write(version); w.Write(count);
            foreach (var r in recs) foreach (var f in r) w.Write(f);
            w.Flush();
            return ms.ToArray();
        }

        static float[] Rec(Vector3 d, float mag, float bv) => new[] { d.x, d.y, d.z, mag, bv };

        static readonly Vector3 N = new Vector3(0.6f, 0f, 0.8f);

        static void Refuses(byte[] bytes, string part)
        {
            var e = Assert.Throws<System.FormatException>(() => StarCatalog.Parse(bytes));
            Assert.That(e.Message, Does.Contain(part));
        }

        [Test]
        public void ThreeStars_RoundTrip()
        {
            var c = StarCatalog.Parse(Make(1, 3, Rec(Vector3.right, -1.46f, 0f), Rec(Vector3.up, 0.5f, 0.65f), Rec(N, 2f, 1.5f)));
            Assert.That(c.Count, Is.EqualTo(3));
            Assert.That(c.Direction[2], Is.EqualTo(N));
            Assert.That(c.Direction[1], Is.EqualTo(Vector3.up));
            Assert.That(c.Magnitude, Is.EqualTo(new[] { -1.46f, 0.5f, 2f }));
            Assert.That(c.ColorIndex, Is.EqualTo(new[] { 0f, 0.65f, 1.5f }));
        }

        [Test]
        public void AnEmptyCatalogue_ParsesToNothing() => Assert.That(StarCatalog.Parse(Make(1, 0)).Count, Is.EqualTo(0));

        [Test]
        public void Empty_HasNoStars()
        {
            Assert.That(StarCatalog.Empty.Count, Is.EqualTo(0));
            Assert.That(StarCatalog.Empty.Direction, Is.Empty);
        }

        [Test] public void NullIsRefused() => Refuses(null, "null");
        [Test] public void TooShortIsRefused() => Refuses(new byte[11], "short");

        [Test]
        public void WrongMagicIsRefused()
        {
            var b = Make(1, 0); b[0] = (byte)'X';
            Refuses(b, "magic");
        }

        [Test] public void WrongVersionIsRefused() => Refuses(Make(2, 0), "version");
        [Test] public void NegativeCountIsRefused() => Refuses(Make(1, -1), "count");
        [Test] public void WrongLengthIsRefused() => Refuses(Make(1, 2, Rec(N, 1f, 0f)), "length");

        [Test]
        public void ANonFiniteNumberIsRefused()
        {
            Refuses(Make(1, 1, Rec(N, float.NaN, 0f)), "finite");
            Refuses(Make(1, 1, Rec(N, 1f, float.PositiveInfinity)), "finite");
        }

        [Test]
        public void ADirectionOffTheUnitSphereIsRefused_NamingTheStar()
            => Refuses(Make(1, 3, Rec(N, 0f, 0f), Rec(N, 1f, 0f), Rec(N * 1.01f, 2f, 0f)), "star 2");

        [Test]
        public void MagnitudesNotAscendingAreRefused_NamingTheStar()
            => Refuses(Make(1, 3, Rec(N, 0f, 0f), Rec(N, 2f, 0f), Rec(N, 1f, 0f)), "star 2");

        [Test]
        public void TheRealAsset_HasSiriusFirst()
        {
            var bytes = System.IO.File.ReadAllBytes(System.IO.Path.Combine(Application.dataPath, "LaisseLeLisse/Sky/Stars.bytes"));
            var c = StarCatalog.Parse(bytes);
            Assert.That(c.Count, Is.EqualTo(9096));
            Assert.That(c.Magnitude[0], Is.EqualTo(-1.46f).Within(0.01f));
            Assert.That(Vector3.Angle(c.Direction[0], SkyFrame.Equatorial(6.7525f, -16.716f)), Is.LessThan(0.05f));
        }
    }
}
