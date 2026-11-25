using NUnit.Framework;
using UnityEngine;

namespace LaisseLeLisse.Tests
{
    public class ShoreFilmTests
    {
        // A plain 3 % slope, still water line at z 6; a run-up bump at z 4.0-4.5 separated from the sea by a dry strip.
        static float Sand(float x, float z) => -(z - 6f) * 0.03f;
        static float WaterWithBump(float x, float z)
        {
            if (z >= 4.0f && z <= 4.5f) return Sand(x, z) + 0.01f;   // the bump tops the sand by 1 cm
            if (z > 5.6f) return 0f;                                   // the sea, still level 0
            return -0.2f;                                              // between: the trough, well under the sand
        }

        static ShoreFilm Film() => new ShoreFilm(8, 128, 1f, 1.4f, 11f, Sand);

        static int Row(ShoreFilm f, float z) => Mathf.Clamp(Mathf.FloorToInt((z - f.MinZ) / (f.MaxZ - f.MinZ) * f.Height), 0, f.Height - 1);

        [Test]
        public void Film_BridgesTheDryStripBetweenTheSeaAndARunUp()
        {
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            Assert.That(f.Opacity(3, Row(f, 5.0f), 10f), Is.GreaterThan(0.5f), "the dry strip is under the sheet");
            Assert.That(f.Opacity(3, Row(f, 4.2f), 10f), Is.GreaterThan(0.5f), "the bump itself");
            Assert.That(f.Opacity(3, Row(f, 3.5f), 10f), Is.EqualTo(0f), "landward of the front: bare sand");
        }

        [Test]
        public void Film_FadesOutInDeepWater()
        {
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            Assert.That(f.Opacity(3, Row(f, 10f), 10f), Is.EqualTo(0f).Within(1e-3f), "12 cm deep: the HDRP sea shows there");
        }

        [Test]
        public void Film_DrainsOverTheBackwash()
        {
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            f.Update((x, z) => z > 5.6f ? 0f : -0.2f, 0f, 10.1f);   // the bump has drained
            int bump = Row(f, 4.2f);
            Assert.That(f.Opacity(3, bump, 10.1f), Is.GreaterThan(0.5f), "a thin sheet lingers");
            Assert.That(f.Opacity(3, bump, 10f + ShoreFilm.BackwashSeconds + 0.01f), Is.EqualTo(0f));
        }

        [Test]
        public void Foam_LacesTheFront()
        {
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            float atFront = f.Foam(3, Row(f, 4.05f), 10f);
            Assert.That(atFront, Is.GreaterThan(0.7f));
            Assert.That(f.Foam(3, Row(f, 4.05f + 0.5f), 10f), Is.EqualTo(0f), "half a metre seaward of the front");
        }

        [Test]
        public void Film_WritesTintAndOpacity()
        {
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            var rgba = new byte[f.Width * f.Height * 4];
            f.WriteRgba(10f, rgba, new Color32(20, 30, 40, 255), new Color32(250, 250, 250, 255));
            int front = (Row(f, 4.05f) * f.Width + 3) * 4, strip = (Row(f, 5.0f) * f.Width + 3) * 4;
            Assert.That(rgba[front], Is.GreaterThan(rgba[strip]), "foam is whiter than the sheet");
            Assert.That(rgba[strip + 3], Is.GreaterThanOrEqualTo((int)(ShoreFilm.SheetAlpha * 255f) - 1), "the sheet is visible");
        }

        [Test]
        public void WetSand_BridgesTheStripToo()
        {
            var w = new ShoreWetness(64, 50f, 30f, 6f);
            w.SetSandHeights(Sand);
            w.MarkUnderWater(WaterWithBump, 1.4f, 11f, 0f, 10f);
            var strip = ShoreWetness.TexelOf(new Vector2(0f, 5.0f), 64, 30f, 6f);
            var land = ShoreWetness.TexelOf(new Vector2(0f, 3.0f), 64, 30f, 6f);
            Assert.That(w.Weight(strip.x, strip.y, 10f), Is.EqualTo(1f), "no wet patch cut off from the sea");
            Assert.That(w.Weight(land.x, land.y, 10f), Is.EqualTo(0f));
        }

