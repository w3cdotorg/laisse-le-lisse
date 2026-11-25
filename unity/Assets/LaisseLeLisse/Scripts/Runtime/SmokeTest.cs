using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using SatchelFile = LaisseLeLisse.Satchel;   // the session's Satchel member is the controller

namespace LaisseLeLisse
{
    /// <summary>
    /// Build smoke test, driven by the command line: <c>-smoke lick|polish|cursor|beach2|satchel|waves|shell|wrack|drift|sound|throw|evening|night|reveal|glass|cairn|lives|postcard|sky|ladder|pad|fps [-noWaves] [-hold] [-topple] [-thing &lt;pebble|ring|hole|glass&gt;] [-filmHalf] [-beach &lt;greve|crique|grande|nuit&gt;] [-eveningAt &lt;minutes&gt;] [-eveningScale &lt;x&gt;] [-nightScale &lt;x&gt;] -smokeOut &lt;dir&gt;</c>.
    /// "sound" listens: it writes sound.txt (one key=value per line, ending in ok=) with the bed's level over two cycles of the sea, the peak of everything
    /// at once, and whether the waves follow a beach switch (plan 17).
    /// "throw" skims stones (plan 18): a polished pebble thrown hard, a second weakly, then a kept one taken out of the bag; it writes throw.txt
    /// (one key=value per line, ending in ok=): the skips, rings and ticks of the first throw, the eye's trip out to sea, the longest frame, and what
    /// the save file says of the kept pebble. It runs on its own save in the out folder, deleted at the start. Needs a build with sound.
    /// "evening" (plan 19) visits eight minutes of the grève's evening (-10 to +38 from sunset), saving a capture and the light's numbers at each, then
    /// a forced green flash and la crique's own light; it writes evening.txt (one key=value per line, ending in ok=) and takes about a minute and a half.
    /// "night" (plan 20) goes to la mer de lait and reads its light (exposure, the star dome, the Milky Way's cube, fill, far focus), counts the film's glowing texels over a
    /// run-up of the sea and again once it has gone down, licks the nearest pebble (sparks), throws it (blue rings), then goes back to la greve and checks that nothing of the night stayed;
    /// it writes night.txt (one key=value per line, ending in ok=) and saves night-surge.png, night-lick.png and night.png.
    /// "reveal" (plan 21) re-shows the nearest pebble as the first stone of the launch beach that hides a quartz ring, garnets, a fossil and a hole, picks it, polishes it to 0.6 and 0.99
    /// (a capture <c>reveal-&lt;kind&gt;-0|1|2.png</c> at rest and at each step), reads how much of what is hidden the layer mask shows, puts it back (the ring is kept instead, in the smoke's own save, and read again in the bag);
    /// it writes reveal.txt (one key=value per line, ending in ok=) and takes about a minute and a half.
    /// "glass" (plan 21) re-shows the nearest thing as the first shard of each of the four colours, picks it, captures it dry and licked (<c>glass-&lt;colour&gt;-dry|wet.png</c>), puts it back, then throws one shard;
    /// it writes glass.txt (one key=value per line, ending in ok=), with the template and its translucency, and takes about a minute.
    /// "cairn" (plan 22) raises a cairn, checks that it stands, seats its top stone back on the one under it, sets it down off the edge so that it falls, then lifts the bottom stone so that the rest comes down;
    /// it writes cairn.txt (one key=value per line, ending in ok=) with the stones, the checks, the knocks and the worst frame, and saves cairn-standing|seated|fell|down.png. Every wait is bounded; the first step that fails is named in failed=.
    /// "lives" (plan 23) goes to la crique, lifts the nearest stone off the sand with the hop chance forced (sandhoppers up at 0.25 s, buried by 5 s), makes the first coiled shell the crab's (none: hermit=none),
    /// holds it for 12 s without a rub (pulled in at the pick, out by 12 s), presses K (it must not be kept), sets it down and lets it walk for 30 s; then goes to la grande plage, counts the flock, checks that no grounded bird
    /// is wetter than the front, scares it, shows the sail in mid-crossing and takes the worst frame of the last 5 s;
    /// it writes lives.txt (one key=value per line, ending in ok=) and saves lives-hop|hermit-hand|hermit-walk|flock|sail.png. Every wait is bounded; the first step that fails is named in failed=.
    /// "postcard" (plan 24) waits for a beach, presses P through the session with the postcard's folder set to the out folder, waits for the file, reads its size from the PNG's header and checks that every
    /// canvas is enabled as before and that one haptic was asked; it writes postcard.txt (one key=value per line, ending in ok=: path, width, height, screen, canvases.restored, haptics, captureMs) and leaves the PNG there.
    /// "sky" (plan 25) reads the rest pose on la greve, lies down (a capture mid-move), reads the eye lying (pitch, exposure compensation, far focus, clouds, the listener's filter, the cursor), turns the gaze 300 px,
    /// then visits la crique, la grande plage and la mer de lait WITHOUT sitting up (each: still lying, pitch, compensation, clouds, a capture), waits for a gull on la grande plage and a shooting star on la mer de lait,
    /// sits up and checks that everything is back (the pose to the bit, compensation 0, la mer de lait's far focus, the filter off, no clouds, the picker enabled);
    /// it writes sky.txt (one key=value per line, ending in ok=) and saves sky-0-down|1-greve|2-look|3-crique|4-grandeplage|5-merdelait|6-sat.png; about 90 s. Every wait is bounded; the first step that fails is named in failed=.
    /// "pad" (plan 26b) plays a few seconds with a controller it makes itself: its stick takes the pointer (the ring shows, the arrow hides), the pointer goes over a thing (the ring tightens),
    /// A picks it (the hints name the controller's buttons), A puts it back, A takes it again and Y, held then let go, throws it (plan 26d), Start opens the menu (a selection, no ring), which must still be open ten seconds later; the d-pad and the stick
    /// take the selection down to "Controls" (no beach changes), A shows the list, B goes back, B closes (the bag stays shut),
    /// and a mouse move takes the pointer and the words back. It writes pad.txt (one key=value per line, ending in ok=; the first lines say what real controller the player sees, if any)
    /// and saves pad-0-rest|1-over|2-held|3-menu|3b-controls|4-list.png; about 55 s. Every wait is bounded; the first step that fails is named in failed=.
    /// "ladder" (plan 26, the handheld trial) weighs what may cost: after the opening it counts <see cref="TrialLadder.CountSeconds"/> of frames for each of <see cref="TrialLadder.Steps"/>
    /// (everything on, then one thing off at a time through the camera's frame settings, then all of them off, then half the lines), and writes ladder.txt: the device as the player sees it,
    /// the display, one line per step, the verdict (the single switch that saves most) and ok=. The file is rewritten after every step (partial=True until the last), so a player that dies
    /// on a step leaves the steps before it. It takes -beach like fps; about a minute and three quarters; saves smoke-ladder.png before the first step.
    /// "fps" records ten seconds of frame times after the opening and reports FrameStats; -noWaves turns the shore decals off first; -eveningAt moves the evening's
    /// clock to a minute before the count and -eveningScale sets its speed (120 makes a write on every frame at 60 fps; the cost of one write is the difference with -eveningScale 0, where the clock stands still).
    /// -nightScale sets the night's clock speed the same way (plan 25b: 120 makes a write of the cube's rotation on every frame at 60 fps; the dome turns every frame at any scale); the line ends with nightScale= and nightEnd= (the clock's minutes at the end).
    /// -hold -thing (pebble, ring, hole or glass; pebble by default) re-shows the held thing as a stone with a quartz ring, a pierced stone or a shard of glass before the count; the line gains thing=.
    /// -topple raises a cairn before the count (no cairn: the line says topple=none) and, one second into it, drops every stone but the bottom one with a push of 0.03 N s along +x; the line gains topple=True falling=&lt;the most stones falling at once&gt;.
    /// -lie lies the eye down (waiting for Lying, bounded) before the count; the line says lie=True, or lie=False when it could not (it works together with -beach).
    /// -beach (greve, crique, grande or nuit) takes the count on that beach, after the switch and its tide; an unknown name reports failed=beach without counting.
    /// Picks the pebble nearest the middle of the layout, runs the gesture, writes a screenshot and
    /// a one-line report in the output directory, then quits. Lets a build be checked without a
    /// hand on the mouse (2026-11-05: the lick left no visible trace in a build, fine in the Editor).
    /// </summary>
    public sealed class SmokeTest : MonoBehaviour
    {
        public readonly struct Args
        {
            public readonly string Mode, OutDir;
            public readonly bool NoWaves, NoSwell, NoFilm;   // NoSwell / NoFilm: fps diagnostics for the swash sheet (plan 8)
            /// <summary>fps only: a pebble is picked and polished while the frames are counted (plan 17b: the idle beach held 60 fps, the stutter was in the hand).</summary>
            public readonly bool Hold;
            /// <summary>fps only: the swash sheet refreshes half its columns per frame (stride 2, 30 Hz a column), to weigh the whole sheet it ships with.</summary>
            public readonly bool FilmHalf;
            /// <summary>fps only: the evening clock's minutes before the count (may be negative); NaN leaves the clock alone.</summary>
            public readonly float EveningAt;
            /// <summary>fps only: the evening clock's scale during the count (1 is real time).</summary>
            public readonly float EveningScale;
            /// <summary>fps only: the night's clock scale during the count (1 is real time; plan 25b).</summary>
            public readonly float NightScale;
            /// <summary>fps only: the beach the count is taken on, as typed (a key of <see cref="TryBeachKey"/>); empty leaves the run on la greve.</summary>
            public readonly string Beach;
            /// <summary>fps -hold only: what the held thing is re-shown as (plan 21): pebble, ring, hole or glass, as typed (<see cref="TryThing"/>); empty is a pebble.</summary>
            public readonly string Thing;
            /// <summary>fps only: a cairn is raised before the count and toppled one second into it (plan 22).</summary>
            public readonly bool Topple;
            /// <summary>fps only: the eye lies down before the count (plan 25).</summary>
            public readonly bool Lie;
            public Args(string mode, string outDir, bool noWaves = false, bool noSwell = false, bool noFilm = false, bool hold = false, bool filmHalf = false, float eveningAt = float.NaN, float eveningScale = 1f, string beach = "", string thing = "", bool topple = false, bool lie = false, float nightScale = 1f)
            { NightScale = nightScale; Lie = lie; Topple = topple; Thing = thing ?? ""; Mode = mode ?? ""; OutDir = outDir ?? ""; NoWaves = noWaves; NoSwell = noSwell; NoFilm = noFilm; Hold = hold; FilmHalf = filmHalf; EveningAt = eveningAt; EveningScale = eveningScale; Beach = beach ?? ""; }
        }

        public BeachSession Session;

        /// <summary>
        /// Whether a smoke run may start: a mode, an out folder (the session's save is redirected into it) and a session. Without
        /// the out folder a run would play its scenario on the player's own save (review of plan 13).
        /// </summary>
        public static bool ShouldRun(Args a, bool hasSession) => a.Mode != "" && a.OutDir != "" && hasSession;

        /// <summary>
        /// A smoke run writes and deletes in its out folder (its own save, reports, captures): never in the player's save folder.
        /// False when <paramref name="outDir"/>, as a full path, equals, lies inside or contains <paramref name="persistentDataPath"/>
        /// (compared without regard to case: a Mac disk usually has none). An empty out folder or an unknown save folder is not this check's business.
        /// </summary>
        public static bool OutDirAllowed(string outDir, string persistentDataPath)
        {
            if (string.IsNullOrEmpty(outDir) || string.IsNullOrEmpty(persistentDataPath)) return true;
            string sep = Path.DirectorySeparatorChar.ToString();
            string dir = Path.GetFullPath(outDir).TrimEnd(Path.DirectorySeparatorChar) + sep;
            string save = Path.GetFullPath(persistentDataPath).TrimEnd(Path.DirectorySeparatorChar) + sep;
            var c = System.StringComparison.OrdinalIgnoreCase;
            return !(dir.StartsWith(save, c) || save.StartsWith(dir, c));
        }

        /// <summary>True when <paramref name="savePath"/> lies inside <paramref name="outDir"/> (both resolved: no sibling sharing a prefix, no climbing out).</summary>
        public static bool SavesInside(string savePath, string outDir)
        {
            if (string.IsNullOrEmpty(savePath) || string.IsNullOrEmpty(outDir)) return false;
            string dir = Path.GetFullPath(outDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(savePath).StartsWith(dir, System.StringComparison.Ordinal);
        }

        public static Args Parse(string[] args)
        {
            string mode = "", outDir = ""; bool noWaves = false, noSwell = false, noFilm = false, hold = false, filmHalf = false;
            float eveningAt = float.NaN, eveningScale = 1f, nightScale = 1f; string beach = "", thing = ""; bool topple = false, lie = false;
            if (args == null) return new Args(mode, outDir);
            // `open --args` may hand "fps -noWaves -smokeOut dir" over as one argument: split what follows -smoke, so that flags and the out folder are read wherever they ride.
            var flat = new System.Collections.Generic.List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                flat.Add(args[i]);
                if (args[i] == "-smoke" && i + 1 < args.Length) flat.AddRange(args[++i].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
            }
            for (int i = 0; i < flat.Count; i++)
            {
                if (flat[i] == "-smoke" && i + 1 < flat.Count) mode = flat[++i];
                else if (flat[i] == "-smokeOut" && i + 1 < flat.Count) outDir = flat[++i];
                else if (flat[i] == "-noWaves") noWaves = true;
                else if (flat[i] == "-noSwell") noSwell = true;
                else if (flat[i] == "-noFilm") noFilm = true;
                else if (flat[i] == "-hold") hold = true;
                else if (flat[i] == "-filmHalf") filmHalf = true;
                else if (flat[i] == "-topple") topple = true;
                else if (flat[i] == "-lie") lie = true;
                else if (flat[i] == "-eveningAt" && i + 1 < flat.Count) { if (TryFloat(flat[++i], out var at)) eveningAt = at; }   // the value is taken whatever it looks like: "-3.5" is not a flag
                else if (flat[i] == "-beach" && i + 1 < flat.Count) beach = flat[++i];
                else if (flat[i] == "-thing" && i + 1 < flat.Count) thing = flat[++i];
                else if (flat[i] == "-eveningScale" && i + 1 < flat.Count) { if (TryFloat(flat[++i], out var sc)) eveningScale = sc; }
                else if (flat[i] == "-nightScale" && i + 1 < flat.Count) { if (TryFloat(flat[++i], out var ns)) nightScale = ns; }
            }
            return new Args(mode, outDir, noWaves, noSwell, noFilm, hold, filmHalf, eveningAt, eveningScale, beach, thing, topple, lie, nightScale);
        }

        static bool TryFloat(string text, out float value)
            => float.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) && !float.IsInfinity(value) && !float.IsNaN(value);

        void Awake()
        {
            var a = Parse(LaunchArgs.All);
            if (a.Mode != "" && !ShouldRun(a, Session != null))
            {
                Debug.LogError("[Smoke] -smoke " + a.Mode + " needs -smokeOut <dir> (and a session): refused, the app runs as a normal launch and no save is touched.");
                return;
            }
            if (a.Mode != "" && !OutDirAllowed(a.OutDir, Application.persistentDataPath))
            {
                Debug.LogError("[Smoke] -smoke " + a.Mode + ": -smokeOut " + a.OutDir + " is, holds or lies inside the player's save folder: refused, the app runs as a normal launch and no save is touched.");
                return;
            }
            if (ShouldRun(a, Session != null)) RedirectSave(a);
        }

        /// <summary>The run's own save: in the out folder, never the player's (review of plan 4b).</summary>
        void RedirectSave(Args a)
        {
            Session.SatchelPath = Path.Combine(a.OutDir, "satchel.json");   // a smoke run never touches the player's collection (review of plan 4b)
            if (a.Mode == "throw" || a.Mode == "reveal") DeleteStaleSave(Session.SatchelPath);   // the kept pebble must be the only record of this run
            if (a.Mode == "satchel") WriteSatchelSeed(Session.SatchelPath);   // Awake runs before every Start: the session's own Start loads this file
        }

        void Start()
        {
            var a = Parse(LaunchArgs.All);
            if (!ShouldRun(a, Session != null) || !OutDirAllowed(a.OutDir, Application.persistentDataPath)) return;   // Awake said why, once
            BeginRun(a);
        }

        /// <summary>
        /// The start <see cref="Start"/> makes, with the arguments given instead of the command line's: the Editor's play mode (an eval calls it) has no smoke
        /// arguments of its own. The same refusals as a launch (an out folder, a session, a folder that is not the player's save), and the same redirection
        /// of the session's save into the out folder, here after the session loaded its own: what the run keeps goes to the out folder, never to the file it loaded.
        /// </summary>
        public void Begin(Args a)
        {
            if (!ShouldRun(a, Session != null) || !OutDirAllowed(a.OutDir, Application.persistentDataPath)) { Debug.LogError("[Smoke] Begin refused: needs a mode, -smokeOut outside the player's save folder, and a session."); return; }
            RedirectSave(a);
            BeginRun(a);
        }

        void BeginRun(Args a)
        {
            Application.runInBackground = true;   // the player pauses when its window is not in front; a smoke run launched from a script must not (2026-11-05: it hung ten minutes behind other windows)
            ladderHead = "";
            StartCoroutine(GuardedSteps(Run(a), why => { PadCleanup(); Report(a, FailureReport(a.Mode, why, ladderHead)); Application.Quit(); }));   // a throwing step must still report and quit, never hang the app
        }

