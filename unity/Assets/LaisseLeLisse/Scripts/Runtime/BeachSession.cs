using System;
using UnityEngine;
using UnityEngine.InputSystem;
using SatchelFile = LaisseLeLisse.Satchel;   // the session's Satchel member is the controller

namespace LaisseLeLisse
{
    /// <summary>
    /// The state machine of a beach session, without Unity objects so it can be tested:
    /// Beach, Lifting, Holding, Licking, Keeping, Returning. One pebble at a time; the three
    /// gestures only the first time a pebble is held; Keep saves synchronously; handedness
    /// changes apply at the next pick-up; hints after stillness.
    /// </summary>
    public sealed class SessionLogic
    {
        public enum State { Beach, Lifting, Holding, Licking, Keeping, Returning, Carrying }   // Carrying is last: no existing value moves (plan 22)

        public State Current { get; private set; } = State.Beach;
        public const float DefaultLowerSeconds = 0.8f;
        public float LiftSeconds = 0.8f, LowerSeconds = DefaultLowerSeconds, StillSeconds = 3f;
        /// <summary>How long a thing set down on purpose takes to come down (plan 22); a plain put back lasts <see cref="LowerSeconds"/>.</summary>
        public const float SetDownSeconds = 0.2f;
        public float KeepSeconds = 1.4f;   // the flap opens, the pebble goes in, the flap closes (plan 9)
        public Handedness Handedness = Handedness.Right;
        public Handedness ActiveHandedness { get; private set; } = Handedness.Right;
        public bool PolishAllowed { get; private set; }
        public bool LickAllowed { get; private set; }
        public bool HintsVisible { get; private set; }
        public int HeldId { get; private set; }
        public float Phase { get; private set; }   // 0..1 within Lifting, Keeping, Returning

        public event Action<int> SaveRequested;

        float still;
        float returnSeconds;   // what the running return lasts; 0 = LowerSeconds

        /// <summary>A finished pebble (kept in the satchel) is rub-only; one put back on the sand stays workable (2026-11-06).</summary>
        public bool Pick(int id, bool finished)
        {
            if (Current != State.Beach) return false;
            HeldId = id;
            ActiveHandedness = Handedness;
            PolishAllowed = LickAllowed = !finished;
            Current = State.Lifting;
            Phase = 0f; still = 0f; HintsVisible = false;
            return true;
        }

        public bool Keep()
        {
            if (Current != State.Holding) return false;
            SaveRequested?.Invoke(HeldId);   // before any animation: a quit mid-lowering loses nothing
            Current = State.Keeping;
            Phase = 0f; HintsVisible = false;
            return true;
        }

        public bool PutBack()
        {
            if (Current != State.Holding) return false;
            Current = State.Returning;
            Phase = 0f; HintsVisible = false; returnSeconds = 0f;
            return true;
        }

        /// <summary>The hand takes up again a thing that was coming down (plan 22): only while the return has not landed.</summary>
        public bool Carry()
        {
            if (Current != State.Returning || Phase >= 1f) return false;
            Current = State.Carrying;
            HintsVisible = false; still = 0f;
            return true;
        }

        /// <summary>Holding or Carrying to Returning, lasting <paramref name="seconds"/> (plan 22).</summary>
        public bool SetDown(float seconds)
        {
            if (Current != State.Holding && Current != State.Carrying) return false;
            Current = State.Returning;
            Phase = 0f; HintsVisible = false; returnSeconds = Mathf.Max(seconds, 0.01f);
            return true;
        }

        /// <summary>A flick lets go of what is held (plan 18): straight to the beach, the hand free at once. Nothing is saved here: a kept thing's record is released by the session before this.</summary>
        public bool Throw()
        {
            if (Current != State.Holding) return false;
            Current = State.Beach;
            HeldId = 0; Phase = 0f; still = 0f; HintsVisible = false;
            return true;
        }

        public void LickStarted()
        {
            if (Current != State.Holding || !LickAllowed) return;
            Current = State.Licking; HintsVisible = false; still = 0f;
        }

        public void LickEnded()
        {
            if (Current == State.Licking) Current = State.Holding;
        }

        public void Tick(float dt, bool mouseMoved)
        {
            switch (Current)
            {
                case State.Lifting:
                    Phase = Mathf.Min(1f, Phase + dt / LiftSeconds);
                    if (Phase >= 1f) { Current = State.Holding; still = 0f; }
                    break;
                case State.Holding:
                    if (mouseMoved) { still = 0f; HintsVisible = false; }
                    else { still += dt; if (still >= StillSeconds) HintsVisible = true; }
                    break;
                case State.Keeping:
                case State.Returning:
                    Phase = Mathf.Min(1f, Phase + dt / (Current == State.Keeping ? KeepSeconds : returnSeconds > 0f ? returnSeconds : LowerSeconds));
                    if (Phase >= 1f) { Current = State.Beach; HeldId = 0; }
                    break;
            }
        }
    }

    /// <summary>Ties the beach together: hand, pebbles, gestures, tongue, sounds, hints, satchel.</summary>
    [DefaultExecutionOrder(10)]   // after FoundPicker: a click is picked first, then the session decides about the bag
    public sealed class BeachSession : MonoBehaviour
    {
        public Camera Camera;
        public HandRig Hand;
        public FoundPicker Picker;
        public HoldGestures Gestures;
        public Tongue Tongue;
        public HandSounds Sound;
        readonly PolishGrain grain = new PolishGrain();
        public Hints Hints;
        public SkipReadout Skips;                     // the one number the app says (plan 18b); null in older scenes and tests: nothing shows, the best is still kept
        public BeachLayout Layout;
        public WrackLine Wrack;                       // the tide's strand of weed on the sand (plan 16); null in older scenes and tests
        public BeachDresser Dresser;
        public ScreenFade Fade;
        public TitleCard Title;
        public Overlay Overlay;
        public SatchelController Satchel;
        public SkyPassers Passers;                    // plan 25: a gull by day, a shooting star by night, for the eye that lies down; null in older scenes and tests
        public LieDown Lie;                           // L: the eye lies down to look at the sky (plan 25); null in older scenes and tests: one always sits
        public WaterRings Rings;                      // the rings of the sea the tide is laid on go with it (plan 18); null in older scenes and tests
        public ThrownThings Thrown;                   // what the hand has let go of (plan 18); null in older scenes and tests: nothing can be thrown
        public StackPhysics Stack;                    // what falls when a pile is disturbed (plan 22); null in older scenes and tests: nothing falls
        public Postcard Postcard;                     // P: the screen without any canvas, written as a PNG (plan 24); null in older scenes and tests
        public SmallLives Lives;                      // the sandhoppers, the flock, the sail and the crab (plan 23); null in older scenes and tests: none of them
        public string SatchelPath;                    // empty = persistentDataPath/satchel.json
        public Vector3 HoldOffset = new Vector3(0.06f, -0.03f, 0.35f);
        /// <summary>Metres above the lining the pebble passes before sinking into the open bag.</summary>
        public float KeepOverHeight = 0.14f;
        readonly CursorReturn cursorReturn = new CursorReturn();
        readonly CarryLogic carry = new CarryLogic();   // R held on a beach thing: the pointer of the carry (plan 22)
        Vector3? returnFrom;                            // where the thing was when a set down began, when it was carried; null: the hold position, as ever
        internal CarryLogic CarryState => carry;
        /// <summary>The small shadow of where a thing on its way down will land (plan 22b); null in older scenes and tests.</summary>
        public LandingShadow Shadow;
        internal Vector3? ReturnFrom => returnFrom;
        readonly StillHint bagHint = new StillHint();   // "Hold B: empty the bag" over the open bag (plan 13)
        Vector2? warpAgain;
        /// <summary>Where the held thing is brought for a lick, in the camera's space (the right hand's; by eye, 2026-11-24, plan 27): nearer, lower, toward the middle, and still in focus (the near blur begins under 0.3 m).</summary>
        [System.NonSerialized] public Vector3 LickOffset = new Vector3(0.02f, -0.095f, 0.28f);   // not kept by the scene: the code's value is the look
        readonly LickReach lickReach = new LickReach();
        internal LickReach LickReachState => lickReach;
        public static readonly Vector3 RestDrop = new Vector3(0f, -0.5f, 0f);   // the idle hand waits out of frame (spec §3.3)
        public float ReachPhase = 0.4f;          // part of the lift spent reaching the pebble on the sand
        public float HoverReach = 0.3f;          // how far the idle hand drifts toward a hovered pebble
        public float MaxTickSeconds = 0.05f;     // a bake hitch must not skip the lift   // keeps the pebble in frame at reading distance while the tongue passes
        public int HeldTextureSize = 512;

        public SessionLogic Logic { get; } = new SessionLogic();
        public BeachSwitchLogic Switch { get; } = new BeachSwitchLogic();
        public OpeningLogic Opening { get; } = new OpeningLogic();
        public OverlayLogic OverlayState { get; } = new OverlayLogic();
        public SatchelData Data { get; private set; }
        public string Language { get; private set; } = "en";
        /// <summary>What the hand holds; null when it is empty.</summary>
        public HeldObject Held { get; private set; }
        public FoundView HeldView => Held?.View;
        /// <summary>Who rests on whom (plan 22): what the session seated, and what a fall left leaning. Nothing of it is saved.</summary>
        public Stacks Stacks { get; } = new Stacks();

        public event Action<FoundView> Picked, Kept, Released, ThrownAway;
        /// <summary>Set down or fallen on the sand, with where.</summary>
        public event Action<FoundView, Vector3> Landed;
        /// <summary>The thing in the hand was rubbed (a degree of turn came from the mouse); the hermit crab inside a shell feels it (plan 23).</summary>
        public event Action Rubbed;
        /// <summary>The bag's part of <see cref="BeachLayout.Forbidden"/> (its footprint and shadow), null when there is no bag; what a walking creature keeps out of (plan 23).</summary>
        public System.Func<Vector3, bool> BagForbidden { get; private set; }
        readonly FlickLogic flickDefaults = new FlickLogic();   // the strength scale when there are no gestures (the smoke's way in)

        int? dressSeed;   // the launch seed of the tide staged by the accepted switch request
        double dressingStamp = -1.0;
        float blackHeldSeconds; bool holdGuardLogged;