        [Test]
        public void View_MeshSitsOnTheSandVerticesLifted()
        {
            var mesh = ShoreFilmView.BuildMesh(30f, 0.25f, 1.5f, 11f, ShoreFilmView.Lift);
            try
            {
                var vs = mesh.vertices; var uv = mesh.uv;
                Assert.That(vs.Length, Is.EqualTo(121 * 39));
                for (int k = 0; k < vs.Length; k += 37)
                {
                    Assert.That(vs[k].y, Is.EqualTo(SandRelief.Height(vs[k].x, vs[k].z) + ShoreFilmView.Lift).Within(1e-5f));
                    Assert.That(Mathf.Repeat(vs[k].x + 15f, 0.25f), Is.EqualTo(0f).Within(1e-4f).Or.EqualTo(0.25f).Within(1e-4f), "on the sand mesh's grid");
                    Assert.That(uv[k].x, Is.InRange(0f, 1f)); Assert.That(uv[k].y, Is.InRange(0f, 1f));
                }
                Assert.That(ShoreFilmView.Lift, Is.InRange(0.005f, 0.02f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Front_IsFeatheredNotStepped()
        {
            // 2026-11-06, first look from above: on a 3 % slope a row of the grid is 2 mm of height, so a 0-to-1 front drew
            // stairs. The edge ramps over FeatherMetres of margin instead.
            var f = Film();
            f.Update((x, z) => 0.02f, 0f, 10f);   // still water 2 cm up: the front sits at z 5.33
            float maxStep = 0f;
            for (int r = 1; r < f.Height; r++) maxStep = Mathf.Max(maxStep, Mathf.Abs(f.Opacity(3, r, 10f) - f.Opacity(3, r - 1, 10f)));
            Assert.That(maxStep, Is.LessThan(0.3f));
            Assert.That(f.Opacity(3, Row(f, 5.6f), 10f), Is.GreaterThan(0.9f), "a few centimetres seaward the sheet is whole");
        }

        [Test]
        public void Backwash_KeepsTheSheetsTintAndThinsOut()
        {
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            f.Update((x, z) => z > 5.6f ? 0f : -0.2f, 0f, 10.5f);   // the run-up has drained; the strip is bare again
            var rgba = new byte[f.Width * f.Height * 4];
            f.WriteRgba(10.5f, rgba, new Color32(60, 68, 72, 255), new Color32(250, 250, 250, 255));
            int strip = (Row(f, 5.4f) * f.Width + 3) * 4;
            Assert.That(rgba[strip + 3], Is.GreaterThan(0), "still draining");
            Assert.That(rgba[strip + 3], Is.LessThan((int)(ShoreFilm.SheetAlpha * 255f)), "thinner than a covered sheet");
            Assert.That(rgba[strip + 1], Is.EqualTo(68), "the sheet's tint");
        }

        [Test]
        public void Backwash_LingersWhenTheWaterDrainsSlowly()
        {
            // Review of plan 8: a smooth drain walked each texel down the feather, re-covering it fainter at every update,
            // so the 1.2 s sheet never lingered. The water here drops 1 mm per update, 50 updates a second.
            var f = Film();
            int row = Row(f, 5.5f);
            float sandAt = Sand(0f, f.Z(row));
            float t = 10f;
            int k = 0;
            for (; k < 200; k++, t += 0.02f)
            {
                float level = sandAt + 0.005f - 0.001f * k;
                f.Update((x, z) => level, 0f, t);
                if (level - sandAt < -ShoreFilm.FeatherMetres) break;   // the texel has just left the feather
            }
            Assert.That(f.Opacity(3, row, t + 0.02f), Is.GreaterThan(0.5f), "a draining sheet lingers through the backwash");
        }

        [Test]
        public void Update_CanTakeEveryOtherColumn()
        {
            // 2026-11-06: the whole film every readback cost about 3 ms on the main thread and the build dropped frames, so the
            // view refreshed half the columns per readback. Plan 17b: the view's default is stride 1; the film keeps the option.
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f, phase: 0, stride: 2);
            int strip = Row(f, 5.0f);
            Assert.That(f.Opacity(0, strip, 10f), Is.GreaterThan(0.5f));
            Assert.That(f.Opacity(1, strip, 10f), Is.EqualTo(0f), "not this time");
            f.Update(WaterWithBump, 0f, 10.03f, phase: 1, stride: 2);
            Assert.That(f.Opacity(1, strip, 10.03f), Is.GreaterThan(0.5f));
            var rgba = new byte[f.Width * f.Height * 4];
            f.WriteRgba(10.03f, rgba, new Color32(60, 68, 72, 255), new Color32(250, 250, 250, 255), phase: 1, stride: 2);
            Assert.That(rgba[(strip * f.Width + 1) * 4 + 3], Is.GreaterThan(0));
            Assert.That(rgba[(strip * f.Width + 0) * 4 + 3], Is.EqualTo(0), "the other half is written next time");
        }

        [Test]
        public void Due_EveryFrameWhenOne_EveryOtherWhenTwo()
        {
            for (int frame = 1; frame <= 6; frame++)
            {
                Assert.That(ShoreWetnessUpdater.Due(frame, 1), Is.True);
                Assert.That(ShoreWetnessUpdater.Due(frame, 0), Is.True);
                Assert.That(ShoreWetnessUpdater.Due(frame, -3), Is.True);
                Assert.That(ShoreWetnessUpdater.Due(frame, 2), Is.EqualTo(frame % 2 == 0));
            }
        }

        [Test]
        public void TheFilm_DefaultsToEveryColumnEveryFrame()
        {
            var go = new GameObject("Shore");
            try
            {
                var view = go.AddComponent<ShoreFilmView>();
                var updater = go.AddComponent<ShoreWetnessUpdater>();
                Assert.That(view.Stride, Is.EqualTo(1), "the whole film at 60 Hz: chosen by eye with the E key, 2026-11-16");
                Assert.That(updater.FilmEveryNthFrame, Is.EqualTo(1));
                Assert.That(updater.EveryNthFrame, Is.EqualTo(2), "the wet mask keeps its every-second-frame");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AFullRefresh_WritesEveryColumn()
        {
            var f = Film();
            int strip = Row(f, 5.0f);
            var tint = new Color32(60, 68, 72, 255); var foam = new Color32(250, 250, 250, 255);
            f.Update(WaterWithBump, 0f, 10f, phase: 0, stride: 1);
            var rgba = new byte[f.Width * f.Height * 4];
            f.WriteRgba(10f, rgba, tint, foam, phase: 0, stride: 1);
            for (int c = 0; c < f.Width; c++)
                Assert.That(rgba[(strip * f.Width + c) * 4 + 3], Is.GreaterThan(0), "column " + c + " of a covered row");

            // What the throttle did: stride 2 leaves the odd columns untouched.
            var g = Film();
            g.Update(WaterWithBump, 0f, 10f, phase: 0, stride: 2);
            var half = new byte[g.Width * g.Height * 4];
            g.WriteRgba(10f, half, tint, foam, phase: 0, stride: 2);
            for (int c = 0; c < g.Width; c++)
                Assert.That(half[(strip * g.Width + c) * 4 + 3] > 0, Is.EqualTo(c % 2 == 0), "column " + c + " at stride 2");
        }

        [Test]
        public void VisibleRows_SpanTheSheetOnly()
        {
            // 2026-11-06: the film mesh shaded every pixel of the band, alpha 0 included, from 1.5 m out (a large part of the
            // screen): the build dropped frames. The view draws only the rows the sheet can be seen in.
            var f = Film();
            f.Update(WaterWithBump, 0f, 10f);
            var rgba = new byte[f.Width * f.Height * 4];
            f.WriteRgba(10f, rgba, new Color32(60, 68, 72, 255), new Color32(250, 250, 250, 255));
            Assert.That(f.VisibleRows(out int first, out int last), Is.True);
            Assert.That(f.Z(first), Is.InRange(3.8f, 4.1f), "from the run-up's front");
            Assert.That(f.Z(last), Is.InRange(5.6f, 9f), "to where the sea is too deep for the sheet");
            var bare = Film();
            bare.Update((x, z) => -1f, 0f, 10f);
            bare.WriteRgba(10f, rgba, new Color32(60, 68, 72, 255), new Color32(250, 250, 250, 255));
            Assert.That(bare.VisibleRows(out _, out _), Is.False);
        }

        [Test]
        public void Film_StaysFadedSeawardOfDeepWater()
        {
            // Plan 8b: the film faded over a deep crest and reappeared over the shallower water behind it (~7 % of its
            // columns), a light rim around the crest that drew basins. Once faded going seaward, it stays faded.
            var f = Film();
            f.Update((x, z) =>
            {
                if (z < 4.0f) return Sand(x, z) - 0.2f;                  // dry, landward of the front
                if (z >= 4.0f && z < 4.6f) return Sand(x, z) + 0.01f;    // the thin front
                if (z >= 4.6f && z < 5.2f) return Sand(x, z) + 0.08f;    // a deep crest
                if (z >= 5.2f && z < 5.8f) return Sand(x, z) + 0.01f;    // shallow again behind it
                return Sand(x, z) + 0.10f;                              // the sea
            }, 0f, 10f);
            Assert.That(f.Opacity(3, Row(f, 4.3f), 10f), Is.GreaterThan(0.5f), "the front shows");
            Assert.That(f.Opacity(3, Row(f, 4.9f), 10f), Is.EqualTo(0f).Within(1e-3f), "faded over the crest");
            Assert.That(f.Opacity(3, Row(f, 5.5f), 10f), Is.EqualTo(0f).Within(1e-3f), "and does not come back behind it");
        }

        // Plan 20: the plankton. A uniform level raised a few millimetres a step, as a surge would: on this slope one centimetre
        // of level is 33 cm of front, so the front really advances over texels.
        static readonly Color32 Blue = new Color32(70, 190, 255, 255);

        static void Drive(ShoreFilm f, ref float t, float from, float to, float dt = 1f / 60f, float step = 0.003f, int stride = 1)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(to - from) / step));
            int phase = 0;
            for (int k = 1; k <= n; k++)
            {
                float level = Mathf.Lerp(from, to, k / (float)n);
                t += dt;
                f.Update((x, z) => level, 0f, t, phase, stride);
                phase = (phase + 1) % stride;
            }
        }

        static float MaxGlow(ShoreFilm f, float now, out int bestC, out int bestR)
        {
            float best = 0f; bestC = -1; bestR = -1;
            for (int r = 0; r < f.Height; r++)
                for (int c = 0; c < f.Width; c++)
                {
                    float g = f.Glow(c, r, now);
                    if (g > best) { best = g; bestC = c; bestR = r; }
                }
            return best;
        }

        static ShoreFilm Tracking() { var f = Film(); f.TrackArrivals = true; return f; }

        [Test]
        public void Glow_FlaresWhereTheFrontArrives_AndFades()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0f, 0f, t);   // the sea stands at the still line
            Drive(f, ref t, 0f, 0.06f);
            float g = MaxGlow(f, t, out int c, out int r);
            Assert.That(g, Is.GreaterThan(0.5f), "the texel the front has just reached glows");
            Assert.That(f.Z(r), Is.LessThan(6f), "landward of the still line: where the front came");
            // The sea goes on standing; the texel is covered for two seconds.
            for (int k = 0; k < 120; k++) { t += 1f / 60f; f.Update((x, z) => 0.06f, 0f, t); }
            Assert.That(f.Glow(c, r, t), Is.EqualTo(0f), "covered for two seconds: dark");
            Assert.That(f.Glow(c, r, t - 1.9f + ShoreFilm.GlowSeconds), Is.EqualTo(0f));
            Assert.That(MaxGlow(f, t, out _, out _), Is.EqualTo(0f), "nothing flares where the sea only stands");
        }

