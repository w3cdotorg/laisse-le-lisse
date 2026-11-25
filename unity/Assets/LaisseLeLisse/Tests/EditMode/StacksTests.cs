using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 2: who rests on whom, over real views.
    public class StacksTests
    {
        StackRig rig;
        Stacks stacks;
        FoundView a, b, c;

        [SetUp]
        public void SetUp()
        {
            rig = new StackRig();
            stacks = new Stacks();
            a = rig.NewView(5, Vector3.zero); b = rig.NewView(9, Vector3.zero); c = rig.NewView(3, Vector3.zero);
            Place(a, 0f, 0f); Place(b, 0f, 0.1f); Place(c, 0f, 0.2f);
        }

        [Test]
        public void CarriesAny_IsTrueOnlyWhileSomethingRestsDirectlyOnIt()
        {
            Assert.That(stacks.CarriesAny(a), Is.False, "unknown");
            Assert.That(stacks.CarriesAny(null), Is.False);
            stacks.Seat(b, a);
            Assert.That(stacks.CarriesAny(a), Is.True);
            Assert.That(stacks.CarriesAny(b), Is.False, "nothing on b");
            Assert.That(stacks.CarriesAny(c), Is.False);
            stacks.Seat(c, b);
            Assert.That(stacks.CarriesAny(b), Is.True);
            Assert.That(stacks.CarriesAny(a), Is.True, "still, through b");
            Assert.That(stacks.Carried(a).Count > 0, Is.EqualTo(stacks.CarriesAny(a)));
            stacks.Seat(b, null);
            Assert.That(stacks.CarriesAny(a), Is.False, "b is on the sand now");
            stacks.Forget(c);
            Assert.That(stacks.CarriesAny(b), Is.False);
            Object.DestroyImmediate(c.gameObject);
            stacks.Seat(b, a);
            Assert.That(stacks.CarriesAny(a), Is.True);
        }

        [TearDown] public void TearDown() => rig.Dispose();

        // a stone centred over (x, y): well put, the way Seat would be told
        static void Place(FoundView v, float x, float y)
        {
            v.transform.position = new Vector3(x, y, 0f);
            v.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
        }


        [Test]
        public void Seat_RecordsWhoRestsOnWhom()
        {
            stacks.Seat(b, a);
            Assert.That(stacks.SupportOf(b), Is.SameAs(a));
            Assert.That(stacks.SupportOf(a), Is.Null);
            Assert.That(stacks.SupportOf(c), Is.Null);
            Assert.That(stacks.Count, Is.EqualTo(1));
        }

        [Test]
        public void Carried_GoesThroughTwoLevels()
        {
            stacks.Seat(b, a); stacks.Seat(c, b);
            Assert.That(stacks.Carried(a), Is.EquivalentTo(new[] { b, c }));
            Assert.That(stacks.Carried(b), Is.EquivalentTo(new[] { c }));
            Assert.That(stacks.Carried(c), Is.Empty);
        }

        [Test]
        public void MustFall_NothingWhenWellPut()
        {
            stacks.Seat(b, a); stacks.Seat(c, b);
            Assert.That(stacks.MustFall(), Is.Empty);
        }

        [Test]
        public void MustFall_AfterForgettingAMiddleStone_NamesWhatItCarried()
        {
            stacks.Seat(b, a); stacks.Seat(c, b);
            stacks.Forget(b);
            Assert.That(stacks.SupportOf(b), Is.Null);
            Assert.That(stacks.MustFall(), Is.EquivalentTo(new[] { c }));
        }

        [Test]
        public void MustFall_AfterForgettingTheBase_NamesTheWholePile()
        {
            stacks.Seat(b, a); stacks.Seat(c, b);
            stacks.Forget(a);
            Assert.That(stacks.MustFall(), Is.EquivalentTo(new[] { b, c }));
        }

        [Test]
        public void MustFall_ADestroyedSupportIsGone()
        {
            stacks.Seat(b, a); stacks.Seat(c, b);
            Object.DestroyImmediate(b.gameObject);
            var fall = stacks.MustFall();
            Assert.That(fall, Is.EquivalentTo(new[] { c }));
            Assert.DoesNotThrow(() => stacks.Carried(a));
        }

        [Test]
        public void MustFall_ATopThatOverhangs()
        {
            // b over a's centre, c over b's edge: 0.35 of b's size along x is outside b's 0.6 * half = 0.3 of its size
            Place(b, 0f, 0.1f);
            var bc = b.transform.TransformPoint(StackRig.ColliderOf(b).GetComponent<MeshCollider>().sharedMesh.bounds.center);
            var ac = a.transform.TransformPoint(a.GetComponent<MeshCollider>().sharedMesh.bounds.center);
            Place(b, ac.x - bc.x, 0.1f);   // centres over each other in x
            bc = b.transform.TransformPoint(b.GetComponent<MeshCollider>().sharedMesh.bounds.center);
            var cc0 = c.transform.TransformPoint(c.GetComponent<MeshCollider>().sharedMesh.bounds.center);
            Place(c, bc.x + 0.35f * b.Size.x - (cc0.x - c.transform.position.x), 0.2f);
            var cc = c.transform.TransformPoint(c.GetComponent<MeshCollider>().sharedMesh.bounds.center);
            stacks.Seat(b, a); stacks.Seat(c, b);
            // the precondition: a alone is not toppled (b and c weighed together stay inside a's limit), so only c can fall
            var mb = StackSettings.Mass(b.Size); var mc = StackSettings.Mass(c.Size);
            var wx = (mb * bc.x + mc * cc.x) / (mb + mc) - ac.x;
            Assert.That(Mathf.Abs(wx), Is.LessThan(StackBalance.BalanceFraction * a.Size.x * 0.5f), "poses chosen so that a keeps b and c");
            Assert.That(stacks.MustFall(), Is.EquivalentTo(new[] { c }));
        }

        [Test]
        public void Clear_ForgetsEverything()
        {
            stacks.Seat(b, a); stacks.Seat(c, b);
            stacks.Clear();
            Assert.That(stacks.Count, Is.EqualTo(0));
            Assert.That(stacks.SupportOf(b), Is.Null);
            Assert.That(stacks.MustFall(), Is.Empty);
            Assert.That(stacks.Carried(a), Is.Empty);
        }

        [Test]
        public void Reseat_ReplacesTheOldLink()
        {
            stacks.Seat(c, a);
            stacks.Seat(c, b);
            Assert.That(stacks.SupportOf(c), Is.SameAs(b));
            Assert.That(stacks.Carried(a), Is.Empty);
            Assert.That(stacks.Carried(b), Is.EquivalentTo(new[] { c }));
            stacks.Seat(c, null);
            Assert.That(stacks.SupportOf(c), Is.Null);
            Assert.That(stacks.Carried(b), Is.Empty);
        }

        [Test]
        public void ALeaningThing_IsNeverWeighed_ButFallsWithItsSupport()
        {
            Place(b, 0.07f, 0.1f);   // far off a
            stacks.Seat(b, a, leaning: true);
            Assert.That(stacks.MustFall(), Is.Empty);
            stacks.Forget(a);
            Assert.That(stacks.MustFall(), Is.EquivalentTo(new[] { b }));
        }

        [Test]
        public void Leans_IsTrueOnlyForAThingRecordedLeaning()
        {
            stacks.Seat(b, a);
            stacks.Seat(c, a, leaning: true);
            Assert.That(stacks.Leans(b), Is.False);
            Assert.That(stacks.Leans(c), Is.True);
            Assert.That(stacks.Leans(a), Is.False, "not recorded");
            Assert.That(stacks.Leans(null), Is.False);
            stacks.Forget(c);
            Assert.That(stacks.Leans(c), Is.False);
        }
    }
}