        IEnumerator Run(Args a)
        {
            yield return new WaitForSeconds(3f);
            bool laid = false;
            yield return Until(() => Session.Layout == null || Session.Layout.Ready, 20f, r => laid = r);   // plan 14: the tide bakes off-thread; no scenario starts before it has landed
            if (!laid) { Report(a, FailureReport(a.Mode, "layout")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
            if (a.Mode == "fps")
            {
                if (a.Beach != "")
                {
                    // plan 20: the count is taken on the beach asked for; before the flags below act on the dresser and before the evening clock is set (a switch would undo them)
                    bool beachReached = TryBeachKey(a.Beach, out var fpsBeach);
                    if (beachReached && fpsBeach != Beach.GreveDuSoir)
                    {
                        bool opened = false;
                        yield return Until(() => Session.Opening.Done, 20f, r => opened = r);
                        beachReached = false;
                        if (opened) yield return SwitchBeach(fpsBeach, r => beachReached = r);
                    }
                    if (!beachReached) { Report(a, FailureReport(a.Mode, "beach")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
                }
                bool noWaves = a.NoWaves;
                if (noWaves && Session.Dresser != null && Session.Dresser.Water != null)
                {
                    Session.Dresser.Water.deformation = false; Session.Dresser.Water.foam = false;
                    if (Session.Dresser.Shore != null) Session.Dresser.Shore.gameObject.SetActive(false);
                }
                var updater = Session.Dresser != null ? Session.Dresser.Wetness : null;
                if (updater != null && a.NoSwell) updater.DisableSwell();
                if (updater != null && a.FilmHalf && updater.Film != null) updater.Film.Stride = 2;
                if (updater != null && a.NoFilm && updater.Film != null) { updater.Film.GetComponent<Renderer>().enabled = false; updater.Film = null; }
                float waited = 0f;
                while (!Session.Opening.Done && waited < 20f) { waited += Time.deltaTime; yield return null; }
                yield return new WaitForSeconds(2f);
                var evening = Session.Dresser != null ? Session.Dresser.Evening : null;
                if (evening != null)
                {
                    if (!float.IsNaN(a.EveningAt)) evening.Nudge(a.EveningAt - evening.Minutes);
                    evening.Scale = a.EveningScale;
                }
                var nightClock = Session.Dresser != null ? Session.Dresser.Night : null;
                if (nightClock != null) nightClock.Scale = a.NightScale;
                System.Collections.Generic.List<FoundView> toppled = null;
                if (a.Topple)
                {
                    // plan 22: a cairn stands before the count (raised before any pick: a hand that holds refuses it); one second into the count it is toppled
                    string cairnFailure = null;
                    yield return EnsureCairn(30f, f => cairnFailure = f);
                    if (cairnFailure == null)
                    {
                        toppled = new System.Collections.Generic.List<FoundView>(Session.Layout.CairnStones);
                        yield return new WaitForSeconds(1f);
                    }
                }
                int toppleFalling = 0; bool toppleDropped = false;
                FoundView held = null;
                if (a.Hold)
                {
                    var lay = Session.Layout;
                    string thing = ThingKey(a.Thing);
                    if (!TryThing(a.Thing, out _)) { Report(a, FailureReport(a.Mode, "thing")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
                    var holdCentre = lay != null ? new Vector3(0f, 0f, (lay.MinZ + lay.MaxZ) * 0.5f) : Vector3.zero;
                    held = lay != null ? (thing == "glass" ? NearestReady(lay.Pebbles, holdCentre) : NearestReady(lay.Pebbles, holdCentre, FoundKind.Pebble)) : null;   // a shard may take the place of any thing; a ring or a hole of a stone
                    if (held != null && thing != "pebble")
                    {
                        // plan 21: the held thing is a stone with a quartz ring, a pierced stone or a shard (the first key that draws it on this beach), not the tide's own
                        FoundKey? thingKey = null;
                        yield return KeyForThing(thing, Session.Switch.Current, k => thingKey = k);
                        bool shown = false;
                        if (thingKey.HasValue) yield return ReShow(held, thingKey.Value, r => shown = r);
                        if (!shown) { Report(a, FailureReport(a.Mode, "thing-key")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
                    }
                    if (held != null) Session.Pick(held);
                    if (held == null || !PickTaken(Session.Held?.View, held)) { Report(a, PickRefusedReport(a.Mode)); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
                    for (int i = 0; i < 300 && (i < 60 || held.PendingTask != null); i++) yield return null;   // the pick's sharper textures land before the count starts
                    yield return new WaitForSeconds(1f);
                }
                bool lying = false;
                if (a.Lie)
                {
                    // plan 25: the count is taken by an eye lying on the sand; after the hold (a hand that holds refuses to lie: lie=False says so) and before the first frame is counted
                    if (Session.LieDown()) yield return Until(() => Session.Lie.Logic.Current == LieLogic.Phase.Lying, LieWaitSeconds, r => lying = r);
                    if (lying) yield return new WaitForSeconds(0.5f);
                }
                var times = new System.Collections.Generic.List<float>();
                var cpu = new System.Collections.Generic.List<float>();
                var timing = new FrameTiming[1];
                float t = 0f;
                while (t < 10f)
                {
                    yield return null;
                    if (held != null) held.State.Polish(Time.deltaTime * 0.3f);   // a slow, steady polish: the layer mask is rewritten on every frame, as under the thumb
                    times.Add(Time.unscaledDeltaTime * 1000f); t += Time.unscaledDeltaTime;
                    if (toppled != null)
                    {
                        if (!toppleDropped && t >= 1f)
                        {
                            toppleDropped = true;
                            for (int i = 1; i < toppled.Count; i++) { Session.Stacks.Forget(toppled[i]); Session.Stack.Drop(toppled[i], new Vector3(0.03f, 0f, 0f)); }   // every stone but the bottom one, pushed along +x (N s)
                        }
                        toppleFalling = Mathf.Max(toppleFalling, Session.Stack.Falling);
                    }
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0) cpu.Add((float)timing[0].cpuMainThreadFrameTime);
                }
                var sum = FrameStats.Summarize(times);
                sum.AvgCpuMs = FrameStats.Mean(cpu);
                Report(a, FpsLine(sum, !noWaves, DisplayState() + " swell=" + !a.NoSwell + " film=" + !a.NoFilm + " hold=" + a.Hold + " thing=" + (a.Hold ? ThingKey(a.Thing) : "none") + " beach=" + FpsBeachKey(a.Beach) + " filmHalf=" + a.FilmHalf + LieField(lying) + (held != null ? " smooth=" + held.State.Smoothness.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : "")
                    + EveningFpsFields(a.EveningAt, a.EveningScale, evening != null ? evening.Minutes : float.NaN) + StpFields()
                    + (a.Topple ? (toppled != null ? " topple=True falling=" + toppleFalling : " topple=none") : "")
                    + NightFpsFields(a.NightScale, nightClock != null ? nightClock.Minutes : float.NaN)));
                if (a.OutDir != "") ScreenCapture.CaptureScreenshot(Path.Combine(a.OutDir, "smoke-fps.png"));   // the last frame, to compare sharpness (plan 19)
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "ladder")
            {
                // plan 26: one launch says what costs. Every step is counted by the clock, not by frames, so a slow machine takes the same minute and three quarters.
                if (a.Beach != "")
                {
                    bool beachReached = TryBeachKey(a.Beach, out var ladderBeach);
                    if (beachReached && ladderBeach != Beach.GreveDuSoir)
                    {
                        bool openedFirst = false;
                        yield return Until(() => Session.Opening.Done, 20f, r => openedFirst = r);
                        beachReached = false;
                        if (openedFirst) yield return SwitchBeach(ladderBeach, r => beachReached = r);
                    }
                    if (!beachReached) { Report(a, FailureReport(a.Mode, "beach")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
                }
                bool ladderOpened = false;
                yield return Until(() => Session.Opening.Done, 20f, r => ladderOpened = r);
                if (!ladderOpened) { Report(a, FailureReport(a.Mode, "opening")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }   // frames of the opening would be counted as the first steps
                yield return new WaitForSecondsRealtime(2f);
                var eye = Camera.main;
                var eyeData = eye != null ? eye.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>() : null;
                if (eyeData == null) { Report(a, FailureReport(a.Mode, "camera")); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
                var overlay = DiagOverlay.Instance;   // with -diag the overlay owns the switches: the ladder uses the same ones, so what it shows is what is counted
                var switches = overlay != null && overlay.Switches != null ? overlay.Switches : new TrialSwitches(eyeData);
                if (overlay != null) overlay.Locked = true;   // a key or a stick click during a counted step would flip a switch under that step's name
                var head = new System.Text.StringBuilder();
                head.Append("mode=ladder\ndevice=").Append(DiagText.Device()).Append("\ndisplay=").Append(DisplayState()).Append("\nbeach=").Append(FpsBeachKey(a.Beach)).Append('\n');
                ladderHead = head.ToString();
                if (a.OutDir != "") ScreenCapture.CaptureScreenshot(Path.Combine(a.OutDir, "smoke-ladder.png"));
                yield return null;
                int width0 = Screen.width, height0 = Screen.height; var mode0 = Screen.fullScreenMode;
                var steps = TrialLadder.Steps;
                var names = new System.Collections.Generic.List<string>();
                var frameMs = new System.Collections.Generic.List<float>();
                var ladderTimes = new System.Collections.Generic.List<float>();
                var ladderCpu = new System.Collections.Generic.List<float>();
                var ladderTiming = new FrameTiming[1];
                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    switches.Clear();
                    if (step.Off != null) for (int k = 0; k < step.Off.Length; k++) switches.Set(step.Off[k], true);
                    bool resized = step.LinesScale != 1f;
                    if (resized) Screen.SetResolution(Mathf.Max(2, Mathf.RoundToInt(width0 * step.LinesScale / 2f) * 2), Mathf.Max(2, Mathf.RoundToInt(height0 * step.LinesScale / 2f) * 2), mode0);
                    yield return new WaitForSecondsRealtime(TrialLadder.SettleSeconds);
                    ladderTimes.Clear(); ladderCpu.Clear();
                    float counted = 0f;
                    while (counted < TrialLadder.CountSeconds)
                    {
                        yield return null;
                        ladderTimes.Add(Time.unscaledDeltaTime * 1000f); counted += Time.unscaledDeltaTime;
                        FrameTimingManager.CaptureFrameTimings();
                        if (FrameTimingManager.GetLatestTimings(1, ladderTiming) > 0) ladderCpu.Add((float)ladderTiming[0].cpuMainThreadFrameTime);
                    }
                    var stepSum = FrameStats.Summarize(ladderTimes);
                    stepSum.AvgCpuMs = FrameStats.Mean(ladderCpu);
                    head.Append(TrialLadder.Line(step, stepSum, Screen.width, Screen.height)).Append('\n');
                    names.Add(step.Name); frameMs.Add(stepSum.AverageFps > 0f ? 1000f / stepSum.AverageFps : 0f);
                    ladderHead = head.ToString();
                    if (resized) { Screen.SetResolution(width0, height0, mode0); yield return null; }
                    if (i < steps.Count - 1) Report(a, head + "partial=True\nfailed=unfinished-after-" + step.Name + "\nok=False");   // a player that dies on the next step leaves this much
                }
                switches.Clear();
                if (overlay != null) overlay.Locked = false;
                Report(a, head + TrialLadder.Verdict(names, frameMs) + "\nok=True");
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "waves")
            {
                yield return new WaitForSeconds(5f);
                var shore = Session.Dresser != null ? Session.Dresser.Shore : null;
                var block = Session.Dresser != null ? Session.Dresser.ShoreBlock : null;
                Report(a, "mode=waves shader=" + (shore != null && shore.material != null ? shore.material.shader.name : "none") + " update=" + (shore != null ? shore.updateMode.ToString() : "none")
                    + " amp=" + (shore != null ? shore.amplitude.ToString("F2") : "-") + " waveLength01=" + (block != null ? block.GetFloat("_Wave_Length").ToString("F3") : "-")
                    + " deformation=" + (Session.Dresser != null && Session.Dresser.Water != null && Session.Dresser.Water.deformation));
                if (a.OutDir != "") ScreenCapture.CaptureScreenshot(Path.Combine(a.OutDir, "smoke-waves.png"));
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "satchel")
            {
                if (!SavesInside(Session.SatchelPath, a.OutDir))   // belt and braces: the scenario releases and tips, it must never do so on a save it did not seed
                {
                    Report(a, "mode=satchel ok=False failed=not-redirected");
                    yield return new WaitForSeconds(0.5f);
                    Application.Quit();
                    yield break;
                }
                yield return RunSatchel(a);
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "sound")
            {
                yield return RunSound(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "throw")
            {
                yield return RunThrow(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "evening")
            {
                yield return RunEvening(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "night")
            {
                yield return RunNight(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "reveal")
            {
                yield return RunReveal(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "glass")
            {
                yield return RunGlass(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "cairn")
            {
                yield return RunCairn(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "lives")
            {
                yield return RunLives(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "postcard")
            {
                yield return RunPostcard(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "pad")
            {
                yield return RunPad(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "sky")
            {
                yield return RunSky(a);
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "beach2")
            {
                float waited = 0f;
                while (!Session.Opening.Done && waited < 20f) { waited += Time.deltaTime; yield return null; }
                bool ok = Session.RequestBeach(Beach.CriqueAuMole, true);   // bypasses the session's gates on purpose: nothing is held in a smoke run; stages the tide as a key press does
                yield return new WaitForSeconds(5f);
                Report(a, "mode=beach2 requested=" + ok + " beach=" + Session.Switch.Current + " phase=" + Session.Switch.CurrentPhase + DressMsField(Session.LastDressSeconds));
                if (a.OutDir != "") ScreenCapture.CaptureScreenshot(Path.Combine(a.OutDir, "smoke-beach2.png"));
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "wrack")
            {
                float opened = 0f;
                while (!Session.Opening.Done && opened < 20f) { opened += Time.deltaTime; yield return null; }
                var wrack = Session.Wrack;
                var wrackRenderer = wrack != null ? wrack.GetComponent<MeshRenderer>() : null;
                var wrackMaterial = wrackRenderer != null ? wrackRenderer.sharedMaterial : null;   // never .material: it would clone
                int fronds = 0;
                if (wrack != null) foreach (var piece in wrack.Pieces) if (piece.Kind == WrackKind.Frond) fronds++;
                string keywords = wrackMaterial != null ? string.Join(",", wrackMaterial.shaderKeywords) : "";
                // One more build of the same beach and seed on a scratch line (the scene's strand and the capture stay as they are), timed.
                int buildMs = 0;
                {
                    var scratch = new GameObject("WrackTiming").AddComponent<WrackLine>();
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    scratch.Build(Session.Switch.Current, Session.Layout != null ? Session.Layout.LaunchSeed : 0, null);
                    watch.Stop();
                    buildMs = (int)watch.ElapsedMilliseconds;
                    Object.Destroy(scratch.gameObject);
                }
                Report(a, WrackReport(wrack != null ? wrack.Pieces.Count : 0, fronds, wrack != null ? wrack.TriangleCount : 0, keywords, buildMs, wrack != null && wrack.Drift != null ? wrack.Drift.Count : 0));
                Capture(a, "smoke-wrack.png");
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            var layout = Session.Layout;
            var centre = new Vector3(0f, 0f, layout != null ? (layout.MinZ + layout.MaxZ) * 0.5f : 0.9f);
            FoundView best;
            if (a.Mode == "shell")
            {
                best = null;
                yield return FindShell(layout, centre, v => best = v);
                if (best == null) { Report(a, "mode=shell ok=False failed=no-shell"); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
            }
            else if (a.Mode == "drift")
            {
                best = null;
                string why = "no-drift";
                yield return FindDrift(layout, centre, (v, failure) => { best = v; if (failure != null) why = failure; });
                if (best == null) { Report(a, "mode=drift ok=False failed=" + why); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
            }
            else best = layout != null ? NearestReady(layout.Pebbles, centre, FoundKind.Pebble) : null;   // lick, polish, cursor: a stone, as in plan 14 (the tide now holds shells too)
            if (best == null) { Report(a, "no pebble"); Application.Quit(); yield break; }
            if (a.Mode == "cursor")
            {
                // Plan 9: the cursor goes back where the pebble was clicked when the lock ends, not to the window centre.
                var mouse = UnityEngine.InputSystem.Mouse.current;
                var start = new Vector2(Screen.width * 0.3f, Screen.height * 0.3f);
                if (mouse != null) mouse.WarpCursorPosition(start);
                yield return new WaitForSeconds(0.5f);
                var before = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
                Session.Pick(best);
                yield return new WaitForSeconds(2f);
                var locked = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
                Session.PutBack();
                yield return new WaitForSeconds(2f);
                var after = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
                Report(a, "mode=cursor before=" + before.ToString("F0") + " locked=" + locked.ToString("F0") + " after=" + after.ToString("F0")
                    + " back=" + ((after - before).magnitude < 3f) + " centre=" + new Vector2(Screen.width * 0.5f, Screen.height * 0.5f).ToString("F0"));
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
                yield break;
            }
            Session.Pick(best);
            if (!PickTaken(Session.Held?.View, best)) { Report(a, PickRefusedReport(a.Mode)); yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }   // the pick was refused: nothing below would measure the stone
            var frames = new System.Collections.Generic.List<float>(60);   // the pick sharpens its textures in the background: the frames after it must not hitch
            // 60 frames at least, 300 at most, and on until the sharper textures have landed: at a high frame rate the landing falls after frame 60
            for (int i = 0; i < 300 && (i < 60 || best.PendingTask != null); i++) { yield return null; frames.Add(Time.unscaledDeltaTime); }
            yield return new WaitForSeconds(1f);
            if (a.Mode == "lick") Session.Lick();
            else if (a.Mode == "polish") { best.State.Polish(60f); }
            else if (a.Mode == "shell" || a.Mode == "drift") { best.State.Polish(60f); Session.Lick(); }   // plan 15: polished right through, then licked
            // The wait of the lick (2 s for a shell or a feather, 3 s for a stone), frame by frame: the longest of them is the lick's cost (plan 27).
            float lickWorst = 0f;
            for (float waited = 0f, wait = a.Mode == "shell" || a.Mode == "drift" ? 2f : 3f; waited < wait; waited += Time.deltaTime)
            {
                yield return null;
                lickWorst = Mathf.Max(lickWorst, Time.unscaledDeltaTime);
                if (Time.deltaTime <= 0f) break;   // a stopped clock: nothing more will pass
            }
            int wet = 0; float now = Time.time;
            if (best.Wet != null) for (int y = 0; y < best.Wet.Size; y++) for (int x = 0; x < best.Wet.Size; x++) if (best.Wet.Weight(x, y, now) > 0.5f) wet++;
            if (a.Mode == "shell")
            {
                var layerMask = best.LayerMaskTexture;
                int worn = layerMask != null ? WornTexels(layerMask.GetRawTextureData(), layerMask.format == TextureFormat.RG16 ? 2 : 1) : 0;
                Report(a, ShellReport(((IShellGenerator)FoundGenerators.Get(best.Key.Version)).SpeciesOf(best.Key), best.State.Smoothness, wet, worn, string.Join(",", best.Material.shaderKeywords)));
                Capture(a, "smoke-shell.png");
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            if (a.Mode == "drift")
            {
                Report(a, DriftReport(Session.Held != null && Session.Held.View == best, DriftGeneratorV300.SpeciesFor(best.Key), best.State.Smoothness, wet, string.Join(",", best.Material.shaderKeywords)));
                Capture(a, "smoke-drift.png");
                yield return new WaitForSeconds(1f);
                Application.Quit();
                yield break;
            }
            Report(a, "mode=" + a.Mode + " state=" + Session.Logic.Current + " pebble=" + best.name + " wetTexels=" + wet + " smooth=" + best.State.Smoothness.ToString("F2") + " keywords=" + string.Join(",", best.Material.shaderKeywords) + PickHitchField(frames)
                + (a.Mode == "lick" && Session.Tongue != null ? TongueField(Session.Tongue.RootHighest, Session.Tongue.TipHighest) + LickWorstField(lickWorst) : ""));
            if (a.OutDir != "") ScreenCapture.CaptureScreenshot(Path.Combine(a.OutDir, "smoke-" + a.Mode + ".png"));
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        // ---- cairn mode (plan 22): a cairn stands, a stone is seated, one falls, the bottom one is lifted ----

        public struct CairnFacts
        {
            public int Stones;           // the cairn's stones, bottom first
            public bool Standing;        // each stone higher than the one under it
            public bool Seated;          // the top stone, set down on the stone it was on, is recorded as resting flat on it
            public bool Fell;            // set down 0.9 of the half-size off the centre, and nothing falling any more, it no longer rests flat there
            public bool Landed;          // ...and its lowest point is within 5 mm of the sand, or it leans on a thing
            public int Collapsed;        // the most stones falling at once after the bottom stone was lifted
            public bool AtRest;          // nothing falls again, within the bound
            public int Knocks;           // Stack.Knocked over the run
            public float WorstFrameMs;   // the longest unscaled frame from the first pick on
            public string Failed;        // the first step that timed out or was refused (null: none)
        }

        /// <summary>The one decision behind ok= in cairn.txt: 3 to 5 stones, every check passed, something collapsed, a knock heard, no frame at or over the limit, no failed step.</summary>
        public static bool CairnOk(CairnFacts f)
            => f.Failed == null && f.Stones >= 3 && f.Stones <= 5 && f.Standing && f.Seated && f.Fell && f.Landed && f.Collapsed >= 1 && f.AtRest && f.Knocks >= 1 && f.WorstFrameMs < WorstFrameLimitMs;

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it); a failed step is named just before ok=.</summary>
        public static string CairnReport(CairnFacts f, bool ok)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("mode=cairn");
            sb.Append("\nstones=").Append(f.Stones).Append("\nstanding=").Append(f.Standing).Append("\nseated=").Append(f.Seated).Append("\nfell=").Append(f.Fell).Append("\nlanded=").Append(f.Landed)
              .Append("\ncollapsed=").Append(f.Collapsed).Append("\natRest=").Append(f.AtRest).Append("\nknocks=").Append(f.Knocks).Append("\nworstFrameMs=").Append(f.WorstFrameMs.ToString("F1", inv));
            if (f.Failed != null) sb.Append("\nfailed=").Append(f.Failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        CairnFacts cairnFacts;
        bool cairnWatch, landedTop;
        System.Action<FoundView, Vector3> cairnLanded;
        int cairnMaxFalling;

        /// <summary>
        /// The cairn's frame watch: the longest frame, and the most stones falling at once, from the first pick on. A coroutine of the run, not an Update:
        /// SmokeTest sits on the shipped session, and without -smoke nothing of it may run per frame.
        /// </summary>
        IEnumerator CairnWatch()
        {
            while (cairnWatch)
            {
                yield return null;
                if (!cairnWatch) yield break;
                cairnFacts.WorstFrameMs = Mathf.Max(cairnFacts.WorstFrameMs, Time.unscaledDeltaTime * 1000f);
                if (Session != null && Session.Stack != null) cairnMaxFalling = Mathf.Max(cairnMaxFalling, Session.Stack.Falling);
            }
        }

        /// <summary>The cairn is raised only when none stands: a tide in four has its own, and a raise is then refused.</summary>
        public static bool NeedsRaising(int standingStones) => standingStones <= 0;

        /// <summary>
        /// A cairn for a scenario: the standing one if the layout has stones, else <c>RaiseACairn()</c> and a bounded wait for the stones.
        /// <paramref name="failed"/> gets null, or "raise" (refused on a tide with none) or "stones" (none after <paramref name="waitSeconds"/>).
        /// </summary>
        IEnumerator EnsureCairn(float waitSeconds, System.Action<string> failed)
        {
            var layout = Session.Layout;
            if (layout == null) { failed("wiring"); yield break; }
            if (NeedsRaising(layout.CairnStones.Count))
            {
                if (!Session.RaiseACairn()) { failed("raise"); yield break; }   // the stones' bakes land later; the layout raises it from its Update
                bool up = false;
                yield return Until(() => layout.CairnStones.Count > 0, waitSeconds, r => up = r);
                if (!up) { failed("stones"); yield break; }
            }
            failed(null);
        }

        IEnumerator RunCairn(Args a)
        {
            cairnFacts = new CairnFacts();
            cairnWatch = false; cairnMaxFalling = 0;
            System.Action<FoundView, float, Collider> knocked = (v, s, c) => cairnFacts.Knocks++;
            if (Session.Stack != null) Session.Stack.Knocked += knocked;
            yield return CairnScenario(a);
            cairnWatch = false;
            if (cairnLanded != null) { Session.Landed -= cairnLanded; cairnLanded = null; }
            if (Session.Stack != null) Session.Stack.Knocked -= knocked;
            Report(a, CairnReport(cairnFacts, CairnOk(cairnFacts)));
        }

        /// <summary>Where a held thing is set down so that the centre of its collider lands on <paramref name="centre"/> (SetDownAt takes the thing's own origin).</summary>
        static Vector3 SetDownPointFor(FoundView view, Vector3 centre)
        {
            var collider = view.GetComponent<MeshCollider>();
            var local = collider != null && collider.sharedMesh != null ? collider.sharedMesh.bounds.center : Vector3.zero;
            var flat = StackSeat.Flat(view.transform.rotation);
            var offset = flat * local;
            return new Vector3(centre.x - offset.x, centre.y, centre.z - offset.z);
        }

        static Vector3 ColliderCentre(FoundView view)
        {
            var collider = view.GetComponent<MeshCollider>();
            return collider != null && collider.sharedMesh != null ? view.transform.TransformPoint(collider.sharedMesh.bounds.center) : view.transform.position;
        }

        /// <summary>
        /// Raises a cairn and plays it: stands, seats, falls, collapses. Every wait is bounded in seconds of unscaled time; the first step that
        /// times out or is refused is named in <c>Failed</c> and ends the run (a check that is merely false stays a fact and the run goes on).
        /// </summary>
        IEnumerator CairnScenario(Args a)
        {
            var layout = Session.Layout;
            if (layout == null || Session.Stack == null) { cairnFacts.Failed = "wiring"; yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { cairnFacts.Failed = "opening"; yield break; }

            string cairnFailure = null;
            yield return EnsureCairn(20f, f => cairnFailure = f);
            if (cairnFailure != null) { cairnFacts.Failed = cairnFailure; yield break; }
            var stones = new System.Collections.Generic.List<FoundView>(layout.CairnStones);   // bottom first; a pick does not take a stone out of this list, but a copy is safer
            cairnFacts.Stones = stones.Count;
            yield return new WaitForSeconds(0.5f);
            bool standing = stones.Count >= 2;
            for (int i = 1; i < stones.Count; i++) if (!(stones[i].transform.position.y > stones[i - 1].transform.position.y)) standing = false;
            cairnFacts.Standing = standing;
            Capture(a, "cairn-standing.png");
            yield return null;
            if (stones.Count < 2) { cairnFacts.Failed = "stones"; yield break; }

            var top = stones[stones.Count - 1]; var below = stones[stones.Count - 2]; var bottom = stones[0];

            // seated: the top stone is taken and set back down on the middle of the stone it was on
            cairnWatch = true;
            StartCoroutine(CairnWatch());
            yield return PickAndHold(top, r => ok = r);
            if (!ok) { cairnFacts.Failed = "pick-top"; yield break; }
            if (!Session.SetDownAt(SetDownPointFor(top, ColliderCentre(below)))) { cairnFacts.Failed = "set-down"; yield break; }
            yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, StepSeconds, r => ok = r);
            if (!ok) { cairnFacts.Failed = "hand"; yield break; }
            yield return null;
            cairnFacts.Seated = Session.Stacks.SupportOf(top) == below;
            Capture(a, "cairn-seated.png");
            yield return null;

            // fell: the same stone, set down 0.9 of the half-size off the centre of the stone below
            yield return PickAndHold(top, r => ok = r);
            if (!ok) { cairnFacts.Failed = "pick-top-again"; yield break; }
            landedTop = false;
            cairnLanded = (v, p) => { if (v == top) landedTop = true; };
            Session.Landed += cairnLanded;
            var edge = ColliderCentre(below) + StackSeat.Flat(below.transform.rotation) * new Vector3(0.9f * below.Size.x * 0.5f, 0f, 0f);   // along the support's own x: beyond the reach whatever its yaw
            if (!Session.SetDownAt(SetDownPointFor(top, edge))) { cairnFacts.Failed = "set-down-edge"; yield break; }
            yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, StepSeconds, r => ok = r);
            if (!ok) { cairnFacts.Failed = "hand-edge"; yield break; }
            // no count of frames: wait until the stone is seen falling, or recorded on something, or has been announced on the sand; then until nothing falls
            yield return Until(() => landedTop || Session.Stack.IsFalling(top) || Session.Stacks.SupportOf(top) != null, 10f, r => ok = r);
            if (!ok) { cairnFacts.Failed = "fall-start"; yield break; }
            yield return Until(() => Session.Stack.Falling == 0, 10f, r => ok = r);
            if (!ok) { cairnFacts.Failed = "fall"; yield break; }
            cairnFacts.Fell = Session.Stacks.SupportOf(top) != below || Session.Stacks.Leans(top);
            {
                Physics.SyncTransforms();
                var collider = top.GetComponent<Collider>();
                float sand = collider != null ? SandRelief.Height(collider.bounds.center.x, collider.bounds.center.z) : 0f;
                cairnFacts.Landed = collider != null && (Mathf.Abs(collider.bounds.min.y - sand) <= 0.005f || Session.Stacks.Leans(top));
            }
            Capture(a, "cairn-fell.png");
            yield return null;

            // collapsed: the bottom stone is lifted, everything it carried comes down
            cairnMaxFalling = 0;
            Session.Pick(bottom);
            cairnMaxFalling = Mathf.Max(cairnMaxFalling, Session.Stack.Falling);
            yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding && PickTaken(Session.Held?.View, bottom) && bottom.Ready, StepSeconds, r => ok = r);
            if (!ok) { cairnFacts.Failed = "pick-bottom"; yield break; }
            float second = 0f;
            while (second < 1f) { second += Time.unscaledDeltaTime; yield return null; }
            cairnFacts.Collapsed = cairnMaxFalling;
            yield return Until(() => Session.Stack.Falling == 0, 10f, r => ok = r);
            if (!ok) { cairnFacts.Failed = "rest"; yield break; }
            cairnFacts.AtRest = true;
            yield return PutBackAndWait(r => ok = r);
            if (!ok) { cairnFacts.Failed = "put-back"; yield break; }
            yield return new WaitForSeconds(0.5f);
            Capture(a, "cairn-down.png");
            yield return null;
        }

        // ---- lives mode (plan 23): sandhoppers, the crab, the flock and the sail, all through the session's and the orchestrator's public calls ----

        public struct LivesFacts
        {
            public int HopsUp;           // hoppers alive 0.25 s after the pick
            public bool HopsBuried;      // none alive 5 s after it
            public bool HermitNone;      // no coiled shell on the tide: not a failure
            public bool PulledIn;        // the crab withdrew at the pick
            public bool Out;             // and was out again (emerge above 0.5) after 12 s in the hand, unrubbed
            public bool Kept;            // K added a record to the bag: must be false
            public bool Walked;          // 30 s on the sand took it at least 0.1 m from where it was set down
            public int FlockBirds;       // active birds on la grande plage
            public bool FlockDry;        // no grounded bird wetter than the front over 20 samples a quarter second apart
            public bool FlockFlew;       // a scare sent a bird flying
            public int FlockCalls;       // calls the flock started during that phase (needs an audio device)
            public bool SailVisible;     // the sail, forced to mid-crossing, shows
            public float WorstFrameMs;   // the longest unscaled frame of the last 5 s on la grande plage
            public string Failed;        // the first step that timed out or was refused (null: none)
        }

        /// <summary>The one decision behind ok= in lives.txt: hoppers up and buried, a crab that pulled in, came out, was not kept and walked (or none this tide), 5 or more birds, dry, that fly and are heard (1 or more calls), a sail, no frame at or over the limit, no failed step.</summary>
        public static bool LivesOk(LivesFacts f)
            => f.Failed == null && f.HopsUp >= 1 && f.HopsBuried
               && (f.HermitNone || (f.PulledIn && f.Out && !f.Kept && f.Walked))
               && f.FlockBirds >= 5 && f.FlockDry && f.FlockFlew && f.FlockCalls >= 1 && f.SailVisible && f.WorstFrameMs < WorstFrameLimitMs;

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it); a failed step is named just before ok=.</summary>
        public static string LivesReport(LivesFacts f, bool ok)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("mode=lives");
            sb.Append("\nhops.up=").Append(f.HopsUp).Append("\nhops.buried=").Append(f.HopsBuried);
            if (f.HermitNone) sb.Append("\nhermit=none");
            else sb.Append("\nhermit.pulledIn=").Append(f.PulledIn).Append("\nhermit.out=").Append(f.Out).Append("\nhermit.kept=").Append(f.Kept).Append("\nhermit.walked=").Append(f.Walked);
            sb.Append("\nflock.birds=").Append(f.FlockBirds).Append("\nflock.dry=").Append(f.FlockDry).Append("\nflock.flew=").Append(f.FlockFlew).Append("\nflock.calls=").Append(f.FlockCalls)
              .Append("\nsail.visible=").Append(f.SailVisible).Append("\nworstFrameMs=").Append(f.WorstFrameMs.ToString("F1", inv));
            if (f.Failed != null) sb.Append("\nfailed=").Append(f.Failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        // ---- postcard mode (plan 24) ----

        public struct PostcardFacts
        {
            public bool FileExists;
            public string Path;
            public int Width, Height;            // read from the PNG's header
            public int ScreenWidth, ScreenHeight;
            public bool CanvasesRestored;        // every Canvas.enabled the same before and after
            public int Haptics;                  // taps asked by the press
            public int CaptureMs;                // from the press to the file written
            public string Failed;                // the first step that timed out (null: none)
        }

        /// <summary>The one decision behind ok= in postcard.txt: a file that exists, a PNG the size of the screen, every canvas as before, exactly one haptic, no failed step.</summary>
        public static bool PostcardOk(PostcardFacts f)
            => f.Failed == null && f.FileExists && f.Width == f.ScreenWidth && f.Height == f.ScreenHeight && f.Width > 0 && f.CanvasesRestored && f.Haptics == 1;

        public static string PostcardReport(PostcardFacts f, bool ok)
        {
            var sb = new System.Text.StringBuilder("mode=postcard");
            sb.Append("\npath=").Append(f.Path ?? "").Append("\nwidth=").Append(f.Width).Append("\nheight=").Append(f.Height)
              .Append("\nscreen=").Append(f.ScreenWidth).Append('x').Append(f.ScreenHeight)
              .Append("\ncanvases.restored=").Append(f.CanvasesRestored).Append("\nhaptics=").Append(f.Haptics).Append("\ncaptureMs=").Append(f.CaptureMs);
            if (f.Failed != null) sb.Append("\nfailed=").Append(f.Failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        /// <summary>The width and height an PNG's header (the IHDR chunk) states; (0, 0) when the bytes are not a PNG or are too short.</summary>
        public static (int width, int height) PngSize(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 24 || bytes[0] != 0x89 || bytes[1] != (byte)'P' || bytes[2] != (byte)'N' || bytes[3] != (byte)'G') return (0, 0);
            int Be(int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
            return (Be(16), Be(20));
        }

        /// <summary>Each canvas by instance id and enabled state, sorted: the order <c>FindObjectsByType</c> returns never matters.</summary>
        internal static string CanvasSnapshot(Canvas[] canvases)
        {
            var keys = new List<string>(canvases.Length);
            foreach (var c in canvases) keys.Add(c.GetEntityId().ToString() + (c.enabled ? ":1" : ":0"));
            keys.Sort(System.StringComparer.Ordinal);
            return string.Join(",", keys);
        }

        static string CanvasStates()
        {
            return CanvasSnapshot(FindObjectsByType<Canvas>(FindObjectsInactive.Include));
        }

        IEnumerator RunPostcard(Args a)
        {
            var f = new PostcardFacts();
            var card = Session.Postcard;
            bool ok = false;
            if (card == null) f.Failed = "wiring";
            else
            {
                yield return Until(() => Session.Opening.Done && Session.Switch.CurrentPhase == BeachSwitchLogic.Phase.Idle, 20f, r => ok = r);
                if (!ok) f.Failed = "opening";
            }
            if (f.Failed == null)
            {
                yield return Seconds(1f);   // a beach, settled
                card.FolderOverride = a.OutDir;   // never ~/Pictures
                string before = CanvasStates();
                int taps = Haptics.Count;
                float t0 = Time.realtimeSinceStartup;
                Session.PostcardPressed();
                yield return Until(() => card.LastPath != null, 15f, r => ok = r);
                f.CaptureMs = Mathf.RoundToInt((Time.realtimeSinceStartup - t0) * 1000f);
                f.Haptics = Haptics.Count - taps;
                f.CanvasesRestored = CanvasStates() == before;
                f.ScreenWidth = Screen.width; f.ScreenHeight = Screen.height;
                if (!ok) f.Failed = "wait";
                else
                {
                    f.Path = card.LastPath;
                    f.FileExists = File.Exists(f.Path);
                    if (f.FileExists)
                    {
                        var head = new byte[24];
                        using (var fs = File.OpenRead(f.Path)) fs.Read(head, 0, head.Length);
                        (f.Width, f.Height) = PngSize(head);
                    }
                }
                yield return Seconds(0.6f);   // the veil has gone
            }
            Report(a, PostcardReport(f, PostcardOk(f)));
        }

        LivesFacts livesFacts;

        IEnumerator RunLives(Args a)
        {
            livesFacts = new LivesFacts();
            SmallLives.ForceHops = true;   // smoke only: every lift off the sand lets the hoppers out
            yield return LivesScenario(a);
            SmallLives.ForceHops = false;
            Report(a, LivesReport(livesFacts, LivesOk(livesFacts)));
        }

        static IEnumerator Seconds(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        /// <summary>The number of birds on show: the pool's children that are active.</summary>
        static int ActiveBirds(Sanderlings birds)
        {
            int n = 0;
            for (int i = 0; i < birds.transform.childCount; i++) { var c = birds.transform.GetChild(i); if (c.name.StartsWith("Sanderling") && c.gameObject.activeSelf) n++; }   // not the two call voices
            return n;
        }

        IEnumerator LivesScenario(Args a)
        {
            var lives = Session.Lives;
            var layout = Session.Layout;
            if (lives == null || layout == null || lives.Hoppers == null || lives.Birds == null || lives.Sail == null || lives.Hermit == null) { livesFacts.Failed = "wiring"; yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { livesFacts.Failed = "opening"; yield break; }

            // la crique: its hop chance and its coiled shells are the richest
            yield return SwitchBeach(Beach.CriqueAuMole, r => ok = r);
            if (!ok) { livesFacts.Failed = "switch-crique"; yield break; }
            yield return new WaitForSeconds(1f);

            // hops: the nearest stone lying on the sand, lifted with the chance forced
            var centre = new Vector3(0f, 0f, (layout.MinZ + layout.MaxZ) * 0.5f);
            var onSand = new System.Collections.Generic.List<FoundView>();
            for (int i = 0; i < layout.Pebbles.Count && i < layout.Count; i++)
            {
                var v = layout.Pebbles[i];
                if (v != null && Session.Stacks.SupportOf(v) == null && !lives.Lives(v)) onSand.Add(v);
            }
            var stone = NearestReady(onSand, centre, FoundKind.Pebble);
            if (stone == null) { livesFacts.Failed = "hop-none"; yield break; }
            Session.Pick(stone);
            if (Session.Held == null || Session.Held.View != stone) { livesFacts.Failed = "hop-pick"; yield break; }
            yield return new WaitForSeconds(0.25f);
            Capture(a, "lives-hop.png");
            livesFacts.HopsUp = lives.Hoppers.Alive;
            yield return new WaitForSeconds(4.75f);
            livesFacts.HopsBuried = lives.Hoppers.Alive == 0;
            yield return PutBackAndWait(r => ok = r);
            if (!ok) { livesFacts.Failed = "hop-put-back"; yield break; }

            // the crab: the tide's own, else the first coiled shell
            FoundView shell = lives.Hermit.View;
            if (shell == null)
            {
                var flags = new System.Collections.Generic.List<bool>();
                lives.CoiledFlags(layout, flags);
                for (int i = 0; i < flags.Count && shell == null; i++) if (flags[i] && layout.Pebbles[i] != null && layout.Pebbles[i].Ready) shell = layout.Pebbles[i];
                if (shell != null) lives.ForceHermit(shell);
            }
            if (shell == null || !lives.Lives(shell)) livesFacts.HermitNone = true;
            else
            {
                bool pulled = false;
                System.Action onPulled = () => pulled = true;
                lives.Hermit.Logic.PulledIn += onPulled;
                Session.Pick(shell);
                if (Session.Held == null || Session.Held.View != shell) { lives.Hermit.Logic.PulledIn -= onPulled; livesFacts.Failed = "hermit-pick"; yield break; }
                livesFacts.PulledIn = pulled;
                yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding, StepSeconds, r => ok = r);
                if (!ok) { lives.Hermit.Logic.PulledIn -= onPulled; livesFacts.Failed = "hermit-hold"; yield break; }
                yield return Seconds(12f);
                lives.Hermit.Logic.PulledIn -= onPulled;
                Capture(a, "lives-hermit-hand.png");
                livesFacts.Out = lives.Hermit.Logic != null && lives.Hermit.Logic.Emerge > 0.5f;
                int keptBefore = Session.Data.kept.Count;
                Session.Keep();   // the public K: a crab's shell goes back instead
                yield return new WaitForSeconds(0.5f);
                livesFacts.Kept = Session.Data.kept.Count != keptBefore;
                yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, StepSeconds, r => ok = r);
                if (!ok) { livesFacts.Failed = "hermit-set-down"; yield break; }
                var from = shell.transform.position;
                float farthest = 0f;
                float walkFor = 0f;
                while (walkFor < 30f && shell != null && lives.Lives(shell))
                {
                    walkFor += Time.unscaledDeltaTime; yield return null;
                    if (shell != null) farthest = Mathf.Max(farthest, Vector2.Distance(new Vector2(shell.transform.position.x, shell.transform.position.z), new Vector2(from.x, from.z)));
                }
                Capture(a, "lives-hermit-walk.png");
                livesFacts.Walked = farthest >= 0.1f;
                yield return null;
            }

            // la grande plage: the flock
            yield return SwitchBeach(Beach.GrandePlage, r => ok = r);
            if (!ok) { livesFacts.Failed = "switch-grande"; yield break; }
            yield return new WaitForSeconds(3f);
            Capture(a, "lives-flock.png");
            livesFacts.FlockBirds = ActiveBirds(lives.Birds);
            var flock = lives.Birds.Flock;
            if (flock == null) { livesFacts.Failed = "flock"; yield break; }
            int callsBefore = lives.Birds.CallsStarted;   // the calls this phase starts: the ground's, then the flush of the scare
            bool dry = true;
            for (int k = 0; k < 20; k++)
            {
                yield return new WaitForSeconds(0.25f);
                float peak = lives.Birds.Peak != null ? lives.Birds.Peak() : 0.07f;
                var birds = flock.Birds;
                for (int i = 0; i < birds.Count; i++)
                {
                    var b = birds[i];
                    if (b.Act != FlockLogic.Act.Run && b.Act != FlockLogic.Act.Probe) continue;
                    if (!(ShoreFront.Z(b.Position.x, Time.time, peak) - b.Position.z > 0f)) dry = false;   // at or past the front: wetter than the front
                }
            }
            livesFacts.FlockDry = dry;
            lives.Birds.Scare(flock.Birds[0].Position);
            yield return new WaitForSeconds(1f);
            bool flew = false;
            for (int i = 0; i < flock.Birds.Count; i++) if (flock.Birds[i].Act == FlockLogic.Act.Fly) flew = true;
            livesFacts.FlockFlew = flew;
            livesFacts.FlockCalls = lives.Birds.CallsStarted - callsBefore;

            // the sail, in the middle of its first crossing
            lives.Sail.ForceMidCrossing();
            yield return new WaitForSeconds(0.5f);
            Capture(a, "lives-sail.png");
            livesFacts.SailVisible = lives.Sail.Visible;
            yield return null;

            // the last five seconds
            float runFor = 0f, worst = 0f;
            while (runFor < 5f)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime; runFor += dt;
                worst = Mathf.Max(worst, dt * 1000f);
            }
            livesFacts.WorstFrameMs = worst;
        }

        // ---- sky mode (plan 25): the eye lies down and looks up, on every beach, then sits up exactly where it sat ----

        const float LieWaitSeconds = 8f, GullSeconds = 40f, StarSeconds = 5f, SkyLookMinDegrees = 5f, SkyCompTolerance = 0.05f;

        /// <summary>What the sky scenario read, as report lines in the order they were taken, and the first step that failed.</summary>
        public sealed class SkyFacts
        {
            readonly List<string> lines = new List<string>();
            public string Failed { get; private set; }
            public IReadOnlyList<string> Lines => lines;
            public void Add(string key, string value) => lines.Add(key + "=" + value);
            public void Add(string key, bool value) => Add(key, value ? "True" : "False");
            public void Add(string key, float value, string format) => Add(key, value.ToString(format, System.Globalization.CultureInfo.InvariantCulture));
            /// <summary>Names the step if no earlier one failed.</summary>
            public void Fail(string step) { if (Failed == null) Failed = step; }
        }

        public static bool SkyOk(SkyFacts f) => f.Failed == null;

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it); a failed step is named just before ok=.</summary>
        public static string SkyReport(SkyFacts f, bool ok)
        {
            var sb = new System.Text.StringBuilder("mode=sky");
            for (int i = 0; i < f.Lines.Count; i++) sb.Append('\n').Append(f.Lines[i]);
            if (f.Failed != null) sb.Append("\nfailed=").Append(f.Failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        /// <summary>A beach visited lying: still lying, the exposure compensation within 0.05 of the beach's own and the clouds as the beach has them.</summary>
        public static bool SkyBeachOk(bool lay, float comp, float expectedComp, bool clouds, bool expectedClouds)
            => lay && Mathf.Abs(comp - expectedComp) <= SkyCompTolerance && clouds == expectedClouds;

        /// <summary>The gaze turned at least 5 degrees to a side for 300 px.</summary>
        public static bool SkyLookOk(float sideDegrees) => Mathf.Abs(sideDegrees) >= SkyLookMinDegrees;

        /// <summary>The fps line's flag: lie=True once the eye lay down before the count, lie=False otherwise (not asked, or refused).</summary>
        public static string LieField(bool lying) => " lie=" + lying;

        // the longest unscaled frame of each part of the run, milliseconds: 0 general, 1 going down, 2 getting up, 3 a beach switch (black frames with a known hitch: reported apart)
        // 4 and 5: getting up and going down a second time, no capture in the way (the fade's own cost: the first time down also pays the cloud layer's first use)
        readonly float[] skyWorst = new float[6];
        readonly int[] skySlow = new int[6];   // frames over SkySlowMs in each part
        public const float SkySlowMs = 25f;
        int skyBucket;

        void SkyFrame() { float ms = Time.unscaledDeltaTime * 1000f; if (ms > skyWorst[skyBucket]) skyWorst[skyBucket] = ms; if (ms > SkySlowMs) skySlow[skyBucket]++; }

        /// <summary>A wait that notes the worst frame of the current bucket.</summary>
        IEnumerator SkyWait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; SkyFrame(); }
        }

        /// <summary><see cref="Until"/> that notes the worst frame of the current bucket.</summary>
        IEnumerator SkyUntil(System.Func<bool> done, float timeout, System.Action<bool> ok)
        {
            float waited = 0f;
            while (!done() && waited < timeout) { yield return null; waited += Time.unscaledDeltaTime; SkyFrame(); }
            ok(done());
        }

        /// <summary>A switch for the sky run: the beach asked for, the tide laid and one second more, all in the switch bucket (the frames of a switch are not the lying eye's).</summary>
        IEnumerator SkySwitch(Beach beach, System.Action<bool> done)
        {
            int was = skyBucket; skyBucket = 3;
            bool up = false, ready = false;
            if (!Session.RequestBeach(beach, true)) { skyBucket = was; done(false); yield break; }
            yield return SkyUntil(() => Session.Switch.Current == beach && Session.Switch.CurrentPhase == BeachSwitchLogic.Phase.Idle, 20f, r => up = r);
            if (up) yield return SkyUntil(() => Session.Layout == null || Session.Layout.Ready, 20f, r => ready = r);
            if (up && ready) yield return SkyWait(1f);
            skyBucket = was;
            done(up && ready);
        }

        static string PoseOf(Transform t)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var p = t.position; var q = t.rotation;
            return p.x.ToString("R", inv) + "," + p.y.ToString("R", inv) + "," + p.z.ToString("R", inv) + "|" + q.x.ToString("R", inv) + "," + q.y.ToString("R", inv) + "," + q.z.ToString("R", inv) + "," + q.w.ToString("R", inv);
        }

        float ElevationDegrees() => Mathf.Asin(Mathf.Clamp(Session.Camera.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

        float CompensationNow()
        {
            var d = Session.Dresser;
            return d != null && d.Volume != null && d.Volume.profile.TryGet<UnityEngine.Rendering.HighDefinition.Exposure>(out var e) ? e.compensation.value : float.NaN;
        }

        static bool CloudLayerOn(BeachDresser d)
            => d != null && d.Volume != null && d.Volume.profile.TryGet<UnityEngine.Rendering.HighDefinition.VisualEnvironment>(out var env) && env.cloudType.value == (int)UnityEngine.Rendering.HighDefinition.CloudType.CloudLayer;

        static string FarFocusText(BeachDresser d) { var v = FarFocusOf(d); return Mathf.RoundToInt(v.x) + "/" + Mathf.RoundToInt(v.y); }

        string MuffleText() { var m = Session.Lie != null ? Session.Lie.Muffle : null; return m != null && m.enabled ? Mathf.RoundToInt(m.cutoffFrequency).ToString() : "off"; }

        /// <summary>One key=value per line under mode=pad, a failed step named before ok= (plan 26b).</summary>
        public static string PadReport(SkyFacts f)
        {
            var sb = new System.Text.StringBuilder("mode=pad");
            for (int i = 0; i < f.Lines.Count; i++) sb.Append('\n').Append(f.Lines[i]);
            if (f.Failed != null) sb.Append("\nfailed=").Append(f.Failed);
            return sb.Append("\nok=").Append(f.Failed == null).ToString();
        }

        /// <summary>Do the hints of a held thing name the controller's own buttons, in their places ("Reposer  A", "X  Garder" since plan 26d)? An empty right hint (a crab's shell is not kept) is fine.</summary>
        public static bool PadHintsOk(string left, string right, in PadLabels l)
            => !string.IsNullOrEmpty(left) && left.EndsWith("  " + l.South, System.StringComparison.Ordinal) && (string.IsNullOrEmpty(right) || right.StartsWith(l.West + "  ", System.StringComparison.Ordinal));

        IEnumerator RunPad(Args a)
        {
            var f = new SkyFacts();
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            padBehaviourBefore = settings.backgroundBehavior; padBehaviourChanged = true;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;   // a smoke's window is often behind another: its made-up controller must still be heard
            yield return PadScenario(a, f, p => padMade = p);
            Report(a, PadReport(f));
            // leave the session as found (the Editor's play mode keeps it)
            PadCleanup();
            if (Session.OverlayState.Open) Session.OverlayState.Close();
            if (Session.Held != null && Session.Logic.Current == SessionLogic.State.Holding) Session.PutBack();
        }

        UnityEngine.InputSystem.Gamepad padMade;
        UnityEngine.InputSystem.InputSettings.BackgroundBehavior padBehaviourBefore;
        bool padBehaviourChanged;

        /// <summary>
        /// Takes the pad smoke's made-up controller away and gives the Input System its behaviour back; safe to call twice, and called when a step throws too
        /// (review of plan 26b: in the Editor's play mode a throw left the controller registered, and the next play began with a controller's words on screen).
        /// </summary>
        void PadCleanup()
        {
            if (padMade != null) { UnityEngine.InputSystem.InputSystem.RemoveDevice(padMade); padMade = null; }
            if (padBehaviourChanged) { UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = padBehaviourBefore; padBehaviourChanged = false; }
        }

        static IEnumerator PadHold(UnityEngine.InputSystem.Gamepad pad, UnityEngine.InputSystem.LowLevel.GamepadState state, float seconds)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, state);
            yield return new WaitForSecondsRealtime(seconds);
        }

        static IEnumerator PadTap(UnityEngine.InputSystem.Gamepad pad, UnityEngine.InputSystem.LowLevel.GamepadButton button)
        {
            yield return PadHold(pad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(button), 0.12f);   // under the 0.25 s that makes a held A a carry
            yield return PadHold(pad, default, 0.15f);
        }

        /// <summary>
        /// The left stick's tilt that takes the pad's pointer toward a place, as a hand would: full tilt far away, less when near (the stick answers with the square
        /// of its tilt, 0.9 screen heights a second at full tilt: <see cref="PadMapping"/>), never inside the dead zone, nothing within <paramref name="reachPx"/>. Pure.
        /// </summary>
        public static Vector2 PadSteerTilt(Vector2 pointer, Vector2 target, float screenHeight, float reachPx = 4f)
        {
            var d = target - pointer;
            float far = d.magnitude;
            if (far <= reachPx || screenHeight <= 0f) return Vector2.zero;
            float wanted = far / 0.12f;   // px/s: there in about a tenth of a second, were the speed held
            float tilt = Mathf.Sqrt(Mathf.Clamp01(wanted / (PadMapping.PointerHeightsPerSecond * screenHeight)));
            return d / far * Mathf.Max(tilt, PadMapping.DeadZone + 0.03f);
        }

        /// <summary>Steers the pad's pointer to a place with the left stick, frame by frame, for at most <paramref name="seconds"/>; then the stick is let go.</summary>
        IEnumerator PadSteer(UnityEngine.InputSystem.Gamepad pad, Vector2 target, float seconds, System.Action<bool> there)
        {
            bool reached = false;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                var tilt = PadSteerTilt(Controls.Current.Pointer, target, Screen.height);
                if (tilt == Vector2.zero) { reached = true; break; }
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = tilt });
                yield return null;
            }
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, default(UnityEngine.InputSystem.LowLevel.GamepadState));
            yield return null;
            there(reached);
        }

        IEnumerator PadScenario(Args a, SkyFacts f, System.Action<UnityEngine.InputSystem.Gamepad> madeOne)
        {
            if (Session.Hints == null || Session.Overlay == null || Session.Camera == null || Session.Layout == null) { f.Fail("wiring"); yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { f.Fail("opening"); yield break; }
            yield return new WaitForSecondsRealtime(1f);

            // 0. what the player sees plugged in, before ours: on the handheld this is the only way to learn it without anyone's thumbs
            var real = UnityEngine.InputSystem.Gamepad.current;
            f.Add("real.gamepads", UnityEngine.InputSystem.Gamepad.all.Count.ToString());
            f.Add("real.joysticks", UnityEngine.InputSystem.Joystick.all.Count.ToString());
            f.Add("real.name", real != null ? real.displayName + " (" + real.layout + ")" : "none");
            if (real != null) { var rl = Controls.Labels; f.Add("real.labels", rl.South + "," + rl.East + "," + rl.North + "," + rl.West + "," + rl.Start + "," + rl.Select + "," + rl.LeftShoulder + "," + rl.RightShoulder); }
            f.Add("help.atStart", Controls.PadHelp);
            f.Add("focused", Application.isFocused);
            f.Add("screen", Screen.width + "x" + Screen.height);

            // 1. our controller takes the pointer: the ring shows, the arrow hides
            var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            madeOne(pad);
            yield return PadHold(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new Vector2(0.6f, 0.3f) }, 0.5f);
            yield return PadHold(pad, default, 0.5f);
            var ring = PadPointer.Instance;
            f.Add("leads", Controls.PadLeads);
            f.Add("help", Controls.PadHelp);
            f.Add("ring", ring != null);
            if (ring == null) { f.Fail("ring"); yield break; }
            f.Add("ring.alpha", ring.Alpha, "F2");
            f.Add("ring.diameter", ring.Diameter, "F0");
            f.Add("arrow.hidden", !Cursor.visible);
            if (!Controls.PadLeads || !Controls.PadHelp || ring.Alpha < 0.99f) f.Fail("rest");
            Capture(a, "pad-0-rest.png");
            yield return null;

            // 2. over a thing: the ring tightens, where the picker looks
            var lay = Session.Layout;
            var thing = NearestReady(lay.Pebbles, new Vector3(0f, 0f, (lay.MinZ + lay.MaxZ) * 0.5f));
            if (thing == null) { f.Fail("no-thing"); yield break; }
            Vector2 at = Session.Camera.WorldToScreenPoint(thing.transform.position);
            at *= (float)Screen.width / Mathf.Max(1, Session.Camera.pixelWidth);   // the same in a player; the Editor's Game view may render at another scale than its screen
            bool there = false;
            yield return PadSteer(pad, at, 8f, r => there = r);
            yield return PadHold(pad, default, 0.5f);
            f.Add("over.reached", there);
            f.Add("over.hovering", Controls.Hovering);
            f.Add("over.ring", ring.Over01, "F2");
            f.Add("over.fromThingPx", (Controls.Current.Pointer - at).magnitude, "F1");   // how near the stick brought it: told, not judged (over a thing the pointer is slowed)
            f.Add("over.ringOffPx", (ring.Place - Controls.Current.Pointer).magnitude, "F1");   // the ring against the pointer the picker reads
            if (!Controls.Hovering || ring.Over01 < 0.9f || (ring.Place - Controls.Current.Pointer).magnitude > 1f) f.Fail("over");
            Capture(a, "pad-1-over.png");
            yield return null;

            // 3. A picks it; a stillness later the hints name the controller's buttons; no ring while the hand holds
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding, 8f, r => ok = r);
            if (!ok) { f.Fail("pick"); yield break; }
            yield return Until(() => Session.Logic.HintsVisible, 8f, r => ok = r);
            yield return new WaitForSecondsRealtime(0.8f);   // the hints' fade
            var labels = Controls.Labels;
            string left = Session.Hints.Left != null ? Session.Hints.Left.text : "", right = Session.Hints.Right != null ? Session.Hints.Right.text : "";
            f.Add("held.hints", ok);
            f.Add("held.left", left);
            f.Add("held.right", right);
            f.Add("held.ring", ring.Alpha, "F2");
            if (!ok || !PadHintsOk(left, right, labels) || ring.Alpha > 0.01f) f.Fail("held");
            Capture(a, "pad-2-held.png");
            yield return null;

            // 4. A, tapped, puts it back (plan 26d: the button that took it; held, it would carry), and the hand stays empty
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, 8f, r => ok = r);
            f.Add("putback", ok);
            if (!ok) { f.Fail("putback"); yield break; }
            yield return new WaitForSecondsRealtime(0.8f);
            f.Add("putback.stays", Session.Held == null);
            if (Session.Held != null) { f.Fail("putback-retaken"); yield break; }

            // 4b. A takes it again; Y, held, winds up; let go, the stone flies (the right stick's flick could not be made by a thumb)
            yield return PadSteer(pad, at, 6f, r => there = r);
            yield return PadHold(pad, default, 0.5f);
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding, 8f, r => ok = r);
            if (!ok) { f.Fail("retake"); yield break; }
            yield return new WaitForSecondsRealtime(0.6f);
            yield return PadHold(pad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.North), 0.6f);
            bool stillInHand = Session.Held != null && Session.Logic.Current == SessionLogic.State.Holding;
            f.Add("throw.heldStillInHand", stillInHand);   // nothing leaves before the button is let go
            if (!stillInHand) { f.Fail("throw-early"); yield break; }
            yield return PadHold(pad, default, 0.1f);
            yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, 0.5f, r => ok = r);   // a throw frees the hand at once; a put back would take most of a second to land
            f.Add("throw", ok);
            if (!ok) { f.Fail("throw"); yield break; }
            yield return new WaitForSecondsRealtime(7f);   // the stone skips and sinks, the eye comes back from the sea

            // 5. Start opens the menu: no ring there, a selection on the beach one is on, words for A and B; and it stays (it used to close after 8 s)
            var beachBefore = Session.Switch.Current;
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            yield return Until(() => Session.OverlayState.Open && Session.OverlayState.Alpha >= 1f, 4f, r => ok = r);
            if (!ok) { f.Fail("menu"); yield break; }
            yield return new WaitForSecondsRealtime(0.4f);
            var firstBeach = Session.Overlay.BeachButtons.Length > 0 && Session.Overlay.BeachButtons[0] != null ? Session.Overlay.BeachButtons[0].GetComponentInChildren<UnityEngine.UI.Text>() : null;
            string hint = Session.Overlay.Hint != null ? Session.Overlay.Hint.text : "";
            f.Add("menu.hint", hint);
            f.Add("menu.beach1", firstBeach != null ? firstBeach.text : "");
            f.Add("menu.ring", ring.Alpha, "F2");
            f.Add("menu.selected", Session.Overlay.Selected != null ? Session.Overlay.Selected.name : "none");
            if (!hint.Contains(labels.South) || !hint.Contains(labels.East) || (firstBeach != null && firstBeach.text.StartsWith("1", System.StringComparison.Ordinal))) f.Fail("menu-words");
            if (ring.Alpha > 0.01f || Session.Overlay.Selected == null || Session.Overlay.Selected != Session.Overlay.BeachButtons[0]) f.Fail("menu-selection");
            Capture(a, "pad-3-menu.png");
            yield return new WaitForSecondsRealtime(10f);
            f.Add("menu.stays", Session.OverlayState.Open);
            if (!Session.OverlayState.Open) { f.Fail("menu-closed"); yield break; }

            // 6. down the menu without the pointer: four steps of the d-pad (three beaches, the language's row), one to the right (the hand), one of the stick (the picture), one more of the d-pad: "Controls"
            for (int i = 0; i < 4; i++) yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            f.Add("menu.row4", Session.Overlay.Selected != null ? Session.Overlay.Selected.name : "none");
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight);
            f.Add("menu.right", Session.Overlay.Selected != null ? Session.Overlay.Selected.name : "none");
            if (Session.Overlay.Selected != Session.Overlay.HandButton) f.Fail("menu-right");
            yield return PadHold(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new Vector2(0f, -1f) }, 0.12f);
            yield return PadHold(pad, default, 0.2f);
            f.Add("menu.picture", Session.Overlay.Selected != null ? Session.Overlay.Selected.name : "none");   // plan 28: the picture's fineness has its row
            if (Session.Overlay.Selected != Session.Overlay.PictureButton) f.Fail("menu-picture");
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            f.Add("menu.at", Session.Overlay.Selected != null ? Session.Overlay.Selected.name : "none");
            f.Add("menu.beach", Session.Switch.Current == beachBefore);   // the d-pad moved the selection: it changed no beach
            if (Session.Overlay.Selected == null || Session.Overlay.Selected != Session.Overlay.ControlsButton || Session.Switch.Current != beachBefore) f.Fail("menu-moves");
            Capture(a, "pad-3b-controls.png");
            yield return null;
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.South);
            yield return new WaitForSecondsRealtime(0.4f);
            string what = Session.Overlay.ControlsWhat != null ? Session.Overlay.ControlsWhat.text : "", with = Session.Overlay.ControlsWith != null ? Session.Overlay.ControlsWith.text : "";
            f.Add("list", Session.Overlay.ShowingControls);
            f.Add("list.rows", what.Length == 0 ? "0" : what.Split('\n').Length.ToString());
            f.Add("list.first", (what.Length == 0 ? "" : what.Split('\n')[0]) + " | " + (with.Length == 0 ? "" : with.Split('\n')[0]));
            f.Add("list.selected", Session.Overlay.Selected != null ? Session.Overlay.Selected.name : "none");
            f.Add("list.hint", Session.Overlay.Hint != null ? Session.Overlay.Hint.text : "");
            if (!Session.Overlay.ShowingControls || what.Length == 0 || !with.Contains(labels.North) || Session.Overlay.Selected != Session.Overlay.BackButton) f.Fail("list");
            Capture(a, "pad-4-list.png");
            yield return null;

            // 7. B: back to the menu; B again: the menu closes, and that press does not open the bag
            yield return PadTap(pad, UnityEngine.InputSystem.LowLevel.GamepadButton.East);
            yield return new WaitForSecondsRealtime(0.3f);
            f.Add("back", !Session.Overlay.ShowingControls && Session.OverlayState.Open);
            if (Session.Overlay.ShowingControls || !Session.OverlayState.Open) f.Fail("back");
            yield return PadHold(pad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East), 0.5f);   // held past the closing: still no bag
            yield return PadHold(pad, default, 0.2f);
            yield return Until(() => !Session.OverlayState.Open && Session.OverlayState.Alpha <= 0f, 4f, r => ok = r);
            yield return new WaitForSecondsRealtime(0.8f);
            f.Add("menu.closed", ok);
            f.Add("bag", Session.BagState.ToString());
            if (!ok) f.Fail("menu-open");
            if (Session.BagState != SatchelLogic.State.Closed) f.Fail("bag-opened");
            yield return PadHold(pad, new UnityEngine.InputSystem.LowLevel.GamepadState { leftStick = new Vector2(0.4f, 0.2f) }, 0.3f);   // the ring comes back on the beach
            yield return PadHold(pad, default, 0.4f);
            f.Add("ring.back", ring.Alpha, "F2");
            if (ring.Alpha < 0.99f) f.Fail("ring-back");

            // 8. a mouse move takes the pointer and the words back
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) { f.Add("mouse", "none"); yield break; }
            // A window that is not in front hears no mouse (found on 2026-11-25 with another app in front: the queued move changed nothing): the step is told as not tried, not judged.
            if (!Application.isFocused) { f.Add("mouse", "unfocused: not tried"); yield break; }
            var from = mouse.position.ReadValue();
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = from + new Vector2(60f, 40f), delta = new Vector2(60f, 40f) });
            yield return new WaitForSecondsRealtime(0.6f);
            f.Add("mouse.leads", !Controls.PadLeads);
            f.Add("mouse.help", Controls.PadHelp);
            f.Add("mouse.ring", ring.Alpha, "F2");
            f.Add("mouse.arrow", Cursor.visible);
            if (Controls.PadLeads || Controls.PadHelp || ring.Alpha > 0.01f) f.Fail("mouse");
        }

        IEnumerator RunSky(Args a)
        {
            var f = new SkyFacts();
            for (int i = 0; i < skyWorst.Length; i++) skyWorst[i] = 0f;
            skyBucket = 0;
            yield return SkyScenario(a, f);
            f.Add("worstFrameMs", skyWorst[0], "F1");
            f.Add("switch.worstMs", skyWorst[3], "F1");
            Report(a, SkyReport(f, SkyOk(f)));
            // leave the session as found (the Editor's play mode keeps it): sitting, on la greve; not measured, not reported
            if (Session.Lie != null && !Session.Seated)
            {
                Session.SitUp();
                yield return Until(() => Session.Seated, LieWaitSeconds, r => { });
            }
            if (Session.Switch.Current != Beach.GreveDuSoir) yield return SwitchBeach(Beach.GreveDuSoir, r => { });
        }

        IEnumerator SkyScenario(Args a, SkyFacts f)
        {
            var lie = Session.Lie;
            if (lie == null || Session.Passers == null || Session.Dresser == null || Session.Camera == null || Session.Picker == null) { f.Fail("wiring"); yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { f.Fail("opening"); yield break; }
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            // 1. la greve as launched, sitting
            var cam = Session.Camera.transform;
            string rest = PoseOf(cam);
            f.Add("rest.pos", rest.Substring(0, rest.IndexOf('|')));
            f.Add("rest.rot", rest.Substring(rest.IndexOf('|') + 1));
            f.Add("sit.clouds", CloudLayerOn(Session.Dresser));
            f.Add("sit.comp", CompensationNow(), "F2");

            // 2. down
            skyBucket = 1;
            if (!Session.LieDown()) { skyBucket = 0; f.Fail("lie-refused"); yield break; }
            yield return SkyWait(LieLogic.DownSeconds * 0.5f);
            Capture(a, "sky-0-down.png");
            yield return SkyUntil(() => lie.Logic.Current == LieLogic.Phase.Lying, LieWaitSeconds, r => ok = r);
            skyBucket = 0;
            f.Add("down.worstMs", skyWorst[1], "F1");
            if (!ok) { f.Fail("down"); yield break; }

            // 2b. up and down again on the spot: while the gaze crosses 8 to 45 degrees the clouds and the zenith's tint fade, and HDRP renders
            // the sky's lighting again for each value written
            yield return SkyWait(0.5f);
            skyBucket = 4;
            if (!Session.SitUp()) { skyBucket = 0; f.Fail("sit-refused"); yield break; }
            yield return SkyUntil(() => lie.Logic.Current == LieLogic.Phase.Sitting, LieWaitSeconds, r => ok = r);
            skyBucket = 0;
            if (!ok) { f.Fail("up"); yield break; }
            yield return SkyWait(0.5f);
            skyBucket = 5;
            if (!Session.LieDown()) { skyBucket = 0; f.Fail("lie-refused"); yield break; }
            yield return SkyUntil(() => lie.Logic.Current == LieLogic.Phase.Lying, LieWaitSeconds, r => ok = r);
            skyBucket = 0;
            f.Add("again.up.worstMs", skyWorst[4], "F1");
            f.Add("again.up.slow", skySlow[4].ToString());
            f.Add("again.down.worstMs", skyWorst[5], "F1");
            f.Add("again.down.slow", skySlow[5].ToString());
            if (!ok) { f.Fail("down"); yield break; }
            yield return SkyWait(1f);
            bool lay = lie.Logic.Current == LieLogic.Phase.Lying;
            float comp = CompensationNow();
            bool clouds = CloudLayerOn(Session.Dresser);
            f.Add("greve.lay", lay);
            f.Add("greve.pitch", ElevationDegrees(), "F1");
            f.Add("greve.comp", comp, "F2");
            f.Add("greve.far", FarFocusText(Session.Dresser));
            f.Add("greve.clouds", clouds);
            f.Add("greve.up", Session.Dresser.Up01, "F2");
            f.Add("greve.muffle", MuffleText());
            f.Add("greve.cursorLocked", Cursor.lockState == CursorLockMode.Locked);   // may be False in a windowed, unfocused or Editor run: reported, never a failure
            Capture(a, "sky-1-greve.png");
            if (!SkyBeachOk(lay, comp, Session.Dresser.Light.ZenithEv * lie.Sky01, clouds, true) || FarFocusText(Session.Dresser) != "3000/9000") f.Fail("greve");
            yield return null;

            // 3. a look: 300 px to the side
            lie.Look.Turn(new Vector2(300f, 0f), lie.RestPitch);
            yield return SkyWait(1f);
            float side = lie.Look.Side;
            f.Add("look.side", side, "F1");
            Capture(a, "sky-2-look.png");
            if (!SkyLookOk(side)) f.Fail("look");
            lie.Look.Turn(new Vector2(-300f, 0f), lie.RestPitch);
            yield return SkyWait(1f);

            // 4. the other beaches, lying all the while
            var beaches = new[] { Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
            var keys = new[] { "crique", "grandeplage", "merdelait" };
            var files = new[] { "sky-3-crique.png", "sky-4-grandeplage.png", "sky-5-merdelait.png" };
            var expectedComp = new[] { 0f, 1.5f, 0f };
            var expectedClouds = new[] { true, true, false };
            for (int i = 0; i < beaches.Length; i++)
            {
                yield return SkySwitch(beaches[i], r => ok = r);
                if (!ok) { f.Fail("switch-" + keys[i]); yield break; }
                yield return SkyWait(3f);   // the rest gaze re-aims at 12 degrees a second
                lay = lie.Logic.Current == LieLogic.Phase.Lying;
                comp = CompensationNow();
                clouds = CloudLayerOn(Session.Dresser);
                f.Add(keys[i] + ".lay", lay);
                f.Add(keys[i] + ".pitch", ElevationDegrees(), "F1");
                f.Add(keys[i] + ".comp", comp, "F2");
                f.Add(keys[i] + ".clouds", clouds);
                Capture(a, files[i]);
                if (!SkyBeachOk(lay, comp, expectedComp[i], clouds, expectedClouds[i])) f.Fail(keys[i]);
                if (!lay) yield break;
                yield return null;

                // 5. what crosses: a gull by day (la grande plage), a star once the stars are out (la mer de lait)
                if (beaches[i] == Beach.GrandePlage || beaches[i] == Beach.MerDeLait)
                {
                    bool gull = beaches[i] == Beach.GrandePlage;
                    var wanted = gull ? PasserKind.Gull : PasserKind.Star;
                    int before = Session.Passers.Passed;
                    bool seen = false;
                    Session.Passers.Force();
                    float waited = 0f, limit = gull ? GullSeconds : StarSeconds;
                    while (waited < limit && Session.Passers.Passed <= before)
                    {
                        yield return null; waited += Time.unscaledDeltaTime; SkyFrame();
                        if (Session.Passers.Passing == wanted) seen = true;
                    }
                    bool crossed = seen && Session.Passers.Passed > before;
                    f.Add(gull ? "gull" : "star", crossed);
                    if (!crossed) f.Fail(gull ? "gull" : "star");
                }
            }

            // 6. up again, exactly where one sat
            skyBucket = 2;
            if (!Session.SitUp()) { skyBucket = 0; f.Fail("sit-refused"); yield break; }
            yield return SkyUntil(() => lie.Logic.Current == LieLogic.Phase.Sitting, LieWaitSeconds, r => ok = r);
            skyBucket = 0;
            f.Add("up.worstMs", skyWorst[2], "F1");
            if (!ok) { f.Fail("up"); yield break; }
            yield return SkyWait(0.5f);
            bool exact = PoseOf(cam) == rest;
            comp = CompensationNow();
            string far = FarFocusText(Session.Dresser), muffle = MuffleText();
            clouds = CloudLayerOn(Session.Dresser);
            float up = Session.Dresser.Up01;
            f.Add("rest.exact", exact);
            f.Add("comp.after", comp, "F2");
            f.Add("far.after", far);
            f.Add("muffle.after", muffle);
            f.Add("clouds.after", clouds);
            f.Add("up.after", up, "F2");
            f.Add("picker.after", Session.Picker.Enabled);
            Capture(a, "sky-6-sat.png");
            if (!exact) f.Fail("rest-exact");
            if (Mathf.Abs(comp) > 0.005f) f.Fail("comp-after");
            if (far != "3000/9000") f.Fail("far-after");
            if (muffle != "off") f.Fail("muffle-after");
            if (clouds) f.Fail("clouds-after");
            if (Mathf.Abs(up) > 0.005f) f.Fail("up-after");
            if (!Session.Picker.Enabled) f.Fail("picker-after");
        }

        // ---- satchel mode (plan 13): migration, glide, release, tip, all through the controller's and the session's public calls ----

        /// <summary>
        /// Runs <paramref name="inner"/> step by step; an exception ends it and is handed to <paramref name="onFailure"/> instead
        /// of killing the coroutine silently (a smoke run that dies without a report or a quit hangs the app). Nested enumerators
        /// (a step yielding another coroutine) are driven here, recursively, so an exception inside them is caught too; every other item is passed on unchanged.
        /// </summary>
        public static IEnumerator GuardedSteps(IEnumerator inner, System.Action<string> onFailure)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(inner);
            while (stack.Count > 0)
            {
                bool more; object current = null;
                try
                {
                    more = stack.Peek().MoveNext();
                    if (more) current = stack.Peek().Current;
                }
                catch (System.Exception e)
                {
                    onFailure(("exception: " + e.GetType().Name + ": " + e.Message).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' '));   // the report is one line
                    yield break;
                }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }   // driven here, under the same guard, not by Unity outside it
                yield return current;   // null, WaitForSeconds, WaitForEndOfFrame...: Unity's to wait for
            }
        }

        // ---- sound mode (plan 17, Task 9) ----
        const float BedSeconds = 18f, WavesWaitSeconds = 20f, PeakSeconds = 1.5f, StrokeHoldSeconds = 1f;

        /// <summary>RMS of a run of samples in dBFS (a full-scale sine is about -3); silence, or nothing gathered, is -120.</summary>
        public static float RmsDb(double sumOfSquares, long count)
        {
            if (count <= 0 || sumOfSquares <= 0.0) return -120f;
            return 20f * Mathf.Log10(Mathf.Sqrt((float)(sumOfSquares / count)));
        }

        static readonly string[] SoundBeachKeys = { "greve", "crique", "grande", "nuit" };

        /// <summary>Every beach recorded, every level in [-50, -20] dBFS, every beach waved at least once in its window, the waves followed each switch,
        /// nothing at or above 0.98 and the 14 one-shots of the burst all started.</summary>
        public static bool SoundOk(bool recorded, float[] bedDb, int[] waves, bool waveSwapped, float peak, int played)
        {
            if (!recorded || !waveSwapped || peak >= 0.98f || played < 14 || bedDb == null || waves == null || bedDb.Length != 4 || waves.Length != 4) return false;
            for (int i = 0; i < 4; i++) if (bedDb[i] < -50f || bedDb[i] > -20f || waves[i] < 1) return false;
            return true;
        }

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it). The beaches in the order grève, crique, grande plage, la mer de lait.</summary>
        public static string SoundReport(string bed, string missing, float[] bedDb, int[] waves, bool waveSwapped, int restarts, float peak, int played, bool ok)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("mode=sound\nbed=" + bed + "\nmissing=" + missing);
            for (int i = 0; i < 4; i++)
                sb.Append("\nbedDb.").Append(SoundBeachKeys[i]).Append('=').Append(bedDb[i].ToString("F2", inv))
                  .Append("\nwaves.").Append(SoundBeachKeys[i]).Append('=').Append(waves[i]);
            sb.Append("\nwaveSwapped=").Append(waveSwapped).Append("\nrestarts=").Append(restarts)
              .Append("\npeak=").Append(peak.ToString("F3", inv)).Append("\nplayed=").Append(played).Append("\nok=").Append(ok);
            return sb.ToString();
        }

        /// <summary>A step that threw or timed out: one line, except in the sound and throw modes, whose report is key=value lines ending in ok=.</summary>
        /// <summary>
        /// Plan 26: a ladder that dies keeps what it had counted. <paramref name="head"/> is the report so far (the device, the display, the steps counted, each line ended);
        /// the failure is named after it instead of replacing it: on the handheld a step that throws is the likely way a run ends, and its earlier steps are the answer.
        /// </summary>
        public static string FailureReport(string mode, string why, string head)
            => string.IsNullOrEmpty(head) ? FailureReport(mode, why) : head + "failed=" + why + "\nok=False";

        /// <summary>What the ladder has written so far in this run ("" outside one): see <see cref="FailureReport(string, string, string)"/>.</summary>
        string ladderHead = "";

        public static string FailureReport(string mode, string why)
            => LinesMode(mode) ? "mode=" + mode + "\nfailed=" + why + "\nok=False" : "mode=" + mode + " ok=False failed=" + why;

        /// <summary>The modes whose report is key=value lines ending in ok= (sound, throw, evening, night, reveal, glass, cairn).</summary>
        static bool LinesMode(string mode) => mode == "sound" || mode == "throw" || mode == "evening" || mode == "night" || mode == "reveal" || mode == "glass" || mode == "cairn" || mode == "lives" || mode == "postcard" || mode == "sky" || mode == "ladder" || mode == "pad";

        /// <summary>The file a mode's report goes to: the sound mode's is sound.txt, the throw mode's throw.txt, the evening mode's evening.txt, the night, reveal, glass and cairn modes' night.txt, reveal.txt, glass.txt and cairn.txt, the others' smoke-&lt;mode&gt;.txt.</summary>
        public static string ReportFileName(string mode, string line)
            => LinesMode(mode) ? mode + ".txt" : "smoke-" + mode + (line.Contains("waves=False") ? "-nowaves" : "") + ".txt";

        static float LargestSample(float[] buffer)
        {
            AudioListener.GetOutputData(buffer, 0);
            float m = 0f;
            for (int i = 0; i < buffer.Length; i++) m = Mathf.Max(m, Mathf.Abs(buffer[i]));
            return m;
        }

        /// <summary>
        /// Listens to the master output. Not run by the tests (it needs a player with an audio device): see HANDOFF.md.
        /// The bed's level over 18 s (two cycles of the sea) on each of the four beaches in turn (grève as launched, crique, la mer de lait, grande plage: the night comes
        /// before la grande plage so that the burst stays on the last, the loudest bed), then the hand's one-shots bursting at the top of a wave. About 100 s.
        /// </summary>
        IEnumerator RunSound(Args a)
        {
            var bed = Session.Dresser != null ? Session.Dresser.Ambient : null;
            var hand = Session.Sound;
            if (bed == null || hand == null) { Report(a, FailureReport(a.Mode, bed == null ? "no-bed" : "no-hand-sounds")); yield break; }
            bool opened = false;
            yield return Until(() => Session.Opening.Done, 20f, r => opened = r);
            if (!opened) { Report(a, FailureReport(a.Mode, "opening")); yield break; }
            yield return Until(() => Session.Opening.Ambient01 >= 1f, 10f, r => { });   // the opening's rise is over, or the first level would include it

            string missing = bed.Bank == null ? "no-bank" : string.Join(",", bed.Bank.Missing());
            if (missing == "") missing = "none";

            // The beaches by their report key (SoundBeachKeys), and the keys in the order they are visited: the night before la grande plage, which keeps the burst.
            var beachOf = new[] { Beach.GreveDuSoir, Beach.CriqueAuMole, Beach.GrandePlage, Beach.MerDeLait };
            var visit = new[] { 0, 1, 3, 2 };
            var levels = new float[4]; var waves = new int[4];
            string bedKind = "recorded";
            bool swapped = true;
            var buffer = new float[1024];
            foreach (int i in visit)
            {
                var beach = beachOf[i];
                if (Session.Switch.Current != beach)   // as in beach2: a switch the session's gates do not stand in front of; the app launches on la grève, so the first is a no-op
                {
                    bool requested = Session.RequestBeach(beach, true), up = false, fired = false;
                    if (requested) yield return Until(() => Session.Switch.Current == beach && Session.Switch.CurrentPhase == BeachSwitchLogic.Phase.Idle && bed.Beach == beach, 20f, r => up = r);
                    if (up) yield return Until(() => bed.LastWaveClip != null, WavesWaitSeconds, r => fired = r);
                    // the last wave's clip must be one of the new beach's own
                    bool mine = up && fired && bed.Bank != null && System.Array.IndexOf(bed.Bank.For(beach).Waves, bed.LastWaveClip) >= 0;
                    if (!mine) swapped = false;
                    yield return Until(() => Session.Opening.Ambient01 >= 1f, 10f, r => { });
                }
                if (!bed.Recorded && bedKind == "recorded") bedKind = "brown:" + SoundBeachKeys[i];

                // The bed alone: RMS of everything the listener heard over 18 s, every frame, channel 0; the waves that fired within the same window.
                double sumSquares = 0; long count = 0;
                int wavesBefore = bed.WavesPlayed;
                float t = 0f;
                while (t < BedSeconds)
                {
                    yield return null;
                    t += Time.unscaledDeltaTime;
                    AudioListener.GetOutputData(buffer, 0);
                    for (int k = 0; k < buffer.Length; k++) sumSquares += (double)buffer[k] * buffer[k];
                    count += buffer.Length;
                }
                levels[i] = RmsDb(sumSquares, count);
                waves[i] = bed.WavesPlayed - wavesBefore;
            }

            // Everything at once, on la grande plage (the loudest bed), starting just before a wave's top: a click, the creak, a rattle of twelve and a
            // full-speed stroke, the largest sample of the master over 1.5 s.
            // BeachSession.Update calls SetStroke(0) every frame when nothing is held, which would silence the stroke on the next frame: the session is
            // disabled for the window (it has no OnEnable/OnDisable; the dresser, the bed and HandSounds tick in their own Update) and restored in finally.
            float top = AmbientMix.NextWaveTop(Time.time);
            while (Time.time < top - 0.2f) yield return null;
            float peak = 0f;
            Session.enabled = false;
            try
            {
                hand.Click(); hand.Creak(); hand.Rattle(HandVoice.RattleMaxClicks); hand.SetStroke(1f, 0f);
                float t = 0f;
                bool released = false;
                while (t < PeakSeconds)
                {
                    yield return null;
                    t += Time.unscaledDeltaTime;
                    if (!released && t >= StrokeHoldSeconds) { hand.SetStroke(0f, 0f); released = true; }
                    peak = Mathf.Max(peak, LargestSample(buffer));
                }
                if (!released) hand.SetStroke(0f, 0f);
                // A frame hitch must not leave rattle clicks unfired when played is read: wait for them (bounded), the peak still tracked.
                float drained = 0f;
                while (hand.PendingClicks > 0 && drained < 3f)
                {
                    yield return null;
                    drained += Time.unscaledDeltaTime;
                    peak = Mathf.Max(peak, LargestSample(buffer));
                }
            }
            finally { Session.enabled = true; }
            int played = hand.Played;
            bool recordedAll = bedKind == "recorded";
            Report(a, SoundReport(bedKind, missing, levels, waves, swapped, bed.Restarts, peak, played, SoundOk(recordedAll, levels, waves, swapped, peak, played)));
        }

        // ---- evening mode (plan 19, Task 6) ----
        const float EveningSettleSeconds = 1.5f, EveningMinuteTolerance = 0.01f, FlashStepSeconds = 8f;

        /// <summary>The minutes of the grève's evening that the mode visits, and the names used in the report and in the capture files (no minus sign in a file name).</summary>
        public static readonly float[] EveningMinutes = { -10f, -4f, 0f, 1.7f, 5f, 12f, 25f, 38f };
        public static readonly string[] EveningLabels = { "m10", "m4", "0", "p1.7", "p5", "p12", "p25", "p38" };

        /// <summary>What the light said at one visit (the dresser's last <see cref="LightState"/>, and the minute the clock stood at).</summary>
        public struct EveningVisit { public float Minutes, Elevation, Lux, Flare, Ev, Fill, Stars, Lamp; }

        /// <summary>What the evening scenario saw. Fields not reached keep their defaults, which make <see cref="EveningReportOk"/> false.</summary>
        public struct EveningFacts
        {
            public EveningVisit[] Visits;                       // one per <see cref="EveningMinutes"/>, in order
            public Color FlashTint; public float FlashFlare;    // the sun disc's tint and flare at the flash's peak
            public float CriqueEv, CriqueStars, CriqueLamp; public bool CriqueOnEvening, CriqueClean;
            public string Failed;                               // the step that stopped the run, if one did
        }

        /// <summary>The tint is green when its g leads the largest of r and b by at least 0.3.</summary>
        public static bool FlashIsGreen(Color tint) => tint.g - Mathf.Max(tint.r, tint.b) >= 0.3f - 1e-4f;

        static bool Near(float a, float b, float tolerance) => Mathf.Abs(a - b) <= tolerance;

        /// <summary>
        /// The one decision behind ok= in evening.txt, and the name of the first thing wrong (null when ok): a step that stopped the run; "visits"; "minute:&lt;label&gt;"
        /// (a visit missed its minute by more than 0.01); "ev" (not 11 at -10, or it rose from one visit to the next); "flare" (1 at -10, 0 from +5 on: the sun's lux
        /// does not fall, its glow does); "lux" (above 0 everywhere and the same at -10 and +38: it is what lights the dusk sky); "lamp" (0 at -10, -4 and 0, 1 at +25 and +38);
        /// "stars" (0 at -10, above 0 at +25); "flash" (the disc tint green);
        /// "crique" (the other beach is not clean).
        /// </summary>
        public static (bool ok, string failed) EveningReportOk(EveningFacts f)
        {
            if (f.Failed != null) return (false, f.Failed);
            var v = f.Visits;
            if (v == null || v.Length != EveningMinutes.Length) return (false, "visits");
            for (int i = 0; i < v.Length; i++) if (!Near(v[i].Minutes, EveningMinutes[i], EveningMinuteTolerance)) return (false, "minute:" + EveningLabels[i]);
            if (!Near(v[0].Ev, LightState.ReferenceEv, 0.01f)) return (false, "ev");
            for (int i = 1; i < v.Length; i++) if (v[i].Ev > v[i - 1].Ev + 1e-3f) return (false, "ev");
            if (!Near(v[0].Flare, 1f, 0.01f)) return (false, "flare");
            for (int i = 4; i < v.Length; i++) if (!Near(v[i].Flare, 0f, 0.01f)) return (false, "flare");
            for (int i = 0; i < v.Length; i++) if (!(v[i].Lux > 0f)) return (false, "lux");
            if (!Near(v[0].Lux, v[v.Length - 1].Lux, 1f)) return (false, "lux");
            for (int i = 0; i < 3; i++) if (!Near(v[i].Lamp, 0f, 0.01f)) return (false, "lamp");
            for (int i = 6; i < 8; i++) if (!Near(v[i].Lamp, 1f, 0.01f)) return (false, "lamp");
            if (!Near(v[0].Stars, 0f, 1e-3f) || !(v[6].Stars > 0f)) return (false, "stars");
            if (!FlashIsGreen(f.FlashTint)) return (false, "flash");
            if (!f.CriqueClean) return (false, "crique");
            return (true, null);
        }

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it). A failed step or check is named just before ok=.</summary>
        public static string EveningReport(EveningFacts f, bool ok, string failed)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string F2(float x) => x.ToString("F2", inv);
            var sb = new System.Text.StringBuilder("mode=evening");
            if (f.Visits != null)
                for (int i = 0; i < f.Visits.Length && i < EveningLabels.Length; i++)
                {
                    var v = f.Visits[i]; string k = "\n" + EveningLabels[i] + ".";
                    sb.Append(k).Append("minutes=").Append(F2(v.Minutes)).Append(k).Append("elevation=").Append(F2(v.Elevation))
                      .Append(k).Append("lux=").Append(v.Lux.ToString("F0", inv)).Append(k).Append("flare=").Append(F2(v.Flare))
                      .Append(k).Append("ev=").Append(F2(v.Ev)).Append(k).Append("fill=").Append(F2(v.Fill))
                      .Append(k).Append("stars=").Append(F2(v.Stars)).Append(k).Append("lamp=").Append(F2(v.Lamp));
                }
            sb.Append("\nflash.tint=").Append(F2(f.FlashTint.r)).Append(',').Append(F2(f.FlashTint.g)).Append(',').Append(F2(f.FlashTint.b))
              .Append("\nflash.flare=").Append(F2(f.FlashFlare)).Append("\nflash.green=").Append(FlashIsGreen(f.FlashTint))
              .Append("\ncrique.ev=").Append(F2(f.CriqueEv)).Append("\ncrique.stars=").Append(F2(f.CriqueStars)).Append("\ncrique.lamp=").Append(F2(f.CriqueLamp))
              .Append("\ncrique.onEvening=").Append(f.CriqueOnEvening).Append("\ncrique.clean=").Append(f.CriqueClean);
            if (failed != null) sb.Append("\nfailed=").Append(failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        /// <summary>The fields the fps line gets for the evening: where the clock was put (none: left alone), its scale, and the minute it stood at when the count ended.</summary>
        public static string EveningFpsFields(float at, float scale, float end)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return " eveningAt=" + (float.IsNaN(at) ? "none" : at.ToString("F2", inv)) + " eveningScale=" + scale.ToString("F2", inv) + " eveningEnd=" + (float.IsNaN(end) ? "none" : end.ToString("F2", inv));
        }

        /// <summary>The fields the fps line ends with for the night (plan 25b): the clock's scale, and the minute it stood at when the count ended.</summary>
        public static string NightFpsFields(float scale, float end)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return " nightScale=" + scale.ToString("F2", inv) + " nightEnd=" + (float.IsNaN(end) ? "none" : end.ToString("F2", inv));
        }

        EveningFacts eveningFacts;

        /// <summary>
        /// The grève's evening, looked at minute by minute with the clock standing still, then a forced green flash, and la crique. Not run by the tests
        /// (it needs a player): see HANDOFF.md. Every wait is bounded; the clock's scale is put back on every path that returns through here.
        /// </summary>
        IEnumerator RunEvening(Args a)
        {
            eveningFacts = new EveningFacts { Visits = new EveningVisit[EveningMinutes.Length] };
            var dresser = Session.Dresser;
            try
            {
                yield return EveningScenario(a);
            }
            finally
            {
                if (dresser != null) { dresser.Evening.Scale = 1f; }
            }
            var verdict = EveningReportOk(eveningFacts);
            Report(a, EveningReport(eveningFacts, verdict.ok, verdict.failed));
        }

        IEnumerator EveningScenario(Args a)
        {
            var facts = eveningFacts;   // a struct: written back through the field at every exit
            var dresser = Session.Dresser;
            if (dresser == null) { facts.Failed = "no-dresser"; eveningFacts = facts; yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { facts.Failed = "opening"; eveningFacts = facts; yield break; }
            if (!dresser.OnEvening) { facts.Failed = "not-evening"; eveningFacts = facts; yield break; }   // the app launches on la grève, which has the evening
            var clock = dresser.Evening;

            clock.Scale = 0f;                       // the clock stands still while we look
            dresser.GreenFlashTonight = false;      // no flash tint in the visits
            for (int i = 0; i < EveningMinutes.Length; i++)
            {
                clock.Nudge(EveningMinutes[i] - clock.Minutes);   // the nudge asks for a write: the dresser makes it at its next Update
                yield return new WaitForSeconds(EveningSettleSeconds);
                Capture(a, "evening-" + EveningLabels[i] + ".png");
                var l = dresser.Light;
                facts.Visits[i] = new EveningVisit
                {
                    Minutes = clock.Minutes, Elevation = SunPath.ElevationDeg(clock.Minutes), Lux = l.SunLux, Flare = l.SunFlare,
                    Ev = l.ExposureEv, Fill = l.FillScale, Stars = l.StarsGain, Lamp = l.Lamp01,
                };
            }

            // A forced green flash: four real seconds before the last light, the clock running, until its peak.
            dresser.GreenFlashTonight = true;
            clock.Scale = 1f;
            clock.Nudge(SunPath.LastLightMinutes - 4f / 60f - clock.Minutes);
            bool peak = false;
            yield return Until(() => GreenFlash.Intensity(clock.Minutes) > 0.95f, FlashStepSeconds, r => peak = r);
            if (!peak) { facts.Failed = "flash"; eveningFacts = facts; yield break; }
            yield return null;   // one frame, so that the light is the peak's
            var fl = dresser.Light;
            facts.FlashTint = fl.SunDiscTint; facts.FlashFlare = fl.SunFlare;
            Capture(a, "evening-flash.png");
            yield return null;
            clock.Scale = 0f;
            dresser.GreenFlashTonight = false;

            // The other beach: its own light, nothing of the evening left on it.
            bool requested = Session.RequestBeach(Beach.CriqueAuMole, true), up = false, ready = false;
            if (!requested) { facts.Failed = "crique-request"; eveningFacts = facts; yield break; }
            yield return Until(() => Session.Switch.Current == Beach.CriqueAuMole && Session.Switch.CurrentPhase == BeachSwitchLogic.Phase.Idle, 20f, r => up = r);
            if (!up) { facts.Failed = "crique-switch"; eveningFacts = facts; yield break; }
            yield return Until(() => Session.Layout == null || Session.Layout.Ready, 20f, r => ready = r);
            if (!ready) { facts.Failed = "crique-layout"; eveningFacts = facts; yield break; }
            yield return new WaitForSeconds(1f);
            var cl = dresser.Light;
            facts.CriqueEv = cl.ExposureEv; facts.CriqueStars = cl.StarsGain; facts.CriqueLamp = cl.Lamp01; facts.CriqueOnEvening = dresser.OnEvening;
            facts.CriqueClean = !dresser.OnEvening && Near(cl.StarsGain, 0f, 1e-3f) && Near(cl.Lamp01, 0f, 1e-3f) && Near(cl.FillScale, 1f, 1e-3f)
                && Near(cl.ExposureEv, BeachPresets.For(Beach.CriqueAuMole).Light.ExposureEv, 0.01f);
            eveningFacts = facts;
        }

        // ---- night mode (plan 20, Task 8) and the beach flag ----

        /// <summary>The beach of a <c>-beach</c> key (greve, crique, grande, nuit: the sound mode's keys, case does not matter); false for anything else.</summary>
        public static bool TryBeachKey(string key, out Beach beach)
        {
            switch ((key ?? "").ToLowerInvariant())
            {
                case "greve": beach = Beach.GreveDuSoir; return true;
                case "crique": beach = Beach.CriqueAuMole; return true;
                case "grande": beach = Beach.GrandePlage; return true;
                case "nuit": beach = Beach.MerDeLait; return true;
            }
            beach = Beach.GreveDuSoir; return false;
        }

        /// <summary>The key the fps line carries: the beach asked for, or "greve" when none was (the app opens there).</summary>
        public static string FpsBeachKey(string asked) => string.IsNullOrEmpty(asked) ? "greve" : asked.ToLowerInvariant();

        /// <summary>Asks for a beach and waits (bounded) for the switch to be over and the tide laid; <paramref name="done"/> gets whether all of it happened.</summary>
        IEnumerator SwitchBeach(Beach beach, System.Action<bool> done)
        {
            bool up = false, ready = false;
            if (!Session.RequestBeach(beach, true)) { done(false); yield break; }   // bypasses the session's gates: nothing is held in a smoke run
            yield return Until(() => Session.Switch.Current == beach && Session.Switch.CurrentPhase == BeachSwitchLogic.Phase.Idle, 20f, r => up = r);
            if (up) yield return Until(() => Session.Layout == null || Session.Layout.Ready, 20f, r => ready = r);
            done(up && ready);
        }

        /// <summary>What the night scenario saw. Fields not reached keep their defaults, which make <see cref="NightReportOk"/> false.</summary>
        public struct NightFacts
        {
            public float Ev, Stars, Fill, Plankton;     // the light on la mer de lait (exposure, stars' gain, fill scale) and the film's plankton
            public bool Cube, GlowRenderer, OnEvening;  // the sky's space emission texture is set; the glow renderer exists and is on; the evening is on
            public bool Dome; public float Turn;        // the star dome exists and is visible; the night's clock in minutes, read after the scenario's waits (plan 25b)
            public Vector2 FarFocus;                    // the depth of field's far focus in force: start, end
            public int GlowAtSurge, GlowAfter, GlowUploads;   // sampled glowing texels at the best moment of a run-up, and at phase 0.85; uploads of the glow
            public int Sparks; public float SparkStrength;    // live sparks on the licked pebble, and its strength
            public Color RingsTint;                     // the rings' tint while a skipped stone's rings live
            public float GrevePlankton, GreveStars;     // back on la greve
            public bool GreveGlowRenderer, GreveOnEvening;
            public bool GreveDome;                      // back on la greve the dome has the evening star (PlanetGain 1) and the light's own gain
            public Vector2 GreveFarFocus;
            public Color GreveRingsTint;
            public string Failed;                       // the step that stopped the run, if one did
        }

        /// <summary>Blue is the largest component and leads red by at least 0.3.</summary>
        public static bool RingsAreBlue(Color tint) => tint.b >= tint.g && tint.b >= tint.r && tint.b - tint.r >= 0.3f - 1e-4f;

        /// <summary>Warm: red is not below blue.</summary>
        public static bool RingsAreWarm(Color tint) => tint.r >= tint.b;

        /// <summary>
        /// The one decision behind ok= in night.txt, and the name of the first thing wrong (null when ok): a step that stopped the run; then "ev" (not under 2), "stars" (not above 0),
        /// "cube", "dome" (no star dome, or not visible), "turn" (the night's clock still at 0), "plankton" (not 1), "glowRenderer", "farFocus" (end under 1000), "onEvening", "glow.atSurge" (under 20), "glow.after" (above a quarter of the surge's),
        /// "glow.uploads" (0), "sparks" (under 1), "sparkStrength" (0), "rings.blue"; then, back on la greve, "greve.plankton", "greve.glowRenderer", "greve.farFocus" (end 100 or more),
        /// "greve.onEvening", "greve.stars" (not 0), "greve.ringsWarm", "greve.dome" (the evening star is not in the dome, or its gain is not the light's).
        /// </summary>
        public static (bool ok, string failed) NightReportOk(NightFacts f)
        {
            if (f.Failed != null) return (false, f.Failed);
            if (!(f.Ev < 2f)) return (false, "ev");
            if (!(f.Stars > 0f)) return (false, "stars");
            if (!f.Cube) return (false, "cube");
            if (!f.Dome) return (false, "dome");
            if (!(f.Turn > 0f)) return (false, "turn");
            if (!Near(f.Plankton, 1f, 1e-3f)) return (false, "plankton");
            if (!f.GlowRenderer) return (false, "glowRenderer");
            if (!(f.FarFocus.y >= 1000f)) return (false, "farFocus");
            if (f.OnEvening) return (false, "onEvening");
            if (f.GlowAtSurge < 20) return (false, "glow.atSurge");
            if (f.GlowAfter > f.GlowAtSurge * 0.25f) return (false, "glow.after");
            if (!(f.GlowUploads > 0)) return (false, "glow.uploads");
            if (f.Sparks < 1) return (false, "sparks");
            if (!(f.SparkStrength > 0f)) return (false, "sparkStrength");
            if (!RingsAreBlue(f.RingsTint)) return (false, "rings.blue");
            if (!Near(f.GrevePlankton, 0f, 1e-3f)) return (false, "greve.plankton");
            if (f.GreveGlowRenderer) return (false, "greve.glowRenderer");
            if (!(f.GreveFarFocus.y < 100f)) return (false, "greve.farFocus");
            if (!f.GreveOnEvening) return (false, "greve.onEvening");
            if (!Near(f.GreveStars, 0f, 1e-3f)) return (false, "greve.stars");
            if (!RingsAreWarm(f.GreveRingsTint)) return (false, "greve.ringsWarm");
            if (!f.GreveDome) return (false, "greve.dome");
            return (true, null);
        }

        /// <summary>One key=value per line, <c>mode=night</c> first, ok= last (no trailing newline: <see cref="Report"/> adds it). A failed step or check is named just before ok=.</summary>
        public static string NightReport(NightFacts f, bool ok, string failed)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string F2(float x) => x.ToString("F2", inv);
            string Focus(Vector2 v) => v.x.ToString("F1", inv) + "/" + v.y.ToString("F1", inv);
            string Tint(Color c) => F2(c.r) + "," + F2(c.g) + "," + F2(c.b);
            var sb = new System.Text.StringBuilder("mode=night");
            sb.Append("\nev=").Append(F2(f.Ev)).Append("\nstars=").Append(F2(f.Stars)).Append("\ncube=").Append(f.Cube).Append("\ndome=").Append(f.Dome).Append("\nturn=").Append(F2(f.Turn)).Append("\nfill=").Append(F2(f.Fill))
              .Append("\nplankton=").Append(F2(f.Plankton)).Append("\nglowRenderer=").Append(f.GlowRenderer).Append("\nfarFocus=").Append(Focus(f.FarFocus))
              .Append("\nonEvening=").Append(f.OnEvening)
              .Append("\nglow.atSurge=").Append(f.GlowAtSurge).Append("\nglow.after=").Append(f.GlowAfter).Append("\nglow.uploads=").Append(f.GlowUploads)
              .Append("\nsparks=").Append(f.Sparks).Append("\nsparkStrength=").Append(F2(f.SparkStrength))
              .Append("\nrings.tint=").Append(Tint(f.RingsTint)).Append("\nrings.blue=").Append(RingsAreBlue(f.RingsTint))
              .Append("\ngreve.plankton=").Append(F2(f.GrevePlankton)).Append("\ngreve.glowRenderer=").Append(f.GreveGlowRenderer).Append("\ngreve.farFocus=").Append(Focus(f.GreveFarFocus))
              .Append("\ngreve.onEvening=").Append(f.GreveOnEvening).Append("\ngreve.stars=").Append(F2(f.GreveStars)).Append("\ngreve.ringsWarm=").Append(RingsAreWarm(f.GreveRingsTint))
              .Append("\ngreve.dome=").Append(f.GreveDome);
            if (failed != null) sb.Append("\nfailed=").Append(failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        /// <summary>
        /// Texels of the film whose glow at <paramref name="now"/> is above <paramref name="threshold"/>, sampling every 4th column and every 2nd row (a cheap eighth of them).
        /// </summary>
        public static int CountGlowing(ShoreFilm film, float now, float threshold = 0.1f)
        {
            if (film == null) return 0;
            int n = 0;
            for (int r = 0; r < film.Height; r += 2)
                for (int c = 0; c < film.Width; c += 4)
                    if (film.Glow(c, r, now) > threshold) n++;
            return n;
        }

        const float NightGlowSeconds = 1f, NightLickSeconds = 2.5f, NightRingsSeconds = 6f, NightSettleSeconds = 1f, NightSavedGlowTexels = 20;

        NightFacts nightFacts;

        static float SurgePhase() => Mathf.Repeat(Time.time / SeaSurge.PeriodSeconds, 1f);

        /// <summary>The scenario fills <see cref="nightFacts"/>, stops at the first step that times out or is refused (naming it in Failed), and the report follows. Not run by the tests: see HANDOFF.md.</summary>
        IEnumerator RunNight(Args a)
        {
            nightFacts = new NightFacts();
            yield return NightScenario(a);
            var verdict = NightReportOk(nightFacts);
            Report(a, NightReport(nightFacts, verdict.ok, verdict.failed));
        }

        static ShoreFilmView FilmOf(BeachDresser d) => d != null && d.Wetness != null ? d.Wetness.Film : null;

        static Vector2 FarFocusOf(BeachDresser d)
        {
            if (d == null || d.Volume == null || !d.Volume.profile.TryGet<UnityEngine.Rendering.HighDefinition.DepthOfField>(out var dof)) return Vector2.zero;
            return new Vector2(dof.farFocusStart.value, dof.farFocusEnd.value);
        }

        IEnumerator NightScenario(Args a)
        {
            var dresser = Session.Dresser;
            if (dresser == null || Session.Rings == null) { nightFacts.Failed = "wiring"; yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { nightFacts.Failed = "opening"; yield break; }

            // 1. Off to la mer de lait.
            yield return SwitchBeach(Beach.MerDeLait, r => ok = r);
            if (!ok) { nightFacts.Failed = "switch"; yield break; }
            yield return new WaitForSeconds(NightSettleSeconds);

            // 2. The light.
            var light = dresser.Light;
            var filmView = FilmOf(dresser);
            if (filmView == null || filmView.Film == null) { nightFacts.Failed = "film"; yield break; }
            nightFacts.Ev = light.ExposureEv; nightFacts.Stars = light.StarsGain; nightFacts.Fill = light.FillScale;
            nightFacts.Plankton = filmView.Plankton;
            nightFacts.GlowRenderer = filmView.GlowRenderer != null && filmView.GlowRenderer.enabled;
            nightFacts.FarFocus = FarFocusOf(dresser);
            nightFacts.OnEvening = dresser.OnEvening;
            nightFacts.Dome = dresser.Stars != null && dresser.Stars.Visible && dresser.Stars.HasStars;   // seen, with a material and more than the planet to draw
            nightFacts.Cube = dresser.Volume != null && dresser.Volume.profile.TryGet<UnityEngine.Rendering.HighDefinition.PhysicallyBasedSky>(out var pbr) && pbr.spaceEmissionTexture.value != null;

            // 3. The plankton: from the moment the sea starts to rise, over the whole run-up plus a second; then again once the sea has gone down for a while.
            float previous = SurgePhase(), waited = 0f; bool crossed = false;
            while (waited < SeaSurge.PeriodSeconds + 2f)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                float phase = SurgePhase();
                if (phase < previous) { crossed = true; break; }
                previous = phase;
            }
            if (!crossed) { nightFacts.Failed = "surge"; yield break; }
            var glow = filmView.Film;
            float sampled = 0f, window = SeaSurge.RiseFraction * SeaSurge.PeriodSeconds + NightGlowSeconds; bool saved = false; int best = 0;
            while (sampled < window)
            {
                int count = CountGlowing(glow, Time.time);
                if (count > best) best = count;
                if (!saved && count > NightSavedGlowTexels) { saved = true; Capture(a, "night-surge.png"); }
                yield return null;
                sampled += Time.unscaledDeltaTime;
            }
            nightFacts.GlowAtSurge = best;
            yield return Until(() => SurgePhase() >= 0.85f, SeaSurge.PeriodSeconds + 2f, r => ok = r);
            if (!ok) { nightFacts.Failed = "glow.after"; yield break; }
            nightFacts.GlowAfter = CountGlowing(glow, Time.time);
            nightFacts.GlowUploads = filmView.GlowUploads;

            // 4. The lick: the nearest stone, as the lick mode does.
            var layout = Session.Layout;
            var centre = new Vector3(0f, 0f, layout != null ? (layout.MinZ + layout.MaxZ) * 0.5f : 0.9f);
            var pebble = layout != null ? NearestReady(layout.Pebbles, centre, FoundKind.Pebble) : null;
            if (pebble == null) { nightFacts.Failed = "no-pebble"; yield break; }
            bool holding = false;
            yield return PickAndHold(pebble, r => holding = r);
            if (!holding) { nightFacts.Failed = "holding"; yield break; }
            Session.Lick();
            yield return new WaitForSeconds(NightLickSeconds);
            var held = Session.HeldView;
            nightFacts.Sparks = held != null && held.Sparks != null ? held.Sparks.Alive : 0;
            nightFacts.SparkStrength = held != null ? held.SparkStrength : 0f;
            Capture(a, "night-lick.png");
            yield return new WaitForEndOfFrame();   // the capture is taken at the end of this frame: the throw must not start inside it

            // 5. The throw, and the rings it leaves.
            yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding, StepSeconds, r => ok = r);   // a throw is refused while the tongue is still passing
            if (!ok) { nightFacts.Failed = "lick-end"; yield break; }
            if (!Session.Throw(new Vector2(StrongFlickPx, 0f))) { nightFacts.Failed = "throw"; yield break; }
            yield return Until(() => Session.Rings.Live >= 1, NightRingsSeconds, r => ok = r);
            nightFacts.RingsTint = Session.Rings.Tint;
            if (!ok) { nightFacts.Failed = "rings"; yield break; }
            Capture(a, "night.png");
            yield return UntilSkimmingEnds(FlightSeconds + RingsSeconds, r => ok = r);   // a flight that does not end in time is not a night fact: the switch below does not need it
            nightFacts.Turn = dresser.Night.Minutes;   // after every wait of the night: the sky has turned

            // 6. Back to la greve: nothing of the night stays.
            yield return SwitchBeach(Beach.GreveDuSoir, r => ok = r);
            if (!ok) { nightFacts.Failed = "back"; yield break; }
            yield return new WaitForSeconds(NightSettleSeconds);
            var back = FilmOf(dresser);
            nightFacts.GrevePlankton = back != null ? back.Plankton : -1f;
            nightFacts.GreveGlowRenderer = back != null && back.GlowRenderer != null && back.GlowRenderer.enabled;
            nightFacts.GreveFarFocus = FarFocusOf(dresser);
            nightFacts.GreveOnEvening = dresser.OnEvening;
            nightFacts.GreveStars = dresser.Light.StarsGain;
            nightFacts.GreveRingsTint = Session.Rings.Tint;
            nightFacts.GreveDome = dresser.Stars != null && Near(dresser.Stars.PlanetGain, 1f, 1e-3f) && Near(dresser.Stars.Gain, dresser.Light.StarsGain, 1e-3f);
        }

        // ---- throw mode (plan 18, Task 7) ----
        const float FlightSeconds = 20f, RingsSeconds = 5f, GazeBackSeconds = 3f, StepSeconds = 10f;
        const float StrongFlickPx = 4500f, WeakFlickPx = 1900f, WorstFrameLimitMs = 40f, GazeOutMin = 0.9f;

        /// <summary>What the throw scenario saw. Fields not reached keep their defaults, which make <see cref="ThrowOk"/> false.</summary>
        public struct ThrowFacts
        {
            public bool Thrown;               // the first throw (polished, 4500 px/s) was accepted
            public float Quality;             // its SkimTraits quality
            public float FirstTouchZ;         // where it first touched the water (NaN: it never did)
            public int Skips;                 // Skipped events of that flight
            public string End;                // Sank, OnSand, Fluttered, flying or none
            public int Rings, Ticks;          // rings shown and one-shots played during that flight and the rings' life
            public int HeldFrames;            // frames in which the hand held something during it (must be 0)
            public float Gaze;                // the largest SeaGaze.Out01 seen (must exceed 0.9)
            public bool GazeBack;             // 0 again within 3 s of everything having ended
            public float WorstFrameMs;        // the longest unscaled frame from the throw to the end
            public bool SecondThrown;         // the weak throw (1900 px/s, unpolished) was accepted
            public string SecondEnd;
            public bool KeptThrown;           // a kept pebble, taken out of the bag, was thrown
            public int KeptInBag;             // views of it in the bag plus kept records: must be 0
            public int KeptReleased;          // records in the file's released list: 1; -1 when the file could not be read
            public bool BagClosed;
            public int LineShown;             // the skip line's Shown when the first throw had sunk: 1 (the sink alone)
            public int LineAtPick;            // lines the second pick showed (Shown after it minus before it): must be 0, the line is for sinks only
            public int Best;                  // Session.Data.bestSkips at that moment: the first throw's skips
            public int BestSaved;             // bestSkips in the save file at that same moment (read from disk): exactly the first throw's skips
            public string AtEnd;              // clear, held or flying
            public string Failed;             // the step that stopped the run, if one did
        }

        /// <summary>Both throws happened and the first sank after at least one skip, with a ring and a tick for each touch (skips + 1), the hand never holding
        /// during the flight, the weak throw ended on the water or the sand, the bag closed, nothing held or flying at the end, the kept pebble released in the file and out of the bag, no frame of 40 ms, the eye out past 0.9 and back.</summary>
        public static bool ThrowOk(ThrowFacts f)
            => f.Failed == null && f.Thrown && f.SecondThrown && f.KeptThrown
            && f.BagClosed && (f.SecondEnd == "Sank" || f.SecondEnd == "OnSand")
            && f.End == "Sank" && f.Skips >= 1 && f.Rings >= f.Skips + 1 && f.Ticks >= f.Skips + 1
            && f.HeldFrames == 0 && f.AtEnd == "clear"
            && f.KeptReleased == 1 && f.KeptInBag == 0
            && f.LineShown >= 1 && f.LineAtPick == 0 && f.Best == f.Skips && f.BestSaved == f.Skips
            && f.WorstFrameMs < WorstFrameLimitMs
            && f.Gaze > GazeOutMin && f.GazeBack;

        /// <summary>One key=value per line, ending in ok= (no trailing newline). A failed step is named just before ok=.</summary>
        public static string ThrowReport(ThrowFacts f, bool ok)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("mode=throw");
            sb.Append("\nthrown=").Append(f.Thrown)
              .Append("\nquality=").Append(f.Quality.ToString("F2", inv))
              .Append("\nfirstTouchZ=").Append(float.IsNaN(f.FirstTouchZ) ? "none" : f.FirstTouchZ.ToString("F2", inv))
              .Append("\nskips=").Append(f.Skips)
              .Append("\nend=").Append(f.End)
              .Append("\nrings=").Append(f.Rings)
              .Append("\nticks=").Append(f.Ticks)
              .Append("\nheld=").Append(f.HeldFrames == 0 ? "none" : f.HeldFrames + "frames")
              .Append("\ngaze=").Append(f.Gaze.ToString("F2", inv))
              .Append("\ngazeBack=").Append(f.GazeBack)
              .Append("\nworstFrameMs=").Append(f.WorstFrameMs.ToString("F1", inv))
              .Append("\nsecond.thrown=").Append(f.SecondThrown)
              .Append("\nsecond.end=").Append(f.SecondEnd)
              .Append("\nkept.thrown=").Append(f.KeptThrown)
              .Append("\nkept.inBag=").Append(f.KeptInBag)
              .Append("\nkept.released=").Append(f.KeptReleased)
              .Append("\nline.shown=").Append(f.LineShown)
              .Append("\nline.atPick=").Append(f.LineAtPick)
              .Append("\nbest=").Append(f.Best)
              .Append("\nbest.saved=").Append(f.BestSaved)
              .Append("\nbagClosed=").Append(f.BagClosed)
              .Append("\natEnd=").Append(f.AtEnd);
            if (f.Failed != null) sb.Append("\nfailed=").Append(f.Failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        /// <summary>What one throw's events said (the scenario subscribes to the session's <see cref="ThrownThings"/>).</summary>
        sealed class Tally
        {
            public int Skips; public bool Sank; public string Landed; public float FirstZ = float.NaN;
            public string End => Sank ? "Sank" : Landed ?? "none";
        }

        ThrowFacts throwFacts;

        static void DeleteStaleSave(string path)
        {
            try { foreach (var stale in new[] { path, path + ".v1" }) if (File.Exists(stale)) File.Delete(stale); }
            catch (System.Exception e) { Debug.LogWarning("[Smoke] stale save not deleted: " + e.Message); }
        }

        /// <summary>The scenario fills <see cref="throwFacts"/>, stops at the first step that times out or is refused (naming it in Failed), and the report follows.</summary>
        IEnumerator RunThrow(Args a)
        {
            throwFacts = new ThrowFacts { FirstTouchZ = float.NaN, End = "none", SecondEnd = "none", KeptReleased = -1, AtEnd = "unread" };
            yield return ThrowScenario(a);
            Report(a, ThrowReport(throwFacts, ThrowOk(throwFacts)));
        }

        /// <summary>Nothing flying and no ring left, or the bound reached; true when it ended.</summary>
        IEnumerator UntilSkimmingEnds(float bound, System.Action<bool> ended)
        {
            yield return Until(() => Session.Thrown.InFlight == 0 && Session.Rings.Live == 0, bound, ended);
        }

        IEnumerator ThrowScenario(Args a)
        {
            var things = Session.Thrown; var rings = Session.Rings; var hand = Session.Sound; var bag = Session.Satchel; var layout = Session.Layout;
            var gaze = GetComponent<SeaGaze>();
            var line = Session.Skips;
            if (things == null || rings == null || hand == null || bag == null || layout == null || gaze == null || line == null) { throwFacts.Failed = "wiring"; yield break; }
            if (!SavesInside(Session.SatchelPath, a.OutDir)) { throwFacts.Failed = "not-redirected"; yield break; }   // the scenario keeps and releases: never on a save it did not start empty
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { throwFacts.Failed = "opening"; yield break; }

            var first = new Tally(); var second = new Tally(); var current = first;
            void OnSkipped(Vector3 at, int index, float speed) { current.Skips++; if (float.IsNaN(current.FirstZ)) current.FirstZ = at.z; }
            void OnSank(Vector3 at, int skips, float speed) { current.Sank = true; if (float.IsNaN(current.FirstZ)) current.FirstZ = at.z; }
            void OnLanded(Transform body, Vector3 at, SkimEnd end) { current.Landed = end.ToString(); }
            things.Skipped += OnSkipped; things.Sank += OnSank; things.Landed += OnLanded;
            try
            {
                // 1. The nearest ready pebble, polished right through, thrown hard.
                var centre = new Vector3(0f, 0f, (layout.MinZ + layout.MaxZ) * 0.5f);
                var pebble = NearestReady(layout.Pebbles, centre, FoundKind.Pebble);
                if (pebble == null) { throwFacts.Failed = "no-pebble"; yield break; }
                bool holding = false;
                yield return PickAndHold(pebble, r => holding = r);
                if (!holding) { throwFacts.Failed = "holding"; yield break; }
                pebble.State.Polish(60f);
                throwFacts.Quality = SkimTraits.For(FoundKind.Pebble, pebble.Size, pebble.State.Smoothness).Quality;

                int ticks0 = hand.Played, rings0 = rings.Shown;
                throwFacts.Thrown = Session.Throw(new Vector2(StrongFlickPx, 0f));
                if (!throwFacts.Thrown) { throwFacts.Failed = "throw"; yield break; }
                float worst = 0f, gazeMax = 0f, t = 0f; int heldFrames = 0;
                while (t < FlightSeconds + RingsSeconds && (things.InFlight > 0 || rings.Live > 0))
                {
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    t += dt; worst = Mathf.Max(worst, dt * 1000f);
                    if (Session.Held != null) heldFrames++;
                    gazeMax = Mathf.Max(gazeMax, gaze.Out01);
                }
                throwFacts.Skips = first.Skips; throwFacts.FirstTouchZ = first.FirstZ;
                throwFacts.End = things.InFlight > 0 ? "flying" : first.End;
                throwFacts.Rings = rings.Shown - rings0; throwFacts.Ticks = hand.Played - ticks0;
                throwFacts.LineShown = line.Shown; throwFacts.Best = Session.Data.bestSkips;   // the sink alone; the best this very throw made
                // The file as it lies on disk right now: later saves (the keep, the release) would write the memory and hide a missing save at the sink.
                try { throwFacts.BestSaved = JsonUtility.FromJson<SatchelData>(File.ReadAllText(Session.SatchelPath)).bestSkips; }
                catch (System.Exception e) { Debug.LogWarning("[Smoke] satchel file not read back at the sink: " + e.Message); throwFacts.BestSaved = -1; }
                throwFacts.HeldFrames = heldFrames; throwFacts.WorstFrameMs = worst; throwFacts.Gaze = gazeMax;
                yield return Until(() => gaze.Out01 <= 0f, GazeBackSeconds, r => throwFacts.GazeBack = r);

                // 2. A second pebble, unpolished, thrown weakly.
                var others = new System.Collections.Generic.List<FoundView>();
                foreach (var v in layout.Pebbles) if (v != null && v != pebble) others.Add(v);
                var next = NearestReady(others, centre, FoundKind.Pebble);
                if (next == null) { throwFacts.Failed = "no-second-pebble"; yield break; }
                int shownBeforePick = line.Shown;
                yield return PickAndHold(next, r => holding = r);
                throwFacts.LineAtPick = line.Shown - shownBeforePick;
                if (!holding) { throwFacts.Failed = "second-holding"; yield break; }
                current = second;
                throwFacts.SecondThrown = Session.Throw(new Vector2(WeakFlickPx, 0f));
                if (!throwFacts.SecondThrown) { throwFacts.Failed = "second-throw"; yield break; }
                yield return UntilSkimmingEnds(FlightSeconds + RingsSeconds, r => ok = r);
                throwFacts.SecondEnd = things.InFlight > 0 ? "flying" : second.End;

                // 3. In the smoke's own save: keep a pebble, open the bag, pick it, throw it out of the bag.
                others.Clear();
                foreach (var v in layout.Pebbles) if (v != null && v != pebble && v != next) others.Add(v);
                var third = NearestReady(others, centre, FoundKind.Pebble);
                if (third == null) { throwFacts.Failed = "no-third-pebble"; yield break; }
                yield return PickAndHold(third, r => holding = r);
                if (!holding) { throwFacts.Failed = "keep-holding"; yield break; }
                Session.Keep();
                yield return Until(() => Session.Logic.Current == SessionLogic.State.Beach && Session.Held == null && Session.Data.kept.Count == 1, StepSeconds, r => ok = r);
                if (!ok) { throwFacts.Failed = "keep"; yield break; }
                if (!bag.Toggle(true)) { throwFacts.Failed = "open"; yield break; }
                yield return Until(() => bag.State.Current == SatchelLogic.State.Open && !bag.State.Gliding && bag.View.Views.Count > 0 && bag.View.Views[0].Ready, StepSeconds, r => ok = r);   // a slow bake of the kept pebble is waited for
                if (!ok) { throwFacts.Failed = "glide"; yield break; }
                var kept = bag.View.Views[0];
                Session.Pick(kept);
                yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding && kept.Ready && Session.Held != null && Session.Held.FromSatchel, StepSeconds, r => ok = r);
                if (!ok) { throwFacts.Failed = "kept-holding"; yield break; }
                throwFacts.KeptThrown = Session.Throw(new Vector2(StrongFlickPx, 0f));
                if (!throwFacts.KeptThrown) { throwFacts.Failed = "kept-throw"; yield break; }
                yield return Until(() => bag.State.Current == SatchelLogic.State.Closed, StepSeconds, r => throwFacts.BagClosed = r);

                int inBag = Session.Data.kept.Count;
                var views = bag.View.Views;
                for (int i = 0; i < views.Count; i++) if (views[i] == kept) inBag++;
                throwFacts.KeptInBag = inBag;
                // The file as it lies on disk, read as text, not the session's memory: the record must have been saved before the flight.
                try
                {
                    var onDisk = JsonUtility.FromJson<SatchelData>(File.ReadAllText(Session.SatchelPath));
                    throwFacts.KeptReleased = onDisk.released.Count;
                }
                catch (System.Exception e) { Debug.LogWarning("[Smoke] satchel file not read back: " + e.Message); }

                yield return UntilSkimmingEnds(FlightSeconds + RingsSeconds, r => ok = r);
                throwFacts.AtEnd = Session.Held != null ? "held" : things.InFlight > 0 ? "flying" : "clear";
            }
            finally { things.Skipped -= OnSkipped; things.Sank -= OnSank; things.Landed -= OnLanded; }
        }

        // ---- reveal and glass modes (plan 21, Task 8) and the thing the held fps run shows ----

        /// <summary>The four things the held fps run can show (<c>-thing</c>), as typed in lower case; empty asks for a pebble.</summary>
        public static string ThingKey(string asked) => string.IsNullOrEmpty(asked) ? "pebble" : asked.ToLowerInvariant();

        /// <summary>pebble (or nothing), ring, hole or glass, case does not matter; false for anything else.</summary>
        public static bool TryThing(string asked, out string thing)
        {
            thing = ThingKey(asked);
            return thing == "pebble" || thing == "ring" || thing == "hole" || thing == "glass";
        }

        /// <summary>The reveals the smoke looks for, in the order of the report's keys.</summary>
        static readonly PebbleReveal[] RevealOrder = { PebbleReveal.QuartzRing, PebbleReveal.Garnets, PebbleReveal.Fossil, PebbleReveal.Hole };
        public static readonly string[] RevealKinds = { "ring", "garnets", "fossil", "hole" };
        /// <summary>The glass colours in the order of the report's keys (the enum's own).</summary>
        static readonly GlassColour[] GlassOrder = { GlassColour.BottleGreen, GlassColour.SeaFoam, GlassColour.Amber, GlassColour.Cobalt };

        const string RevealTemplate = "RevealLayered", GlassTemplate = "GlassLayered";
        const int RevealSearchSeeds = 3000, GlassSearchSeeds = 400;
        const float RevealShownMin = 0.9f, HoleOpenMin = 0.99f, FlatRestTolerance = 1e-3f;
        const float PolishStepSeconds = 2f, PolishMid = 0.6f, PolishEnd = 0.99f;

        /// <summary>
        /// Pure: the first key, seed 1 upward, that draws each reveal on this beach under the current pebble generator (index: ring, garnets, fossil, hole);
        /// null where none shows up within <paramref name="maxSeed"/>. The shape library must be loaded (<see cref="FoundGenerators.PrepareAll"/>). Any thread.
        /// </summary>
        public static FoundKey?[] FirstRevealKeys(Beach beach, int maxSeed)
        {
            var gen = (PebbleGeneratorV4)FoundGenerators.Get(FoundGenerators.CurrentPebble);
            var found = new FoundKey?[RevealOrder.Length];
            int missing = found.Length;
            for (int seed = 1; seed <= maxSeed && missing > 0; seed++)
            {
                var key = new FoundKey(seed, FoundGenerators.CurrentPebble, beach);
                var reveal = gen.RevealOf(key);
                int i = System.Array.IndexOf(RevealOrder, reveal);
                if (i >= 0 && !found[i].HasValue) { found[i] = key; missing--; }
            }
            return found;
        }

        /// <summary>Pure: the first key, seed 1 upward, of each glass colour (index: the colour's enum value); null where none shows up within <paramref name="maxSeed"/>. Any thread.</summary>
        public static FoundKey?[] FirstGlassKeys(Beach beach, int maxSeed)
        {
            var gen = FoundGenerators.Get(FoundGenerators.CurrentGlass);
            var found = new FoundKey?[GlassOrder.Length];
            int missing = found.Length;
            for (int seed = 1; seed <= maxSeed && missing > 0; seed++)
            {
                var key = new FoundKey(seed, FoundGenerators.CurrentGlass, beach);
                int i = (int)((GlassLook)gen.Build(key).Look).Colour;
                if (!found[i].HasValue) { found[i] = key; missing--; }
            }
            return found;
        }

        /// <summary>
        /// Pure: the mean of the layer mask's R (0..1) over the mask texels whose relief texel is not zero, that is, how much of what is hidden shows. The mask holds
        /// <paramref name="bytesPerTexel"/> bytes a texel, R first, <paramref name="maskSize"/> square; the relief is <paramref name="reliefSize"/> square and is read the way
        /// <see cref="RevealRecipe.WriteLayerMask"/> reads it. -1 when nothing is hidden or a map is missing: a quiet 0 would pass for "not shown".
        /// </summary>
        public static float ShownMean(byte[] mask, int bytesPerTexel, int maskSize, byte[] relief, int reliefSize)
        {
            if (mask == null || relief == null || bytesPerTexel < 1 || maskSize < 1 || reliefSize < 1 || mask.Length < maskSize * maskSize * bytesPerTexel || relief.Length < reliefSize * reliefSize) return -1f;
            double sum = 0.0; int count = 0;
            for (int y = 0; y < maskSize; y++)
            {
                int sy = Mathf.Min(reliefSize - 1, (int)((y + 0.5f) * reliefSize / maskSize));
                for (int x = 0; x < maskSize; x++)
                {
                    int sx = Mathf.Min(reliefSize - 1, (int)((x + 0.5f) * reliefSize / maskSize));
                    if (relief[sy * reliefSize + sx] == 0) continue;
                    sum += mask[(y * maskSize + x) * bytesPerTexel] / 255.0;
                    count++;
                }
            }
            return count > 0 ? (float)(sum / count) : -1f;
        }

        /// <summary>What the reveal scenario saw, one entry per kind in <see cref="RevealKinds"/> order. Fields not reached keep their defaults, which make <see cref="RevealOk"/> false.</summary>
        public struct RevealFacts
        {
            public string[] Keys;                  // the key shown for each kind, as text
            public string[] Template;              // the template of its material
            public bool[] Keywords;                // the held material has _LAYEREDLIT_3_LAYERS and _ALPHATEST_ON (a keyword ships only if the saved template carries it)
            public bool[] Inner;                   // the held material's _BaseColorMap1 is its own, not the stone's _BaseColorMap0
            public float[] ShownRest, ShownPolished;   // mean R of the layer mask over the hidden texels, at rest and polished to 0.99
            public float HoleCutoffRest, HoleCutoffPolished;   // the pierced stone's _AlphaCutoff
            public float KeptShown;                // the same mean, on the kept ring read again in the bag
            public string Failed;                  // the step that stopped the run, if one did
        }

        /// <summary>
        /// The one decision behind ok= in reveal.txt, and the name of the first thing wrong (null when ok): a step that stopped the run; "kinds" (not four of each);
        /// then, kind by kind, "template.&lt;kind&gt;" (not RevealLayered), "shown.&lt;kind&gt;.rest" (not 0: nothing shows at rest) and "shown.&lt;kind&gt;.polished" (not above 0.9);
        /// "hole.cutoff.rest" (not 0), "hole.cutoff.polished" (not above 0.99), "kept.shown" (not above 0.9). Per kind, after its template: "keywords.&lt;kind&gt;" and "inner.&lt;kind&gt;".
        /// </summary>
        public static (bool ok, string failed) RevealOk(RevealFacts f)
        {
            if (f.Failed != null) return (false, f.Failed);
            int n = RevealKinds.Length;
            if (f.Template == null || f.ShownRest == null || f.ShownPolished == null || f.Template.Length != n || f.ShownRest.Length != n || f.ShownPolished.Length != n) return (false, "kinds");
            if (f.Keywords == null || f.Inner == null || f.Keywords.Length != n || f.Inner.Length != n) return (false, "kinds");
            for (int i = 0; i < n; i++)
            {
                if (f.Template[i] != RevealTemplate) return (false, "template." + RevealKinds[i]);
                if (!f.Keywords[i]) return (false, "keywords." + RevealKinds[i]);
                if (!f.Inner[i]) return (false, "inner." + RevealKinds[i]);
                if (!Near(f.ShownRest[i], 0f, FlatRestTolerance)) return (false, "shown." + RevealKinds[i] + ".rest");
                if (!(f.ShownPolished[i] > RevealShownMin)) return (false, "shown." + RevealKinds[i] + ".polished");
            }
            if (!Near(f.HoleCutoffRest, 0f, FlatRestTolerance)) return (false, "hole.cutoff.rest");
            if (!(f.HoleCutoffPolished > HoleOpenMin)) return (false, "hole.cutoff.polished");
            if (!(f.KeptShown > RevealShownMin)) return (false, "kept.shown");
            return (true, null);
        }

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it). A failed step or check is named just before ok=.</summary>
        public static string RevealReport(RevealFacts f, bool ok, string failed)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("mode=reveal");
            for (int i = 0; i < RevealKinds.Length; i++)
            {
                string k = RevealKinds[i];
                if (f.Keys != null && i < f.Keys.Length && f.Keys[i] != null) sb.Append("\nkey.").Append(k).Append('=').Append(f.Keys[i]);
                if (f.Template != null && i < f.Template.Length && f.Template[i] != null) sb.Append("\ntemplate.").Append(k).Append('=').Append(f.Template[i]);
                if (f.ShownRest != null && i < f.ShownRest.Length) sb.Append("\nshown.").Append(k).Append(".rest=").Append(f.ShownRest[i].ToString("F2", inv));
                if (f.ShownPolished != null && i < f.ShownPolished.Length) sb.Append("\nshown.").Append(k).Append(".polished=").Append(f.ShownPolished[i].ToString("F2", inv));
            }
            sb.Append("\nhole.cutoff.rest=").Append(f.HoleCutoffRest.ToString("F3", inv)).Append("\nhole.cutoff.polished=").Append(f.HoleCutoffPolished.ToString("F3", inv))
              .Append("\nkept.shown=").Append(f.KeptShown.ToString("F2", inv))
              .Append("\nkeywords=").Append(AllTrue(f.Keywords)).Append("\ninner=").Append(AllTrue(f.Inner));
            if (failed != null) sb.Append("\nfailed=").Append(failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        /// <summary>
        /// Whether a diffusion profile the app registers has a hash, as a float (how a material stores it), equal to this one. It looks in HDRP's default volume profile (what a build ships),
        /// then in the volume manager's stack if that holds a list: HDRP evaluates a stack per camera, so the manager's own stack is empty. HDRP keeps the hash in an internal field,
        /// read by reflection; a build that no longer finds it answers false, which the report names.
        /// </summary>
        internal static bool VolumeRegistersProfile(float materialHash, out bool reflectionFailed)
        {
            reflectionFailed = false;
            if (materialHash == 0f) return false;
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var profileField = typeof(UnityEngine.Rendering.HighDefinition.DiffusionProfileSettings).GetField("profile", any);
            var hashField = profileField?.FieldType.GetField("hash", any);
            if (hashField == null) { reflectionFailed = true; return false; }
            foreach (var profiles in RegisteredDiffusionProfileLists())
            {
                foreach (var settings in profiles)
                {
                    if (settings == null) continue;
                    var data = profileField.GetValue(settings);
                    if (data == null) continue;
                    uint hash = (uint)hashField.GetValue(data);
                    if (System.BitConverter.SingleToInt32Bits(materialHash) == unchecked((int)hash)) return true;
                }
            }
            return false;
        }

        /// <summary>The diffusion profile arrays the app registers: the default volume profile's first, then the volume manager's stack when it holds one. Missing settings, profile, component or array are skipped.</summary>
        static System.Collections.Generic.List<UnityEngine.Rendering.HighDefinition.DiffusionProfileSettings[]> RegisteredDiffusionProfileLists()
        {
            var lists = new System.Collections.Generic.List<UnityEngine.Rendering.HighDefinition.DiffusionProfileSettings[]>();
            var defaults = GraphicsSettings.GetRenderPipelineSettings<UnityEngine.Rendering.HighDefinition.HDRPDefaultVolumeProfileSettings>();
            var defaultProfile = defaults != null ? defaults.volumeProfile : null;
            if (defaultProfile != null && defaultProfile.TryGet<UnityEngine.Rendering.HighDefinition.DiffusionProfileList>(out var defaultList) && defaultList != null)
            {
                var value = defaultList.diffusionProfiles.value;
                if (value != null) lists.Add(value);
            }
            var stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            var stackList = stack != null ? stack.GetComponent<UnityEngine.Rendering.HighDefinition.DiffusionProfileList>() : null;
            var stackValue = stackList != null ? stackList.diffusionProfiles.value : null;
            if (stackValue != null) lists.Add(stackValue);
            return lists;
        }

        static bool AllTrue(bool[] values)
        {
            if (values == null || values.Length == 0) return false;
            foreach (var v in values) if (!v) return false;
            return true;
        }

        /// <summary>What the glass scenario saw, one entry per colour in the enum's order. Fields not reached keep their defaults, which make <see cref="GlassOk"/> false.</summary>
        public struct GlassFacts
        {
            public string Kind, Template;
            public bool Translucent;         // _MaterialID 5 and the transmission keyword on
            public bool ProfileReflectionFailed;   // HDRP's hash field was not found by reflection: the profile could not be checked
            public bool Profile;             // the volume stack's diffusion profile list holds a profile whose hash, as a float, is the held material's _DiffusionProfileHash0
            public int[] Seeds;              // the first seed of each colour
            public float[] Wet;              // mean of the layer mask after a lick (0..1)
            public bool Thrown;              // the throw was accepted
            public string End;               // Sank, OnSand, Fluttered, flying or none
            public string Failed;
        }

        /// <summary>
        /// The one decision behind ok= in glass.txt, and the name of the first thing wrong (null when ok): a step that stopped the run; "kind" (not Glass), "template" (not GlassLayered),
        /// "translucent", "profile-reflection" (HDRP's hash field was not found: not checked), "profile" (the held glass names no profile the volume registers), "colours" (not four entries), "wet.&lt;colour&gt;" (a lick left the mask at 0), "thrown", "end" (flying, none or anything a shard does not do).
        /// </summary>
        public static (bool ok, string failed) GlassOk(GlassFacts f)
        {
            if (f.Failed != null) return (false, f.Failed);
            if (f.Kind != "Glass") return (false, "kind");
            if (f.Template != GlassTemplate) return (false, "template");
            if (!f.Translucent) return (false, "translucent");
            if (f.ProfileReflectionFailed) return (false, "profile-reflection");
            if (!f.Profile) return (false, "profile");
            if (f.Wet == null || f.Wet.Length != GlassOrder.Length) return (false, "colours");
            for (int i = 0; i < GlassOrder.Length; i++) if (!(f.Wet[i] > 0f)) return (false, "wet." + GlassOrder[i]);
            if (!f.Thrown) return (false, "thrown");
            if (f.End != "Sank" && f.End != "OnSand" && f.End != "Fluttered") return (false, "end");
            return (true, null);
        }

        /// <summary>One key=value per line, ending in ok= (no trailing newline: <see cref="Report"/> adds it). A failed step or check is named just before ok=.</summary>
        public static string GlassReport(GlassFacts f, bool ok, string failed)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder("mode=glass");
            if (f.Kind != null) sb.Append("\nkind=").Append(f.Kind);
            if (f.Template != null) sb.Append("\ntemplate=").Append(f.Template);
            sb.Append("\ntranslucent=").Append(f.Translucent).Append("\nprofile=").Append(f.Profile);
            for (int i = 0; i < GlassOrder.Length; i++)
            {
                if (f.Seeds != null && i < f.Seeds.Length) sb.Append("\nseed.").Append(GlassOrder[i]).Append('=').Append(f.Seeds[i]);
                if (f.Wet != null && i < f.Wet.Length) sb.Append("\nwet.").Append(GlassOrder[i]).Append('=').Append(f.Wet[i].ToString("F2", inv));
            }
            sb.Append("\nthrown=").Append(f.Thrown).Append("\nend=").Append(f.End ?? "none");
            if (failed != null) sb.Append("\nfailed=").Append(failed);
            return sb.Append("\nok=").Append(ok).ToString();
        }

        RevealFacts revealFacts;
        GlassFacts glassFacts;

        /// <summary>
        /// Shows <paramref name="key"/> on a view that already lies on the sand: the same spot, a smoothness of 0, and waits (bounded) until it has landed.
        /// A natural key only: the pick sharpens the picked view by baking again, from the key before the view is Ready and from the look it shows once it is (FoundView.Sharpen), so a forced reveal would be dropped before that and kept after; a natural key is the same either way.
        /// </summary>
        IEnumerator ReShow(FoundView view, FoundKey key, System.Action<bool> done)
        {
            var spot = view.transform.position - Vector3.up * view.RestHeight;   // the unlifted spot: RestOn lifts by the new thing's own height
            view.ShowAsync(key, 0f);
            view.RestOn(spot);
            bool ok = false;
            yield return Until(() => view.Ready || view.Failed, 20f, r => ok = r);
            done(ok && view.Ready);
        }

        /// <summary>The first key that draws this thing (ring, hole or glass) on this beach, found on a worker thread; null when none shows up.</summary>
        IEnumerator KeyForThing(string thing, Beach beach, System.Action<FoundKey?> done)
        {
            FoundGenerators.PrepareAll();   // main thread: the shape library, so that a worker can build
            Task<FoundKey?[]> search = thing == "glass" ? Task.Run(() => FirstGlassKeys(beach, GlassSearchSeeds)) : Task.Run(() => FirstRevealKeys(beach, RevealSearchSeeds));
            bool finished = false;
            yield return Until(() => search.IsCompleted, 60f, r => finished = r);
            FoundKey? key = null;
            if (finished && !search.IsFaulted)
            {
                var all = search.Result;
                if (thing == "glass") { foreach (var k in all) if (k.HasValue && (!key.HasValue || k.Value.Seed < key.Value.Seed)) key = k; }   // the lowest seed of the four colours
                else key = all[System.Array.IndexOf(RevealOrder, thing == "ring" ? PebbleReveal.QuartzRing : PebbleReveal.Hole)];
            }
            else if (search.IsFaulted) FoundView.Observe(search);
            done(key);
        }

        /// <summary>The relief of this view's bake at the size its textures have, baked on a worker (a bake is pure); null when it fails.</summary>
        IEnumerator ReliefOf(FoundView view, System.Action<byte[], int> done)
        {
            var look = view.Look; int seed = view.Key.Seed, size = view.TextureSize;
            var bake = Task.Run(() => look.Bake(seed, size));
            bool finished = false;
            yield return Until(() => bake.IsCompleted, 60f, r => finished = r);
            if (finished && !bake.IsFaulted) done(bake.Result.Relief, bake.Result.Size);
            else { if (bake.IsFaulted) FoundView.Observe(bake); done(null, 0); }
        }

        /// <summary>The view's layer mask, read back: <see cref="ShownMean"/> over the hidden texels of this relief.</summary>
        static float ShownOf(FoundView view, byte[] relief, int reliefSize)
        {
            var tex = view.LayerMaskTexture;
            if (tex == null) return -1f;
            return ShownMean(tex.GetRawTextureData(), tex.format == TextureFormat.RG16 ? 2 : 1, tex.width, relief, reliefSize);
        }

        /// <summary>Polishes the view, in steps over <paramref name="seconds"/> of real time, until its smoothness is <paramref name="target"/> (under 1).</summary>
        static IEnumerator PolishTo(FoundView view, float target, float seconds)
        {
            float from = view.State.Smoothness;
            if (from >= target) yield break;
            float total = -FoundState.PolishScaleSeconds * Mathf.Log((1f - target) / (1f - from));   // the polish seconds that lead from here to there
            float done = 0f, t = 0f;
            while (t < seconds)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime; t += dt;
                float step = Mathf.Min(total - done, total * dt / seconds);
                view.State.Polish(step); done += step;
            }
            if (done < total) view.State.Polish(total - done);
        }

        /// <summary>Puts back what the hand holds, and waits (bounded) until the hand is free; true when it is.</summary>
        IEnumerator PutBackAndWait(System.Action<bool> done)
        {
            Session.PutBack();
            bool ok = false;
            yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, StepSeconds, r => ok = r);
            done(ok);
        }