        [Test]
        public void Glow_DiesExactlyAtGlowSeconds_AndFallsBeforeIt()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0f, 0f, t);
            Drive(f, ref t, 0f, 0.06f);
            MaxGlow(f, t, out int c, out int r);
            // The last step reached it a sixtieth ago at most: compare two instants, both under the one cover.
            float a = f.Glow(c, r, t), b = f.Glow(c, r, t + 0.5f), d = f.Glow(c, r, t + 1.0f);
            Assert.That(a, Is.GreaterThan(b)); Assert.That(b, Is.GreaterThan(d)); Assert.That(d, Is.GreaterThan(0f));
            Assert.That(f.Glow(c, r, t + ShoreFilm.GlowSeconds), Is.EqualTo(0f), "exactly nothing, not a few percent");
        }

        [Test]
        public void Glow_NothingWhereTheSeaStands()
        {
            var f = Tracking();
            float t = 10f;
            for (int k = 0; k < 300; k++) { t += 1f / 60f; f.Update((x, z) => 0f, 0f, t); Assert.That(MaxGlow(f, t, out _, out _), Is.EqualTo(0f), "step " + k); }
        }

        [Test]
        public void Glow_ComesAgainWithTheNextSurge()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0f, 0f, t);
            Drive(f, ref t, 0f, 0.06f);
            Assert.That(MaxGlow(f, t, out _, out _), Is.GreaterThan(0.5f));
            Drive(f, ref t, 0.06f, 0f, 1f / 30f);   // drains
            for (int k = 0; k < 40; k++) { t += 0.1f; f.Update((x, z) => 0f, 0f, t); }   // dry for longer than the backwash and the glow
            Assert.That(MaxGlow(f, t, out _, out _), Is.EqualTo(0f));
            Drive(f, ref t, 0f, 0.06f);
            Assert.That(MaxGlow(f, t, out _, out _), Is.GreaterThan(0.5f), "the next surge lights again");
        }

        [Test]
        public void Glow_NoFlashAfterAPause()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0.05f, 0f, t);
            t += 30f;   // the app was hidden
            f.Update((x, z) => 0.05f, 0f, t);
            Assert.That(MaxGlow(f, t, out _, out _), Is.EqualTo(0f), "the wet band does not flare all at once");
            Drive(f, ref t, 0.05f, 0.09f);
            Assert.That(MaxGlow(f, t, out _, out _), Is.GreaterThan(0.5f), "a front that really advances still lights");
        }

        [Test]
        public void Glow_NoFlashAfterAPause_WithAlternatingColumns()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0.05f, 0f, t, 0, 2);
            t += 1f / 60f; f.Update((x, z) => 0.05f, 0f, t, 1, 2);
            Assert.That(MaxGlow(f, t, out _, out _), Is.EqualTo(0f), "the other half of the columns does not flare on the next call");
        }

        [Test]
        public void Glow_FollowsTheStride()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0f, 0f, t, 0, 2);
            Drive(f, ref t, 0f, 0.06f, stride: 2);
            var dst = new byte[f.Width * f.Height * 4];
            for (int k = 0; k < dst.Length; k++) dst[k] = 77;
            f.WriteGlow(t, dst, Blue, 0, 2);
            bool anyEven = false;
            for (int r = 0; r < f.Height; r++)
                for (int c = 0; c < f.Width; c++)
                {
                    int k = (r * f.Width + c) * 4;
                    if (c % 2 == 1) { Assert.That(dst[k], Is.EqualTo(77), "column " + c + " is left as it was"); Assert.That(dst[k + 3], Is.EqualTo(77)); }
                    else { Assert.That(dst[k + 3], Is.EqualTo(255)); anyEven |= dst[k + 2] > 0; }
                }
            Assert.That(anyEven, Is.True, "the written columns glow");
        }

        [Test]
        public void WriteGlow_WritesTheColourTimesTheGlow_AndMarksItsRows()
        {
            var f = Tracking();
            float t = 10f;
            f.Update((x, z) => 0f, 0f, t);
            Drive(f, ref t, 0f, 0.06f);
            f.Update((x, z) => -0.2f, 0f, t + 0.02f);   // the whole sheet drains away
            float now = t + 1.25f;                      // past the backwash, inside the glow
            var dst = new byte[f.Width * f.Height * 4];
            var rgba = new byte[dst.Length];
            f.WriteRgba(now, rgba, new Color32(60, 68, 72, 255), new Color32(250, 250, 250, 255));
            Assert.That(f.VisibleRows(out _, out _), Is.False, "the sheet is gone");
            f.WriteGlow(now, dst, Blue);
            Assert.That(f.VisibleRows(out int first, out int last), Is.True, "the glow keeps its rows");
            float g = MaxGlow(f, now, out int c, out int r);
            Assert.That(g, Is.GreaterThan(1f / 255f));
            Assert.That(r, Is.InRange(first, last));
            int k = (r * f.Width + c) * 4;
            Assert.That(dst[k], Is.EqualTo(Mathf.RoundToInt(70 * g))); Assert.That(dst[k + 1], Is.EqualTo(Mathf.RoundToInt(190 * g)));
            Assert.That(dst[k + 2], Is.EqualTo(Mathf.RoundToInt(255 * g))); Assert.That(dst[k + 3], Is.EqualTo(255));
            int dark = (0 * f.Width + 0) * 4;   // the landward edge: never reached
            Assert.That(dst[dark], Is.EqualTo(0)); Assert.That(dst[dark + 2], Is.EqualTo(0)); Assert.That(dst[dark + 3], Is.EqualTo(255));
        }

        [Test]
        public void WithoutTracking_NothingIsRemembered()
        {
            var off = Film(); var on = Tracking();
            float t1 = 10f, t2 = 10f;
            off.Update((x, z) => 0f, 0f, t1); on.Update((x, z) => 0f, 0f, t2);
            Drive(off, ref t1, 0f, 0.06f); Drive(on, ref t2, 0f, 0.06f);
            Assert.That(MaxGlow(off, t1, out _, out _), Is.EqualTo(0f), "tracking off: no glow anywhere");
            Assert.That(MaxGlow(on, t2, out _, out _), Is.GreaterThan(0f));
            var a = new byte[off.Width * off.Height * 4]; var b = new byte[a.Length];
            off.WriteRgba(t1, a, new Color32(20, 30, 40, 255), new Color32(250, 250, 250, 255));
            on.WriteRgba(t2, b, new Color32(20, 30, 40, 255), new Color32(250, 250, 250, 255));
            Assert.That(b, Is.EqualTo(a), "the sheet's bytes do not depend on the tracking");
            // The assertions of Film_WritesTintAndOpacity, tracking on.
            var g = Tracking();
            g.Update(WaterWithBump, 0f, 10f);
            var rgba = new byte[g.Width * g.Height * 4];
            g.WriteRgba(10f, rgba, new Color32(20, 30, 40, 255), new Color32(250, 250, 250, 255));
            int front = (Row(g, 4.05f) * g.Width + 3) * 4, strip = (Row(g, 5.0f) * g.Width + 3) * 4;
            Assert.That(rgba[front], Is.GreaterThan(rgba[strip]));
            Assert.That(rgba[strip + 3], Is.GreaterThanOrEqualTo((int)(ShoreFilm.SheetAlpha * 255f) - 1));
        }

        // The view (plan 20): the glow's second texture and renderer, only where the beach has plankton.
        static (GameObject go, ShoreFilmView view, GameObject glow) GlowView(bool withRenderer)
        {
            var go = new GameObject("ShoreFilm");
            var view = go.AddComponent<ShoreFilmView>();
            GameObject glow = null;
            if (withRenderer)
            {
                glow = new GameObject("ShoreGlow"); glow.transform.SetParent(go.transform, false);
                glow.AddComponent<MeshFilter>(); var r = glow.AddComponent<MeshRenderer>(); r.enabled = false;
                view.GlowRenderer = r;
            }
            view.Ensure();
            return (go, view, glow);
        }

        static void Free(GameObject go, ShoreFilmView view)
        {
            view.GetType().GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
            Object.DestroyImmediate(go);
        }

        static void Surge(ShoreFilmView view, ref float t, int steps)
        {
            for (int k = 0; k < steps; k++)
            {
                float level = 0.003f * k; t += 1f / 60f;
                view.Refresh((x, z) => level, 0f, t);
            }
        }

        [Test]
        public void Plankton_Zero_LeavesTheGlowRendererOff_AndWritesNothing()
        {
            var (go, view, glow) = GlowView(true);
            try
            {
                float t = 10f;
                Surge(view, ref t, 30);
                Assert.That(view.Plankton, Is.EqualTo(0f));
                Assert.That(view.GlowUploads, Is.EqualTo(0));
                Assert.That(view.GlowRenderer.enabled, Is.False);
                Assert.That(view.GlowTexture, Is.Null, "no second texture is even made");
                Assert.That(view.Film.TrackArrivals, Is.False);
            }
            finally { Free(go, view); }
        }

        [Test]
        public void Plankton_One_UploadsTheGlow()
        {
            var (go, view, glow) = GlowView(true);
            try
            {
                view.Plankton = 1f;
                float t = 10f;
                Surge(view, ref t, 30);
                Assert.That(view.Film.TrackArrivals, Is.True);
                Assert.That(view.GlowUploads, Is.EqualTo(30), "one upload a refresh");
                Assert.That(view.GlowRenderer.enabled, Is.True);
                Assert.That(view.GlowTexture, Is.Not.Null);
                Assert.That(view.GlowTexture.width, Is.EqualTo(256)); Assert.That(view.GlowTexture.height, Is.EqualTo(128));
                Assert.That(view.GlowTexture.format, Is.EqualTo(TextureFormat.RGBA32));
                Assert.That(glow.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null, "the glow shares the view's mesh");
                Assert.That(glow.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(go.GetComponent<MeshFilter>().sharedMesh));
                var block = new MaterialPropertyBlock();
                view.GlowRenderer.GetPropertyBlock(block);
                Assert.That(block.GetTexture("_EmissiveColorMap"), Is.SameAs(view.GlowTexture));
                Assert.That(block.GetColor("_EmissiveColor").r, Is.EqualTo(view.GlowNits).Within(1e-3f));
                Assert.That(block.GetColor("_EmissiveColor").a, Is.EqualTo(1f));
                view.Plankton = 0f;
                view.Refresh((x, z) => 0f, 0f, t + 0.1f);
                Assert.That(view.GlowRenderer.enabled, Is.False, "put out with the plankton");
                Assert.That(view.GlowUploads, Is.EqualTo(30), "and nothing more is uploaded");
            }
            finally { Free(go, view); }
        }

        [Test]
        public void Plankton_WithoutAGlowRenderer_DoesNothing()
        {
            var (go, view, _) = GlowView(false);
            try
            {
                view.Plankton = 1f;
                float t = 10f;
                Surge(view, ref t, 10);
                Assert.That(view.GlowUploads, Is.EqualTo(0));
                Assert.That(view.GlowTexture, Is.Null, "the saved scene has no glow child: nothing is made");
            }
            finally { Free(go, view); }
        }

        [Test]
        public void WriteGlow_CostForTheWholeFilm()
        {
            var f = new ShoreFilm(256, 128, 15f, 1.5f, 8f, Sand) { TrackArrivals = true };
            float t = 10f;
            f.Update((x, z) => 0f, 0f, t);
            Drive(f, ref t, 0f, 0.06f);
            var dst = new byte[256 * 128 * 4];
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int k = 0; k < 1000; k++) f.WriteGlow(t, dst, Blue);
            sw.Stop();
            TestContext.Out.WriteLine("WriteGlow full film: " + (sw.Elapsed.TotalMilliseconds * 1000.0 / 1000.0).ToString("F1") + " us per call");
            Assert.That(sw.Elapsed.TotalMilliseconds, Is.LessThan(5000.0));
        }
    }
}
