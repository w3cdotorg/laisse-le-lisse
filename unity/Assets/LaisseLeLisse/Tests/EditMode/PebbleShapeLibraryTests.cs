using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class PebbleShapeLibraryTests
    {
        static Vector3[] Directions()
        {
            Icosphere.Build(4, out var dirs, out _);
            return dirs;
        }

        static void Scan(int subdivisions, Vector3 scale, out Vector3[] v, out int[] t)
        {
            Icosphere.Build(subdivisions, out var unit, out t);
            v = unit.Select(u => Vector3.Scale(u, scale)).ToArray();
        }

        [Test]
        public void Sampler_UnitSphereGivesOnes()
        {
            Scan(2, Vector3.one, out var v, out var t);
            var r = PebbleShapeLibrary.SampleRadii(v, t, Directions());
            Assert.That(r.Length, Is.EqualTo(2562));
            foreach (var x in r) Assert.That(x, Is.EqualTo(1f).Within(0.02f));
        }

        [Test]
        public void Sampler_EllipsoidFollowsScale()
        {
            Scan(3, new Vector3(1f, 0.5f, 0.5f), out var v, out var t);
            var dirs = Directions();
            var r = PebbleShapeLibrary.SampleRadii(v, t, dirs);
            int ix = System.Array.FindIndex(dirs, d => Vector3.Dot(d, Vector3.right) > 0.999f);
            int iy = System.Array.FindIndex(dirs, d => Vector3.Dot(d, Vector3.up) > 0.999f);
            Assert.That(ix, Is.GreaterThanOrEqualTo(0)); Assert.That(iy, Is.GreaterThanOrEqualTo(0));
            Assert.That(r[ix], Is.EqualTo(1f).Within(0.02f));
            Assert.That(r[iy], Is.EqualTo(0.5f).Within(0.02f));
        }

        [Test]
        public void Sampler_TakesFarthestHit()
        {
            Scan(2, Vector3.one, out var outer, out var outerT);
            Scan(2, Vector3.one * 0.5f, out var inner, out var innerT);
            var v = outer.Concat(inner).ToArray();
            var t = outerT.Concat(innerT.Select(i => i + outer.Length)).ToArray();
            var r = PebbleShapeLibrary.SampleRadii(v, t, Directions());
            foreach (var x in r) Assert.That(x, Is.EqualTo(1f).Within(0.02f));
        }

        [Test]
        public void Sampler_FillsMisses()
        {
            Scan(2, Vector3.one, out var v, out var t);
            // Remove every triangle whose centroid is in the top 20 % (y > 0.8): a hole at the pole.
            var kept = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                float y = (v[t[i]].y + v[t[i + 1]].y + v[t[i + 2]].y) / 3f;
                if (y <= 0.8f) kept.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            }
            var dirs = Directions();
            var r = PebbleShapeLibrary.SampleRadii(v, kept.ToArray(), dirs);
            for (int i = 0; i < dirs.Length; i++)
            {
                Assert.That(float.IsFinite(r[i]), "non-finite at " + i);
                Assert.That(r[i], Is.InRange(0.9f, 1.02f), "direction " + dirs[i]);
            }
        }
    }
}
