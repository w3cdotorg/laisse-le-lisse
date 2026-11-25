using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class SatchelLogicTests
    {
        static void Run(SatchelLogic s, float seconds) { for (float t = 0f; t < seconds - 1e-4f; t += 1f / 60f) s.Tick(1f / 60f); }

        [Test]
        public void Toggle_OpensThenCloses()
        {
            var s = new SatchelLogic { OpenSeconds = 0.5f };
            Assert.That(s.Toggle(allowed: false, count: 3), Is.False);
            Assert.That(s.Toggle(true, 3), Is.True); Assert.That(s.Current, Is.EqualTo(SatchelLogic.State.Opening)); Assert.That(s.Count, Is.EqualTo(3));
            Assert.That(s.Toggle(true, 3), Is.False, "mid-move");
            Run(s, 0.25f); Assert.That(s.Open01, Is.EqualTo(0.5f).Within(0.08f)); Assert.That(s.PickingAllowed, Is.False);
            Run(s, 0.3f); Assert.That(s.Current, Is.EqualTo(SatchelLogic.State.Open)); Assert.That(s.Open01, Is.EqualTo(1f)); Assert.That(s.PickingAllowed, Is.True);
            Assert.That(s.Toggle(true, 3), Is.True); Run(s, 0.6f); Assert.That(s.Current, Is.EqualTo(SatchelLogic.State.Closed)); Assert.That(s.Open01, Is.EqualTo(0f));
        }

        [Test]
        public void Flags_FireOnce()
        {
            var s = new SatchelLogic { OpenSeconds = 0.1f };
            s.Toggle(true, 1); int opened = 0, closed = 0;
            for (int i = 0; i < 30; i++) { s.Tick(1f / 60f); if (s.JustOpened) opened++; if (s.JustClosed) closed++; }
            s.Toggle(true, 1);
            for (int i = 0; i < 30; i++) { s.Tick(1f / 60f); if (s.JustOpened) opened++; if (s.JustClosed) closed++; }
            Assert.That(opened, Is.EqualTo(1)); Assert.That(closed, Is.EqualTo(1));
        }

        [Test]
        public void Slots_ThreeRowsInView()
        {
            var s = new SatchelLogic(); s.Toggle(true, 12); Run(s, 3f);   // glide run out
            Assert.That(s.Rows, Is.EqualTo(4));
            Assert.That(s.SlotLocal(0).x, Is.EqualTo(-SatchelLogic.ColumnPitch).Within(1e-4f));
            Assert.That(s.SlotLocal(2).x, Is.EqualTo(SatchelLogic.ColumnPitch).Within(1e-4f));
            Assert.That(s.SlotLocal(3).z, Is.EqualTo(SatchelLogic.RowPitch).Within(1e-4f), "second row further in");
            Assert.That(s.SlotLocal(0).z, Is.EqualTo(0f).Within(1e-4f));
            for (int i = 0; i <= 8; i++) Assert.That(s.SlotVisible(i), Is.True, "slot " + i);
            Assert.That(s.SlotVisible(9), Is.False, "fourth row waits");
        }

        [Test]
        public void Scroll_ClampsToTheRows()
        {
            var s = new SatchelLogic(); s.Toggle(true, 40); Run(s, 3f);   // 14 rows, glide run out
            s.ScrollBy(-1f); Assert.That(s.Scroll, Is.EqualTo(0f));
            s.ScrollBy(100f); Assert.That(s.Scroll, Is.EqualTo(11f), "last three rows in view");
            Assert.That(s.SlotLocal(35).z, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(s.SlotVisible(0), Is.False); Assert.That(s.SlotVisible(39), Is.True);
            var few = new SatchelLogic(); few.Toggle(true, 3); Run(few, 3f); few.ScrollBy(5f); Assert.That(few.Scroll, Is.EqualTo(0f));
        }

        [Test]
        public void Open_GlidesForwardToTheNewest()
        {
            var s = new SatchelLogic { OpenSeconds = 0.5f };
            s.Toggle(true, 12);   // 4 rows
            Assert.That(s.Gliding, Is.True); Assert.That(s.Scroll, Is.EqualTo(1f));
            Run(s, 0.3f); Assert.That(s.Current, Is.EqualTo(SatchelLogic.State.Opening)); Assert.That(s.Scroll, Is.EqualTo(1f), "still in its starting place while opening");
            Run(s, 0.2f + SatchelLogic.GlideSeconds * 0.5f); Assert.That(s.Gliding, Is.True); Assert.That(s.Scroll, Is.EqualTo(0.5f).Within(0.15f));
            Run(s, SatchelLogic.GlideSeconds); Assert.That(s.Gliding, Is.False); Assert.That(s.Scroll, Is.EqualTo(0f));

            var big = new SatchelLogic { OpenSeconds = 0.5f };
            big.Toggle(true, 40);   // 14 rows
            Assert.That(big.Scroll, Is.EqualTo(2f), "starts two rows in, not at the oldest");
            Run(big, 0.5f + SatchelLogic.GlideSeconds + 0.1f); Assert.That(big.Scroll, Is.EqualTo(0f)); Assert.That(big.Gliding, Is.False);

            var fits = new SatchelLogic { OpenSeconds = 0.5f };
            fits.Toggle(true, 9);
            Assert.That(fits.Gliding, Is.False);
            for (int i = 0; i < 120; i++) { fits.Tick(1f / 60f); Assert.That(fits.Scroll, Is.EqualTo(0f)); }
        }

        [Test]
        public void Glide_StopsWhenTheUserScrolls()
        {
            var s = new SatchelLogic { OpenSeconds = 0.5f };
            s.Toggle(true, 40);   // 14 rows, the glide starts 2 rows in: no clamp in reach of the assertions
            Run(s, 0.5f + SatchelLogic.GlideSeconds * 0.5f);
            Assert.That(s.Gliding, Is.True);
            float mid = s.Scroll; Assert.That(mid, Is.GreaterThan(0f).And.LessThan(2f));
            s.ScrollBy(0.5f);
            Assert.That(s.Gliding, Is.False);
            Assert.That(s.Scroll, Is.EqualTo(mid + 0.5f).Within(1e-4f), "the delta applies from where the glide was");
            Run(s, 1f); Assert.That(s.Scroll, Is.EqualTo(mid + 0.5f).Within(1e-4f));
        }

        [Test]
        public void Glide_IgnoresAZeroScroll()
        {
            var s = new SatchelLogic { OpenSeconds = 0.5f };
            s.Toggle(true, 40);
            Run(s, 0.5f + SatchelLogic.GlideSeconds * 0.5f);
            s.ScrollBy(0f); Assert.That(s.Gliding, Is.True);
            Run(s, SatchelLogic.GlideSeconds); Assert.That(s.Gliding, Is.False); Assert.That(s.Scroll, Is.EqualTo(0f));
            var o = new SatchelLogic { OpenSeconds = 0.5f };
            o.Toggle(true, 40); Run(o, 0.2f);
            o.ScrollBy(0.7f); Assert.That(o.Gliding, Is.True, "a scroll while opening does not end the glide"); Assert.That(o.Scroll, Is.EqualTo(2.7f).Within(1e-4f), "the delta applies and is clamped, as before");
        }

        [Test]
        public void Glide_EndsWhenTheBagCloses()
        {
            var s = new SatchelLogic { OpenSeconds = 0.5f };
            s.Toggle(true, 12); Run(s, 0.5f + 0.4f);
            Assert.That(s.Toggle(true, 12), Is.True); Assert.That(s.Gliding, Is.False);
            float held = s.Scroll; Run(s, 0.3f); Assert.That(s.Scroll, Is.EqualTo(held));
        }
    }
}
