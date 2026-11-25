using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class WrackPathTests
    {
        static readonly Beach[] Beaches = { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };

        [Test]
        public void Path_IsDeterministic_AndDiffersBySeed()
        {
            foreach (var b in Beaches)
            {
                var a = WrackPath.For(b, 7);
                var again = WrackPath.For(b, 7);
                var other = WrackPath.For(b, 8);
                bool differs = false;
                for (float x = -1.5f; x <= 1.5f; x += 0.25f)
                {
                    Assert.AreEqual(a.Z(x), again.Z(x), b.ToString());
                    Assert.AreEqual(a.Density(x), again.Density(x), b.ToString());
                    if (a.Z(x) != other.Z(x)) differs = true;
                }
                Assert.IsTrue(differs, b.ToString());
            }
        }

        [Test]
        public void Path_StaysBehindTheField()
        {
            foreach (var b in Beaches)
                for (int seed = 0; seed < 50; seed++)
                {
                    var p = WrackPath.For(b, seed);
                    for (float x = -1.2f; x <= 1.2f; x += 0.05f)
                        Assert.That(p.Z(x), Is.InRange(1.25f, 1.85f), $"{b} seed {seed} x {x}");
                }
        }

        [Test]
        public void Path_Meanders()
        {
            foreach (var b in Beaches)
            {
                int meandering = 0;
                for (int seed = 0; seed < 50; seed++)
                {
                    var p = WrackPath.For(b, seed);
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (float x = -1.5f; x <= 1.5f; x += 0.02f)
                    {
                        float z = p.Z(x);
                        if (z < lo) lo = z;
                        if (z > hi) hi = z;
                    }
                    if (hi - lo >= 0.08f) meandering++;
                }
                Assert.GreaterOrEqual(meandering, 45, b.ToString());
            }
        }

        [Test]
        public void Density_IsWithin01_AndVaries()
        {
            foreach (var b in Beaches)
                for (int seed = 0; seed < 20; seed++)
                {
                    var p = WrackPath.For(b, seed);
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (float x = WrackPath.MinX; x <= WrackPath.MaxX; x += 0.02f)
                    {
                        float d = p.Density(x);
                        Assert.That(d, Is.InRange(0f, 1f));
                        if (d < lo) lo = d;
                        if (d > hi) hi = d;
                    }
                    Assert.Greater(hi - lo, 0.2f, $"{b} seed {seed}");
                }
        }

        [Test]
        public void YawTurnsALengthwisePieceOntoTheTangent()
        {
            // The strand's direction at x is atan2(dz, dx) from +x toward +z; Unity's yaw about +y turns +x toward -z,
            // so a piece laid along the strand needs the opposite sign. Driftwood stays within 35 degrees of it.
            foreach (var b in Beaches)
            {
                int checkedWood = 0;
                for (int seed = 0; seed < 50; seed++)
                {
                    var path = WrackPath.For(b, seed);
                    foreach (var piece in WrackComposer.Compose(b, seed, null).Pieces)
                    {
                        if (piece.Kind != WrackKind.Driftwood) continue;
                        float x = piece.Position.x;
                        float tangent = Mathf.Atan2(path.Z(x + 0.01f) - path.Z(x - 0.01f), 0.02f);
                        var along = new Vector3(Mathf.Cos(tangent), 0f, Mathf.Sin(tangent));
                        var axis = Quaternion.Euler(0f, piece.Yaw, 0f) * Vector3.right;
                        float angle = Vector3.Angle(axis, along);
                        angle = Mathf.Min(angle, 180f - angle);
                        Assert.LessOrEqual(angle, 36f, $"{b} seed {seed}");
                        checkedWood++;
                    }
                }
                Assert.Greater(checkedWood, 10, b.ToString());
            }
        }
    }
}
