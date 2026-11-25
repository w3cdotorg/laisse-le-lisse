using NUnit.Framework;

namespace LaisseLeLisse.Tests
{
    public class ShoreFrontTests
    {
        const float Peak = 0.07f;

        [Test]
        public void Z_IsWetSeaward_DryLandward()
        {
            const float x = 0f, t = 1.0f;
            float level = SeaSurge.Level(t, Peak);
            float z = ShoreFront.Z(x, t, Peak);
            Assert.That(SandRelief.Height(x, z), Is.LessThanOrEqualTo(level + ShoreFront.Allowance + 1e-4f));
            Assert.That(SandRelief.Height(x, z - 0.02f), Is.GreaterThan(level + ShoreFront.Allowance));
        }

        [Test]
        public void Z_ComesInAtTheTop_GoesOutAtTheBottom()
        {
            float top = SeaSurge.PeriodSeconds * SeaSurge.RiseFraction;            // end of the rise: the peak
            float bottom = SeaSurge.PeriodSeconds;                                 // end of the backwash: the low
            Assert.That(SeaSurge.Level(top, Peak), Is.GreaterThan(SeaSurge.Level(bottom, Peak)));
            foreach (float x in new[] { -3f, 0f, 2.5f })
                Assert.That(ShoreFront.Z(x, bottom, Peak) - ShoreFront.Z(x, top, Peak), Is.GreaterThanOrEqualTo(2f), "x " + x);
        }

        [Test]
        public void Z_MatchesTheFilm()
        {
            foreach (float t in new[] { 1.0f, 2.7f, 5f, 8f })
            {
                var film = new ShoreFilm(256, 128, 15f, 1.5f, 8f, SandRelief.Height);
                film.Update((x, z) => SeaSurge.Level(t, Peak), ShoreFront.Allowance, t);
                for (int c = 100; c <= 156; c++)
                {
                    int row = -1;
                    for (int r = 0; r < film.Height; r++) if (film.Opacity(c, r, t) >= 0.9f) { row = r; break; }
                    Assert.That(row, Is.GreaterThanOrEqualTo(0), "a front in column " + c + " at t " + t);
                    Assert.That(film.Z(row), Is.EqualTo(ShoreFront.Z(film.X(c), t, Peak)).Within(0.1f), "column " + c + " at t " + t);
                }
            }
        }
    }
}