        /// <summary>
        /// The gate of both black holds (the opening and a switch's Dressing): the tide has landed, or the hold has lasted
        /// <see cref="SessionGates.MaxBlackHoldSeconds"/> of real time. Called once a tick. Logs once when it lets go of a tide that is not ready.
        /// </summary>
        bool TideIn(bool ready)
        {
            bool waiting = !ready && (!Opening.Done || Switch.CurrentPhase == BeachSwitchLogic.Phase.Dressing);
            if (waiting) blackHeldSeconds += Time.unscaledDeltaTime; else { blackHeldSeconds = 0f; holdGuardLogged = false; }
            bool tideIn = SessionGates.TideIn(ready, blackHeldSeconds);
            if (tideIn && !ready && !holdGuardLogged)
            {
                holdGuardLogged = true;
                int pending = 0;
                if (Layout != null) foreach (var v in Layout.Pebbles) if (v != null && !v.Ready && !v.Failed) pending++;
                Debug.LogWarning("BeachSession: the tide is not in after " + SessionGates.MaxBlackHoldSeconds + " s, lifting the black anyway; " + pending + " views still pending.");
            }
            return tideIn;
        }
        /// <summary>
        /// Seconds of real time between the tick that reached Dressing (before <see cref="Dress"/>) and the first tick of FadingIn,
        /// for the last beach switch: how long the screen was really held black. -1 before any switch has finished Dressing.
        /// </summary>
        public float LastDressSeconds { get; private set; } = -1f;
        readonly System.Random spotRng = new System.Random();   // where a released pebble is set down
        Vector3 handBase;

#if UNITY_EDITOR
        const string DefaultFile = "satchel.dev.json";   // the Editor keeps its own collection: play-mode checks must not write into the player's (review of plan 4b)
#else
        const string DefaultFile = SatchelFile.FileName;
#endif
        string Path => string.IsNullOrEmpty(SatchelPath) ? System.IO.Path.Combine(Application.persistentDataPath, DefaultFile) : SatchelPath;

        void Start()
        {
            Data = SatchelFile.Load(Path);
            FoundGenerators.PrepareAll();   // main thread: what the workers' bakes need is loaded
            int launchSeed = BeachLayout.NewLaunchSeed();
            Passers?.Reseed(launchSeed ^ 0x1D872B41);   // the sky's passers follow the launch
            if (Layout != null) { FrameLayout(); Layout.Beach = Switch.Current; Layout.Cairn = CairnDraw.For(Switch.Current, launchSeed); Layout.Stage(Switch.Current, launchSeed); }   // first, so the tide's bakes are not queued behind the bag's
            FullScreenRenderSize.CurrentSetting = Data.lines;   // the player's fineness from the save (plan 28)
            if (Data.lines != 0) FullScreenRenderSize.Apply(Data.lines);   // the camera's FullScreenRenderSize may have started before this, with 0 (Start order is not defined); a no-op in the Editor and when nothing changes
            Language = AppSettings.Language(Data, Application.systemLanguage);
            Logic.Handedness = AppSettings.ParseHandedness(Data.handedness);
            if (Hand != null && Camera != null) { Hand.Handedness = Logic.Handedness; Hand.Attach(Camera.transform); handBase = Hand.transform.localPosition + RestDrop; Hand.transform.localPosition = handBase; }
            Opening.ShowTitle = SessionGates.TitleCardAllowed(Data.titleCardShown, Data.ReadOnly);
            Satchel?.Bind(Data, d => SatchelFile.Save(Path, d));   // the camera's pose now is the one the lean comes back to
            Lie?.Bind();   // and the one lying down comes back to
            if (Satchel != null) Satchel.Poured += count => Sound?.Rattle(count);
            var bag = Bag;
            if (Picker != null && bag != null) Picker.Filter = v => Satchel.State.Current == SatchelLogic.State.Open ? bag.Contains(v) : !bag.Contains(v);
            if (Picker != null && bag != null) { var bagRoot = bag.transform; Picker.AssistFrom = c => BagState == SatchelLogic.State.Open || !c.transform.IsChildOf(bagRoot); }   // the closed bag's click opens it: no assist from it
            if (Overlay != null)
            {
                Overlay.BeachChosen += OnBeachChosen;
                Overlay.LanguageToggled += () => SetLanguage(Language == "fr" ? "en" : "fr");
                Overlay.HandToggled += OnHandToggled;
                Overlay.PictureToggled += OnPictureToggled;
                Overlay.QuitRequested += Quit;
                SetOverlayLabels();
                Overlay.SetPicture(FullScreenRenderSize.LinesInForce(Data.lines));
            }
            if (Dresser != null) { Dresser.AmbientScale = 0f; var preset = BeachPresets.For(Switch.Current); Dresser.Apply(preset); DressRings(preset); Dresser.WarmSky(); }   // the cloud layer's first use is paid here, behind the opening's black (plan 25)
            if (Sound != null) Sound.Beach = Switch.Current;
            Fade?.Set(1f);
            Rings?.Prewarm(new Vector3(0f, Dresser != null && Dresser.Water != null ? Dresser.Water.transform.position.y : 0f, 12f));   // the first ring's shader (and the gaze's depth of field) are paid behind the black, not by the first throw
            if (Layout != null)
            {
                if (bag != null && bag.BodyCollider != null)
                {
                    var bagBounds = bag.BodyCollider.bounds;
                    var footprint = bagBounds; footprint.Expand(0.10f);   // no pebble inside or against the bag
                    var restEye = Camera != null ? Camera.transform.position : Vector3.zero;   // at rest, as Bind kept it: the pose the layout's frame uses
                    // ...and none the bag hides from the camera at rest: the footprint is its base, and the camera looks at it from low (plan 14)
                    bagRule = p => footprint.Contains(new Vector3(p.x, footprint.center.y, p.z)) || (Camera != null && BagShadow.Hides(bagBounds, restEye, p + Vector3.up * 0.02f));
                }
                ComposeForbidden();
                FrameLayout(); Layout.Beach = Switch.Current;
            }
            Wrack?.Build(Switch.Current, launchSeed, bagRule);   // before the pebbles, with the same seed and the bag's rule alone; with or without a layout, as Dress does
            SetStrand();
            if (Layout != null) Layout.Cairn = CairnDraw.For(Switch.Current, launchSeed);   // the same plan the stage was given
            Layout?.Build(launchSeed);   // the opening waits, black, until it has landed
            Lives?.NewTide(Switch.Current, launchSeed);   // the small lives of the same tide, once (the crab waits for the layout to land)
            if (Picker != null) Picker.Picked += OnPicked;
            if (Gestures != null)
            {
                Gestures.Enabled = false;
                Gestures.Polished += OnPolished;
                Gestures.RubbedBy += OnRubbed;
                Gestures.LickStarted += OnLickStarted;
                Gestures.Flicked += v => { if (!Controls.PadLeads) Throw(v); };   // a controller throws with a button (plan 26d): its stick's hard stroke must never send the stone to sea
            }
            WireStack();
            if (Thrown != null) { Thrown.Landed += OnThrownLanded; Thrown.Gone += OnThrownGone; Thrown.Skipped += OnThrownSkipped; Thrown.Sank += OnThrownSank; }
            Logic.SaveRequested += OnSaveRequested;
        }

        /// <summary>Subscribes to the fall's end (plan 22). Idempotent; Start calls it, and so do the tests, which do not run Start.</summary>
        internal void WireStack()
        {
            if (Layout != null)
            {
                Layout.Removable = CanBeGivenUp;
                Layout.GivenUp -= OnGivenUp;
                Layout.GivenUp += OnGivenUp;
                Layout.CairnRaised -= OnCairnRaised;
                Layout.CairnRaised += OnCairnRaised;
                if (Layout.CairnStones.Count > 0) OnCairnRaised(Layout.CairnStones);   // raised before the wiring (a tide laid synchronously): seat it now
            }
            if (Stack == null) return;
            Stack.CameToRest -= OnCameToRest;
            Stack.CameToRest += OnCameToRest;
            Stack.Knocked -= OnKnocked;
            Stack.Knocked += OnKnocked;
        }

        /// <summary>What a cairn may take out of its way: not the thing in the hand (nor what it was taken from or is to be set on), nothing falling, nothing that carries or rests on another.</summary>
        internal bool CanBeGivenUp(FoundView view)
        {
            if (view == null) return false;
            if (Held != null && (Held.View == view || Held.SetOn == view || Held.WasOn == view)) return false;
            if (Stack != null && Stack.IsFalling(view)) return false;
            return Stacks.SupportOf(view) == null && !Stacks.Leans(view) && Stacks.Carried(view).Count == 0;
        }

        /// <summary>A thing is given up for a cairn: nothing here may keep it (the picker's hover; the stacks).</summary>
        void OnGivenUp(FoundView view)
        {
            if (Picker != null && Picker.Hovered == view) Picker.SetHovered(null);
            Stacks.Forget(view);
        }

        /// <summary>A cairn stands (plan 22): each stone but the bottom one rests on the one under it. After <see cref="Stacks"/>.Clear of the tide, which a raise always follows.</summary>
        internal void OnCairnRaised(System.Collections.Generic.IReadOnlyList<FoundView> stones)
        {
            for (int i = 1; i < stones.Count; i++) Stacks.Seat(stones[i], stones[i - 1]);
        }

        /// <summary>
        /// Raises a cairn on the present tide (the dev key C and the smoke): a forced plan from a fresh seed. False while a thing is held,
        /// and when the layout says no (one stands already, or no spot is free).
        /// </summary>
        public bool RaiseACairn()
        {
            if (Layout == null || Held != null) return false;
            var plan = CairnDraw.For(Layout.Beach, BeachLayout.NewLaunchSeed(), force: true);
            return plan.HasValue && Layout.AddCairn(plan.Value);
        }

        readonly KnockGate knockGate = new KnockGate();

        /// <summary>A falling stone knocked something (plan 22): heard through the gate, on stone when what it struck is a thing of the beach.</summary>
        internal void OnKnocked(FoundView view, float speed, Collider other)
        {
            if (view == null || Sound == null) return;
            if (speed < HandVoice.MinKnockSpeed) return;
            if (!knockGate.Allow(view.GetHashCode(), Time.unscaledTime)) return;
            Sound.Knock(KindOf(view), speed, other != null && other.GetComponent<FoundView>() != null);
        }

        /// <summary>Pick a pebble as a click would (the picker calls this; the workbench and tests may too).</summary>
        public void Pick(FoundView view) => OnPicked(view);
        /// <summary>Starts a lick as the gesture would (smoke test and scripted checks).</summary>
        public void Lick() => OnLickStarted();