        IEnumerator RunReveal(Args a)
        {
            var kinds = RevealKinds.Length;
            revealFacts = new RevealFacts
            {
                Keys = new string[kinds], Template = new string[kinds], Keywords = new bool[kinds], Inner = new bool[kinds], ShownRest = new float[kinds], ShownPolished = new float[kinds],
            };
            yield return RevealScenario(a);
            var verdict = RevealOk(revealFacts);
            Report(a, RevealReport(revealFacts, verdict.ok, verdict.failed));
        }

        /// <summary>
        /// Four stones in turn (garnets, fossil, hole, then the ring, which is kept instead of put back): the nearest ready pebble is shown as the first key of that reveal on the launch beach,
        /// picked, captured at rest, polished to 0.6 and to 0.99 over two seconds each (a capture after each), read, put back. No beach switch: the launch beach has every family these need.
        /// Every wait is bounded; the first step that fails is named in <c>Failed</c> and ends the run.
        /// </summary>
        IEnumerator RevealScenario(Args a)
        {
            var layout = Session.Layout; var bag = Session.Satchel;
            if (layout == null || bag == null || Session.Dresser == null) { revealFacts.Failed = "wiring"; yield break; }
            if (!SavesInside(Session.SatchelPath, a.OutDir)) { revealFacts.Failed = "not-redirected"; yield break; }   // the ring is kept: never on a save this run did not redirect
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { revealFacts.Failed = "opening"; yield break; }

            FoundGenerators.PrepareAll();   // main thread: the shape library, so that the search can build on a worker
            var beach = Session.Switch.Current;
            var search = Task.Run(() => FirstRevealKeys(beach, RevealSearchSeeds));
            yield return Until(() => search.IsCompleted, 90f, r => ok = r);
            if (!ok || search.IsFaulted) { if (search.IsFaulted) FoundView.Observe(search); revealFacts.Failed = "search"; yield break; }
            var keys = search.Result;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!keys[i].HasValue) { revealFacts.Failed = "no-key:" + RevealKinds[i]; yield break; }
                revealFacts.Keys[i] = keys[i].Value.ToString();
            }

