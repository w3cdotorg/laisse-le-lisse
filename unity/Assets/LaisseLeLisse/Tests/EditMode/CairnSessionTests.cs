using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    // Plan 22, task 6: the session seats a cairn's stones on one another when the layout raises it.
    public class CairnSessionTests
    {
        GameObject host, layoutGo; Material template; BeachSession session; BeachLayout layout;

        [SetUp]
        public void SetUp()
        {
            FoundView.ResetLandingBudget();
            FoundBakery.ForceSynchronous = true;
            layoutGo = new GameObject("Layout");
            template = new Material(Shader.Find("HDRP/LayeredLit"));
            layout = layoutGo.AddComponent<BeachLayout>();
            layout.Materials = layoutGo.AddComponent<FoundMaterials>(); layout.Materials.Stone = template; layout.Materials.Shell = template; layout.Materials.Reveal = template; layout.Materials.Glass = template;
            layout.TextureSize = 64; layout.Count = 24;
            layout.MinZ = 0.5f; layout.MaxZ = 1.3f; layout.HalfWidth = 1.0f;
            layout.Frame = new RestFrame(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(18.97f, 0f, 0f), 50f, 1.6f);
            host = new GameObject("session");
            session = host.AddComponent<BeachSession>();
            session.Layout = layout;
            session.WireStack();
        }

        [TearDown]
        public void TearDown()
        {
            FoundBakery.ForceSynchronous = null;
            Object.DestroyImmediate(host); Object.DestroyImmediate(layoutGo); Object.DestroyImmediate(template);
        }

        [Test]
        public void ARaisedCairn_IsSeatedStoneOnStone()
        {
            for (int seed = 1; seed < 200 && layout.CairnStones.Count == 0; seed++)
            {
                session.Stacks.Clear();
                layout.Cairn = CairnDraw.For(layout.Beach, seed, force: true);
                layout.Build(seed);
            }
            var pile = layout.CairnStones;
            Assert.That(pile.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(session.Stacks.SupportOf(pile[0]), Is.Null, "the bottom one lies on the sand");
            for (int i = 1; i < pile.Count; i++) Assert.That(session.Stacks.SupportOf(pile[i]), Is.SameAs(pile[i - 1]));
            Assert.That(session.Stacks.MustFall(), Is.Empty, "a cairn that stands does not fall");
        }

        [Test]
        public void RaiseACairn_OnThePresentTide_OnceOnly()
        {
            layout.Build(777);
            bool raised = false;
            for (int i = 0; i < 40 && layout.CairnStones.Count == 0; i++) raised = session.RaiseACairn();
            Assert.That(raised, Is.True);
            Assert.That(layout.CairnStones.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(session.Stacks.SupportOf(layout.CairnStones[1]), Is.SameAs(layout.CairnStones[0]));
            Assert.That(session.RaiseACairn(), Is.False, "one stands");
        }

        [Test]
        public void APileThatCannotStand_IsNotSeated()
        {
            layout.PilePlacementFails = true;
            for (int seed = 1; seed < 12; seed++)
            {
                layout.Cairn = CairnDraw.For(layout.Beach, seed, force: true);
                layout.Build(seed);
            }
            Assert.That(layout.CairnStones, Is.Empty);
            Assert.That(session.Stacks.Count, Is.EqualTo(0), "nothing recorded in Stacks");
            Assert.That(layout.Pebbles.Count, Is.EqualTo(24));
        }

        [Test]
        public void TheDevKey_DoesNotTake_AStackedOrHeldThing()
        {
            layout.Build(5);
            var heldView = layout.Pebbles[0]; var carrier = layout.Pebbles[1]; var carried = layout.Pebbles[2]; var plain = layout.Pebbles[3];
            carried.transform.position = carrier.transform.position + Vector3.up * 0.03f;   // squarely over it: the pick lets nothing fall
            session.Stacks.Seat(carried, carrier);
            session.Pick(heldView);
            Assert.That(session.Held, Is.Not.Null);
            Assert.That(layout.Removable(heldView), Is.False, "the thing in the hand");
            Assert.That(layout.Removable(carrier), Is.False, "it carries another");
            Assert.That(layout.Removable(carried), Is.False, "it rests on another");
            Assert.That(layout.Removable(plain), Is.True);

            // a crowd on every spot of a plan, all of them stacked: the key finds nothing it may take
            var plan = CairnDraw.For(layout.Beach, 9, force: true).Value;
            var crowd = new System.Collections.Generic.List<FoundView>();
            foreach (var u in plan.Spots)
            {
                var v = new GameObject("Crowd").AddComponent<FoundView>();
                float x = (2f * u.x - 1f) * layout.HalfWidth, z = CairnDraw.MinZ + u.y * (CairnDraw.MaxZ - CairnDraw.MinZ);
                v.transform.position = new Vector3(x, SandRelief.Height(x, z), z);
                layout.Adopt(v); crowd.Add(v);
            }
            for (int i = 1; i < crowd.Count; i++) session.Stacks.Seat(crowd[i], crowd[0]);
            session.Stacks.Seat(crowd[0], plain);
            int before = layout.Pebbles.Count;
            Assert.That(layout.AddCairn(plan), Is.False);
            Assert.That(layout.Pebbles.Count, Is.EqualTo(before), "nothing was given up");
            Assert.That(crowd.TrueForAll(v => v != null));
        }
    }
}