        void OnPicked(FoundView view)
        {
            if (view == null || !view.Ready) return;   // a pebble still baking has no face to pick
            var record = Satchel != null ? Satchel.TakeOut(view) : null;   // one released onto the sand is no longer the bag's: workable again; in hand, the bag's layout leaves it alone
            if (!Logic.Pick(view.Key.Seed, record != null)) { if (record != null) Satchel.PutBackIn(view); return; }   // a kept pebble is finished: rub-only (spec §3.4, §3.6)
            Held = new HeldObject { View = view, Record = record, ReturnPosition = view.transform.position, ReturnRotation = view.transform.rotation };
            var col = view.GetComponent<Collider>(); if (col != null) col.enabled = false;
            returnFrom = null; carry.End();
            Held.WasOn = Stacks.SupportOf(view);   // what it rested on, for a tap of R
            var body = view.GetComponent<FoundBody>();
            Held.WasFalling = body != null && body.Falling;   // picked in mid-air: its pose is no place to go back to
            Stack?.Release(view);                  // picked in mid-fall: the body goes, no rest is announced
            Stacks.Forget(view);
            LetFall(push: false);                  // whatever it carried, directly or not, comes down
            FoundBody.Prepare(view);               // the hull is cooked now, not when it is next set down on a stone
            Sound?.Click(KindOf(view));
            if (Hand != null)
            {
                if (Hand.Handedness != Logic.ActiveHandedness) { Hand.Handedness = Logic.ActiveHandedness; Hand.Attach(Camera.transform); handBase = Hand.transform.localPosition + RestDrop; Hand.transform.localPosition = handBase; }
                var r = view.GetComponent<Renderer>();
                var size = r != null ? r.localBounds.size : Vector3.one * 0.05f;
                Hand.PoseFor(Handling.PinchSize(size, view.ShowsItsTop));   // a shell is pinched along its height, seen top-on (plan 15)
            }
            view.Sharpen(HeldTextureSize);   // sharper textures in the background; mesh, wetness and state stay
            Picked?.Invoke(view);
        }

        /// <summary>Where the held thing rests: in the hand's hold, or on its way to the mouth and back around a lick (plan 27). Every state reads it: a thing kept or put back just after a lick leaves from where it is.</summary>
        Vector3 HeldRest() => Camera.transform.TransformPoint(LickReach.Offset(HoldOffset, LickOffset, lickReach.Blend, Logic.ActiveHandedness == Handedness.Left));

        /// <summary>P (or later the pad's shoulder): a postcard when a beach is on screen, nothing in the black.</summary>
        internal void PostcardPressed()
        {
            if (Postcard == null || !PostcardLogic.Allowed(Opening.Done, Switch.CurrentPhase)) return;
            Postcard.Take();
        }

        /// <summary>The cursor is locked and hidden while a pebble is in hand and while one is not sitting (plan 25: the mouse turns the gaze).</summary>
        internal bool CursorWanted => SessionGates.CursorLocked(Held != null || !Seated);

        /// <summary>True without a <see cref="Lie"/>: one always sits.</summary>
        public bool Seated => Lie == null || !Lie.enabled || Lie.Seated;   // a lying switched off sits (it put the eye back as it went: LieDown.SitNow)

        /// <summary>L from the sitting: lies down if allowed, false otherwise (and false when not sitting: <see cref="SitUp"/> is the way up).</summary>
        public bool LieDown() => Lie != null && Lie.enabled && Seated && Lie.Logic.Toggle(LieAllowedNow());

        /// <summary>Sits back up from lying or going down; false when already sitting or getting up.</summary>
        public bool SitUp() => Lie != null && Lie.enabled && Lie.Logic.SitUp();

        bool LieAllowedNow() => SessionGates.LieAllowed(Free, Logic.Current, Opening.Done, Switch.CurrentPhase, OverlayState.Alpha, BagState);

        bool bagWasHeld, secondaryWasHeld;
        /// <summary>The right button went down (or was already down) while one was not sitting: that press is spent, it is never the overlay's long press. Cleared by the first frame it is up.</summary>
        bool secondaryVoid;

        /// <summary>
        /// What the overlay's long press is handed: the right button, unless this press began while not sitting (the one that sat up, or one already
        /// down when L was pressed). Read after <see cref="LieStep"/> in the frame; internal so a test can read it (EditMode frames have no time).
        /// </summary>
        internal bool SecondaryForOverlay(in ControlFrame f) => f.SecondaryHeld && !secondaryVoid;

        /// <summary>
        /// What turns the gaze while lying: the carried hand's motion, plus on a pad the right stick (the mouse's delta is both of them in one
        /// frame: it counts once).
        /// </summary>
        /// <summary>What moves a carried thing this frame: the mouse's own travel, or a controller's stick at <see cref="PadMapping.CarrySlow"/> of the pointer's speed (a place to set a stone on another is small).</summary>
        internal static Vector2 CarryMove(in ControlFrame f) => f.FromPad ? f.CarryDelta * PadMapping.CarrySlow : f.CarryDelta;

        internal static Vector2 LookDelta(in ControlFrame f) => f.CarryDelta + (f.FromPad ? f.DragDelta : Vector2.zero);

        /// <summary>
        /// L and the presses that sit the eye back up (plan 25). Seated, L lies down if allowed. Not seated, L turns the move round from where it is
        /// (down again if allowed) and Escape, a click (the pad's A; its right stick turns the gaze), K, R, a fresh right button or a fresh B only sit up. True when the frame's press was spent on that:
        /// nothing else is done with it (no overlay, no bag, no pick). P and the beach keys are no presses of that kind.
        /// </summary>
        internal bool LieStep(in ControlFrame f)
        {
            bool freshBag = f.BagHeld && !bagWasHeld;
            bagWasHeld = f.BagHeld;
            bool freshSecondary = f.SecondaryHeld && !secondaryWasHeld;
            secondaryWasHeld = f.SecondaryHeld;
            if (!f.SecondaryHeld) secondaryVoid = false;
            else if (Lie != null && !Seated) secondaryVoid = true;
            if (Lie == null || !Lie.enabled) return false;
            if (Seated) { if (f.LiePressed) Lie.Logic.Toggle(LieAllowedNow()); return false; }
            if (f.LiePressed) { Lie.Logic.Toggle(LieAllowedNow()); return true; }
            bool click = f.FromPad ? f.PadSouthPressed : f.PrimaryPressed;   // the pad's right stick is a drag: it turns the gaze, it is no click
            if (f.EscapePressed || click || f.KeepPressed || f.PutBackPressed || freshSecondary || freshBag) { Lie.Logic.SitUp(); return true; }
            return false;
        }

        /// <summary>What the pad's mapping needs to know this frame (plan 24): the left stick is the carried hand, the right stick is the bag's wheel only while the bag listens to it (open, hand empty).</summary>
        internal void PublishPadContext()
        {
            Controls.Carrying = Logic.Current == SessionLogic.State.Returning || Logic.Current == SessionLogic.State.Carrying || !Seated;   // lying, the left stick turns the gaze
            Controls.BagOpen = BagState == SatchelLogic.State.Open && Free;
            Controls.Holding = Logic.Current == SessionLogic.State.Holding;   // the pad's left stick turns the thing (plan 26b)
            Controls.MenuOpen = OverlayState.Open;   // the pad's stick and d-pad move the menu's selection, B cancels (plan 26c)
            Controls.InHand = Held != null;   // the pad's A puts back and carries, X keeps, Y throws (plan 26d); with an empty hand A takes
            Controls.KeptInHand = Held != null && Held.FromSatchel;   // a thing out of the bag: A puts it back in the bag, X sets it on the sand
        }

        /// <summary>
        /// The menu by a controller, without the pointer (plan 26c; 2026-11-25: the request that up, down, left and right with the stick or the pad move about the menu, A validate,
        /// B cancel or leave it). While the menu shows and the controller leads, a selection stands in for the pointer: it starts on the beach
        /// one is on, the frame's <see cref="ControlFrame.MenuMove"/> moves it, A presses the selected button, B goes back from the list or closes the menu.
        /// With the mouse leading there is no selection and nothing here acts.
        /// </summary>
        internal void PadMenu(in ControlFrame ctl)
        {
            if (Overlay == null) return;
            bool navigate = OverlayState.Open && Controls.PadLeads;
            if (navigate != Overlay.PadNavigation)
            {
                int beach = 0;
                for (int i = 0; i < Overlay.Order.Length; i++) if (Overlay.Order[i] == Switch.Current) beach = i;
                Overlay.SetPadNavigation(navigate, beach);
                return;   // the frame the selection appears presses nothing: nobody had seen what was selected (review of plan 26c)
            }
            if (!navigate) return;
            if (ctl.MenuMove != Vector2Int.zero) Overlay.Navigate(ctl.MenuMove);
            if (ctl.PadSouthPressed) Overlay.ActivateSelected();
            else if (ctl.MenuCancelPressed && !Overlay.Cancel()) OverlayState.Close();
        }

        /// <summary>The pad's A presses what its pointer is on while the overlay shows (the UI module has no pad bindings). A mouse frame never comes here. Since plan 26c the menu is used by its selection (<see cref="PadMenu"/>) and the overlay refuses this click while it has one.</summary>
        internal void PadClick(in ControlFrame ctl)
        {
            // Only while the menu is open (review of plan 26c): during its fade-out the raycasts are back, and an A meant for a pebble pressed the menu button under the hidden pointer.
            if (ctl.FromPad && ctl.PadSouthPressed && Overlay != null && OverlayState.Open) Overlay.ClickAt(ctl.Pointer);
        }

