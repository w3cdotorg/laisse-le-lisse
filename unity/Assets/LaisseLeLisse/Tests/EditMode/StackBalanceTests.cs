using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 2: which stones of a pile must fall. Plain data, no Unity objects.
    public class StackBalanceTests
    {
        static readonly Vector3 Size = new Vector3(0.08f, 0.02f, 0.08f);   // half 0.04, balance limit 0.024

        static StackBalance.Stone S(int id, int support, float x, float y, float mass = 0.1f, bool leaning = false, Vector3? size = null, Quaternion? rot = null) =>
            new StackBalance.Stone(id, support, new Vector3(x, y, 0f), size ?? Size, rot ?? Quaternion.identity, mass, leaning);

        static List<int> Falls(params StackBalance.Stone[] s) { var l = StackBalance.Falls(s); l.Sort(); return l; }

        [Test]
        public void Falls_AStoneOnTheSand_Never()
        {
            Assert.That(Falls(S(1, 0, 0f, 0f)), Is.Empty);
            Assert.That(Falls(), Is.Empty);
        }

        [Test]
        public void Falls_AWellPutPile_Never()
        {
            Assert.That(Falls(S(1, 0, 0f, 0f), S(2, 1, 0.012f, 0.02f), S(3, 2, 0.024f, 0.04f)), Is.Empty);   // 0.3 of the half size (0.012) at each level; by hand: stone 2 weighs 3 at 0.012 off (limit 0.024), the base weighs 2 and 3 at 0.018 (limit 0.024)
        }

        [Test]
        public void Falls_APileThatLeansTooFar_FromTheStoneThatCannotCarryIt()
        {
            var r = Falls(S(1, 0, 0f, 0f), S(2, 1, 0.016f, 0.02f), S(3, 2, 0.032f, 0.04f), S(4, 3, 0.048f, 0.06f));
            Assert.That(r, Is.EqualTo(new List<int> { 2, 3, 4 }));
        }

        [Test]
        public void Falls_OnlyTheTop_WhenOnlyTheTopOverhangs()
        {
            // B over 0.7 of A's half size: A's balance fails for B alone; the base carries A and B at 0.014 on average
            var r = Falls(S(1, 0, 0f, 0f), S(2, 1, 0f, 0.02f), S(3, 2, 0.028f, 0.04f));
            Assert.That(r, Is.EqualTo(new List<int> { 3 }));
        }

        [Test]
        public void Falls_WhatStoodOnAStoneThatIsGone()
        {
            var r = Falls(S(2, 9, 0f, 0.02f), S(3, 2, 0f, 0.04f), S(1, 0, 0.5f, 0f));
            Assert.That(r, Is.EqualTo(new List<int> { 2, 3 }));
        }

        [Test]
        public void Falls_TwoStonesSideBySideOnOne_AreWeighedTogether()
        {
            var r = Falls(S(1, 0, 0f, 0f), S(2, 1, -0.04f, 0.02f), S(3, 1, 0.04f, 0.02f));
            Assert.That(r, Is.Empty, "each is far off centre, together they balance");
        }

        [Test]
        public void Falls_ALeaningStoneIsNotWeighed()
        {
            // far off its support: weighed it would topple the base's pile, leaning it is left out
            var far = Falls(S(1, 0, 0f, 0f), S(2, 1, 0.07f, 0.0f, leaning: true));
            Assert.That(far, Is.Empty);
            var gone = Falls(S(2, 1, 0.07f, 0.0f, leaning: true));
            Assert.That(gone, Is.EqualTo(new List<int> { 2 }), "it falls when its support is gone");
            // what only it carries is not weighed either, but is carried
            var carried = Falls(S(1, 0, 0f, 0f), S(2, 1, 0.07f, 0f, leaning: true), S(3, 2, 0.07f, 0.02f));
            Assert.That(carried, Is.Empty);
            var carriedGone = Falls(S(2, 1, 0.07f, 0f, leaning: true), S(3, 2, 0.07f, 0.02f));
            Assert.That(carriedGone, Is.EqualTo(new List<int> { 2, 3 }));
        }

        [Test]
        public void Falls_ALeaningChildStays_WhenItsSupportCannotCarryTheOthers()
        {
            // base, an overhanging child (0.05 off: its own weight alone is outside 0.024) and a leaning child on the same base
            var r = Falls(S(1, 0, 0f, 0f), S(2, 1, 0.05f, 0.02f), S(3, 1, -0.07f, 0.0f, leaning: true));
            Assert.That(r, Is.EqualTo(new List<int> { 2 }));
        }

        [Test]
        public void Falls_HeavierStonesCountMore()
        {
            var even = Falls(S(1, 0, 0f, 0f, 1f, size: new Vector3(0.1f, 0.02f, 0.1f)), S(2, 1, 0f, 0.02f, 0.1f), S(3, 1, 0.04f, 0.02f, 0.1f));
            Assert.That(even, Is.Empty, "centre at 0.02 inside the 0.03 limit");
            var heavy = Falls(S(1, 0, 0f, 0f, 1f, size: new Vector3(0.1f, 0.02f, 0.1f)), S(2, 1, 0f, 0.02f, 0.1f), S(3, 1, 0.04f, 0.02f, 0.9f));
            Assert.That(heavy, Is.EqualTo(new List<int> { 2, 3 }), "centre at 0.036 outside it");
        }

        [Test]
        public void Falls_UsesTheStonesOwnAxes()
        {
            var turned = Quaternion.Euler(0f, 90f, 0f);
            var narrow = new Vector3(0.08f, 0.02f, 0.03f);   // narrow along its z; turned, that is world x
            var r = Falls(S(1, 0, 0f, 0f, size: narrow, rot: turned), S(2, 1, 0.02f, 0.02f));
            Assert.That(r, Is.EqualTo(new List<int> { 2 }), "0.02 along the narrow side (limit 0.009)");
            var r2 = Falls(S(1, 0, 0f, 0f, size: narrow, rot: Quaternion.identity), S(2, 1, 0.02f, 0.02f));
            Assert.That(r2, Is.Empty, "0.02 along the long side (limit 0.024)");
        }
    }
}
