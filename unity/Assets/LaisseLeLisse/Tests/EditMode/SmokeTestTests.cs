using System.Linq;
using NUnit.Framework;
using UnityEngine;
using LaisseLeLisse;

namespace LaisseLeLisse.Tests
{
    public class SmokeTestTests
    {
        [Test]
        public void SmokeArgs_ParseModeAndOutput()
        {
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "lick", "-smokeOut", "/tmp/out" });
            Assert.That(a.Mode, Is.EqualTo("lick"));
            Assert.That(a.OutDir, Is.EqualTo("/tmp/out"));
        }

        [Test]
        public void SmokeArgs_NoneWhenAbsent()
        {
            var a = SmokeTest.Parse(new[] { "/app", "-fullscreen", "windowed" });
            Assert.That(a.Mode, Is.EqualTo(""));
            Assert.That(a.OutDir, Is.EqualTo(""));
        }

        [Test]
        public void SmokeArgs_FlagsMayRideInTheModeToken()
        {
            var joined = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -noWaves", "-smokeOut", "/tmp/out" });
            Assert.That(joined.Mode, Is.EqualTo("fps")); Assert.That(joined.NoWaves, Is.True);
            var separate = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-noWaves" });
            Assert.That(separate.Mode, Is.EqualTo("fps")); Assert.That(separate.NoWaves, Is.True);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps" }).NoWaves, Is.False);
        }

        [Test]
        public void SmokeArgs_OutFolderMayRideInTheModeToken()
        {
            // `open --args -smoke "satchel -smokeOut /tmp/x"` hands everything over as one argument: Parse splits it, so the out folder is recovered.
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "satchel -smokeOut /tmp/x" });
            Assert.That(a.Mode, Is.EqualTo("satchel"));
            Assert.That(a.OutDir, Is.EqualTo("/tmp/x"));
            var b = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -noWaves -smokeOut /tmp/y -noFilm" });
            Assert.That(b.Mode, Is.EqualTo("fps")); Assert.That(b.OutDir, Is.EqualTo("/tmp/y"));
            Assert.That(b.NoWaves, Is.True); Assert.That(b.NoFilm, Is.True);
            var c = SmokeTest.Parse(new[] { "/app", "-smoke", "satchel -smokeOut" });
            Assert.That(c.OutDir, Is.EqualTo(""), "a flag with no value gives no folder");
            Assert.That(SmokeTest.ShouldRun(c, true), Is.False, "and then the run is refused");
        }

        [Test]
        public void ShouldRun_NeedsAModeAnOutFolderAndASession()
        {
            foreach (var mode in new[] { "", "satchel" })
                foreach (var outDir in new[] { "", "/tmp/x" })
                    foreach (var session in new[] { false, true })
                    {
                        bool expected = mode != "" && outDir != "" && session;
                        Assert.That(SmokeTest.ShouldRun(new SmokeTest.Args(mode, outDir), session), Is.EqualTo(expected),
                            "mode='" + mode + "' out='" + outDir + "' session=" + session);
                    }
        }

        [Test]
        public void SatchelScenario_RefusesASavePathOutsideTheOutFolder()
        {
            var outDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "smoke-out");
            Assert.That(SmokeTest.SavesInside(System.IO.Path.Combine(outDir, "satchel.json"), outDir), Is.True);
            Assert.That(SmokeTest.SavesInside("", outDir), Is.False, "no path at all");
            Assert.That(SmokeTest.SavesInside(null, outDir), Is.False);
            Assert.That(SmokeTest.SavesInside("/Users/someone/Library/Application Support/io.github.w3cdotorg.laisse-le-lisse/satchel.json", outDir), Is.False, "the player's own save");
            Assert.That(SmokeTest.SavesInside(System.IO.Path.Combine(outDir + "-other", "satchel.json"), outDir), Is.False, "a sibling that shares the prefix");
            Assert.That(SmokeTest.SavesInside(System.IO.Path.Combine(outDir, "..", "satchel.json"), outDir), Is.False, "a path that climbs out");
            Assert.That(SmokeTest.SavesInside(System.IO.Path.Combine(outDir, "satchel.json"), ""), Is.False, "no out folder");
        }

        [Test]
        public void FpsLine_CarriesTheDisplayStateOfTheLaunch()
        {
            var sum = new FrameSummary { Frames = 600, AverageFps = 59.9f, OnePercentLowFps = 56.7f, P99FrameMs = 17.6f, MaxFrameMs = 41.27f, AvgCpuMs = 8.25f };
            var line = SmokeTest.FpsLine(sum, waves: true, display: "fullScreenMode=FullScreenWindow screen=3420x2148 current=3420x2148@60Hz vsync=1 maxQueued=2");
            StringAssert.StartsWith("mode=fps waves=True frames=600 avgFps=59.9 onePercentLow=56.7 p99ms=17.6", line, "the old fields first: earlier reports stay comparable");
            StringAssert.Contains("p99ms=17.6 maxMs=41.3 cpuMs=8.3", line);
            StringAssert.Contains("fullScreenMode=FullScreenWindow", line);
            StringAssert.Contains("@60Hz", line);
        }

        [Test]
        public void SmokeArgs_TheFpsRunCanHoldAPebble()
        {
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold -smokeOut /tmp/y" }).Hold, Is.True);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-hold", "-noFilm" }).Hold, Is.True);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps" }).Hold, Is.False);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold -filmHalf" }).FilmHalf, Is.True);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold" }).FilmHalf, Is.False);
        }

        [Test]
        public void SmokeArgs_SwellAndFilmCanBeTurnedOff()
        {
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -noSwell", "-noFilm" });
            Assert.That(a.NoSwell, Is.True); Assert.That(a.NoFilm, Is.True);
            var b = SmokeTest.Parse(new[] { "/app", "-smoke", "fps" });
            Assert.That(b.NoSwell, Is.False); Assert.That(b.NoFilm, Is.False);
        }

        [Test]
        public void WrackReport_OkNeedsPiecesTrianglesAndTheMaterialKeywords()
        {
            var line = SmokeTest.WrackReport(40, 36, 900, "_DOUBLESIDED_ON,_MASKMAP", 37, 3);
            Assert.That(line, Is.EqualTo("mode=wrack ok=True pieces=40 fronds=36 drift=3 triangles=900 keywords=_DOUBLESIDED_ON,_MASKMAP buildMs=37"));
            StringAssert.Contains("ok=False", SmokeTest.WrackReport(0, 0, 0, "_DOUBLESIDED_ON,_MASKMAP", 0, 0));
            StringAssert.Contains("ok=False", SmokeTest.WrackReport(40, 36, 900, "_MASKMAP", 37, 3));
            StringAssert.Contains("ok=False", SmokeTest.WrackReport(40, 36, 900, "_DOUBLESIDED_ON", 37, 3));
            Assert.That(SmokeTest.WrackReport(40, 36, 900, "_DOUBLESIDED_ON,_MASKMAP", 37, 0), Does.Contain(" drift=0 "), "a strand that offers nothing shows");
        }

        [Test]
        public void SatchelReport_HasTheNewFields()
        {
            var line = SmokeTest.SatchelReport(rows: 3, views: 9, kept: 0, released: 9, onSand: 9, migrated: true, backup: true);
            foreach (var field in new[] { "mode=satchel", "rows=3", "views=9", "kept=0", "released=9", "onSand=9", "migrated=1", "backup=1" })
                StringAssert.Contains(field, line);
            StringAssert.DoesNotContain("\n", line, "one line");
            StringAssert.Contains("migrated=0", SmokeTest.SatchelReport(3, 9, 0, 9, 9, migrated: false, backup: true));
            StringAssert.Contains("backup=0", SmokeTest.SatchelReport(3, 9, 0, 9, 9, migrated: true, backup: false));
        }

        [Test]
        public void SatchelReport_OrderIsStable()
        {
            Assert.That(SmokeTest.SatchelReport(3, 9, 0, 9, 9, true, true), Is.EqualTo("mode=satchel rows=3 views=9 kept=0 released=9 onSand=9 migrated=1 backup=1"));
            Assert.That(SmokeTest.SatchelReport(2, 5, 1, 8, 7, false, false), Is.EqualTo("mode=satchel rows=2 views=5 kept=1 released=8 onSand=7 migrated=0 backup=0"));
        }

        [Test]
        public void SatchelSeedFile_IsSchema1WithNineIdlessRecords()
        {
            var text = SmokeTest.SatchelSeedFile();
            var data = JsonUtility.FromJson<SatchelData>(text);
            Assert.That(data.schemaVersion, Is.EqualTo(1));
            Assert.That(data.kept.Count, Is.EqualTo(9));
            Assert.That(data.kept.Select(r => r.seed).Distinct().Count(), Is.EqualTo(9));
            Assert.That(data.kept.All(r => r.id == "" && r.generatorVersion == 3 && r.beach == "GreveDuSoir" && r.keptAt != ""), Is.True);
            Assert.That(data.kept.All(r => r.TryGetKey(out _)), Is.True, "the app can rebuild every one");
            Assert.That(data.titleCardShown, Is.True);
            StringAssert.DoesNotContain("\"id\"", text, "a schema 1 file has no id field");
            StringAssert.DoesNotContain("released", text);
        }

        [Test]
        public void SatchelFailure_NamesTheFirstValueThatIsNotTheExpectedOne()
        {
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 9, 9, true, true, 8, 1, 0, 9), Is.Null);
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 9, 9, false, true, 8, 1, 0, 9), Is.EqualTo("migration"));
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 9, 9, true, false, 8, 1, 0, 9), Is.EqualTo("backup"));
            Assert.That(SmokeTest.SatchelFailure(2, 9, 0, 9, 9, true, true, 8, 1, 0, 9), Is.EqualTo("rows"));
            Assert.That(SmokeTest.SatchelFailure(3, 8, 0, 9, 9, true, true, 8, 1, 0, 9), Is.EqualTo("views"));
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 9, 9, true, true, 9, 0, 0, 9), Is.EqualTo("afterRelease"));
            Assert.That(SmokeTest.SatchelFailure(3, 9, 1, 9, 9, true, true, 8, 1, 0, 9), Is.EqualTo("kept"));
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 8, 9, true, true, 8, 1, 0, 9), Is.EqualTo("released"));
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 9, 8, true, true, 8, 1, 0, 9), Is.EqualTo("onSand"));
            Assert.That(SmokeTest.SatchelFailure(3, 9, 0, 9, 9, true, true, 8, 1, 9, 0), Is.EqualTo("file"));
        }

        // ---- plan 14, task 5: what the smoke says about the bakes ----

        [Test]
        public void PickHitchMs_IsTheLongestFrameInWholeMilliseconds()
        {
            Assert.That(SmokeTest.PickHitchMs(new[] { 0.016f, 0.0334f, 0.017f }), Is.EqualTo(33));
            Assert.That(SmokeTest.PickHitchMs(new[] { 0.5f }), Is.EqualTo(500));
            Assert.That(SmokeTest.PickHitchMs(new float[0]), Is.EqualTo(0), "no frame, no hitch");
            Assert.That(SmokeTest.PickHitchField(new[] { 0.016f, 0.0334f }), Is.EqualTo(" pickHitchMs=33"));
            // Plan 27: how high the tongue's tip and its root's open end came in the frame (0 its bottom edge, 1 its top).
            Assert.That(SmokeTest.TongueField(-0.314f, 0.267f), Is.EqualTo(" tongueRootVy=-0.31 tongueTipVy=0.27 tongueOk=True"));
            Assert.That(SmokeTest.TongueField(0.02f, 0.3f), Is.EqualTo(" tongueRootVy=0.02 tongueTipVy=0.30 tongueOk=False"), "the root's end in the frame");
            Assert.That(SmokeTest.LickWorstField(0.0168f), Is.EqualTo(" lickWorstMs=17"), "the longest frame while the tongue passed");
            Assert.That(SmokeTest.TongueField(float.NegativeInfinity, float.NegativeInfinity), Is.EqualTo(" tongueRootVy=none tongueTipVy=none tongueOk=False"), "no tongue was seen");
        }

        [Test]
        public void DressMs_IsTheSessionsDressingHoldInWholeMilliseconds()
        {
            Assert.That(SmokeTest.DressMs(0.9504f), Is.EqualTo(950));
            Assert.That(SmokeTest.DressMs(0f), Is.EqualTo(0));
            Assert.That(SmokeTest.DressMs(-1f), Is.EqualTo(-1), "no switch has finished Dressing");
            Assert.That(SmokeTest.DressMsField(0.9504f), Is.EqualTo(" dressMs=950"));
        }

        [Test]
        public void ReportFields_UseAnAsciiMinusWhateverTheCulture()
        {
            var saved = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                var swedish = (System.Globalization.CultureInfo)new System.Globalization.CultureInfo("en-US").Clone();
                swedish.NumberFormat.NegativeSign = "\u2212";   // as sv-SE writes it
                System.Threading.Thread.CurrentThread.CurrentCulture = swedish;
                Assume.That((-1).ToString(), Is.Not.EqualTo("-1"), "this culture writes another minus sign");
                Assert.That(SmokeTest.DressMsField(-1f), Is.EqualTo(" dressMs=-1"), "the -1 path is where the culture would show");
                Assert.That(SmokeTest.PickHitchField(new[] { 1.2346f }), Is.EqualTo(" pickHitchMs=1235"));
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = saved; }
        }

        static System.Collections.IEnumerator ThrowsOnTheSecondStep()
        {
            yield return 1;
            throw new System.InvalidOperationException("boom");
        }

        [Test]
        public void GuardedSteps_StopOnAnExceptionAndReportIt()
        {
            string why = null; var seen = new System.Collections.Generic.List<object>();
            var guarded = SmokeTest.GuardedSteps(ThrowsOnTheSecondStep(), w => why = w);
            while (guarded.MoveNext()) seen.Add(guarded.Current);
            Assert.That(seen, Is.EqualTo(new object[] { 1 }), "the first step ran, then the guard ended the run");
            StringAssert.Contains("InvalidOperationException", why); StringAssert.Contains("boom", why);

            why = null; var fine = SmokeTest.GuardedSteps(new[] { 1, 2 }.GetEnumerator(), w => why = w);
            int n = 0; while (fine.MoveNext()) n++;
            Assert.That(n, Is.EqualTo(2)); Assert.That(why, Is.Null, "no failure when nothing throws");
        }

        static System.Collections.IEnumerator NestedThatThrowsAfterTwoSteps()
        {
            yield return "a";
            yield return null;
            throw new System.InvalidOperationException("deep boom");
        }

        static System.Collections.IEnumerator OuterWithANestedStep()
        {
            yield return 1;
            yield return NestedThatThrowsAfterTwoSteps();   // Unity would run this outside any try/catch
            yield return 99;   // never reached
        }

        [Test]
        public void GuardedSteps_StopOnAnExceptionInsideANestedStep()
        {
            var calls = new System.Collections.Generic.List<string>(); var seen = new System.Collections.Generic.List<object>();
            var guarded = SmokeTest.GuardedSteps(OuterWithANestedStep(), w => calls.Add(w));
            while (guarded.MoveNext()) seen.Add(guarded.Current);
            Assert.That(seen, Is.EqualTo(new object[] { 1, "a", null }), "what came before the throw came through, in order; the nested enumerator itself is never handed on");
            Assert.That(calls.Count, Is.EqualTo(1), "the failure callback got it once");
            StringAssert.Contains("InvalidOperationException", calls[0]); StringAssert.Contains("deep boom", calls[0]);
            Assert.That(guarded.MoveNext(), Is.False, "ended");
        }

        static System.Collections.IEnumerator Waits()
        {
            yield return null;
            yield return new WaitForSeconds(1f);
            yield return Inner();
            yield return new WaitForEndOfFrame();
        }

        static System.Collections.IEnumerator Inner() { yield return 7; yield return null; }

        [Test]
        public void GuardedSteps_PassWaitsThroughUnchanged()
        {
            var seen = new System.Collections.Generic.List<object>(); string why = null;
            var guarded = SmokeTest.GuardedSteps(Waits(), w => why = w);
            while (guarded.MoveNext()) seen.Add(guarded.Current);
            Assert.That(why, Is.Null);
            Assert.That(seen.Count, Is.EqualTo(5));
            Assert.That(seen[0], Is.Null);
            Assert.That(seen[1], Is.TypeOf<WaitForSeconds>());
            Assert.That(seen[2], Is.EqualTo(7)); Assert.That(seen[3], Is.Null, "the nested enumerator's own items, flattened");
            Assert.That(seen[4], Is.TypeOf<WaitForEndOfFrame>());
        }

        static System.Collections.IEnumerator ThrowsWithLineBreaks()
        {
            yield return null;
            throw new System.InvalidOperationException("first line\nsecond line\r\nthird");
        }

        [Test]
        public void GuardedSteps_KeepTheReportOnOneLine()
        {
            string why = null;
            var guarded = SmokeTest.GuardedSteps(ThrowsWithLineBreaks(), w => why = w);
            while (guarded.MoveNext()) { }
            Assert.That(why, Is.Not.Null);
            StringAssert.DoesNotContain("\n", why); StringAssert.DoesNotContain("\r", why);
            StringAssert.Contains("first line second line third", why);
        }

        [Test]
        public void NearestReady_ChoosesFromTheTideOnly()
        {
            var go = new GameObject("Smoke");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var mats = go.AddComponent<FoundMaterials>(); mats.Stone = template; mats.Reveal = template; mats.Glass = template;
                FoundView Make(string name, Vector3 at, bool show)
                {
                    var g = new GameObject(name); g.transform.SetParent(go.transform, false); g.transform.position = at;
                    var v = g.AddComponent<FoundView>(); v.Materials = mats; v.TextureSize = 32;
                    if (show) v.Show(new FoundKey(5, FoundGenerators.CurrentPebble, Beach.GreveDuSoir), 0f);
                    return v;
                }
                var centre = new Vector3(0f, 0f, 0.9f);
                var kept = Make("Kept", centre, true);                               // a satchel view, nearer than anything on the beach
                var landing = Make("Landing", centre + Vector3.right * 0.1f, false); // a tide pebble still landing
                var far = Make("Far", centre + Vector3.right * 0.5f, true);
                var nearer = Make("Nearer", centre + Vector3.right * 0.2f, true);
                var tide = new[] { landing, far, nearer };
                Assert.That(SmokeTest.NearestReady(tide, centre), Is.SameAs(nearer), "a view that has not landed, or is not of the tide, is never chosen");
                Assert.That(SmokeTest.NearestReady(new FoundView[0], centre), Is.Null);
                Assert.That(kept.Ready, Is.True);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void NearestReady_OfAKind_SkipsTheOtherKind()
        {
            var go = new GameObject("Smoke");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var mats = go.AddComponent<FoundMaterials>(); mats.Stone = template; mats.Shell = template; mats.Reveal = template; mats.Glass = template;
                FoundView Make(string name, Vector3 at, int version)
                {
                    var g = new GameObject(name); g.transform.SetParent(go.transform, false); g.transform.position = at;
                    var v = g.AddComponent<FoundView>(); v.Materials = mats; v.TextureSize = 32;
                    v.Show(new FoundKey(5, version, Beach.GreveDuSoir), 0f);
                    return v;
                }
                var centre = new Vector3(0f, 0f, 0.9f);
                var shell = Make("Shell", centre + Vector3.right * 0.1f, 100);    // nearer than any pebble
                var pebble = Make("Pebble", centre + Vector3.right * 0.3f, 3);
                var farPebble = Make("FarPebble", centre + Vector3.right * 0.6f, 3);
                var tide = new[] { shell, farPebble, pebble };
                Assert.That(SmokeTest.NearestReady(tide, centre, FoundKind.Pebble), Is.SameAs(pebble), "the pebble modes choose a pebble, not the shell beside them");
                Assert.That(SmokeTest.NearestReady(tide, centre, FoundKind.Shell), Is.SameAs(shell));
                Assert.That(SmokeTest.NearestReady(new[] { shell }, centre, FoundKind.Pebble), Is.Null, "no ready pebble, no answer");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void NearestReadyShell_ChoosesTheNearestShellOfTheTide()
        {
            var go = new GameObject("Smoke");
            var template = new Material(Shader.Find("HDRP/LayeredLit"));
            try
            {
                var mats = go.AddComponent<FoundMaterials>(); mats.Stone = template; mats.Shell = template; mats.Reveal = template; mats.Glass = template;
                FoundView Make(string name, Vector3 at, int version, bool show)
                {
                    var g = new GameObject(name); g.transform.SetParent(go.transform, false); g.transform.position = at;
                    var v = g.AddComponent<FoundView>(); v.Materials = mats; v.TextureSize = 32;
                    if (show) v.Show(new FoundKey(5, version, Beach.GreveDuSoir), 0f);
                    return v;
                }
                var centre = new Vector3(0f, 0f, 0.9f);
                var stone = Make("Stone", centre, 3, true);                                         // the nearest of all, but a stone
                var landing = Make("Landing", centre + Vector3.right * 0.1f, FoundGenerators.CurrentShell, false);          // a shell still landing
                var far = Make("Far", centre + Vector3.right * 0.5f, FoundGenerators.CurrentShell, true);
                var nearer = Make("Nearer", centre + Vector3.right * 0.2f, FoundGenerators.CurrentShell, true);
                Assert.That(SmokeTest.NearestReadyShell(new[] { stone, landing, far, nearer }, centre), Is.SameAs(nearer));
                Assert.That(SmokeTest.NearestReadyShell(new[] { stone, landing }, centre), Is.Null, "no ready shell, no answer");
                Assert.That(SmokeTest.NearestReadyShell(new FoundView[0], centre), Is.Null);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(template); }
        }

        [Test]
        public void WornTexels_CountsTheLayerMaskTexelsWhoseRIsAboveHalf()
        {
            // RG16: two bytes a texel, R first.
            var mask = new byte[] { 200, 0, 127, 255, 128, 0, 255, 255, 0, 255 };
            Assert.That(SmokeTest.WornTexels(mask, 2), Is.EqualTo(3));
            Assert.That(SmokeTest.WornTexels(new byte[] { 0, 128, 255 }, 1), Is.EqualTo(2), "R8: every byte is a texel");
            Assert.That(SmokeTest.WornTexels(new byte[0], 2), Is.EqualTo(0));
            Assert.That(SmokeTest.WornTexels(null, 2), Is.EqualTo(0));
        }

        [Test]
        public void ShellReport_FieldsInAFixedOrder()
        {
            Assert.That(SmokeTest.ShellReport(ShellSpecies.Periwinkle, 1f, 120, 45, "_A,_B"),
                Is.EqualTo("mode=shell ok=True species=Periwinkle smooth=1.00 wetTexels=120 worn=45 keywords=_A,_B"));
            Assert.That(SmokeTest.ShellReport(ShellSpecies.Limpet, 0.456f, 0, 0, ""), Does.Contain("smooth=0.46"));
        }

        [Test]
        public void DriftReport_FieldsInAFixedOrder_OkNeedsHeldPolishedAndWet()
        {
            // The smoothness a real run reaches: the smoke polishes for 60 s and Polish(60) from 0 gives 0.9975, not 1.
            var polished = new FoundState();
            polished.Polish(60f);
            Assert.That(polished.Smoothness, Is.LessThan(0.999f).And.GreaterThan(0.99f), "the premise: a healthy run never reaches 0.999");
            Assert.That(SmokeTest.DriftReport(true, DriftSpecies.Feather, polished.Smoothness, 120, "_A,_B"),
                Is.EqualTo("mode=drift ok=True species=Feather smooth=1.00 wetTexels=120 keywords=_A,_B"));
            Assert.That(SmokeTest.DriftReport(false, DriftSpecies.Feather, 1f, 120, ""), Does.Contain("ok=False"), "not held");
            Assert.That(SmokeTest.DriftReport(true, DriftSpecies.Driftwood, 0.5f, 120, ""), Does.Contain("ok=False"), "not polished");
            Assert.That(SmokeTest.DriftReport(true, DriftSpecies.CrabMoult, 1f, 0, ""), Does.Contain("ok=False"), "dry");
            Assert.That(SmokeTest.DriftReport(true, DriftSpecies.CrabMoult, 0.456f, 3, ""), Does.Contain("smooth=0.46"));
        }

        [Test]
        public void ARefusedPick_IsReportedAndNamed()
        {
            var go = new GameObject("a"); var other = new GameObject("b");
            try
            {
                var a = go.AddComponent<FoundView>(); var b = other.AddComponent<FoundView>();
                Assert.That(SmokeTest.PickTaken(a, a), Is.True);
                Assert.That(SmokeTest.PickTaken(a, b), Is.False, "another view is in hand");
                Assert.That(SmokeTest.PickTaken(null, a), Is.False, "nothing is in hand");
                Assert.That(SmokeTest.PickRefusedReport("shell"), Is.EqualTo("mode=shell ok=False failed=pick-refused"));
                Assert.That(SmokeTest.PickRefusedReport("polish"), Is.EqualTo("mode=polish ok=False failed=pick-refused"));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(other); }
        }

        [Test]
        public void SoundOk_NeedsEveryBeachRecordedInRangeAndWavingAndAQuietPeak()
        {
            float[] db = { -35f, -33f, -30f, -36f }; int[] w = { 2, 2, 2, 2 };
            Assert.That(SmokeTest.SoundOk(true, db, w, true, 0.5f, 14), Is.True);
            Assert.That(SmokeTest.SoundOk(false, db, w, true, 0.5f, 14), Is.False, "a brown bed somewhere");
            Assert.That(SmokeTest.SoundOk(true, db, w, false, 0.5f, 14), Is.False, "the waves did not change with a beach");
            for (int i = 0; i < 4; i++)
            {
                var low = (float[])db.Clone(); low[i] = -51f;
                var high = (float[])db.Clone(); high[i] = -19f;
                var none = (int[])w.Clone(); none[i] = 0;
                Assert.That(SmokeTest.SoundOk(true, low, w, true, 0.5f, 14), Is.False, "beach " + i + " too quiet");
                Assert.That(SmokeTest.SoundOk(true, high, w, true, 0.5f, 14), Is.False, "beach " + i + " too loud");
                Assert.That(SmokeTest.SoundOk(true, db, none, true, 0.5f, 14), Is.False, "beach " + i + " fired no wave");
            }
            Assert.That(SmokeTest.SoundOk(true, new[] { -50f, -20f, -35f, -40f }, new[] { 1, 1, 1, 1 }, true, 0.5f, 14), Is.True, "the bounds are inclusive; one wave is enough");
            Assert.That(SmokeTest.SoundOk(true, db, w, true, 0.98f, 14), Is.False, "clipping");
            Assert.That(SmokeTest.SoundOk(true, db, w, true, 0.5f, 13), Is.False, "a one-shot went missing");
        }

        [Test]
        public void RmsDb_IsDbfs_AndSilenceIsFloored()
        {
            Assert.That(SmokeTest.RmsDb(0.25 * 1000, 1000), Is.EqualTo(-6.0206f).Within(1e-3f), "a constant 0.5");
            Assert.That(SmokeTest.RmsDb(0, 1000), Is.EqualTo(-120f));
            Assert.That(SmokeTest.RmsDb(1, 0), Is.EqualTo(-120f), "nothing gathered");
        }

        [Test]
        public void SoundReport_IsOneKeyValuePerLine_AndEndsInOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");   // a machine whose decimal mark is a comma
                var lines = SmokeTest.SoundReport("recorded", "none", new[] { -33.456f, -31.2f, -29.004f, -38.5f }, new[] { 2, 2, 3, 2 }, true, 0, 0.4321f, 14, true).TrimEnd().Split('\n');
                Assert.That(lines, Is.EqualTo(new[]
                {
                    "mode=sound", "bed=recorded", "missing=none", "bedDb.greve=-33.46", "waves.greve=2", "bedDb.crique=-31.20", "waves.crique=2",
                    "bedDb.grande=-29.00", "waves.grande=3", "bedDb.nuit=-38.50", "waves.nuit=2", "waveSwapped=True", "restarts=0", "peak=0.432", "played=14", "ok=True"
                }));
                Assert.That(string.Join("", lines), Does.Not.Contain(","), "numbers carry a point, not a comma");
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        static SmokeTest.ThrowFacts GoodThrow() => new SmokeTest.ThrowFacts
        {
            Thrown = true, Quality = 0.93f, FirstTouchZ = 9.4f, Skips = 5, End = "Sank", Rings = 7, Ticks = 6, HeldFrames = 0,
            Gaze = 1f, GazeBack = true, WorstFrameMs = 17.3f, SecondThrown = true, SecondEnd = "OnSand",
            KeptThrown = true, KeptInBag = 0, KeptReleased = 1, BagClosed = true, AtEnd = "clear",
            LineShown = 1, LineAtPick = 0, Best = 5, BestSaved = 5,
        };

        [Test]
        public void ThrowOk_NeedsEveryPartOfTheScenario()
        {
            Assert.That(SmokeTest.ThrowOk(GoodThrow()), Is.True);
            var f = GoodThrow(); f.Thrown = false; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the first throw did not happen");
            f = GoodThrow(); f.SecondThrown = false; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the weak throw did not happen");
            f = GoodThrow(); f.KeptThrown = false; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the kept pebble was not thrown");
            f = GoodThrow(); f.End = "OnSand"; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the first did not sink");
            f = GoodThrow(); f.Skips = 0; f.Rings = 5; f.Ticks = 5; Assert.That(SmokeTest.ThrowOk(f), Is.False, "no skip at all");
            f = GoodThrow(); f.Rings = 5; Assert.That(SmokeTest.ThrowOk(f), Is.False, "fewer rings than skips + 1");
            f = GoodThrow(); f.Rings = 6; Assert.That(SmokeTest.ThrowOk(f), Is.True, "skips + 1 rings is enough");
            f = GoodThrow(); f.Ticks = 5; Assert.That(SmokeTest.ThrowOk(f), Is.False, "fewer ticks than skips + 1");
            f = GoodThrow(); f.HeldFrames = 1; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the hand held something in the flight");
            f = GoodThrow(); f.AtEnd = "held"; Assert.That(SmokeTest.ThrowOk(f), Is.False);
            f = GoodThrow(); f.AtEnd = "flying"; Assert.That(SmokeTest.ThrowOk(f), Is.False);
            f = GoodThrow(); f.KeptReleased = 0; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the save does not say released");
            f = GoodThrow(); f.KeptInBag = 1; Assert.That(SmokeTest.ThrowOk(f), Is.False, "still in the bag");
            f = GoodThrow(); f.WorstFrameMs = 40f; Assert.That(SmokeTest.ThrowOk(f), Is.False, "under 40 ms, strictly");
            f = GoodThrow(); f.WorstFrameMs = 39.9f; Assert.That(SmokeTest.ThrowOk(f), Is.True);
            f = GoodThrow(); f.Gaze = 0.9f; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the eye must go out past 0.9");
            f = GoodThrow(); f.Gaze = 0.91f; Assert.That(SmokeTest.ThrowOk(f), Is.True);
            f = GoodThrow(); f.Failed = "keep"; Assert.That(SmokeTest.ThrowOk(f), Is.False, "a step that stopped the run");
            f = GoodThrow(); f.BagClosed = false; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the bag did not close");
            f = GoodThrow(); f.SecondEnd = "Sank"; Assert.That(SmokeTest.ThrowOk(f), Is.True, "a weak throw may sink");
            f = GoodThrow(); f.SecondEnd = "OnSand"; Assert.That(SmokeTest.ThrowOk(f), Is.True);
            f = GoodThrow(); f.SecondEnd = "Fluttered"; Assert.That(SmokeTest.ThrowOk(f), Is.False, "a pebble does not flutter");
            f = GoodThrow(); f.SecondEnd = "flying"; Assert.That(SmokeTest.ThrowOk(f), Is.False, "still in the air");
            f = GoodThrow(); f.SecondEnd = "none"; Assert.That(SmokeTest.ThrowOk(f), Is.False, "never ended");
            f = GoodThrow(); f.GazeBack = false; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the eye did not come back");
            f = GoodThrow(); f.LineShown = 0; Assert.That(SmokeTest.ThrowOk(f), Is.False, "no line at the sink");
            f = GoodThrow(); f.LineShown = 2; Assert.That(SmokeTest.ThrowOk(f), Is.True, "at least one");
            f = GoodThrow(); f.LineAtPick = 1; Assert.That(SmokeTest.ThrowOk(f), Is.False, "a pick showed a line");
            f = GoodThrow(); f.Best = 4; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the best is not the first throw's skips");
            f = GoodThrow(); f.BestSaved = 4; Assert.That(SmokeTest.ThrowOk(f), Is.False, "the saved best is under the skips");
            f = GoodThrow(); f.BestSaved = 0; Assert.That(SmokeTest.ThrowOk(f), Is.False, "nothing saved at the sink");
            f = GoodThrow(); f.BestSaved = 9; Assert.That(SmokeTest.ThrowOk(f), Is.False, "saved at the sink means exactly the skips");
        }

        [Test]
        public void ThrowReport_IsOneKeyValuePerLine_AndEndsInOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");   // a machine whose decimal mark is a comma
                var lines = SmokeTest.ThrowReport(GoodThrow(), true).TrimEnd().Split('\n');
                Assert.That(lines, Is.EqualTo(new[]
                {
                    "mode=throw", "thrown=True", "quality=0.93", "firstTouchZ=9.40", "skips=5", "end=Sank", "rings=7", "ticks=6", "held=none",
                    "gaze=1.00", "gazeBack=True", "worstFrameMs=17.3", "second.thrown=True", "second.end=OnSand",
                    "kept.thrown=True", "kept.inBag=0", "kept.released=1", "line.shown=1", "line.atPick=0", "best=5", "best.saved=5", "bagClosed=True", "atEnd=clear", "ok=True"
                }));
                Assert.That(string.Join("", lines), Does.Not.Contain(","), "numbers carry a point, not a comma");
                var f = GoodThrow(); f.HeldFrames = 3; f.FirstTouchZ = float.NaN; f.Failed = "keep";
                var bad = SmokeTest.ThrowReport(f, false).Split('\n');
                Assert.That(bad, Does.Contain("held=3frames"));
                Assert.That(bad, Does.Contain("firstTouchZ=none"), "no touch, no z");
                Assert.That(bad, Does.Contain("failed=keep"), "the step that stopped the run, before ok=");
                Assert.That(bad[bad.Length - 1], Is.EqualTo("ok=False"));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void TheThrowMode_ReportsLikeTheSoundMode_KeyValueLinesInItsOwnFile()
        {
            Assert.That(SmokeTest.FailureReport("throw", "holding"), Is.EqualTo("mode=throw\nfailed=holding\nok=False"));
            Assert.That(SmokeTest.FailureReport("polish", "x"), Is.EqualTo("mode=polish ok=False failed=x"), "the others keep their line");
            Assert.That(SmokeTest.ReportFileName("throw", "mode=throw\nok=True"), Is.EqualTo("throw.txt"));
            Assert.That(SmokeTest.ReportFileName("sound", "x"), Is.EqualTo("sound.txt"));
            Assert.That(SmokeTest.Parse(new[] { "-smoke", "throw", "-smokeOut", "/tmp/x" }).Mode, Is.EqualTo("throw"));
            Assert.That(SmokeTest.ShouldRun(SmokeTest.Parse(new[] { "-smoke", "throw" }), true), Is.False, "never without -smokeOut");
        }

        [Test]
        public void OutDirAllowed_NeverTheFolderOfThePlayersSave_NorOneAroundIt_NorOneInsideIt()
        {
            const string save = "/Users/someone/Library/Application Support/io.github.w3cdotorg.laisse-le-lisse";
            Assert.That(SmokeTest.OutDirAllowed("/Users/someone/results/throw", save), Is.True);
            Assert.That(SmokeTest.OutDirAllowed(save + "-smoke", save), Is.True, "a sibling sharing a prefix is not inside it");
            Assert.That(SmokeTest.OutDirAllowed(save, save), Is.False, "the folder itself");
            Assert.That(SmokeTest.OutDirAllowed(save + "/", save), Is.False, "a trailing separator changes nothing");
            Assert.That(SmokeTest.OutDirAllowed(save + "/sub/dir", save), Is.False, "inside it");
            Assert.That(SmokeTest.OutDirAllowed(save + "/../io.github.w3cdotorg.laisse-le-lisse", save), Is.False, "climbing back in");
            Assert.That(SmokeTest.OutDirAllowed("/Users/someone/Library/Application Support", save), Is.False, "one that contains it");
            Assert.That(SmokeTest.OutDirAllowed("/", save), Is.False, "the root contains it");
            Assert.That(SmokeTest.OutDirAllowed(save.ToUpperInvariant(), save), Is.False, "a case-insensitive disk is the same folder");
            Assert.That(SmokeTest.OutDirAllowed("", save), Is.True, "no folder is the missing -smokeOut's refusal, not this one");
            Assert.That(SmokeTest.OutDirAllowed("/tmp/x", ""), Is.True, "no known save folder, nothing to protect");
        }

        // ---- evening mode and the fps flags (plan 19, Task 6) ----

        [Test]
        public void SmokeArgs_EveningFlags_ParseNegativeNumbers_AndDefaultToLeaveTheClockAlone()
        {
            var d = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-smokeOut", "/tmp/o" });
            Assert.That(float.IsNaN(d.EveningAt), Is.True, "no -eveningAt: the clock is left alone");
            Assert.That(d.EveningScale, Is.EqualTo(1f));
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-eveningAt", "-3.5", "-eveningScale", "30", "-smokeOut", "/tmp/o" });
            Assert.That(a.EveningAt, Is.EqualTo(-3.5f)); Assert.That(a.EveningScale, Is.EqualTo(30f));
            Assert.That(a.Mode, Is.EqualTo("fps")); Assert.That(a.OutDir, Is.EqualTo("/tmp/o"), "a negative number is not taken for a flag, and the rest still parses");
            var joined = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -eveningAt -3.5 -eveningScale 0.5 -smokeOut /tmp/o" });
            Assert.That(joined.EveningAt, Is.EqualTo(-3.5f)); Assert.That(joined.EveningScale, Is.EqualTo(0.5f)); Assert.That(joined.OutDir, Is.EqualTo("/tmp/o"));
            var rubbish = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-eveningAt", "soon", "-eveningScale" });
            Assert.That(float.IsNaN(rubbish.EveningAt), Is.True); Assert.That(rubbish.EveningScale, Is.EqualTo(1f));
        }

        [Test]
        public void SmokeArgs_NightScale_ParsesLikeTheEveningsAndDefaultsToRealTime()
        {
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-smokeOut", "/tmp/o" }).NightScale, Is.EqualTo(1f));
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-beach", "nuit", "-nightScale", "120", "-smokeOut", "/tmp/o" });
            Assert.That(a.NightScale, Is.EqualTo(120f)); Assert.That(a.Mode, Is.EqualTo("fps")); Assert.That(a.Beach, Is.EqualTo("nuit")); Assert.That(a.OutDir, Is.EqualTo("/tmp/o"));
            var joined = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -nightScale 0.5 -eveningScale 30 -smokeOut /tmp/o" });
            Assert.That(joined.NightScale, Is.EqualTo(0.5f)); Assert.That(joined.EveningScale, Is.EqualTo(30f), "the two scales are apart"); Assert.That(joined.OutDir, Is.EqualTo("/tmp/o"));
            var rubbish = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-nightScale", "fast" });
            Assert.That(rubbish.NightScale, Is.EqualTo(1f));
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-nightScale" }).NightScale, Is.EqualTo(1f), "a flag without a value is real time");
        }

        [Test]
        public void NightFpsFields_NameTheScaleAndTheEnd()
        {
            Assert.That(SmokeTest.NightFpsFields(120f, 7.5f), Is.EqualTo(" nightScale=120.00 nightEnd=7.50"));
            Assert.That(SmokeTest.NightFpsFields(1f, float.NaN), Is.EqualTo(" nightScale=1.00 nightEnd=none"));
        }

        [Test]
        public void SmokeArgs_EveningFlags_UseThePointWhateverTheCulture()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                Assert.That(SmokeTest.Parse(new[] { "-smoke", "fps", "-eveningAt", "1.7" }).EveningAt, Is.EqualTo(1.7f));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void EveningFpsFields_NameTheFlagsAndTheEnd()
        {
            Assert.That(SmokeTest.EveningFpsFields(-3.5f, 30f, 2.25f), Is.EqualTo(" eveningAt=-3.50 eveningScale=30.00 eveningEnd=2.25"));
            Assert.That(SmokeTest.EveningFpsFields(float.NaN, 1f, -9.9f), Is.EqualTo(" eveningAt=none eveningScale=1.00 eveningEnd=-9.90"));
        }

        static SmokeTest.EveningFacts GoodEvening()
        {
            float[] ev = { 11f, 10.8f, 10.4f, 9.5f, 8f, 6f, 4.5f, 4f };
            float[] flare = { 1f, 1f, 1f, 0.5f, 0f, 0f, 0f, 0f };
            float[] stars = { 0f, 0f, 0f, 0f, 0f, 0.1f, 0.6f, 1f };
            float[] lamp = { 0f, 0f, 0f, 0f, 0.2f, 0.6f, 1f, 1f };
            var visits = new SmokeTest.EveningVisit[8];
            for (int i = 0; i < 8; i++)
                visits[i] = new SmokeTest.EveningVisit { Minutes = SmokeTest.EveningMinutes[i], Elevation = 2f - i, Lux = 16000f, Flare = flare[i], Ev = ev[i], Fill = 1f, Stars = stars[i], Lamp = lamp[i] };
            return new SmokeTest.EveningFacts
            {
                Visits = visits,
                FlashTint = GreenFlash.Tint, FlashFlare = 0.9f,
                CriqueEv = 13f, CriqueStars = 0f, CriqueLamp = 0f, CriqueOnEvening = false, CriqueClean = true,
            };
        }

        static void EveningFails(SmokeTest.EveningFacts f, string why, string message)
        {
            var r = SmokeTest.EveningReportOk(f);
            Assert.That(r.ok, Is.False, message); Assert.That(r.failed, Is.EqualTo(why), message);
        }

        [Test]
        public void EveningReportOk_TheGoodEvening()
        {
            var r = SmokeTest.EveningReportOk(GoodEvening());
            Assert.That(r.ok, Is.True); Assert.That(r.failed, Is.Null);
        }

        [Test]
        public void EveningReportOk_NamesEachWayToFail()
        {
            var f = GoodEvening(); f.Failed = "opening"; EveningFails(f, "opening", "a step that stopped the run names itself");
            f = GoodEvening(); f.Visits = null; EveningFails(f, "visits", "no visit at all");
            f = GoodEvening(); f.Visits = new SmokeTest.EveningVisit[3]; EveningFails(f, "visits", "too few visits");
            f = GoodEvening(); f.Visits[3].Minutes = 1.5f; EveningFails(f, "minute:p1.7", "a visit that missed its minute");
            f = GoodEvening(); f.Visits[3].Minutes = 1.705f; Assert.That(SmokeTest.EveningReportOk(f).ok, Is.True, "within 0.01");
            f = GoodEvening(); f.Visits[4].Ev = 10f; EveningFails(f, "ev", "the exposure rose from p1.7 to p5");
            f = GoodEvening(); f.Visits[0].Ev = 10f; f.Visits[1].Ev = 9.9f; EveningFails(f, "ev", "the exposure is not 11 at -10 (and rises)");
            f = GoodEvening(); for (int i = 0; i < 8; i++) f.Visits[i].Ev = 10f; EveningFails(f, "ev", "flat but not 11 at -10");
            f = GoodEvening(); f.Visits[2].Lamp = 0.5f; EveningFails(f, "lamp", "a lamp lit before sunset");
            f = GoodEvening(); f.Visits[6].Lamp = 0.9f; EveningFails(f, "lamp", "a lamp not lit at +25");
            f = GoodEvening(); f.Visits[7].Lamp = 0f; EveningFails(f, "lamp", "a lamp out at +38");
            f = GoodEvening(); f.Visits[0].Flare = 0.5f; EveningFails(f, "flare", "no flare at -10");
            f = GoodEvening(); f.Visits[4].Flare = 0.2f; EveningFails(f, "flare", "a flare left at +5");
            f = GoodEvening(); f.Visits[7].Flare = 0.1f; EveningFails(f, "flare", "a flare left at +38");
            f = GoodEvening(); f.Visits[7].Lux = 0f; EveningFails(f, "lux", "the dusk sky unlit");
            f = GoodEvening(); f.Visits[7].Lux = 9000f; EveningFails(f, "lux", "lux not the same at -10 and +38");
            f = GoodEvening(); f.Visits[3].Lux = 0f; EveningFails(f, "lux", "lux gone in the middle");
            f = GoodEvening(); f.Visits[0].Stars = 0.2f; EveningFails(f, "stars", "stars before sunset");
            f = GoodEvening(); f.Visits[6].Stars = 0f; EveningFails(f, "stars", "no stars at +25");
            f = GoodEvening(); f.FlashTint = new Color(1f, 0.6f, 0.2f); EveningFails(f, "flash", "an orange disc is not a flash");
            f = GoodEvening(); f.FlashTint = new Color(0.4f, 0.65f, 0.3f); EveningFails(f, "flash", "green by less than 0.3");
            f = GoodEvening(); f.FlashTint = new Color(0.1f, 0.6f, 0.3f); Assert.That(SmokeTest.EveningReportOk(f).ok, Is.True, "green by 0.3 is green");
            f = GoodEvening(); f.CriqueClean = false; EveningFails(f, "crique", "a crique that is not clean");
        }

        [Test]
        public void EveningReport_IsOneKeyValuePerLine_AndEndsInOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                var lines = SmokeTest.EveningReport(GoodEvening(), true, null).TrimEnd().Split('\n');
                Assert.That(lines[0], Is.EqualTo("mode=evening"));
                Assert.That(lines, Does.Contain("m10.ev=11.00"));
                Assert.That(lines, Does.Contain("p1.7.minutes=1.70"));
                Assert.That(lines, Does.Contain("p38.lamp=1.00"));
                Assert.That(lines, Does.Contain("p5.flare=0.00"));
                Assert.That(lines, Has.None.StartsWith("photo.")); Assert.That(lines, Has.None.StartsWith("back."));
                Assert.That(lines, Does.Contain("flash.tint=0.10,1.00,0.30")); Assert.That(lines, Does.Contain("flash.green=True"));
                Assert.That(lines, Does.Contain("crique.clean=True"));
                Assert.That(lines[lines.Length - 1], Is.EqualTo("ok=True"));
                Assert.That(lines, Has.None.StartsWith("failed="));
                foreach (var l in lines) if (!l.StartsWith("flash.tint=")) Assert.That(l, Does.Not.Contain(","), "numbers carry a point, not a comma");
                var bad = SmokeTest.EveningReport(GoodEvening(), false, "flash").Split('\n');
                Assert.That(bad[bad.Length - 2], Is.EqualTo("failed=flash")); Assert.That(bad[bad.Length - 1], Is.EqualTo("ok=False"));
                var empty = SmokeTest.EveningReport(new SmokeTest.EveningFacts { Failed = "opening" }, false, "opening").Split('\n');
                Assert.That(empty[empty.Length - 1], Is.EqualTo("ok=False"), "a run that stopped at once still reports");
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void TheEveningMode_ReportsLikeTheThrowMode_KeyValueLinesInItsOwnFile()
        {
            Assert.That(SmokeTest.FailureReport("evening", "layout"), Is.EqualTo("mode=evening\nfailed=layout\nok=False"));
            Assert.That(SmokeTest.ReportFileName("evening", "mode=evening\nok=True"), Is.EqualTo("evening.txt"));
            Assert.That(SmokeTest.EveningLabels.Length, Is.EqualTo(8)); Assert.That(SmokeTest.EveningMinutes.Length, Is.EqualTo(8));
            Assert.That(SmokeTest.ShouldRun(SmokeTest.Parse(new[] { "-smoke", "evening" }), true), Is.False, "never without -smokeOut");
        }

        // ---- night mode and the fps -beach flag (plan 20, Task 8) ----

        [Test]
        public void SmokeArgs_TheNightMode_AndTheBeachFlag()
        {
            var n = SmokeTest.Parse(new[] { "/app", "-smoke", "night", "-smokeOut", "/tmp/o" });
            Assert.That(n.Mode, Is.EqualTo("night")); Assert.That(n.OutDir, Is.EqualTo("/tmp/o")); Assert.That(n.Beach, Is.EqualTo(""));
            Assert.That(SmokeTest.ShouldRun(SmokeTest.Parse(new[] { "-smoke", "night" }), true), Is.False, "never without -smokeOut");
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-beach", "nuit", "-hold", "-smokeOut", "/tmp/o" });
            Assert.That(a.Mode, Is.EqualTo("fps")); Assert.That(a.Beach, Is.EqualTo("nuit")); Assert.That(a.Hold, Is.True); Assert.That(a.OutDir, Is.EqualTo("/tmp/o"));
            var joined = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -beach crique -smokeOut /tmp/o" });
            Assert.That(joined.Beach, Is.EqualTo("crique")); Assert.That(joined.OutDir, Is.EqualTo("/tmp/o"));
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-beach" }).Beach, Is.EqualTo(""), "a flag without a value is none");
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps" }).Beach, Is.EqualTo(""));
        }

        [Test]
        public void TryBeachKey_ReadsTheFourKeys_AndNothingElse()
        {
            Assert.That(SmokeTest.TryBeachKey("greve", out var b) && b == Beach.GreveDuSoir, Is.True);
            Assert.That(SmokeTest.TryBeachKey("crique", out b) && b == Beach.CriqueAuMole, Is.True);
            Assert.That(SmokeTest.TryBeachKey("grande", out b) && b == Beach.GrandePlage, Is.True);
            Assert.That(SmokeTest.TryBeachKey("nuit", out b) && b == Beach.MerDeLait, Is.True);
            Assert.That(SmokeTest.TryBeachKey("NUIT", out b) && b == Beach.MerDeLait, Is.True, "case does not matter");
            Assert.That(SmokeTest.TryBeachKey("plage", out _), Is.False);
            Assert.That(SmokeTest.TryBeachKey("", out _), Is.False);
            Assert.That(SmokeTest.TryBeachKey(null, out _), Is.False);
            Assert.That(SmokeTest.FpsBeachKey(""), Is.EqualTo("greve"), "none: the run stays on la greve");
            Assert.That(SmokeTest.FpsBeachKey("Nuit"), Is.EqualTo("nuit"));
        }

        static SmokeTest.NightFacts GoodNight() => new SmokeTest.NightFacts
        {
            Ev = 0f, Stars = 1f, Cube = true, Dome = true, Turn = 1.5f, GreveDome = true, Fill = 0.3f, Plankton = 1f, GlowRenderer = true, FarFocus = new Vector2(400f, 3000f), OnEvening = false,
            GlowAtSurge = 120, GlowAfter = 3, GlowUploads = 40, Sparks = 5, SparkStrength = 0.6f,
            RingsTint = new Color(0.2f, 0.5f, 1f),
            GrevePlankton = 0f, GreveGlowRenderer = false, GreveFarFocus = new Vector2(10f, 60f), GreveOnEvening = true, GreveStars = 0f, GreveRingsTint = new Color(1f, 0.9f, 0.8f),
        };

        static void NightFails(SmokeTest.NightFacts f, string why, string message)
        {
            var r = SmokeTest.NightReportOk(f);
            Assert.That(r.ok, Is.False, message); Assert.That(r.failed, Is.EqualTo(why), message);
        }

        [Test]
        public void NightReportOk_TheGoodNight()
        {
            var r = SmokeTest.NightReportOk(GoodNight());
            Assert.That(r.ok, Is.True); Assert.That(r.failed, Is.Null);
        }

        [Test]
        public void NightReportOk_NamesEachWayToFail()
        {
            var f = GoodNight(); f.Failed = "switch"; NightFails(f, "switch", "a step that stopped the run names itself, first");
            f = GoodNight(); f.Failed = "back"; f.Ev = 5f; NightFails(f, "back", "a failed step comes before any other rule");
            f = GoodNight(); f.Ev = 2f; NightFails(f, "ev", "the exposure is not under 2");
            f = GoodNight(); f.Ev = 1.9f; Assert.That(SmokeTest.NightReportOk(f).ok, Is.True, "under 2 is night");
            f = GoodNight(); f.Stars = 0f; NightFails(f, "stars", "no stars");
            f = GoodNight(); f.Cube = false; NightFails(f, "cube", "the Milky Way's cube is not set");
            f = GoodNight(); f.Dome = false; NightFails(f, "dome", "no star dome, or not visible, or with nothing to draw");
            f = GoodNight(); f.Turn = 0f; NightFails(f, "turn", "the night's clock never moved");
            f = GoodNight(); f.Turn = 0.01f; Assert.That(SmokeTest.NightReportOk(f).ok, Is.True, "any turn is a turn");
            f = GoodNight(); f.Plankton = 0f; NightFails(f, "plankton", "no plankton");
            f = GoodNight(); f.Plankton = 0.5f; NightFails(f, "plankton", "plankton is 1 at night");
            f = GoodNight(); f.GlowRenderer = false; NightFails(f, "glowRenderer", "no glow renderer");
            f = GoodNight(); f.FarFocus = new Vector2(10f, 999f); NightFails(f, "farFocus", "far focus end under 1000");
            f = GoodNight(); f.FarFocus = new Vector2(10f, 1000f); Assert.That(SmokeTest.NightReportOk(f).ok, Is.True, "1000 is enough");
            f = GoodNight(); f.OnEvening = true; NightFails(f, "onEvening", "the night is not the evening");
            f = GoodNight(); f.GlowAtSurge = 19; f.GlowAfter = 0; NightFails(f, "glow.atSurge", "under 20 texels at the surge");
            f = GoodNight(); f.GlowAtSurge = 20; f.GlowAfter = 5; Assert.That(SmokeTest.NightReportOk(f).ok, Is.True, "20 is enough, a quarter is allowed");
            f = GoodNight(); f.GlowAtSurge = 100; f.GlowAfter = 26; NightFails(f, "glow.after", "more than a quarter left");
            f = GoodNight(); f.GlowUploads = 0; NightFails(f, "glow.uploads", "the glow was never uploaded");
            f = GoodNight(); f.Sparks = 0; NightFails(f, "sparks", "no spark");
            f = GoodNight(); f.SparkStrength = 0f; NightFails(f, "sparkStrength", "no spark strength");
            f = GoodNight(); f.RingsTint = new Color(1f, 0.6f, 0.3f); NightFails(f, "rings.blue", "warm rings at night");
            f = GoodNight(); f.RingsTint = new Color(0.5f, 0.6f, 0.7f); NightFails(f, "rings.blue", "blue by less than 0.3");
            f = GoodNight(); f.RingsTint = new Color(0.2f, 0.9f, 0.7f); NightFails(f, "rings.blue", "green is the largest, not blue");
            f = GoodNight(); f.RingsTint = new Color(0.2f, 0.4f, 0.5f); Assert.That(SmokeTest.NightReportOk(f).ok, Is.True, "blue by 0.3 is blue");
            f = GoodNight(); f.GrevePlankton = 1f; NightFails(f, "greve.plankton", "plankton left on la greve");
            f = GoodNight(); f.GreveGlowRenderer = true; NightFails(f, "greve.glowRenderer", "glow renderer left on la greve");
            f = GoodNight(); f.GreveFarFocus = new Vector2(10f, 100f); NightFails(f, "greve.farFocus", "the night's far focus kept on la greve");
            f = GoodNight(); f.GreveOnEvening = false; NightFails(f, "greve.onEvening", "la greve has lost its evening");
            f = GoodNight(); f.GreveStars = 0.2f; NightFails(f, "greve.stars", "stars on la greve before sunset");
            f = GoodNight(); f.GreveRingsTint = new Color(0.2f, 0.5f, 1f); NightFails(f, "greve.ringsWarm", "blue rings left on la greve");
            f = GoodNight(); f.GreveDome = false; NightFails(f, "greve.dome", "the evening star is not in the dome on la greve");
        }

        [Test]
        public void NightReport_IsOneKeyValuePerLine_ModeFirst_OkLast()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                var lines = SmokeTest.NightReport(GoodNight(), true, null).TrimEnd().Split('\n');
                Assert.That(lines[0], Is.EqualTo("mode=night"));
                foreach (var key in new[] { "ev=", "stars=", "cube=True", "dome=True", "turn=1.50", "fill=", "plankton=1.00", "glowRenderer=True", "farFocus=400.0/3000.0", "onEvening=False",
                    "glow.atSurge=120", "glow.after=3", "glow.uploads=40", "sparks=5", "sparkStrength=0.60", "rings.tint=0.20,0.50,1.00", "rings.blue=True",
                    "greve.plankton=0.00", "greve.glowRenderer=False", "greve.farFocus=10.0/60.0", "greve.onEvening=True", "greve.stars=0.00", "greve.ringsWarm=True", "greve.dome=True" })
                    Assert.That(lines.Any(l => l.StartsWith(key)), Is.True, key);
                Assert.That(lines[lines.Length - 1], Is.EqualTo("ok=True"));
                Assert.That(lines, Has.None.StartsWith("failed="));
                foreach (var l in lines) if (!l.StartsWith("rings.tint=")) Assert.That(l, Does.Not.Contain(","), "numbers carry a point, not a comma");
                var bad = SmokeTest.NightReport(GoodNight(), false, "rings.blue").Split('\n');
                Assert.That(bad[bad.Length - 2], Is.EqualTo("failed=rings.blue")); Assert.That(bad[bad.Length - 1], Is.EqualTo("ok=False"));
                var empty = SmokeTest.NightReport(new SmokeTest.NightFacts { Failed = "switch" }, false, "switch").Split('\n');
                Assert.That(empty[0], Is.EqualTo("mode=night")); Assert.That(empty[empty.Length - 2], Is.EqualTo("failed=switch")); Assert.That(empty[empty.Length - 1], Is.EqualTo("ok=False"), "a run that stopped at once still reports");
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void TheNightMode_ReportsLikeTheEveningMode_KeyValueLinesInItsOwnFile()
        {
            Assert.That(SmokeTest.FailureReport("night", "layout"), Is.EqualTo("mode=night\nfailed=layout\nok=False"));
            Assert.That(SmokeTest.ReportFileName("night", "mode=night\nok=True"), Is.EqualTo("night.txt"));
            Assert.That(SmokeTest.FailureReport("fps", "beach"), Is.EqualTo("mode=fps ok=False failed=beach"), "the fps run names a beach that could not be reached like its other failures");
        }

        // ---- plan 21, task 8: the reveal and glass modes, and the thing the held fps run shows ----

        static SmokeTest.RevealFacts GoodReveal() => new SmokeTest.RevealFacts
        {
            Keys = new[] { "v4:GreveDuSoir:11", "v4:CriqueAuMole:47", "v4:GrandePlage:11", "v4:GrandePlage:376" },
            Template = new[] { "RevealLayered", "RevealLayered", "RevealLayered", "RevealLayered" },
            Keywords = new[] { true, true, true, true }, Inner = new[] { true, true, true, true },
            ShownRest = new[] { 0f, 0f, 0f, 0f },
            ShownPolished = new[] { 0.99f, 0.97f, 1f, 0.95f },
            HoleCutoffRest = 0f, HoleCutoffPolished = 0.995f, KeptShown = 0.98f,
        };

        [Test]
        public void RevealOk_NeedsEveryKindShownAndTheHoleOpen()
        {
            Assert.That(SmokeTest.RevealOk(GoodReveal()), Is.EqualTo((true, (string)null)));
            var f = GoodReveal(); f.Failed = "pick-refused"; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "pick-refused")), "a step that stopped the run");
            f = GoodReveal(); f.Template[2] = "PebbleLayered"; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "template.fossil")));
            f = GoodReveal(); f.Keywords[1] = false; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "keywords.garnets")), "no LayeredLit keyword or alpha test on the held material");
            f = GoodReveal(); f.Inner[3] = false; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "inner.hole")), "the inner layer shows the stone's own map");
            f = GoodReveal(); f.Inner = null; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "kinds")));
            f = GoodReveal(); f.ShownRest[1] = 0.2f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "shown.garnets.rest")), "nothing shows at rest");
            f = GoodReveal(); f.ShownRest[0] = -1f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "shown.ring.rest")), "no hidden texel at all reads as -1");
            f = GoodReveal(); f.ShownPolished[0] = 0.9f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "shown.ring.polished")), "above 0.9, strictly");
            f = GoodReveal(); f.ShownPolished[0] = 0.91f; Assert.That(SmokeTest.RevealOk(f).ok, Is.True);
            f = GoodReveal(); f.ShownPolished[3] = 0f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "shown.hole.polished")));
            f = GoodReveal(); f.HoleCutoffRest = 0.3f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "hole.cutoff.rest")), "a hole is not open before the polish");
            f = GoodReveal(); f.HoleCutoffPolished = 0.99f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "hole.cutoff.polished")), "above 0.99, strictly");
            f = GoodReveal(); f.KeptShown = 0.5f; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "kept.shown")), "the kept ring must show in the bag");
            f = GoodReveal(); f.ShownPolished = new[] { 1f }; Assert.That(SmokeTest.RevealOk(f), Is.EqualTo((false, "kinds")), "every kind or nothing");
            Assert.That(SmokeTest.RevealOk(new SmokeTest.RevealFacts { Failed = "layout" }), Is.EqualTo((false, "layout")), "a run that stopped at once still has a verdict");
            Assert.That(SmokeTest.RevealOk(new SmokeTest.RevealFacts()).ok, Is.False, "what was not reached is not ok");
        }

        [Test]
        public void RevealReport_IsOneKeyValuePerLine_AndEndsInOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                var lines = SmokeTest.RevealReport(GoodReveal(), true, null).TrimEnd().Split('\n');
                Assert.That(lines, Is.EqualTo(new[]
                {
                    "mode=reveal",
                    "key.ring=v4:GreveDuSoir:11", "template.ring=RevealLayered", "shown.ring.rest=0.00", "shown.ring.polished=0.99",
                    "key.garnets=v4:CriqueAuMole:47", "template.garnets=RevealLayered", "shown.garnets.rest=0.00", "shown.garnets.polished=0.97",
                    "key.fossil=v4:GrandePlage:11", "template.fossil=RevealLayered", "shown.fossil.rest=0.00", "shown.fossil.polished=1.00",
                    "key.hole=v4:GrandePlage:376", "template.hole=RevealLayered", "shown.hole.rest=0.00", "shown.hole.polished=0.95",
                    "hole.cutoff.rest=0.000", "hole.cutoff.polished=0.995", "kept.shown=0.98", "keywords=True", "inner=True", "ok=True",
                }));
                Assert.That(string.Join("", lines), Does.Not.Contain(","), "numbers carry a point, not a comma");
                var bad = SmokeTest.RevealReport(GoodReveal(), false, "kept.shown").Split('\n');
                Assert.That(bad[bad.Length - 2], Is.EqualTo("failed=kept.shown")); Assert.That(bad[bad.Length - 1], Is.EqualTo("ok=False"));
                var empty = SmokeTest.RevealReport(new SmokeTest.RevealFacts { Failed = "layout" }, false, "layout").Split('\n');
                Assert.That(empty[0], Is.EqualTo("mode=reveal")); Assert.That(empty[empty.Length - 2], Is.EqualTo("failed=layout")); Assert.That(empty[empty.Length - 1], Is.EqualTo("ok=False"));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        static SmokeTest.GlassFacts GoodGlass() => new SmokeTest.GlassFacts
        {
            Kind = "Glass", Template = "GlassLayered", Translucent = true, Profile = true,
            Seeds = new[] { 3, 1, 9, 6 }, Wet = new[] { 0.31f, 0.42f, 0.28f, 0.35f }, Thrown = true, End = "Sank",
        };

        [Test]
        public void GlassOk_NeedsTheTranslucentTemplateAndAWetLick()
        {
            Assert.That(SmokeTest.GlassOk(GoodGlass()), Is.EqualTo((true, (string)null)));
            var f = GoodGlass(); f.Failed = "holding"; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "holding")));
            f = GoodGlass(); f.Kind = "Pebble"; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "kind")));
            f = GoodGlass(); f.Template = "RevealLayered"; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "template")));
            f = GoodGlass(); f.Translucent = false; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "translucent")), "_MaterialID 5 and the transmission keyword");
            f = GoodGlass(); f.Profile = false; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "profile")), "the volume registers no profile the held glass names");
            f = GoodGlass(); f.ProfileReflectionFailed = true; f.Profile = false; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "profile-reflection")), "HDRP's field not found is not the same as not registered");
            f = GoodGlass(); f.Wet[2] = 0f; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "wet.Amber")), "a lick that left no wet");
            f = GoodGlass(); f.Wet[3] = 0.001f; Assert.That(SmokeTest.GlassOk(f).ok, Is.True, "above 0 is enough");
            f = GoodGlass(); f.Thrown = false; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "thrown")));
            f = GoodGlass(); f.End = "flying"; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "end")), "still in the air");
            f = GoodGlass(); f.End = "none"; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "end")), "never ended");
            f = GoodGlass(); f.End = "Fluttered"; Assert.That(SmokeTest.GlassOk(f).ok, Is.True, "a shard may flutter");
            f = GoodGlass(); f.End = "OnSand"; Assert.That(SmokeTest.GlassOk(f).ok, Is.True);
            f = GoodGlass(); f.Wet = new[] { 1f }; Assert.That(SmokeTest.GlassOk(f), Is.EqualTo((false, "colours")));
            Assert.That(SmokeTest.GlassOk(new SmokeTest.GlassFacts()).ok, Is.False, "what was not reached is not ok");
        }

        [Test]
        public void GlassReport_IsOneKeyValuePerLine_AndEndsInOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                var lines = SmokeTest.GlassReport(GoodGlass(), true, null).TrimEnd().Split('\n');
                Assert.That(lines, Is.EqualTo(new[]
                {
                    "mode=glass", "kind=Glass", "template=GlassLayered", "translucent=True", "profile=True",
                    "seed.BottleGreen=3", "wet.BottleGreen=0.31", "seed.SeaFoam=1", "wet.SeaFoam=0.42",
                    "seed.Amber=9", "wet.Amber=0.28", "seed.Cobalt=6", "wet.Cobalt=0.35",
                    "thrown=True", "end=Sank", "ok=True",
                }));
                Assert.That(string.Join("", lines), Does.Not.Contain(","), "numbers carry a point, not a comma");
                var bad = SmokeTest.GlassReport(GoodGlass(), false, "wet.Amber").Split('\n');
                Assert.That(bad[bad.Length - 2], Is.EqualTo("failed=wet.Amber")); Assert.That(bad[bad.Length - 1], Is.EqualTo("ok=False"));
                var empty = SmokeTest.GlassReport(new SmokeTest.GlassFacts { Failed = "layout" }, false, "layout").Split('\n');
                Assert.That(empty[0], Is.EqualTo("mode=glass")); Assert.That(empty[empty.Length - 1], Is.EqualTo("ok=False"), "a run that stopped at once still reports");
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void TheRevealAndGlassModes_ReportLikeTheNightMode_KeyValueLinesInTheirOwnFiles()
        {
            Assert.That(SmokeTest.FailureReport("reveal", "layout"), Is.EqualTo("mode=reveal\nfailed=layout\nok=False"));
            Assert.That(SmokeTest.FailureReport("glass", "layout"), Is.EqualTo("mode=glass\nfailed=layout\nok=False"));
            Assert.That(SmokeTest.ReportFileName("reveal", "mode=reveal\nok=True"), Is.EqualTo("reveal.txt"));
            Assert.That(SmokeTest.ReportFileName("glass", "mode=glass\nok=True"), Is.EqualTo("glass.txt"));
            Assert.That(SmokeTest.ShouldRun(SmokeTest.Parse(new[] { "-smoke", "reveal" }), true), Is.False, "never without -smokeOut: the keep would land on the player's save");
            Assert.That(SmokeTest.Parse(new[] { "-smoke", "glass", "-smokeOut", "/tmp/x" }).Mode, Is.EqualTo("glass"));
        }

        static SmokeTest.CairnFacts GoodCairn() => new SmokeTest.CairnFacts
        {
            Stones = 4, Standing = true, Seated = true, Fell = true, Landed = true, Collapsed = 3, AtRest = true, Knocks = 5, WorstFrameMs = 22f, Failed = null,
        };

        [Test]
        public void CairnOk_NeedsEveryPartOfTheScenario()
        {
            Assert.That(SmokeTest.CairnOk(GoodCairn()), Is.True);
            var f = GoodCairn(); f.Stones = 2; Assert.That(SmokeTest.CairnOk(f), Is.False, "fewer than 3 stones");
            f = GoodCairn(); f.Stones = 6; Assert.That(SmokeTest.CairnOk(f), Is.False, "more than 5 stones");
            f = GoodCairn(); f.Stones = 3; Assert.That(SmokeTest.CairnOk(f), Is.True);
            f = GoodCairn(); f.Stones = 5; Assert.That(SmokeTest.CairnOk(f), Is.True);
            f = GoodCairn(); f.Standing = false; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.Seated = false; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.Fell = false; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.Landed = false; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.Collapsed = 0; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.AtRest = false; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.Knocks = 0; Assert.That(SmokeTest.CairnOk(f), Is.False);
            f = GoodCairn(); f.WorstFrameMs = 40f; Assert.That(SmokeTest.CairnOk(f), Is.False, "the limit is exclusive: under 40 ms");
            f = GoodCairn(); f.WorstFrameMs = 39.9f; Assert.That(SmokeTest.CairnOk(f), Is.True);
            f = GoodCairn(); f.Failed = "stones"; Assert.That(SmokeTest.CairnOk(f), Is.False);
            Assert.That(SmokeTest.CairnOk(new SmokeTest.CairnFacts()), Is.False, "what was not reached is not ok");
        }

        [Test]
        public void CairnReport_IsOneKeyValuePerLine_AndEndsInOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");   // decimals must not turn into commas
                var f = GoodCairn();
                var good = SmokeTest.CairnReport(f, true);
                Assert.That(good, Is.EqualTo("mode=cairn\nstones=4\nstanding=True\nseated=True\nfell=True\nlanded=True\ncollapsed=3\natRest=True\nknocks=5\nworstFrameMs=22.0\nok=True"));
                f.Failed = "seated"; f.Seated = false;
                var bad = SmokeTest.CairnReport(f, false);
                var lines = bad.Split('\n');
                Assert.That(lines[lines.Length - 1], Is.EqualTo("ok=False"));
                Assert.That(lines[lines.Length - 2], Is.EqualTo("failed=seated"));
                Assert.That(lines[0], Is.EqualTo("mode=cairn"));
                Assert.That(bad, Does.Not.EndWith("\n"));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void TheCairnMode_ReportsLikeTheNightMode_KeyValueLinesInItsOwnFile()
        {
            Assert.That(SmokeTest.FailureReport("cairn", "raise"), Is.EqualTo("mode=cairn\nfailed=raise\nok=False"));
            Assert.That(SmokeTest.ReportFileName("cairn", "mode=cairn\nok=True"), Is.EqualTo("cairn.txt"));
            Assert.That(SmokeTest.Parse(new[] { "-smoke", "cairn", "-smokeOut", "/tmp/x" }).Mode, Is.EqualTo("cairn"));
            Assert.That(SmokeTest.ShouldRun(SmokeTest.Parse(new[] { "-smoke", "cairn" }), true), Is.False, "never without -smokeOut");
        }

        [Test]
        public void SmokeArgs_TheFpsRunCanToppleACairn()
        {
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-topple" }).Topple, Is.True);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -topple -smokeOut /tmp/y" }).Topple, Is.True, "riding in the mode token");
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold -topple" }).Hold, Is.True);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps" }).Topple, Is.False);
        }

        [Test]
        public void WithoutASmoke_NothingRunsPerFrame()
        {
            // SmokeTest sits on the shipped session: it must declare no per-frame callback (a coroutine of a run is the only thing that may sample).
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var name in new[] { "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnRenderObject", "OnPreRender", "OnPostRender" })
                Assert.That(typeof(SmokeTest).GetMethod(name, flags), Is.Null, name + " would run every frame of the normal game");
        }

        [Test]
        public void ACairnSmoke_UsesTheStandingCairnFirst()
        {
            Assert.That(SmokeTest.NeedsRaising(0), Is.True, "none stands: raise one");
            Assert.That(SmokeTest.NeedsRaising(3), Is.False, "the tide's own stands: a raise would be refused");
            Assert.That(SmokeTest.NeedsRaising(5), Is.False);
        }

        [Test]
        public void HoldThing_ParsesItsFlag()
        {
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold -thing glass -smokeOut /tmp/y" }).Thing, Is.EqualTo("glass"));
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-hold", "-thing", "hole" }).Thing, Is.EqualTo("hole"));
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold" }).Thing, Is.EqualTo(""), "none asked");
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps -hold -thing" }).Thing, Is.EqualTo(""), "a flag with nothing after it");
            Assert.That(SmokeTest.ThingKey(""), Is.EqualTo("pebble"), "the default is a pebble");
            Assert.That(SmokeTest.ThingKey("Ring"), Is.EqualTo("ring"));
            foreach (var ok in new[] { "pebble", "ring", "hole", "glass", "RING", "" }) Assert.That(SmokeTest.TryThing(ok, out _), Is.True, ok);
            Assert.That(SmokeTest.TryThing("fossil", out _), Is.False, "the held run knows four things");
            Assert.That(SmokeTest.TryThing("pebble?", out _), Is.False);
            Assert.That(SmokeTest.FailureReport("fps", "thing"), Is.EqualTo("mode=fps ok=False failed=thing"));
        }

        [Test]
        public void ShownMean_ReadsTheLayerMaskOverTheHiddenTexelsOnly()
        {
            // A 4 x 4 mask over a 2 x 2 relief: the relief's texel (1, 0) hides something, the others do not.
            var relief = new byte[] { 0, 200, 0, 0 };
            var mask = new byte[4 * 4 * 2];
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) mask[2 * (y * 4 + x)] = (byte)(x >= 2 && y < 2 ? 255 : 50);   // R: 255 where the relief says so, 50 elsewhere
            Assert.That(SmokeTest.ShownMean(mask, 2, 4, relief, 2), Is.EqualTo(1f).Within(1e-6f), "only the four mask texels of the hidden relief texel count");
            for (int i = 0; i < mask.Length; i += 2) mask[i] = 51;
            Assert.That(SmokeTest.ShownMean(mask, 2, 4, relief, 2), Is.EqualTo(0.2f).Within(1e-6f));
            Assert.That(SmokeTest.ShownMean(mask, 2, 4, new byte[] { 0, 0, 0, 0 }, 2), Is.EqualTo(-1f), "nothing hidden: -1, never a quiet 0");
            Assert.That(SmokeTest.ShownMean(mask, 2, 4, null, 0), Is.EqualTo(-1f));
            Assert.That(SmokeTest.ShownMean(null, 2, 4, relief, 2), Is.EqualTo(-1f));
        }

        [Test]
        public void FirstRevealKeys_FindsTheFirstSeedOfEachRevealOnABeach()
        {
            // La grande plage: the golden keys of PebbleGoldenV4Tests (first fossil 11, first ring 47); the scan stops at 60, so the hole (376) is not found.
            var found = SmokeTest.FirstRevealKeys(Beach.GrandePlage, 60);
            Assert.That(found.Length, Is.EqualTo(4), "ring, garnets, fossil, hole");
            Assert.That(found[0], Is.EqualTo(new FoundKey(47, FoundGenerators.CurrentPebble, Beach.GrandePlage)));
            Assert.That(found[1], Is.Null, "la grande plage has no schist: no garnets");
            Assert.That(found[2], Is.EqualTo(new FoundKey(11, FoundGenerators.CurrentPebble, Beach.GrandePlage)));
            Assert.That(found[3], Is.Null, "not within 60 seeds");
        }

        [Test]
        public void FirstGlassKeys_FindsTheFirstSeedOfEachColour()
        {
            var found = SmokeTest.FirstGlassKeys(Beach.GrandePlage, 40);
            Assert.That(found.Length, Is.EqualTo(4), "BottleGreen, SeaFoam, Amber, Cobalt");
            Assert.That(found[(int)GlassColour.SeaFoam].Value.Seed, Is.EqualTo(1));
            Assert.That(found[(int)GlassColour.BottleGreen].Value.Seed, Is.EqualTo(3));
            Assert.That(found[(int)GlassColour.Cobalt].Value.Seed, Is.EqualTo(6));
            Assert.That(found[(int)GlassColour.Amber].Value.Seed, Is.EqualTo(9));
            foreach (var k in found) Assert.That(k.Value.Version, Is.EqualTo(FoundGenerators.CurrentGlass));
        }

        [Test]
        public void TheDefaultVolumeProfile_RegistersTheGlassProfile()
        {
            var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/LaisseLeLisse/Generated/GlassLayered.mat");
            Assert.That(mat, Is.Not.Null, "the saved glass template");
            float hash = mat.GetFloat("_DiffusionProfileHash0");
            Assert.That(SmokeTest.VolumeRegistersProfile(hash, out bool failed), Is.True, "the default volume profile lists the glass profile");
            Assert.That(failed, Is.False);
            Assert.That(SmokeTest.VolumeRegistersProfile(1.2345f, out failed), Is.False, "a made-up hash is registered nowhere");
            Assert.That(failed, Is.False);
        }

        // ---- lives mode (plan 23) ----

        static SmokeTest.LivesFacts GoodLives() => new SmokeTest.LivesFacts
        {
            HopsUp = 5, HopsBuried = true, HermitNone = false, PulledIn = true, Out = true, Kept = false, Walked = true,
            FlockBirds = 7, FlockDry = true, FlockFlew = true, FlockCalls = 4, SailVisible = true, WorstFrameMs = 18f, Failed = null,
        };

        [Test]
        public void LivesOk_Rules()
        {
            Assert.That(SmokeTest.LivesOk(GoodLives()), Is.True);
            var f = GoodLives(); f.HopsUp = 0; Assert.That(SmokeTest.LivesOk(f), Is.False, "no hopper up");
            f = GoodLives(); f.HopsUp = 1; Assert.That(SmokeTest.LivesOk(f), Is.True);
            f = GoodLives(); f.HopsBuried = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.PulledIn = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.Out = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.Kept = true; Assert.That(SmokeTest.LivesOk(f), Is.False, "a crab's shell must not be kept");
            f = GoodLives(); f.Walked = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.HermitNone = true; f.PulledIn = false; f.Out = false; f.Walked = false; Assert.That(SmokeTest.LivesOk(f), Is.True, "no crab this tide is not a failure");
            f = GoodLives(); f.FlockBirds = 4; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.FlockBirds = 5; Assert.That(SmokeTest.LivesOk(f), Is.True);
            f = GoodLives(); f.FlockDry = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.FlockFlew = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.FlockCalls = 0; Assert.That(SmokeTest.LivesOk(f), Is.False, "a flock that is never heard");
            f = GoodLives(); f.FlockCalls = 1; Assert.That(SmokeTest.LivesOk(f), Is.True);
            f = GoodLives(); f.SailVisible = false; Assert.That(SmokeTest.LivesOk(f), Is.False);
            f = GoodLives(); f.WorstFrameMs = 40f; Assert.That(SmokeTest.LivesOk(f), Is.False, "the limit is exclusive");
            f = GoodLives(); f.WorstFrameMs = 39.9f; Assert.That(SmokeTest.LivesOk(f), Is.True);
            f = GoodLives(); f.Failed = "switch"; Assert.That(SmokeTest.LivesOk(f), Is.False);
            Assert.That(SmokeTest.LivesOk(new SmokeTest.LivesFacts()), Is.False, "what was not reached is not ok");
        }

        [Test]
        public void LivesReport_Format()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                Assert.That(SmokeTest.LivesReport(GoodLives(), true),
                    Is.EqualTo("mode=lives\nhops.up=5\nhops.buried=True\nhermit.pulledIn=True\nhermit.out=True\nhermit.kept=False\nhermit.walked=True\nflock.birds=7\nflock.dry=True\nflock.flew=True\nflock.calls=4\nsail.visible=True\nworstFrameMs=18.0\nok=True"));
                var none = GoodLives(); none.HermitNone = true;
                Assert.That(SmokeTest.LivesReport(none, true), Does.Contain("\nhermit=none\n").And.Not.Contain("hermit.pulledIn"));
                var bad = GoodLives(); bad.Failed = "hop-pick"; bad.HopsUp = 0;
                var text = SmokeTest.LivesReport(bad, false);
                var lines = text.Split('\n');
                Assert.That(lines[0], Is.EqualTo("mode=lives"));
                Assert.That(lines[lines.Length - 1], Is.EqualTo("ok=False"));
                Assert.That(lines[lines.Length - 2], Is.EqualTo("failed=hop-pick"));
                Assert.That(text, Does.Not.EndWith("\n"));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void TheLivesMode_ReportsInItsOwnFile_AndParses()
        {
            Assert.That(SmokeTest.FailureReport("lives", "layout"), Is.EqualTo("mode=lives\nfailed=layout\nok=False"));
            Assert.That(SmokeTest.ReportFileName("lives", "mode=lives\nok=True"), Is.EqualTo("lives.txt"));
            Assert.That(SmokeTest.Parse(new[] { "-smoke", "lives", "-smokeOut", "/tmp/x" }).Mode, Is.EqualTo("lives"));
        }

        // ---- sky mode and fps -lie (plan 25) ----

        [Test]
        public void TheSkyMode_ReportsInItsOwnFile_AndParses()
        {
            Assert.That(SmokeTest.Parse(new[] { "-smoke", "sky", "-smokeOut", "/tmp/x" }).Mode, Is.EqualTo("sky"));
            Assert.That(SmokeTest.FailureReport("sky", "switch-crique"), Is.EqualTo("mode=sky\nfailed=switch-crique\nok=False"));
            Assert.That(SmokeTest.ReportFileName("sky", "mode=sky\nok=True"), Is.EqualTo("sky.txt"));
        }

        [Test]
        public void TheLieFlag_IsTheFpsModes_AndHarmlessElsewhere()
        {
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-lie", "-smokeOut", "/tmp/o" }).Lie, Is.True);
            var joined = SmokeTest.Parse(new[] { "/app", "-smoke", "fps -lie -beach crique -smokeOut /tmp/o" });
            Assert.That(joined.Lie, Is.True, "one argument, the way `open --args` hands it over");
            Assert.That(joined.Beach, Is.EqualTo("crique"), "it works together with -beach");
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "fps", "-smokeOut", "/tmp/o" }).Lie, Is.False, "off by default");
            var lick = SmokeTest.Parse(new[] { "/app", "-smoke", "lick", "-lie", "-smokeOut", "/tmp/o" });
            Assert.That(lick.Mode, Is.EqualTo("lick"), "a stray -lie changes no mode");
            Assert.That(lick.Hold, Is.False);
            Assert.That(SmokeTest.Parse(new[] { "/app", "-smoke", "sky", "-smokeOut", "/tmp/o" }).Lie, Is.False);
        }

        [Test]
        public void SkyChecks_Rules()
        {
            Assert.That(SmokeTest.SkyBeachOk(true, 1.5f, 1.5f, true, true), Is.True);
            Assert.That(SmokeTest.SkyBeachOk(true, 1.54f, 1.5f, true, true), Is.True, "within 0.05");
            Assert.That(SmokeTest.SkyBeachOk(true, 1.56f, 1.5f, true, true), Is.False, "comp off by more than 0.05");
            Assert.That(SmokeTest.SkyBeachOk(false, 0f, 0f, false, false), Is.False, "no longer lying");
            Assert.That(SmokeTest.SkyBeachOk(true, 0f, 0f, true, false), Is.False, "clouds where there should be none");
            Assert.That(SmokeTest.SkyBeachOk(true, 0f, 0f, false, true), Is.False, "no clouds where there should be some");
            Assert.That(SmokeTest.SkyLookOk(5.1f), Is.True);
            Assert.That(SmokeTest.SkyLookOk(4.9f), Is.False, "under 5 degrees");
            Assert.That(SmokeTest.SkyLookOk(-6f), Is.True, "the side's sign is not the check's business");
        }

        [Test]
        public void SkyReport_OneKeyPerLine_FailureNamedBeforeOk()
        {
            var before = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("fr-FR");
                var f = new SmokeTest.SkyFacts();
                f.Add("sit.comp", 0f.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                f.Add("greve.lay", true);
                f.Add("down.worstMs", 18.04f, "F1");
                Assert.That(SmokeTest.SkyReport(f, true), Is.EqualTo("mode=sky\nsit.comp=0.00\ngreve.lay=True\ndown.worstMs=18.0\nok=True"));
                Assert.That(SmokeTest.SkyOk(f), Is.True);
                f.Fail("look");
                f.Fail("later");
                Assert.That(f.Failed, Is.EqualTo("look"), "the first failed step is the one named");
                Assert.That(SmokeTest.SkyOk(f), Is.False);
                var text = SmokeTest.SkyReport(f, false);
                var lines = text.Split('\n');
                Assert.That(lines[lines.Length - 1], Is.EqualTo("ok=False"));
                Assert.That(lines[lines.Length - 2], Is.EqualTo("failed=look"));
                Assert.That(text, Does.Not.EndWith("\n"));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = before; }
        }

        [Test]
        public void FpsLine_CarriesLie()
        {
            Assert.That(SmokeTest.LieField(true), Is.EqualTo(" lie=True"));
            Assert.That(SmokeTest.LieField(false), Is.EqualTo(" lie=False"));
        }

        // ---- postcard mode (plan 24) ----

        static SmokeTest.PostcardFacts GoodPostcard() => new SmokeTest.PostcardFacts
        {
            FileExists = true, Path = "/o/Laisse-le lisse 2026-11-23 09.20.14.png", Width = 1280, Height = 800, ScreenWidth = 1280, ScreenHeight = 800,
            CanvasesRestored = true, Haptics = 1, CaptureMs = 120, Failed = null,
        };

        [Test]
        public void PostcardOk_Rules()
        {
            Assert.That(SmokeTest.PostcardOk(GoodPostcard()), Is.True);
            var f = GoodPostcard(); f.FileExists = false; Assert.That(SmokeTest.PostcardOk(f), Is.False, "no file");
            f = GoodPostcard(); f.Width = 640; Assert.That(SmokeTest.PostcardOk(f), Is.False, "not the screen's width");
            f = GoodPostcard(); f.Height = 799; Assert.That(SmokeTest.PostcardOk(f), Is.False, "not the screen's height");
            f = GoodPostcard(); f.CanvasesRestored = false; Assert.That(SmokeTest.PostcardOk(f), Is.False, "a canvas left changed");
            f = GoodPostcard(); f.Haptics = 0; Assert.That(SmokeTest.PostcardOk(f), Is.False, "no tap");
            f = GoodPostcard(); f.Haptics = 2; Assert.That(SmokeTest.PostcardOk(f), Is.False, "two taps");
            f = GoodPostcard(); f.Failed = "wait"; Assert.That(SmokeTest.PostcardOk(f), Is.False, "a failed step");
            Assert.That(SmokeTest.ReportFileName("postcard", "mode=postcard\nok=True"), Is.EqualTo("postcard.txt"));
            Assert.That(SmokeTest.Parse(new[] { "-smoke", "postcard", "-smokeOut", "/tmp/x" }).Mode, Is.EqualTo("postcard"));
        }

        [Test]
        public void PostcardReport_NamesEveryField()
        {
            var text = SmokeTest.PostcardReport(GoodPostcard(), true);
            foreach (var key in new[] { "ok=True", "path=", "width=1280", "height=800", "screen=1280x800", "canvases.restored=True", "haptics=1", "captureMs=120" })
                StringAssert.Contains(key, text);
            Assert.That(text, Does.StartWith("mode=postcard"));
            StringAssert.Contains("failed=wait", SmokeTest.PostcardReport(new SmokeTest.PostcardFacts { Failed = "wait" }, false));
            Assert.That(SmokeTest.FailureReport("postcard", "x"), Is.EqualTo("mode=postcard\nfailed=x\nok=False"));
        }

        [Test]
        public void PngSize_ReadsTheHeader()
        {
            var bytes = new byte[33];
            bytes[0] = 0x89; bytes[1] = (byte)'P'; bytes[2] = (byte)'N'; bytes[3] = (byte)'G';
            bytes[16] = 0; bytes[17] = 0; bytes[18] = 0x05; bytes[19] = 0x00;   // 1280
            bytes[20] = 0; bytes[21] = 0; bytes[22] = 0x03; bytes[23] = 0x20;   // 800
            Assert.That(SmokeTest.PngSize(bytes), Is.EqualTo((1280, 800)));
            Assert.That(SmokeTest.PngSize(new byte[10]), Is.EqualTo((0, 0)), "too short");
            Assert.That(SmokeTest.PngSize(new byte[33]), Is.EqualTo((0, 0)), "not a PNG");
        }

        [Test]
        public void Ladder_IsALinesModeThatTakesABeach()
        {
            // Plan 26: the ladder's report is key=value lines in ladder.txt, a failure is named the same way, and it is counted on the beach asked for.
            var a = SmokeTest.Parse(new[] { "/app", "-smoke", "ladder", "-beach", "nuit", "-smokeOut", "/tmp/x" });
            Assert.That(a.Mode, Is.EqualTo("ladder")); Assert.That(a.Beach, Is.EqualTo("nuit")); Assert.That(a.OutDir, Is.EqualTo("/tmp/x"));
            Assert.That(SmokeTest.ReportFileName("ladder", "mode=ladder\nok=True"), Is.EqualTo("ladder.txt"));
            Assert.That(SmokeTest.FailureReport("ladder", "camera"), Is.EqualTo("mode=ladder\nfailed=camera\nok=False"));
        }

        [Test]
        public void Ladder_AFailureKeepsTheStepsAlreadyCounted()
        {
            // Review of plan 26: a step that throws wrote "mode=ladder / failed= / ok=False" over ladder.txt and lost the device line and every step counted before it.
            string head = "mode=ladder\ndevice=gpu=x\nstep=all avgFps=31.0\nstep=noSea avgFps=40.0\n";
            Assert.That(SmokeTest.FailureReport("ladder", "exception: boom", head), Is.EqualTo(head + "failed=exception: boom\nok=False"));
            Assert.That(SmokeTest.FailureReport("ladder", "camera", ""), Is.EqualTo("mode=ladder\nfailed=camera\nok=False"), "nothing counted yet: the plain report");
            Assert.That(SmokeTest.FailureReport("ladder", "camera", null), Is.EqualTo("mode=ladder\nfailed=camera\nok=False"));
        }
    
        [Test]
        public void Pad_ReportsLinesAndJudgesTheHints()
        {
            // Plan 26b: the pad smoke's report, and its rule for the hints of a held thing (the controller's own names, in their places).
            var f = new SmokeTest.SkyFacts();
            f.Add("leads", true);
            Assert.That(SmokeTest.PadReport(f), Is.EqualTo("mode=pad\nleads=True\nok=True"));
            f.Fail("over"); f.Fail("held");
            Assert.That(SmokeTest.PadReport(f), Is.EqualTo("mode=pad\nleads=True\nfailed=over\nok=False"), "the first step that failed");
            Assert.That(SmokeTest.ReportFileName("pad", "mode=pad"), Is.EqualTo("pad.txt"));
            var x = PadLabels.Xbox;
            Assert.That(SmokeTest.PadHintsOk("Reposer  A", "X  Garder", x), Is.True);
            Assert.That(SmokeTest.PadHintsOk("Reposer  X", "Y  Garder", x), Is.False, "plan 24's buttons, before plan 26d");
            Assert.That(SmokeTest.PadHintsOk("Reposer  A", "", x), Is.True, "a thing that is not kept has no right hint");
            Assert.That(SmokeTest.PadHintsOk("Reposer  R", "K  Garder", x), Is.False, "the keys' names while a controller leads");
            Assert.That(SmokeTest.PadHintsOk("", "X  Garder", x), Is.False);
        }
    
        [Test]
        public void PadSteerTilt_GoesTowardThePlaceAndLetsGoThere()
        {
            // Plan 26b: the pad smoke drives the pointer with the stick, as a hand does (seating it by a warp let the mouse take the lead back).
            var far = SmokeTest.PadSteerTilt(new UnityEngine.Vector2(100f, 100f), new UnityEngine.Vector2(900f, 100f), 800f);
            Assert.That(far.x, Is.EqualTo(1f).Within(1e-4f)); Assert.That(far.y, Is.EqualTo(0f).Within(1e-4f), "full tilt, straight at it");
            var near = SmokeTest.PadSteerTilt(new UnityEngine.Vector2(100f, 100f), new UnityEngine.Vector2(100f, 109f), 800f);
            Assert.That(near.x, Is.EqualTo(0f).Within(1e-4f)); Assert.That(near.y, Is.GreaterThan(PadMapping.DeadZone), "never inside the dead zone"); Assert.That(near.y, Is.LessThan(0.5f));
            Assert.That(SmokeTest.PadSteerTilt(new UnityEngine.Vector2(100f, 100f), new UnityEngine.Vector2(101f, 100f), 800f), Is.EqualTo(UnityEngine.Vector2.zero), "there");
            Assert.That(SmokeTest.PadSteerTilt(UnityEngine.Vector2.zero, UnityEngine.Vector2.one * 50f, 0f), Is.EqualTo(UnityEngine.Vector2.zero), "no screen: nothing");
        }
    
        [Test]
        public void PadThrowVelocity_ATapIsAWeakThrow_AFullHoldTheHardest_OutwardFromTheHand()
        {
            // Plan 26d: a controller throws with a button; its hold is the strength, the left stick or the holding hand the side.
            var flick = new FlickLogic();
            var tap = BeachSession.PadThrowVelocity(0f, 0f, false, flick.MinSpeedPx, flick.FullSpeedPx);
            Assert.That(tap.x, Is.GreaterThan(flick.MinSpeedPx), "a tap still throws"); Assert.That(tap.y, Is.EqualTo(0f));
            Assert.That(FlickLogic.Strength01(tap.magnitude, flick.MinSpeedPx, flick.FullSpeedPx), Is.LessThan(0.15f), "weakly");
            var full = BeachSession.PadThrowVelocity(1f, 0f, false, flick.MinSpeedPx, flick.FullSpeedPx);
            Assert.That(full.x, Is.EqualTo(flick.FullSpeedPx).Within(0.5f));
            Assert.That(BeachSession.PadThrowVelocity(3f, 0f, false, flick.MinSpeedPx, flick.FullSpeedPx).x, Is.EqualTo(flick.FullSpeedPx).Within(0.5f), "no harder than the hardest");
            Assert.That(BeachSession.PadThrowVelocity(0.5f, 0f, true, flick.MinSpeedPx, flick.FullSpeedPx).x, Is.LessThan(0f), "a left hand throws to the left");
            Assert.That(BeachSession.PadThrowVelocity(0.5f, -1f, false, flick.MinSpeedPx, flick.FullSpeedPx).x, Is.LessThan(0f), "the stick's side wins over the hand's");
            Assert.That(BeachSession.PadThrowVelocity(0.5f, 1f, true, flick.MinSpeedPx, flick.FullSpeedPx).x, Is.GreaterThan(0f));
        }
    }
}