        void Update()
        {
            bool moved = Gestures != null && Gestures.MouseMovedThisFrame;
            float dt = Mathf.Min(Time.deltaTime, MaxTickSeconds);   // one clamp for every logic: a bake hitch must not skip a fade or a lift
            var before = Logic.Current;
            Logic.Tick(dt, moved);
            Stack?.Tick(dt);   // the only thing that steps PhysX, and only while something falls (StackPhysics has no Update of its own)
            if (Logic.Current == SessionLogic.State.Beach && Held != null)
            {
                if (before == SessionLogic.State.Keeping) FinishKeep();
                else if (before == SessionLogic.State.Returning) FinishReturn();
            }
            if (Dresser != null && Dresser.Light.ExposureEv != 0f)   // a default light (all zeros) until the first Apply
            {
                if (Picker != null) Picker.GlowScale = Dresser.Light.EmissiveScale;
                if (Rings != null) Rings.Gleam = Dresser.Light.Gleam;
            }
            PublishPadContext();
            var ctl = Controls.Current;
            bool holdingKept = Held != null && Held.FromSatchel;
            KeyStep(ctl);
            PadThrow(ctl);
            bool lieSpent = LieStep(ctl);
            if (ctl.PostcardPressed) PostcardPressed();
            StepCarry(dt, ctl.PutBackHeld, CarryMove(ctl));
            StepShadow(dt);
            bool seated = Seated;
            bool overlayOk = seated && SessionGates.OverlayAllowed(Free, Logic.Current, Opening.Done, Switch.CurrentPhase, BagState);
            bool satchelOk = seated && SessionGates.SatchelToggleAllowed(Free, Logic.Current, OverlayState.Alpha, Switch.CurrentPhase, Opening.Done);
            bool tipOk = seated && SessionGates.TipAllowed(Free, Logic.Current, OverlayState.Alpha, Switch.CurrentPhase, BagState);
            var mouseNow = Mouse.current;   // only for WarpCursorPosition below
            BeachKey(ctl.Beach);
            if (ctl.EscapePressed && !lieSpent)
            {
                switch (SessionGates.EscapeFor(holdingKept && Logic.Current == SessionLogic.State.Holding, Held != null, BagState, overlayOk))
                {
                    case SessionGates.EscapeTarget.PutBackKept: PutBack(); break;
                    case SessionGates.EscapeTarget.CloseSatchel: Satchel?.Toggle(satchelOk); break;
                    case SessionGates.EscapeTarget.Overlay: OverlayState.ToggleRequested(true, true); break;
                }
            }
            if (Satchel != null)
            {
                Satchel.KeepFlap = Logic.Current == SessionLogic.State.Keeping && !holdingKept ? KeepChoreography.Flap(Logic.Phase) : 0f;   // a keep opens the flap for the pebble to go in (plan 9)
                Satchel.Tick(dt, satchelOk, tipOk, Free, ReadSatchelInput(ctl));
                if (Satchel.State.JustOpened) Sound?.Creak();
            }
            if (Lie != null && Lie.enabled) Lie.Tick(dt, Lie.Logic.Current == LieLogic.Phase.Lying ? LookDelta(ctl) : Vector2.zero);   // never a disabled one: its tick would undo what its OnDisable gave back
            if (Passers != null && Dresser != null) Passers.Tick(dt, Lie != null && Lie.Logic.Current == LieLogic.Phase.Lying, Dresser.Light);   // after the lie: lying, not on the way down or up
            OverlayState.RightButton(SecondaryForOverlay(ctl), dt, overlayOk);
            OverlayState.Tick(dt);
            Overlay?.SetAlpha(OverlayState.Alpha);
            PadMenu(ctl);
            PadClick(ctl);
            Controls.MenuOpen = OverlayState.Open;   // again, after this frame's Escape and B: the next frame is built knowing it (PublishPadContext ran before them)
            if (Picker != null) Picker.Enabled = seated && SessionGates.PickingAllowed(Free, Logic.Current, OverlayState.Alpha, Switch.CurrentPhase, BagState);
            bool lockCursor = CursorWanted;
            if (warpAgain.HasValue && mouseNow != null) { if (Application.isFocused) { mouseNow.WarpCursorPosition(warpAgain.Value); Controls.SessionWarped(warpAgain.Value); } warpAgain = null; }
            if ((Cursor.lockState == CursorLockMode.Locked) != lockCursor)
            {
                if (lockCursor && mouseNow != null) cursorReturn.Locking(mouseNow.position.ReadValue());
                Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !lockCursor;
                // macOS pins a locked cursor to the window centre: send it back where the pebble was clicked, and again next
                // frame in case the unlock recentres it late (plan 9).
                var back = lockCursor ? null : cursorReturn.Unlocking();
                if (back.HasValue && mouseNow != null && Application.isFocused) { mouseNow.WarpCursorPosition(back.Value); Controls.SessionWarped(back.Value); warpAgain = back; }   // never move the cursor in another app
            }
            bool layoutReady = TideIn(Layout == null || Layout.Ready);   // the first beach, or the new tide of a switch, has landed (or the guard let go)
            Opening.Tick(dt, layoutReady);
            if (Opening.TitleStarted) { Data.titleCardShown = true; TrySave(); }
            Title?.Set(Strings.Get("title", Language), Opening.TitleAlpha);
            Switch.OpeningDone = Opening.Done;
            var phaseBefore = Switch.CurrentPhase;
            if (Switch.Tick(dt, layoutReady)) { dressingStamp = Time.realtimeSinceStartupAsDouble; LastDressSeconds = -1f; if (Dresser != null) Dresser.AmbientScale = 0f; Dress(Switch.Current); }
            else if (phaseBefore == BeachSwitchLogic.Phase.Dressing && Switch.CurrentPhase == BeachSwitchLogic.Phase.FadingIn && dressingStamp >= 0.0)
            {
                LastDressSeconds = (float)(Time.realtimeSinceStartupAsDouble - dressingStamp);
                dressingStamp = -1.0;
            }
            if (Dresser != null) Dresser.AmbientScale = Opening.Ambient01 * (1f - Switch.Alpha);   // the sound follows the black
            Fade?.Set(Mathf.Max(Switch.Alpha, Opening.BlackAlpha));
            if (Skips != null) Skips.Dim = 1f - Mathf.Max(OverlayState.Alpha, Mathf.Max(Switch.Alpha, Opening.BlackAlpha));
            if (Gestures != null)
            {
                Gestures.Enabled = Logic.Current == SessionLogic.State.Holding;
                Gestures.PolishAllowed = Logic.PolishAllowed;
                Gestures.LickAllowed = Logic.LickAllowed;
                if (Logic.Current == SessionLogic.State.Holding)
                {
                    bool polishing = Gestures.Current == GestureLogic.Gesture.Polish;
                    float smooth = Held != null ? Held.View.State.Smoothness : 0f;
                    Sound?.SetStroke(polishing ? Gestures.StrokeSpeed01 : 0f, smooth, KindOf(Held?.View));
                    PolishGrain.Smoothness = smooth;
                    if (grain.Step(Gestures.Strokes.Speed * dt, polishing, smooth, dt)) Haptics.Grain(smooth);   // the grain under the thumb (plan 24)
                }
                else { Sound?.SetStroke(0f); grain.Reset(); }
                if (Hand != null) Hand.Thumb(Logic.Current == SessionLogic.State.Holding ? Gestures.Thumb : 0f);
                if (Hand != null) Hand.ThumbOnFace = Held != null && Logic.Current == SessionLogic.State.Holding;   // read by the hand's LateUpdate this frame
            }
            bagHint.Tick(dt, BagState == SatchelLogic.State.Open && Free && Data.kept.Count > 0, ctl.AnyActivity, Logic.StillSeconds);
            if (Overlay != null && (Controls.PadHelp != overlayPadHelp || Controls.LabelsVersion != overlayLabelsVersion)) SetOverlayLabels();   // the device in use changed: the menu's words follow
            if (Hints != null)
            {
                RefreshHintWords();
                if (Logic.HintsVisible)
                {
                    if (holdingKept) Hints.Show(hintOntoSand, hintBackInBag);
                    else if (Lives != null && Lives.Lives(HeldView)) Hints.Show(hintPutBack, "");   // the crab's shell is not kept: no keep word
                    else Hints.Show(hintPutBack, hintKeep);
                }
                else if (bagHint.Visible) Hints.Show("", hintEmptyBag);   // by the bag, bottom right
                else Hints.Hide();
            }

            if (Held == null) lickReach.Reset(); else lickReach.Tick(dt, Logic.Current == SessionLogic.State.Licking);
            if (Lie != null && Lie.Gaze != null) Lie.Gaze.Near01 = lickReach.Blend;   // the eye's focus comes in with the thing (plan 27)
            if (Held == null) return;
            var held = Held.View.transform;
            switch (Logic.Current)
            {
                case SessionLogic.State.Lifting:
                {
                    float e = Mathf.SmoothStep(0f, 1f, Logic.Phase);
                    held.position = Vector3.Lerp(Held.ReturnPosition, HeldRest(), e);   // from where it was picked
                    if (Held.View.ShowsItsTop) held.rotation = Quaternion.Slerp(Held.ReturnRotation, PresentedRotation(), e);   // a shell turns its top to the eye over the lift (plan 15); the rub takes over once held
                    break;
                }
                case SessionLogic.State.Holding:
                    held.position = HeldRest();
                    if (before == SessionLogic.State.Lifting && Held.View.ShowsItsTop) held.rotation = PresentedRotation();   // the lift's last step, whole
                    break;
                case SessionLogic.State.Licking:
                    held.position = HeldRest();
                    break;
                case SessionLogic.State.Keeping:
                {
                    var bag = Bag;
                    if (bag != null && bag.Lining != null)
                    {
                        // Over the open bag, into it, hidden under the closing flap (plan 9).
                        var inside = bag.Lining.position + Vector3.up * 0.02f;
                        var over = inside + Vector3.up * KeepOverHeight;
                        held.position = KeepChoreography.Position(Logic.Phase, HeldRest(), over, inside);
                        var r = Held.View.GetComponent<Renderer>(); if (r != null) r.enabled = KeepChoreography.Visible(Logic.Phase);
                        if (Logic.Phase >= KeepChoreography.OverEnd) Hand?.SetHoldPose(0f);   // the hand opens over the bag
                    }
                    else
                    {
                        var o = HoldOffset; if (Logic.ActiveHandedness == Handedness.Left) o.x = -o.x;
                        var away = Camera.transform.TransformPoint(o + new Vector3(Logic.ActiveHandedness == Handedness.Left ? -0.35f : 0.35f, -0.45f, 0f));   // toward where a bag would be
                        held.position = Vector3.Lerp(HeldRest(), away, Mathf.SmoothStep(0f, 1f, Logic.Phase));
                    }
                    break;
                }
                case SessionLogic.State.Returning:
                {
                    float e = Mathf.SmoothStep(0f, 1f, Logic.Phase);
                    held.position = Vector3.Lerp(returnFrom ?? HeldRest(), Held.ReturnPosition, e);   // a carried thing comes down from where it is; a tap's start is the hold, as before
                    held.rotation = Quaternion.Slerp(held.rotation, Held.ReturnRotation, e);
                    break;
                }
            }
        }

        /// <summary>K and R as the Input System says them this frame (plan 22: a tap of R is the put back, and R pressed on a beach thing may become a carry).</summary>
        internal void KeyStep(in ControlFrame f) => KeyStep(f.KeepPressed, f.PutBackPressed);

        /// <summary>A tap of the controller's throw button still throws: this share over <see cref="FlickLogic.MinSpeedPx"/> (by eye, 2026-11-25).</summary>
        public const float PadThrowFloor = 1.15f;