            var centre = new Vector3(0f, 0f, (layout.MinZ + layout.MaxZ) * 0.5f);
            foreach (int i in new[] { 1, 2, 3, 0 })   // the ring last: it leaves the sand for the bag
            {
                string kind = RevealKinds[i];
                var key = keys[i].Value;
                var view = NearestReady(layout.Pebbles, centre, FoundKind.Pebble);
                if (view == null) { revealFacts.Failed = "no-pebble"; yield break; }
                yield return ReShow(view, key, r => ok = r);
                if (!ok) { revealFacts.Failed = "show:" + kind; yield break; }
                yield return PickAndHold(view, r => ok = r);   // the pick sharpens it: the textures of the held size have landed when this returns
                if (!ok) { revealFacts.Failed = "holding:" + kind; yield break; }
                if (!view.Key.Equals(key)) { revealFacts.Failed = "key:" + kind; yield break; }

                byte[] relief = null; int reliefSize = 0;
                yield return ReliefOf(view, (r, s) => { relief = r; reliefSize = s; });
                if (relief == null) { revealFacts.Failed = "relief:" + kind; yield break; }
                revealFacts.Template[i] = view.Look.Recipe.Template(view.Materials).name;
                var held = view.Material;
                revealFacts.Keywords[i] = held.IsKeywordEnabled("_LAYEREDLIT_3_LAYERS") && held.IsKeywordEnabled("_ALPHATEST_ON");
                revealFacts.Inner[i] = held.GetTexture("_BaseColorMap1") != null && held.GetTexture("_BaseColorMap1") != held.GetTexture("_BaseColorMap0");
                yield return new WaitForSeconds(0.5f);
                Capture(a, "reveal-" + kind + "-0.png");
                revealFacts.ShownRest[i] = ShownOf(view, relief, reliefSize);
                if (i == 3) revealFacts.HoleCutoffRest = view.Material.GetFloat("_AlphaCutoff");

                yield return PolishTo(view, PolishMid, PolishStepSeconds);
                yield return new WaitForSeconds(0.5f);
                Capture(a, "reveal-" + kind + "-1.png");
                yield return PolishTo(view, PolishEnd, PolishStepSeconds);
                yield return new WaitForSeconds(0.7f);   // the layer mask is rewritten at the next frame: settle
                Capture(a, "reveal-" + kind + "-2.png");
                revealFacts.ShownPolished[i] = ShownOf(view, relief, reliefSize);
                if (i == 3) revealFacts.HoleCutoffPolished = view.Material.GetFloat("_AlphaCutoff");
                yield return new WaitForSeconds(0.3f);

                if (i != 0)
                {
                    yield return PutBackAndWait(r => ok = r);
                    if (!ok) { revealFacts.Failed = "put-back:" + kind; yield break; }
                    continue;
                }

                // The ring is kept, in the smoke's own save, and read again in the bag.
                int keptBefore = Session.Data.kept.Count;
                Session.Keep();
                yield return Until(() => Session.Logic.Current == SessionLogic.State.Beach && Session.Held == null && Session.Data.kept.Count == keptBefore + 1, StepSeconds, r => ok = r);
                if (!ok) { revealFacts.Failed = "keep"; yield break; }
                if (!bag.Toggle(true)) { revealFacts.Failed = "open"; yield break; }
                FoundView keptView = null;
                yield return Until(() =>
                {
                    if (bag.State.Current != SatchelLogic.State.Open || bag.State.Gliding) return false;
                    foreach (var v in bag.View.Views) if (v != null && v.Ready && v.Key.Equals(key)) { keptView = v; return true; }
                    return false;
                }, StepSeconds, r => ok = r);   // a slow bake of the kept ring is waited for
                if (!ok || keptView == null) { revealFacts.Failed = "glide"; yield break; }
                yield return new WaitForSeconds(0.5f);
                byte[] keptRelief = null; int keptSize = 0;
                yield return ReliefOf(keptView, (r, s) => { keptRelief = r; keptSize = s; });
                if (keptRelief == null) { revealFacts.Failed = "relief:kept"; yield break; }
                revealFacts.KeptShown = ShownOf(keptView, keptRelief, keptSize);
                Capture(a, "reveal-ring-kept.png");
                yield return new WaitForSeconds(0.3f);
                bag.Close();
                yield return Until(() => bag.State.Current == SatchelLogic.State.Closed, StepSeconds, r => ok = r);
                if (!ok) { revealFacts.Failed = "close"; yield break; }
            }
        }

        IEnumerator RunGlass(Args a)
        {
            int colours = GlassOrder.Length;
            glassFacts = new GlassFacts { Seeds = new int[colours], Wet = new float[colours] };
            yield return GlassScenario(a);
            var verdict = GlassOk(glassFacts);
            Report(a, GlassReport(glassFacts, verdict.ok, verdict.failed));
        }

        /// <summary>
        /// For each colour: the nearest ready thing is shown as the first shard of that colour on the launch beach, picked, captured dry, licked, read and captured wet, put back.
        /// Then one shard is thrown hard and its end read. Every wait is bounded; the first step that fails is named in <c>Failed</c> and ends the run.
        /// </summary>
        IEnumerator GlassScenario(Args a)
        {
            var layout = Session.Layout; var things = Session.Thrown;
            if (layout == null || things == null || Session.Dresser == null) { glassFacts.Failed = "wiring"; yield break; }
            bool ok = false;
            yield return Until(() => Session.Opening.Done, 20f, r => ok = r);
            if (!ok) { glassFacts.Failed = "opening"; yield break; }

            FoundGenerators.PrepareAll();
            var beach = Session.Switch.Current;
            var search = Task.Run(() => FirstGlassKeys(beach, GlassSearchSeeds));
            yield return Until(() => search.IsCompleted, 60f, r => ok = r);
            if (!ok || search.IsFaulted) { if (search.IsFaulted) FoundView.Observe(search); glassFacts.Failed = "search"; yield break; }
            var keys = search.Result;
            for (int i = 0; i < keys.Length; i++)
            {
                if (!keys[i].HasValue) { glassFacts.Failed = "no-key:" + GlassOrder[i]; yield break; }
                glassFacts.Seeds[i] = keys[i].Value.Seed;
            }

            var centre = new Vector3(0f, 0f, (layout.MinZ + layout.MaxZ) * 0.5f);
            for (int i = 0; i < GlassOrder.Length; i++)
            {
                var colour = GlassOrder[i];
                var key = keys[i].Value;
                var view = NearestReady(layout.Pebbles, centre);
                if (view == null) { glassFacts.Failed = "no-thing"; yield break; }
                yield return ReShow(view, key, r => ok = r);
                if (!ok) { glassFacts.Failed = "show:" + colour; yield break; }
                yield return PickAndHold(view, r => ok = r);
                if (!ok) { glassFacts.Failed = "holding:" + colour; yield break; }
                if (i == 0)
                {
                    var look = view.Look;
                    var mat = view.Material;
                    glassFacts.Kind = FoundGenerators.Get(view.Key.Version).Kind.ToString();
                    glassFacts.Template = look.Recipe.Template(view.Materials).name;
                    glassFacts.Translucent = Mathf.RoundToInt(mat.GetFloat("_MaterialID")) == 5 && mat.IsKeywordEnabled("_MATERIAL_FEATURE_TRANSMISSION");
                    glassFacts.Profile = VolumeRegistersProfile(mat.GetFloat("_DiffusionProfileHash0"), out glassFacts.ProfileReflectionFailed);
                }
                yield return new WaitForSeconds(0.5f);
                Capture(a, "glass-" + colour + "-dry.png");

                Session.Lick();
                yield return new WaitForSeconds(2f);
                var tex = view.LayerMaskTexture;
                glassFacts.Wet[i] = tex != null ? MaskMean(tex.GetRawTextureData(), tex.format == TextureFormat.RG16 ? 2 : 1) : -1f;
                Capture(a, "glass-" + colour + "-wet.png");
                yield return new WaitForSeconds(0.3f);
                yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding, StepSeconds, r => ok = r);   // the tongue is done: a put back is refused while it passes
                if (!ok) { glassFacts.Failed = "lick:" + colour; yield break; }
                yield return PutBackAndWait(r => ok = r);
                if (!ok) { glassFacts.Failed = "put-back:" + colour; yield break; }
            }

            // One shard thrown hard, and its end read.
            string landed = null;
            void OnLanded(Transform body, Vector3 at, SkimEnd end) { landed = end.ToString(); }
            void OnSank(Vector3 at, int skips, float speed) { landed = SkimEnd.Sank.ToString(); }   // a sinking shard never lands: its last touch says so
            things.Landed += OnLanded; things.Sank += OnSank;
            try
            {
                var shard = NearestReady(layout.Pebbles, centre);
                if (shard == null) { glassFacts.Failed = "no-thing-to-throw"; yield break; }
                yield return ReShow(shard, keys[(int)GlassColour.SeaFoam].Value, r => ok = r);
                if (!ok) { glassFacts.Failed = "show:throw"; yield break; }
                yield return PickAndHold(shard, r => ok = r);
                if (!ok) { glassFacts.Failed = "holding:throw"; yield break; }
                glassFacts.Thrown = Session.Throw(new Vector2(StrongFlickPx, 0f));
                if (!glassFacts.Thrown) { glassFacts.Failed = "throw"; yield break; }
                yield return UntilSkimmingEnds(FlightSeconds + RingsSeconds, r => ok = r);
                glassFacts.End = things.InFlight > 0 ? "flying" : (landed ?? "none");
            }
            finally { things.Landed -= OnLanded; things.Sank -= OnSank; }
        }

        /// <summary>Mean of a layer mask's first channel over its texels, 0..1 (a lick that left nothing wet reads 0).</summary>
        public static float MaskMean(byte[] mask, int bytesPerTexel)
        {
            if (mask == null || bytesPerTexel < 1 || mask.Length < bytesPerTexel) return -1f;
            double sum = 0.0; int count = 0;
            for (int i = 0; i + bytesPerTexel <= mask.Length; i += bytesPerTexel) { sum += mask[i] / 255.0; count++; }
            return (float)(sum / count);
        }

        /// <summary>Picks a thing as a click would and waits until the hand holds it, ready, and its sharper textures have landed (bounded).</summary>
        IEnumerator PickAndHold(FoundView view, System.Action<bool> holding)
        {
            Session.Pick(view);
            bool ok = false;
            yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding && PickTaken(Session.Held?.View, view) && view.Ready, StepSeconds, r => ok = r);
            for (int i = 0; ok && i < 300 && (i < 30 || view.PendingTask != null); i++) yield return null;
            holding(ok);
        }

        /// <summary>Waits until <paramref name="done"/> holds, at most <paramref name="timeout"/> seconds; sets <paramref name="ok"/> to whether it did.</summary>
        static IEnumerator Until(System.Func<bool> done, float timeout, System.Action<bool> ok)
        {
            float waited = 0f;
            while (!done() && waited < timeout) { waited += Time.unscaledDeltaTime; yield return null; }
            ok(done());
        }

        IEnumerator RunSatchel(Args a)
        {
            string failed = null;
            bool ok = false;
            void Step(string name) { if (!ok && failed == null) failed = name; }   // the first step that timed out or was refused

            yield return Until(() => Session.Opening.Done, 20f, r => ok = r); Step("opening");
            var path = Session.SatchelPath;
            var data = Session.Data;
            bool migrated = data.schemaVersion == SatchelFile.CurrentSchema && data.kept.Count == SeedSeeds.Length && data.kept.TrueForAll(r => !string.IsNullOrEmpty(r.id));
            bool backup = File.Exists(path + ".v1");
            var bag = Session.Satchel; var layout = Session.Layout;

            ok = bag.Toggle(true); Step("open");
            yield return Until(() => bag.State.Current == SatchelLogic.State.Open && !bag.State.Gliding && bag.View.Views.Count > 0, 10f, r => ok = r); Step("glide");
            int rows = bag.State.Rows, views = bag.View.Views.Count;
            yield return new WaitForSeconds(0.3f);
            Capture(a, "smoke-satchel-open.png");

            bag.State.ScrollBy(0.5f); bag.View.ApplyLayout(bag.State);   // what the controller does for the wheel; clamped to nothing with nine pebbles in three rows
            yield return null;

            int onSandBefore = layout.Pebbles.Count;
            var newest = bag.View.Views.Count > 0 ? bag.View.Views[0] : null;
            ok = newest != null; Step("newest");
            if (ok) Session.Pick(newest);
            yield return Until(() => Session.Logic.Current == SessionLogic.State.Holding, 10f, r => ok = r); Step("holding");
            if (ok) ok = Session.ReleaseHeld(); Step("release");
            yield return Until(() => Session.Held == null && Session.Logic.Current == SessionLogic.State.Beach, 10f, r => ok = r); Step("landed");
            int afterKept = Session.Data.kept.Count, afterReleased = Session.Data.released.Count;

            yield return Until(() => bag.State.Current == SatchelLogic.State.Closed, 10f, r => ok = r); Step("closed");
            ok = bag.Toggle(true); Step("reopen");
            yield return Until(() => bag.State.Current == SatchelLogic.State.Open && !bag.State.Gliding && bag.View.Views.Count > 0, 10f, r => ok = r); Step("reglide");
            ok = bag.Tip(System.DateTime.UtcNow); Step("tip");
            yield return Until(() => !bag.Tipping, 10f, r => ok = r); Step("tipped");
            yield return Until(() => bag.State.Current == SatchelLogic.State.Closed, 10f, r => ok = r); Step("closedAgain");
            yield return new WaitForSeconds(0.5f);
            Capture(a, "smoke-satchel-tipped.png");
            int kept = Session.Data.kept.Count, released = Session.Data.released.Count, onSand = layout.Pebbles.Count - onSandBefore;   // the one released by hand and the poured ones, now listed by the layout

            // The file as it lies on disk, read as text: a Load would rewrite nothing here (schema 2), but parsing the text cannot.
            int fileKept = -1, fileReleased = -1;
            try { var onDisk = JsonUtility.FromJson<SatchelData>(File.ReadAllText(path)); fileKept = onDisk.kept.Count; fileReleased = onDisk.released.Count; }
            catch (System.Exception e) { Debug.LogWarning("[Smoke] satchel file not read back: " + e.Message); }

            failed ??= SatchelFailure(rows, views, kept, released, onSand, migrated, backup, afterKept, afterReleased, fileKept, fileReleased);
            Report(a, SatchelReport(rows, views, kept, released, onSand, migrated, backup)
                + " afterRelease=" + afterKept + "/" + afterReleased + " file=" + fileKept + "/" + fileReleased + " ok=" + (failed == null) + (failed != null ? " failed=" + failed : ""));
        }

        /// <summary>The longest of the frame times (seconds), in whole milliseconds; 0 for none.</summary>
        /// <summary>
        /// The tide's pebble nearest <paramref name="centre"/> that has landed. Only the tide is offered (never a view of the satchel,
        /// kept pebbles may be nearer), and the smoke modes need a stone lying on the sand.
        /// </summary>
        public static FoundView NearestReady(System.Collections.Generic.IEnumerable<FoundView> tide, Vector3 centre)
        {
            FoundView best = null; float bd = float.MaxValue;
            foreach (var v in tide)
            {
                if (v == null || !v.Ready) continue;
                float d = Vector3.Distance(v.transform.position, centre);
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        /// <summary>The nearest landed thing of the tide whose generator makes this kind of thing; null when there is none.</summary>
        public static FoundView NearestReady(System.Collections.Generic.IEnumerable<FoundView> tide, Vector3 centre, FoundKind kind)
        {
            var ofKind = new System.Collections.Generic.List<FoundView>();
            foreach (var v in tide)
                if (v != null && FoundGenerators.TryGet(v.Key.Version, out var g) && g.Kind == kind) ofKind.Add(v);
            return NearestReady(ofKind, centre);
        }

        /// <summary>The nearest landed shell of the tide; null when there is none.</summary>
        public static FoundView NearestReadyShell(System.Collections.Generic.IEnumerable<FoundView> tide, Vector3 centre) => NearestReady(tide, centre, FoundKind.Shell);

        /// <summary>Texels of a layer mask (raw bytes, <paramref name="bytesPerTexel"/> each, R first) whose R is above 127: what shows the inner layer.</summary>
        public static int WornTexels(byte[] layerMask, int bytesPerTexel)
        {
            if (layerMask == null || bytesPerTexel < 1) return 0;
            int n = 0;
            for (int i = 0; i + bytesPerTexel <= layerMask.Length; i += bytesPerTexel) if (layerMask[i] > 127) n++;
            return n;
        }

        /// <summary>The hand holds the view that was asked for (a refused pick leaves it empty or on another one).</summary>
        public static bool PickTaken(FoundView held, FoundView wanted) => held != null && held == wanted;

        public static string PickRefusedReport(string mode) => "mode=" + mode + " ok=False failed=pick-refused";

        /// <summary>The wrack report (drift = the tide's drift spots): ok when the strand has pieces and triangles and its material is double-sided with a mask map; buildMs is one more build of the tide, timed.</summary>
        public static string WrackReport(int pieces, int fronds, int triangles, string keywords, int buildMs, int drift) =>
            "mode=wrack ok=" + (pieces > 0 && triangles > 0 && keywords.Contains("_DOUBLESIDED_ON") && keywords.Contains("_MASKMAP"))
            + " pieces=" + pieces + " fronds=" + fronds + " drift=" + drift + " triangles=" + triangles + " keywords=" + keywords + " buildMs=" + buildMs;

        /// <summary>The shell report, fields in a fixed order.</summary>
        public static string ShellReport(ShellSpecies species, float smooth, int wetTexels, int worn, string keywords) =>
            "mode=shell ok=True species=" + species + " smooth=" + smooth.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + " wetTexels=" + wetTexels + " worn=" + worn + " keywords=" + keywords;

        /// <summary>The drift report: ok when the thing is held, polished right through (Polish(60) from 0 gives 0.9975, so the bar is 0.99) and wet somewhere.</summary>
        public static string DriftReport(bool held, DriftSpecies species, float smooth, int wetTexels, string keywords) =>
            "mode=drift ok=" + (held && smooth >= 0.99f && wetTexels > 0) + " species=" + species + " smooth=" + smooth.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + " wetTexels=" + wetTexels + " keywords=" + keywords;

        /// <summary>The nearest ready drift thing of the tide; a tide with none is rebuilt with the next launch seed, up to 20 times. Hands over null when none turns up.</summary>
        IEnumerator FindDrift(BeachLayout layout, Vector3 centre, System.Action<FoundView, string> found)
        {
            // After the opening (as the wrack and satchel modes): a re-lay under the fade would pop in view.
            bool opened = false;
            yield return Until(() => Session.Opening.Done, 20f, r => opened = r);
            if (!opened) { found(null, "opening"); yield break; }
            int seed = layout != null ? layout.LaunchSeed : 0;
            for (int attempt = 0; attempt <= 20; attempt++)
            {
                if (layout != null)
                {
                    bool ready = false;
                    yield return Until(() => layout.Ready, 20f, r => ready = r);
                    if (!ready) { found(null, "layout"); yield break; }   // a layout that never lands is not "no drift thing"
                    var drift = NearestReady(layout.Pebbles, centre, FoundKind.Drift);
                    if (drift != null) { found(drift, null); yield break; }
                }
                if (layout == null || attempt == 20 || !Session.TideMayBeRelaid) break;
                Session.RelayTide(++seed);
            }
            found(null, null);
        }

        /// <summary>The nearest ready shell of the tide; a tide with none is rebuilt with fresh seeds, up to five times. Hands over null when none turns up.</summary>
        IEnumerator FindShell(BeachLayout layout, Vector3 centre, System.Action<FoundView> found)
        {
            for (int attempt = 0; attempt <= 5; attempt++)
            {
                var shell = layout != null ? NearestReadyShell(layout.Pebbles, centre) : null;
                if (shell != null) { found(shell); yield break; }
                if (layout == null || attempt == 5) break;
                layout.Build(BeachLayout.NewLaunchSeed() + attempt * 7919);
                bool ready = false;
                yield return Until(() => layout.Ready, 20f, r => ready = r);
                if (!ready) break;
            }
            found(null);
        }

        public static int PickHitchMs(System.Collections.Generic.IReadOnlyList<float> frameSeconds)
        {
            float longest = 0f;
            for (int i = 0; i < frameSeconds.Count; i++) longest = Mathf.Max(longest, frameSeconds[i]);
            return Mathf.RoundToInt(longest * 1000f);
        }

        /// <summary>
        /// The lick's tongue (plan 27): how high its root's open end and its tip came in the frame (0 the bottom edge, 1 the top; "none":
        /// never in front of the eye). Ok when the tip was seen and the root's end never was.
        /// </summary>
        public static string TongueField(float rootHighest, float tipHighest)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string root = float.IsNegativeInfinity(rootHighest) ? "none" : rootHighest.ToString("F2", inv);
            string tip = float.IsNegativeInfinity(tipHighest) ? "none" : tipHighest.ToString("F2", inv);
            bool ok = tipHighest > 0f && rootHighest < 0f;
            return " tongueRootVy=" + root + " tongueTipVy=" + tip + " tongueOk=" + ok;
        }

        /// <summary>The longest frame of the three seconds a lick is given, in milliseconds (plan 27: the tongue reads the stone's face and moves 26 bones each frame of it).</summary>
        public static string LickWorstField(float seconds) => " lickWorstMs=" + Mathf.RoundToInt(seconds * 1000f).ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The field the lick and polish reports end with (the lick's goes on with the tongue's).</summary>
        public static string PickHitchField(System.Collections.Generic.IReadOnlyList<float> frameSeconds) =>
            " pickHitchMs=" + PickHitchMs(frameSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The session's Dressing hold (<see cref="BeachSession.LastDressSeconds"/>, real time behind black, Dress included) in whole milliseconds; -1 when no switch finished Dressing.</summary>
        public static int DressMs(float dressSeconds) => dressSeconds < 0f ? -1 : Mathf.RoundToInt(dressSeconds * 1000f);

        /// <summary>The field the beach2 report ends with.</summary>
        public static string DressMsField(float dressSeconds) =>
            " dressMs=" + DressMs(dressSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);

        static void Capture(Args a, string file) { if (a.OutDir != "") ScreenCapture.CaptureScreenshot(Path.Combine(a.OutDir, file)); }

        /// <summary>The satchel report, fields in a fixed order (plan 13): what the bag showed, what the tip left, what the migration did.</summary>
        public static string SatchelReport(int rows, int views, int kept, int released, int onSand, bool migrated, bool backup) =>
            "mode=satchel rows=" + rows + " views=" + views + " kept=" + kept + " released=" + released + " onSand=" + onSand
            + " migrated=" + (migrated ? 1 : 0) + " backup=" + (backup ? 1 : 0);

        /// <summary>
        /// Null when every value is the expected one (nine seeded pebbles in three rows, one released by hand: 8/1, the rest
        /// tipped: 0/9 with all nine on the sand, the file agreeing); otherwise the name of the first that is not.
        /// </summary>
        public static string SatchelFailure(int rows, int views, int kept, int released, int onSand, bool migrated, bool backup, int afterKept, int afterReleased, int fileKept, int fileReleased)
        {
            int n = SeedSeeds.Length;
            if (!migrated) return "migration";
            if (!backup) return "backup";
            if (rows != 3) return "rows";
            if (views != n) return "views";
            if (afterKept != n - 1 || afterReleased != 1) return "afterRelease";
            if (kept != 0) return "kept";
            if (released != n) return "released";
            if (onSand != n) return "onSand";
            if (fileKept != 0 || fileReleased != n) return "file";
            return null;
        }

        static readonly int[] SeedSeeds = { 1101, 2202, 3303, 4404, 5505, 6606, 7707, 8808, 9909 };

        /// <summary>A schema 1 file as the first versions wrote it: nine kept pebbles, no id, no released list.</summary>
        public static string SatchelSeedFile()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var records = new System.Collections.Generic.List<string>();
            for (int i = 0; i < SeedSeeds.Length; i++)
                records.Add("{\"seed\": " + SeedSeeds[i] + ", \"generatorVersion\": 3, \"smoothness\": " + (0.1f + 0.1f * i).ToString("F2", inv)
                    + ", \"beach\": \"GreveDuSoir\", \"keptAt\": \"2026-11-0" + (i % 9 + 1) + "T10:00:00Z\"}");
            return "{\"schemaVersion\": 1, \"language\": \"\", \"handedness\": \"right\", \"titleCardShown\": true, \"kept\": [" + string.Join(", ", records) + "]}";
        }

        static void WriteSatchelSeed(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                foreach (var stale in new[] { path, path + ".v1" }) if (File.Exists(stale)) File.Delete(stale);   // an earlier run's leftovers would hide the migration
                File.WriteAllText(path, SatchelSeedFile());
            }
            catch (System.Exception e) { Debug.LogWarning("[Smoke] satchel seed not written: " + e.Message); }
        }

        /// <summary>The fps report: the original fields first (earlier reports stay comparable), then the main-thread time and the display state of the launch (plan 7).</summary>
        public static string FpsLine(FrameSummary sum, bool waves, string display) =>
            "mode=fps waves=" + waves + " frames=" + sum.Frames + " avgFps=" + sum.AverageFps.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + " onePercentLow=" + sum.OnePercentLowFps.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + " p99ms=" + sum.P99FrameMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + " maxMs=" + sum.MaxFrameMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + " cpuMs=" + sum.AvgCpuMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " " + display;

        /// <summary>Plan 19: the render scale in force (stp=off without STP) and the size it renders at (rendered=WxH). HDRP's handler ignores a forced percentage, so the size is computed here.</summary>
        static string StpFields()
        {
            var size = StpRenderScale.RenderedSize(Screen.width, Screen.height, StpRenderScale.InForce);
            return " stp=" + StpRenderScale.Label(StpRenderScale.InForce) + " rendered=" + size.x + "x" + size.y;
        }

        static string DisplayState()
        {
            var cur = Screen.currentResolution;
            return "res=" + Screen.width + "x" + Screen.height + " fullScreenMode=" + Screen.fullScreenMode
                 + " current=" + cur.width + "x" + cur.height + "@" + Mathf.RoundToInt((float)cur.refreshRateRatio.value) + "Hz"
                 + " vsync=" + QualitySettings.vSyncCount + " maxQueued=" + QualitySettings.maxQueuedFrames
                 + " windowDisplay=" + Screen.mainWindowDisplayInfo.width + "x" + Screen.mainWindowDisplayInfo.height;
        }

        static void Report(Args a, string line)
        {
            Debug.Log("[Smoke] " + line);
            if (a.OutDir == "") return;
            try { Directory.CreateDirectory(a.OutDir); File.WriteAllText(Path.Combine(a.OutDir, ReportFileName(a.Mode, line)), line + "\n"); }
            catch (System.Exception e) { Debug.LogWarning("[Smoke] report not written: " + e.Message); }
        }
    }
}