        /// <summary>
        /// A controller's throw as the flick's velocity the law takes (plan 26d; 2026-11-25: a stone could not be thrown for a skip with a controller):
        /// a stick cannot be let go on the move as a mouse button is, so a button throws and its hold is the strength, from a little over the weakest flick (a tap)
        /// to the hardest (the hold complete). Sideways as the left stick said at the release, else outward from the hand that holds. Pure.
        /// </summary>
        internal static Vector2 PadThrowVelocity(float charge01, float side, bool leftHanded, float minSpeedPx, float fullSpeedPx)
        {
            float toward = side != 0f ? Mathf.Sign(side) : (leftHanded ? -1f : 1f);
            return new Vector2(toward * Mathf.Lerp(minSpeedPx * PadThrowFloor, fullSpeedPx, Mathf.Clamp01(charge01)), 0f);
        }

        /// <summary>The controller's throw button was let go with a thing in hand: the throw, by the same door as a flick (<see cref="Throw"/> refuses what cannot be thrown now).</summary>
        internal void PadThrow(in ControlFrame f)
        {
            if (!f.ThrowReleased) return;   // only a controller says it, whoever leads the pointer on that frame (review of plan 26d: a mouse nudged on the release lost the throw)
            var flick = Gestures != null ? Gestures.Flick : flickDefaults;
            Throw(PadThrowVelocity(f.ThrowCharge01, f.ThrowSide, Logic.ActiveHandedness == Handedness.Left, flick.MinSpeedPx, flick.FullSpeedPx));
        }

        internal void KeyStep(bool kPressed, bool rPressed)
        {
            if (Logic.Current != SessionLogic.State.Holding || Held == null) return;
            if (Held.FromSatchel) { if (kPressed) PutBack(); else if (rPressed) ReleaseHeld(); }   // K back in the bag (spec §3.6), R onto the sand (plan 13)
            else if (kPressed && Lives != null && Lives.Lives(HeldView)) PutBack();   // a shell with a live crab is not kept (plan 23)
            else if (kPressed && Logic.Keep()) Sound?.Creak();
            else if (rPressed) PressR();
        }

        /// <summary>
        /// R pressed on a beach thing in Holding: the put back of before, and a press that becomes a carry if R is held for
        /// <see cref="CarryLogic.HoldSeconds"/>. The pointer starts on the screen point of the sand under the thing's place.
        /// </summary>
        internal void PressR()
        {
            PutBack();
            if (Logic.Current != SessionLogic.State.Returning || Held == null || Held.FromSatchel || Camera == null) return;
            var place = Held.ReturnPosition;
            var onSand = Camera.WorldToScreenPoint(new Vector3(place.x, SandRelief.Height(place.x, place.z), place.z));
            if (onSand.z > 0f) carry.Press(new Vector2(onSand.x, onSand.y));
        }

        /// <summary>The ray through a screen point met with the sand (a plane in the field, then the relief under the point found); null when it does not meet it.</summary>
        internal Vector3? SandPoint(Vector2 pointer)
        {
            if (Camera == null) return null;
            var ray = Camera.ScreenPointToRay(new Vector3(pointer.x, pointer.y, 0f));
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return null;
            float h = SandRelief.Height(0f, 1f);
            Vector3 p = default;
            for (int i = 0; i < 4; i++)
            {
                float t = (h - ray.origin.y) / ray.direction.y;
                if (t <= 0f) return null;
                p = ray.origin + ray.direction * t;
                h = SandRelief.Height(p.x, p.z);
            }
            return new Vector3(p.x, h, p.z);
        }

        /// <summary>
        /// One frame of what R held does (plan 22), from what the Input System says: a press that is still down past the hold becomes a carry; in a
        /// carry the mouse moves the pointer over the sand (<see cref="BeachLayout.InField"/>), and the thing eases above what is under it, held beside the pointer's place
        /// (plan 22b, <see cref="CarrySide"/>); R let go sets it down at the pointer's place, or, when that place is not reachable (the bag, the wrack), at the place it was picked from, by the same rule.
        /// </summary>
        internal void StepCarry(float dt, bool rHeld, Vector2 mouseDelta)
        {
            if (carry.Pressed && Logic.Current == SessionLogic.State.Returning && Held != null)
            {
                if (carry.Tick(dt, rHeld) && !Logic.Carry()) carry.End();
            }
            else if (carry.Pressed && Logic.Current != SessionLogic.State.Carrying) carry.End();   // the thing landed, or was taken away
            if (Logic.Current != SessionLogic.State.Carrying) return;
            if (Held == null || Held.View == null || !carry.Carrying || Camera == null) { AbandonCarry(); return; }

            if (rHeld)
            {
                carry.Move(mouseDelta, p => { var s = SandPoint(p); return s.HasValue && (Layout == null || Layout.InField(s.Value)); });   // over the bag and the wrack too: only the set down is refused there
                var sand = SandPoint(carry.Pointer);
                if (!sand.HasValue) return;
                var view = Held.View; var tr = view.transform;
                var half = new Vector2(view.Size.x, view.Size.z) * 0.5f;
                var beside = sand.Value + CarrySide(view);   // held beside the place it will go to: the place and its shadow stay in view
                float top = Mathf.Max(StackSeat.TopUnder(sand.Value, half), StackSeat.TopUnder(beside, half));
                var target = new Vector3(beside.x, top + CarryLogic.HoverGap + view.RestHeight, beside.z);
                float k = CarryLogic.Follow(dt);
                tr.position = Vector3.Lerp(tr.position, target, k);
                tr.rotation = Quaternion.Slerp(tr.rotation, StackSeat.Flat(Held.ReturnRotation), k);
                return;
            }
            var at = SandPoint(carry.Pointer) ?? Held.ReturnPosition;
            if (Layout != null && !Layout.Reachable(at)) at = Held.ReturnPosition;   // let go over the bag or the wrack: set down where it was picked from, by the ordinary rule (seated, on the sand, or let go clear)
            carry.End();
            if (!SetDownAt(at, SessionLogic.SetDownSeconds)) AbandonCarry();   // refused: never left carrying
        }

        /// <summary>
        /// From the place a carried thing will go to, to where the hand holds it meanwhile (plan 22b, moved on 2026-11-20 after a screen capture):
        /// <see cref="CarryLogic.Offset"/>, across along the eye's right laid on the ground (to the right for the right hand, to the left for the
        /// left one: the arm comes from that side) and beyond along the eye's forward laid on the ground (the place lies in front of the thing).
        /// </summary>
        internal Vector3 CarrySide(FoundView view)
        {
            if (Camera == null || view == null) return Vector3.zero;
            var right = Camera.transform.right; right.y = 0f;
            var forward = Camera.transform.forward; forward.y = 0f;
            if (right.sqrMagnitude < 1e-6f || forward.sqrMagnitude < 1e-6f) return Vector3.zero;
            var offset = CarryLogic.Offset(Mathf.Max(view.Size.x, view.Size.z), Logic.ActiveHandedness == Handedness.Left);
            return right.normalized * offset.x + forward.normalized * offset.y;
        }

        // The landing shadow (plan 22b): where the carried thing would be set down now, asked again only when the pointer has moved or the plan is old.
        const float PlanMaxAge = 0.25f, PlanMovedMetres = 0.001f;
        Vector3 planPoint, planPosition; float planAge = float.MaxValue; bool planValid;

        /// <summary>
        /// The shadow's decisions for one frame (Update calls it after StepCarry; tests call it): in a carry it lies at the plan for the pointer's sand
        /// point (none while that point is not reachable); while a thing that lands on the beach is returning, at its landing point; in any other state it goes.
        /// </summary>
        internal void StepShadow(float dt)
        {
            if (Shadow == null) return;
            var state = Logic.Current;
            bool carrying = state == SessionLogic.State.Carrying && carry.Carrying;
            bool landing = state == SessionLogic.State.Returning && Held != null && !(Held.FromSatchel && !Held.ReturnsToSand);
            if (Held == null || Held.View == null || !Held.View.Ready || (!carrying && !landing)) { planValid = false; if (Shadow.Shown) Shadow.Hide(); return; }
            var view = Held.View;
            if (landing)
            {
                planValid = false;
                Shadow.Show(LandingPoint(view, Held.ReturnPosition, Held.ReturnRotation), Held.ReturnRotation, view.Size);
                return;
            }
            var flat = StackSeat.Flat(Held.ReturnRotation);   // the very flat SetDownAt takes in a carry
            var at = SandPoint(carry.Pointer) ?? Held.ReturnPosition;
            if (Layout != null && !Layout.Reachable(at)) { planValid = false; if (Shadow.Shown) Shadow.Hide(); return; }   // over the bag or the wrack: nothing is set down here, so no shadow
            planAge += dt;
            if (!planValid || planAge > PlanMaxAge || (at - planPoint).sqrMagnitude > PlanMovedMetres * PlanMovedMetres)
            {
                planValid = PlanSetDown(view, at, flat, out planPosition, out _, out _);
                planPoint = at; planAge = 0f;
            }
            if (!planValid) { if (Shadow.Shown) Shadow.Hide(); return; }
            Shadow.Show(LandingPoint(view, planPosition, flat), flat, view.Size);
        }

        /// <summary>
        /// A carry that cannot go on (nothing held, the thing destroyed, no camera, a set down refused) ends in a defined state: the pointer is
        /// forgotten and what is held goes back where it was picked, plainly; with nothing held the return runs out to the beach.
        /// </summary>
        void AbandonCarry()
        {
            carry.End();
            if (Logic.Current != SessionLogic.State.Carrying) return;
            if (Held != null && Held.View == null) Held = null;
            if (Held == null) Shadow?.Hide();
            if (Held != null)
            {
                returnFrom = Held.View.transform.position;
                Held.SetOn = null; Held.Falls = false;
            }
            Logic.SetDown(Logic.LowerSeconds);
        }

        /// <summary>Where a held shell ends the lift: its rest rotation turned so its top looks at the eye (plan 15).</summary>
        Quaternion PresentedRotation() => Handling.Present(Held.ReturnRotation, Camera.transform.forward, Camera.transform.up, Handling.PresentTiltDegrees);

        float reach;   // 0 = resting out of frame, 1 = socket on the pebble

        void LateUpdate()
        {
            // The hand rests out of frame; it drifts toward a hovered pebble, reaches it during the first part of
            // the lift, and from then on its socket is pulled onto the pebble (lifting, holding, licking, keeping, returning).
            if (Hand == null || Hand.Socket == null) return;
            Hand.transform.localPosition = handBase;
            Transform target = null;
            float wanted = 0f;
            if (Held != null && Logic.Current != SessionLogic.State.Beach)
            {
                target = Held.View.transform;
                wanted = Logic.Current == SessionLogic.State.Lifting ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Logic.Phase / ReachPhase))
                       : Logic.Current == SessionLogic.State.Keeping && Bag != null ? KeepChoreography.HandReach(Logic.Phase)   // lets go over the bag (plan 9 review)
                       : 1f;
                reach = wanted;
            }
            else
            {
                if (Picker != null && Picker.Hovered != null) { target = Picker.Hovered.transform; wanted = HoverReach; }
                reach = Mathf.MoveTowards(reach, wanted, Time.deltaTime * 2f);
                if (target == null) target = lastTarget;
            }
            if (target != null)
            {
                lastTarget = target;
                Hand.transform.position += (target.position - Hand.Socket.position) * reach;
            }

            // The thumb on the face we see, sliding across it with the stroke (plan 10); after the hand is placed, so the
            // solve sees this frame's hand. It ramps on in Holding and off otherwise (Update sets ThumbOnFace), the lick
            // included: the tongue passes up the middle of that face.
            if (Held != null && Hand.FaceWeight > 0f && Camera != null)
            {
                var cam = Camera.transform;
                var side = Logic.ActiveHandedness == Handedness.Left ? -cam.right : cam.right;   // the thumb comes from the hand's side
                float stroke = Gestures != null ? Gestures.Thumb : 0f;
                if (Logic.ActiveHandedness == Handedness.Left) stroke = -stroke;
                if (Held.View.ShowsItsTop)
                {
                    // a shell: held by its lower edge, the top left clear for the eye (plan 15); the thumb slides along that edge with the stroke
                    var toEye = (cam.position - Held.View.transform.position).normalized;
                    var rotation = Held.View.transform.rotation;
                    var offset = Handling.ThumbOffset(cam.up, side, Handling.ExtentAlong(Held.View.Size, rotation, cam.up), Handling.ExtentAlong(Held.View.Size, rotation, side), 0f);
                    Hand.PlaceThumb(Held.View.SurfacePoint(toEye, offset) + toEye * ThumbContact.PadMetres, toEye, stroke);   // the stroke bends the thumb along its length (plan 24b)
                }
                else
                {
                    var dir = ThumbContact.Direction(cam.position - Held.View.transform.position, side, cam.up, 0f);
                    Hand.PlaceThumb(Held.View.SurfacePoint(dir) + dir * ThumbContact.PadMetres, dir, stroke);   // the stroke bends the thumb along its length (plan 24b)
                }
            }
        }
        Transform lastTarget;

        void OnPolished(float seconds)
        {
            if (Held == null || Logic.Current != SessionLogic.State.Holding || !Logic.PolishAllowed) return;
            Held.View.State.Polish(seconds);
        }

        /// <summary>The beach key of this frame's controls (0 none, 1 to 4: grève, crique, grande plage, mer de lait).</summary>
        internal void BeachKey(int n)
        {
            switch (n)
            {
                case 1: OnBeachChosen(Beach.GreveDuSoir); break;
                case 2: OnBeachChosen(Beach.CriqueAuMole); break;
                case 3: OnBeachChosen(Beach.GrandePlage); break;
                case 4: OnBeachChosen(Beach.MerDeLait); break;
            }
        }

        void OnBeachChosen(Beach beach)
        {
            bool free = SessionGates.BeachSwitchAllowed(Free, Logic.Current, Switch.CurrentPhase, BagState);   // refused while a released pebble travels to the sand (it is still in hand) and while the bag pours out
            RequestBeach(beach, free);
            if (free) OverlayState.Close();   // a choice was made, the same beach included
        }

        /// <summary>
        /// Asks for a beach (<see cref="BeachSwitchLogic.Request"/>); when accepted, the new tide starts baking at once, during
        /// the fade out, and is laid behind black by <see cref="Dress"/>. False when refused. The overlay, the keys and the smoke test come through here.
        /// </summary>
        public bool RequestBeach(Beach beach, bool holdingNothing)
        {
            if (!Switch.Request(beach, holdingNothing)) return false;
            dressSeed = BeachLayout.NewLaunchSeed();
            if (Layout != null) { FoundGenerators.PrepareAll(); FrameLayout(); Layout.Cairn = CairnDraw.For(beach, dressSeed.Value); Layout.Stage(beach, dressSeed.Value); }
            return true;
        }



        /// <summary>The tide is laid for the frame at rest, even while the camera leans over the bag.</summary>
        void FrameLayout()
        {
            if (Layout == null) return;
            Layout.Frame = Satchel != null ? Satchel.RestFrame : (Camera != null ? RestFrame.Of(Camera) : (RestFrame?)null);
        }

        /// <summary>Saves the language first, then applies it: hints and overlay read Language every frame.</summary>
        public void SetLanguage(string lang)
        {
            Language = AppSettings.ChangeLanguage(Data, lang, d => SatchelFile.Save(Path, d));
            SetOverlayLabels();
        }

        bool overlayPadHelp; int overlayLabelsVersion = -1;

        /// <summary>The overlay's words for the language and the device in use (plan 26b); read again when either changes (<see cref="Update"/> compares, it does not rebuild every frame).</summary>
        internal void SetOverlayLabels()
        {
            overlayPadHelp = Controls.PadHelp; overlayLabelsVersion = Controls.LabelsVersion;
            Overlay?.SetLabels(Language, Logic.Handedness, overlayPadHelp, Controls.Labels);
        }

        // The hint lines, built when the language or the device's words change, so that showing them every frame allocates nothing. Two spaces between a word and its key, as before plan 26b.
        string hintLang; bool hintPad; int hintLabelsVersion = -1;
        string hintPutBack = "", hintKeep = "", hintOntoSand = "", hintBackInBag = "", hintEmptyBag = "";

        void RefreshHintWords()
        {
            bool pad = Controls.PadHelp; int version = Controls.LabelsVersion;
            if (hintLang == Language && hintPad == pad && hintLabelsVersion == version) return;
            hintLang = Language; hintPad = pad; hintLabelsVersion = version;
            var l = Controls.Labels;
            string putBackKey = ControlWords.PutBack(pad, l), keepKey = ControlWords.Keep(pad, l);
            hintPutBack = Strings.Get("putback", Language) + "  " + putBackKey;
            hintOntoSand = Strings.Get("ontosand", Language) + "  " + (pad ? keepKey : putBackKey);   // on a controller a kept thing's buttons are the other way round (PadMapping, keptInHand)
            hintKeep = keepKey + "  " + Strings.Get("keep", Language);
            hintBackInBag = (pad ? putBackKey : keepKey) + "  " + Strings.Get("backinbag", Language);
            hintEmptyBag = string.Format(Strings.Get("emptybag", Language), ControlWords.Bag(pad, l));
        }

        void OnHandToggled()
        {
            Logic.Handedness = AppSettings.ToggleHandedness(Data, d => SatchelFile.Save(Path, d));   // applies at the next pick
            SetOverlayLabels();
        }

        /// <summary>The picture button: the next fineness from what is in force now, saved like the hand (the same path logic, so a smoke run writes where the others do), applied at once.</summary>
        void OnPictureToggled()
        {
            int inForce = FullScreenRenderSize.LinesInForce(Data.lines);
            int lines = AppSettings.ChangeLines(Data, inForce, d => SatchelFile.Save(Path, d), FullScreenRenderSize.DisplayLines());
            FullScreenRenderSize.CurrentSetting = lines;
            FullScreenRenderSize.Apply(lines);
            Overlay?.SetPicture(lines);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        System.Func<Vector3, bool> bagRule;   // the satchel's footprint and shadow; the wrack is built with this alone

        /// <summary>The layout refuses the bag's ground and what the wrack blocks (its sticks): one delegate for the session.</summary>
        void ComposeForbidden() { var bag = bagRule; BagForbidden = bag; Layout.Forbidden = p => (bag != null && bag(p)) || (Wrack != null && Wrack.Blocks(p)); }

        /// <summary>The tide's strand, for the layout to lay shells along; none without a wrack.</summary>
        void SetStrand()
        {
            if (Layout == null) return;
            Layout.Drift = Wrack != null ? Wrack.Drift : null;   // the tide's drift things, laid with the layout
            if (Wrack == null) { Layout.Strand = null; return; }
            Layout.Strand = StrandOf(Wrack.Path);
        }

        /// <summary>The line shells lie along: the eye-side edge of the weed, so they lie in front of its core, not under it.</summary>
        internal static System.Func<float, float> StrandOf(WrackPath path) => x => path.Z(x) - path.HalfWidth;

        /// <summary>The rings take the beach's tint (warm by day, blue at night); the alpha stays the one the builder gave.</summary>
        void DressRings(BeachPreset preset)
        {
            if (Rings == null) return;
            var t = preset.RingTint; t.a = Rings.Tint.a; Rings.Tint = t;
        }

        /// <summary>Behind black: the preset goes on the scene and a new tide of pebbles comes in.</summary>
        void Dress(Beach beach)
        {
            FoundGenerators.PrepareAll();
            if (Dresser != null) { var preset = BeachPresets.For(beach); Dresser.Apply(preset); DressRings(preset); }
            if (Sound != null) Sound.Beach = beach;
            int seed = dressSeed ?? BeachLayout.NewLaunchSeed();   // none staged (a request that did not come through RequestBeach): the bakes start now
            dressSeed = null;
            LayTide(beach, seed);
        }

        /// <summary>Behind the black, before a new tide: nothing of the old sea stays.</summary>
        internal void ForgetTheOldSea()
        {
            Rings?.Clear();    // a ring of the old sea must not show on the new one
            Thrown?.Clear();   // what still flies goes with the old tide (Gone destroys it), never over the new sea
            Skips?.Clear();    // the line of a stone that sank in the old sea
            Stack?.Clear();    // nothing falls on, and no pile outlives its tide (plan 22)
            Stacks.Clear();
            knockGate.Clear();
            carry.End();
            Lives?.Forget();   // nothing of the old tide's small lives stays (plan 23)
            Passers?.Cancel(); // nor of the old sky's: a gull on its way does not cross the new beach's sky (plan 25: one may change beach lying down)
        }

        void LayTide(Beach beach, int seed)
        {
            ForgetTheOldSea();
            Wrack?.Build(beach, seed, bagRule);
            SetStrand();
            if (Layout != null) { FrameLayout(); Layout.Beach = beach; Layout.Cairn = CairnDraw.For(beach, seed); Layout.Build(seed); }   // the staged bakes, if any; Switch holds Dressing, black, until they have landed
            Lives?.NewTide(beach, seed);   // plan 23: the same tide's small lives, once per built tide
        }

        /// <summary>
        /// Lays the current beach's tide again for another launch seed, as Dress does (wrack, strand, drift, layout), without the preset
        /// or the switch. For the smoke mode and checks that need a tide with a drift thing; true when the new tide has one (landed or not).
        /// Refuses (false, nothing laid) while something is held or the bag is not closed: Layout.Build clears the layout, which would
        /// destroy the held view and lay a tide under the open bag's lining.
        /// </summary>
        internal bool RelayTide(int launchSeed)
        {
            if (!TideMayBeRelaid) return false;
            LayTide(Switch.Current, launchSeed);
            if (Layout != null)
                foreach (var v in Layout.Pebbles)
                    if (v != null && FoundGenerators.TryGet(v.Key.Version, out var g) && g.Kind == FoundKind.Drift) return true;
            return false;
        }

        void OnRubbed(Vector2 degrees)
        {
            if (Held == null || Logic.Current != SessionLogic.State.Holding) return;
            Held.View.transform.Rotate(Camera.transform.up, degrees.x, Space.World);
            Held.View.transform.Rotate(Camera.transform.right, degrees.y, Space.World);
            Rubbed?.Invoke();
        }

        void OnLickStarted()
        {
            if (Held == null || Logic.Current != SessionLogic.State.Holding || !Logic.LickAllowed) return;
            Logic.LickStarted();
            Held.View.SparkStrength = BeachPresets.For(Switch.Current).Plankton;   // the night's plankton keeps a few sparks on the wet stone (plan 20)
            Held.View.SparkEye = Camera != null ? Camera.transform : null;
            if (Tongue != null) Tongue.Pass(Held.View, Camera.transform, () => Logic.LickEnded());
            else Logic.LickEnded();
        }

        void OnSaveRequested(int id)
        {
            if (Held == null) return;
            SatchelFile.Keep(Data, Held.View.Key, Held.View.State.Smoothness, DateTime.UtcNow);
            TrySave();
        }

        void TrySave()
        {
            try { SatchelFile.Save(Path, Data); }
            catch (Exception e) { Debug.LogError("Satchel save failed, the data stays in memory and is saved at the next change: " + e.Message); }
        }

        void FinishKeep()
        {
            Haptics.Tap(HapticPattern.LevelChange);   // a thing lands in the bag (plan 24)
            Kept?.Invoke(Held.View);
            Layout?.Remove(Held.View);
            if (Application.isPlaying) Destroy(Held.View.gameObject); else DestroyImmediate(Held.View.gameObject);   // EditMode tests run this path too
            Held = null;
            Hand?.SetHoldPose(0f);
        }

        internal void FinishReturn()
        {
            var held = Held; var view = held.View;
            Shadow?.Hide();
            view.transform.SetPositionAndRotation(held.ReturnPosition, held.ReturnRotation);
            var col = view.GetComponent<Collider>(); if (col != null) col.enabled = true;
            Held = null;
            bool carriedDown = returnFrom.HasValue;
            returnFrom = null; carry.End();
            Hand?.SetHoldPose(0f);
            if (!held.ReturnsToSand)
            {
                if (held.FromSatchel) Satchel?.PutBackIn(view);   // put back in the bag: the layout takes it again, in the slot it has now
                else
                {
                    LandBeachThing(held);
                    if (carriedDown) RetargetCursor(held.ReturnPosition);   // the cursor ends on the thing, where it was set down
                }
                return;
            }
            // Landed on the sand: no longer the bag's, a beach pebble again (workable, smoothness as it was), cleared by the next tide.
            if (Satchel == null || !Satchel.Release(view, DateTime.UtcNow))
            {
                Debug.LogError("A pebble released onto the sand was not the bag's any more; it stays in the bag's keeping.");
                Bag?.SetInTransit(view, false);
                return;
            }
            Layout?.Adopt(view);
            RetargetCursor(held.ReturnPosition);   // the cursor ends on the pebble, not where it was clicked in the open bag
            Sound?.Click(KindOf(view));   // shingle, not leather
            Released?.Invoke(view);
            Landed?.Invoke(view, held.ReturnPosition);
        }

        /// <summary>The cursor, unlocked at the landing, goes to the thing's screen point; never off the window.</summary>
        void RetargetCursor(Vector3 world)
        {
            if (Camera == null) return;
            var onScreen = Camera.WorldToScreenPoint(world);
            if (onScreen.z > 0f && Camera.pixelRect.Contains(onScreen)) cursorReturn.Retarget(onScreen);
        }

        /// <summary>A beach thing touches down (plan 22): the click is the sound of that, then it is seated on a stone, falls, or lies on the sand.</summary>
        void LandBeachThing(HeldObject held)
        {
            var view = held.View;
            if (held.Falls || ((object)held.SetOn != null && (held.SetOn == null || (Stack != null && Stack.IsFalling(held.SetOn)))))   // set over an edge, or the support went, or is falling, while it came down
            {
                Stack?.Drop(view);   // silent at the release: its knocks will speak
                return;
            }
            if (held.SetOn != null)
            {
                Sound?.Knock(KindOf(view), HandVoice.SeatSpeed, true);   // stone on stone
                Stacks.Seat(view, held.SetOn);
                LetFall(push: true);   // what it is set on may not bear the weight
                return;
            }
            Sound?.Click(KindOf(view));
            Landed?.Invoke(view, held.ReturnPosition);   // a beach thing set down on the sand
        }

        /// <summary>Every stone of the piles that must fall now is forgotten and dropped; with a small push away from its support (an unbalanced one tips over the way it leans) or without.</summary>
        void LetFall(bool push)
        {
            foreach (var view in Stacks.MustFall())
            {
                var impulse = Vector3.zero;
                var support = Stacks.SupportOf(view);
                if (push && support != null)
                {
                    var away = CentreOf(view) - CentreOf(support); away.y = 0f;
                    if (away.sqrMagnitude > 1e-8f) impulse = away.normalized * (0.02f * StackSettings.Mass(view.Size));   // N s: about 2 cm/s
                }
                Stacks.Forget(view);
                Stack?.Drop(view, impulse);
            }
        }

        static Vector3 CentreOf(FoundView view)
        {
            var collider = view.GetComponent<MeshCollider>();
            return collider != null && collider.sharedMesh != null ? view.transform.TransformPoint(collider.sharedMesh.bounds.center) : view.transform.position;
        }

        /// <summary>A fallen thing is at rest (plan 22): on another it is recorded as leaning on it, else it lies on the sand.</summary>
        internal void OnCameToRest(FoundView view)
        {
            if (view == null) return;
            var under = StackSeat.Under(view) ?? StackSeat.Touching(view);   // propped against a stone with its centre over the sand still leans on it
            if (under != null) Stacks.Seat(view, under, leaning: true);
            else Landed?.Invoke(view, view.transform.position);
        }

        /// <summary>
        /// Where a thing set down at a point would end, and on what (plan 22b): the sweep, the falling support, the seat, the hand's slide onto
        /// it, the let go just clear. Changes no state: <see cref="SetDownAt"/> calls it, and so does the landing shadow, so that the shadow
        /// never lies. False when the view is not ready.
        /// </summary>
        internal bool PlanSetDown(FoundView view, Vector3 point, Quaternion flat, out Vector3 position, out FoundView setOn, out bool falls)
        {
            position = default; setOn = null; falls = false;
            if (view == null || !view.Ready) return false;
            var probe = StackSeat.SweepDown(view, point, flat);
            position = new Vector3(point.x, SandRelief.Height(point.x, point.z) + view.RestHeight, point.z);
            var support = probe.Support;
            if (support != null && Stack != null && Stack.IsFalling(support))
            {
                position = new Vector3(point.x, probe.Y + StackSeat.ReleaseGap, point.z);   // a stone that is moving is not something lying flat: let go just clear
                falls = true;
            }
            else if (support != null)
            {
                var local = view.GetComponent<MeshCollider>().sharedMesh.bounds.center;
                var centre = new Vector3(point.x, 0f, point.z) + flat * local;
                if (StackSeat.Seats(centre, CentreOf(support), support.transform.rotation, support.Size))
                {
                    position = new Vector3(point.x, probe.Y, point.z);
                    setOn = support;
                }
                else
                {
                    // The hand seats what is set down anywhere over the stone, not only over its middle: the centre is moved onto the seat.
                    var reached = false;
                    if (StackSeat.Reaches(centre, CentreOf(support), support.transform.rotation, support.Size))
                    {
                        var shift = StackSeat.IntoSeat(centre, CentreOf(support), support.transform.rotation, support.Size) - centre;
                        var shifted = new Vector3(point.x + shift.x, point.y, point.z + shift.z);
                        var again = StackSeat.SweepDown(view, shifted, flat);   // the height changes on a curved stone
                        if (again.Support == support)
                        {
                            position = new Vector3(shifted.x, again.Y, shifted.z);
                            setOn = support;
                            reached = true;
                        }
                    }
                    if (!reached)
                    {
                        position = new Vector3(point.x, probe.Y + StackSeat.ReleaseGap, point.z);
                        falls = true;
                    }
                }
            }
            return true;
        }

        /// <summary>The point on the surface under the collider's centre when the thing's origin is at <paramref name="position"/> (plan 22b).</summary>
        internal Vector3 LandingPoint(FoundView view, Vector3 position, Quaternion flat)
        {
            var collider = view.GetComponent<MeshCollider>();
            var local = collider != null && collider.sharedMesh != null ? collider.sharedMesh.bounds.center : Vector3.zero;
            var centre = position + flat * local;
            return new Vector3(centre.x, position.y - view.RestHeight, centre.z);
        }

        /// <summary>
        /// Sets the thing in the hand down at a point (plan 22): swept down flat onto what is under it. On the sand it lies as any thing
        /// does; over the seat of a stone that lies flat it is seated; anywhere else it comes down just clear and falls when it lands.
        /// False, nothing changed, unless a beach thing is held (Holding or Carrying).
        /// </summary>
        public bool SetDownAt(Vector3 point, float seconds = SessionLogic.DefaultLowerSeconds)
        {
            if (Held == null || Held.FromSatchel || Held.View == null || !Held.View.Ready) return false;
            if (Logic.Current != SessionLogic.State.Holding && Logic.Current != SessionLogic.State.Carrying) return false;
            var view = Held.View;
            bool carried = Logic.Current == SessionLogic.State.Carrying;
            var flat = carried ? StackSeat.Flat(Held.ReturnRotation) : StackSeat.Flat(view.transform.rotation);   // a carry eased the thing toward that yaw
            if (!PlanSetDown(view, point, flat, out var position, out var setOn, out var falls)) return false;
            var from = view.transform.position;
            if (!Logic.SetDown(seconds)) return false;
            returnFrom = carried ? from : (Vector3?)null;
            Held.ReturnPosition = position;
            Held.ReturnRotation = flat;
            Held.SetOn = setOn;
            Held.Falls = falls;
            return true;
        }

        /// <summary>
        /// A flick lets go of what is held (plan 18; <see cref="HoldGestures.Flicked"/> calls it, the smoke may too): the flick's
        /// velocity in pixels per second. False, and nothing changed (state, hand, bag, save, layout), when nothing can be thrown now:
        /// not holding (lifting, licking, keeping and returning included), the opening not done, a beach switch running, the overlay
        /// up, the bag tipping, or a kept thing whose record cannot be released. The thing then belongs to <see cref="Thrown"/>
        /// until it lands on the sand or is gone.
        /// </summary>
        public bool Throw(Vector2 flickVelocityPx)
        {
            if (Held == null || Thrown == null) return false;
            var view = Held.View;
            if (!SessionGates.ThrowAllowed(Logic.Current, Opening.Done, Switch.CurrentPhase, OverlayState.Alpha, Satchel != null && Satchel.Tipping, view != null && view.Ready)) return false;

            // What can fail comes first: the path, then the kept thing's release. Everything after cannot.
            var kind = KindOf(view);
            DriftSpecies? drift = kind == FoundKind.Drift ? DriftGeneratorV300.SpeciesFor(view.Key) : (DriftSpecies?)null;
            var traits = SkimTraits.For(kind, view.Size, view.State.Smoothness, drift);
            var flick = Gestures != null ? Gestures.Flick : flickDefaults;
            var (strength, side) = SkimLaw.FlickToThrow(flickVelocityPx, flick.MinSpeedPx, flick.FullSpeedPx);
            float seaY = Dresser != null && Dresser.Water != null ? Dresser.Water.transform.position.y : 0f;
            var path = SkimLaw.Throw(view.transform.position, strength, side, traits, seaY, SandRelief.Height);

            bool fromBag = Held.FromSatchel;
            if (fromBag)
            {
                // The record leaves the bag and is saved now, before the flight (a quit in mid-flight loses nothing); false: it stays in the hand.
                // Release also takes the view out of the bag's keeping (its in-transit mark goes with the entry), so the closing bag leaves it alone.
                if (Satchel == null || !Satchel.Release(view, DateTime.UtcNow)) return false;
                view.transform.SetParent(Layout != null ? Layout.transform : null, true);   // out of the bag's lining, which is not the sea's
                Satchel.Close();
            }
            else Layout?.Remove(view);   // listed no more, so the next tide does not destroy what flies; Remove leaves the object alone

            if (!Logic.Throw()) Debug.LogError("BeachSession: a throw was accepted but the state machine was not holding.");   // cannot happen: Current was checked above
            Held = null;
            Hand?.SetHoldPose(0f);
            Sound?.SetStroke(0f);
            // The hand is pointed at a fixed anchor where the thing was let go, not at the thing (it flies at 11 to 17 m/s): the arm
            // eases back to rest as after a put-back. The thumb is not placed without a held view (LateUpdate), so it needs nothing.
            var anchor = ThrowAnchor();
            if (anchor != null) { anchor.position = view.transform.position; lastTarget = anchor; }
            if (!Thrown.Launch(view.transform, path, traits.Quality > 0.4f))   // its collider stays off, as in the hand
            {
                Debug.LogError("BeachSession: the thrown thing could not be launched; it would be nobody's, it is destroyed.");
                Destroy(view.gameObject);
                return true;   // it did leave the hand
            }
            ThrownAway?.Invoke(view);
            if (fromBag) Released?.Invoke(view);
            return true;
        }

        /// <summary>A transform the hand reaches toward after a throw: a child of the camera, made once, found again by name.</summary>
        Transform ThrowAnchor()
        {
            if (throwAnchor != null) return throwAnchor;
            if (Camera == null) return null;
            throwAnchor = Camera.transform.Find("ThrowAnchor");
            if (throwAnchor == null)
            {
                var go = new GameObject("ThrowAnchor");
                go.transform.SetParent(Camera.transform, false);
                throwAnchor = go.transform;
            }
            return throwAnchor;
        }
        Transform throwAnchor;

        /// <summary>A thrown thing came down on the sand (or fluttered down): a beach thing again, resting where it fell, clickable once more.</summary>
        void OnThrownLanded(Transform body, Vector3 at, SkimEnd end)
        {
            var view = body != null ? body.GetComponent<FoundView>() : null;
            if (view == null) return;
            view.transform.SetPositionAndRotation(at + Vector3.up * view.RestHeight, Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f));   // lying on the sand as the layout lays things
            var col = view.GetComponent<Collider>(); if (col != null) col.enabled = true;
            Layout?.Adopt(view);
            Sound?.Click(KindOf(view));
            Landed?.Invoke(view, at);
        }

        /// <summary>A bounce on the sea: a tick, higher each time, quieter and duller by the distance from the camera to the touch (plan 18).</summary>
        void OnThrownSkipped(Vector3 at, int index, float speed) => Sound?.Skip(index, DistanceFromCamera(at));

        /// <summary>A stone sinks: the plop, then the line, this throw and the best ever (the only time the line shows). A better best is kept in the file now, once (never at each skip).</summary>
        internal void OnThrownSank(Vector3 at, int skips, float speed)
        {
            Sound?.Plop(DistanceFromCamera(at));
            int best = SkipLine.Best(skips, Data.bestSkips);
            if (best != Data.bestSkips) { Data.bestSkips = best; TrySave(); }
            Skips?.Show(SkipLine.AfterThrow(Mathf.Clamp(skips, 0, SkimLaw.MaxSkips), best, Language));
        }

        float DistanceFromCamera(Vector3 at) => Camera != null ? Vector3.Distance(Camera.transform.position, at) : HandVoice.NearMetres;

        /// <summary>A thrown thing sank out of sight, or a new tide ended its flight: nothing keeps it.</summary>
        void OnThrownGone(Transform body)
        {
            if (body != null) Destroy(body.gameObject);
        }

        /// <summary>The kind of the thing a view shows (its generator's), for the sounds it makes; a pebble when unknown.</summary>
        internal static FoundKind KindOf(FoundView view) => view != null && FoundGenerators.TryGet(view.Key.Version, out var g) ? g.Kind : FoundKind.Pebble;

        public void Keep() { if (Held != null && (Held.FromSatchel || (Lives != null && Lives.Lives(HeldView)))) PutBack(); else if (Logic.Keep()) Sound?.Creak(); }   // a kept pebble goes back in the bag, never kept twice
        /// <summary>
        /// R tapped. A thing taken from a pile goes back through the same seat rule, since the pile may have changed while it was held (plan 22);
        /// any other beach thing goes back where it was; a kept one into the bag. A kept thing settles on the lining of the open bag: a soft set-down at
        /// the press, no leather (the creak is for the bag itself, plan 17b); a beach thing clicks when it lands, not when R is pressed.
        /// </summary>
        public void PutBack()
        {
            if (Logic.Current != SessionLogic.State.Holding) return;   // a carried thing is set down by R let go, never put back
            if (Held != null && !Held.FromSatchel && ((object)Held.WasOn != null || Held.WasFalling || OldPlaceIsTaken())) { SetDownAt(Held.ReturnPosition, Logic.LowerSeconds); return; }
            if (Logic.PutBack() && Held != null && Held.FromSatchel) { Sound?.Settle(KindOf(Held.View)); Haptics.Tap(HapticPattern.LevelChange); }
        }

        /// <summary>A thing picked from the sand: another thing now lies where it was (sweeping it down at its old pose meets a thing, not the sand).</summary>
        bool OldPlaceIsTaken()
        {
            if (Held == null || Held.View == null) return false;
            return StackSeat.SweepDown(Held.View, Held.ReturnPosition, Held.ReturnRotation).Support != null;
        }

        /// <summary>
        /// R on a pebble taken out of the bag (plan 13): the bag closes and the camera comes back up while the hand sets the
        /// pebble on a free spot of the sand; it is released from the bag when it lands. False when nothing kept is held.
        /// </summary>
        public bool ReleaseHeld()
        {
            if (Held == null || !Held.FromSatchel || Layout == null || Logic.Current != SessionLogic.State.Holding) return false;
            var spot = Satchel != null && Satchel.Layout != null ? Satchel.LandingSpot() : Layout.FreeSpot(spotRng);   // by the bag and in view, as a poured pebble
            if (!Logic.PutBack()) return false;
            Held.ReturnPosition = spot + Vector3.up * (Held.View.RestHeight);   // rests on the sand as BeachLayout.Build lays them (a held view is landed)
            Held.ReturnRotation = Quaternion.Euler(0f, (float)(spotRng.NextDouble() * 360.0), 0f);
            Held.ReturnsToSand = true;
            Bag?.SetInTransit(Held.View, true);   // still the bag's until it lands, but the closing bag no longer hides or re-slots it
            Satchel?.Close();
            return true;
        }

        SatchelView Bag => Satchel != null ? Satchel.View : null;
        /// <summary>Nothing in hand and the bag closed: the only time a tide may be laid again under the player.</summary>
        internal bool TideMayBeRelaid => Held == null && BagState == SatchelLogic.State.Closed;

        internal SatchelLogic.State BagState => Satchel != null ? Satchel.State.Current : SatchelLogic.State.Closed;   // internal: the pad smoke reads it (plan 26c)
        /// <summary>Nothing in hand and nothing pouring out of the bag: what every gate means by "holding nothing".</summary>
        bool Free => Held == null && (Satchel == null || !Satchel.Tipping);

        /// <summary>The satchel's input this frame, from the Input System: the only place it is read.</summary>
        internal SatchelInput ReadSatchelInput(in ControlFrame f)
        {
            if (!f.HasPointer) return new SatchelInput(f.BagHeld);
            bool clickedBody = false;
            var body = Bag != null ? Bag.BodyCollider : null;
            if (f.PrimaryPressed && body != null && Camera != null && BagState == SatchelLogic.State.Closed)
            {
                var ray = Camera.ScreenPointToRay(f.Pointer);
                clickedBody = Physics.Raycast(ray, out var hit, 3f) && hit.collider == body;   // the first thing under the cursor decides: a pebble in front wins
            }
            float drag = f.PrimaryHeld ? f.DragDelta.y : 0f;
            float wheel = Mathf.Clamp(f.Scroll, -3f, 3f);
            return new SatchelInput(f.BagHeld, clickedBody, drag, wheel);
        }
    }
}
