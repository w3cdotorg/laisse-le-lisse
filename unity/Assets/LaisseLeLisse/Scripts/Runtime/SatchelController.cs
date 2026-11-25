using System;
using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>One frame of what the satchel listens to; BeachSession fills it from the Input System (the only place it is read).</summary>
    public readonly struct SatchelInput
    {
        public readonly bool BHeld;         // the B key is down
        public readonly bool ClickedBody;   // a left press this frame whose ray first hits the bag's body
        public readonly float DragDeltaY;   // mouse delta y, pixels, while the left button is held
        public readonly float WheelY;       // mouse scroll y this frame, raw, clamped to ±3

        public SatchelInput(bool bHeld = false, bool clickedBody = false, float dragDeltaY = 0f, float wheelY = 0f)
        { BHeld = bHeld; ClickedBody = clickedBody; DragDeltaY = dragDeltaY; WheelY = wheelY; }
    }

    /// <summary>
    /// The satchel on the sand, carved out of BeachSession (plan 13, roadmap audit items 4 and 5): opened and closed by a
    /// tap on B or a click on the body, scrolled by drag and wheel, the flap and the content, the camera leaning over the
    /// open bag, the release of a kept pebble, and a long press on B that tips the open bag out onto the sand
    /// (<see cref="TipChoreography"/>). The session keeps the gates and calls <see cref="Tick"/> once a frame.
    /// </summary>
    public sealed class SatchelController : MonoBehaviour
    {
        public SatchelView View;
        public Camera Camera;
        /// <summary>The beach the bag is tipped out onto: where the poured pebbles land, and who owns them once they lie there.</summary>
        public BeachLayout Layout;
        public float LeanHeight = 0.55f;          // above the middle row: the cavity about half the frame high (by eye, 2026-11-10)
        public float LeanSetBack = 0.15f;         // toward the viewer along the bag's forward, as the old lean's 0.15 toward the base camera
        public float ScrollPixelsPerRow = 140f;
        public float WheelRowsPerUnit = 0.15f;    // by eye, 2026-11-10, to be tuned at the machine
        public float HoldLeanDegrees = 10f;       // the bag starts to go while B is held: the only sign a tip is coming
        public float SettleDegreesPerSecond = 40f;   // let go before the end: back upright in a quarter of a second (by eye, 2026-11-10)
        public int SpotDraws = 24;                // a poured pebble lands on the free spot nearest the bag's mouth of this many, in view (by eye, 2026-11-10)
        public float SpotViewMargin = 0.12f;      // a landing spot lies this far inside the frame seen from the rest pose, viewport units (by eye, 2026-11-10)
        public float SlideSeconds = 0.15f;        // a pebble slides one row down the tipped bag into the place of the one that left (by eye, 2026-11-10)
        /// <summary>How far the session's keep choreography holds the flap open this frame (plan 9); 0 otherwise.</summary>
        public float KeepFlap { get; set; }

        public SatchelLogic State { get; } = new SatchelLogic();
        /// <summary>The bag is being tipped out: nothing may be picked, toggled, kept or switched meanwhile.</summary>
        public bool Tipping { get; private set; }
        /// <summary>Raised once per tip, as the first pebble leaves the bag, with how many pour out; never when none does.</summary>
        public event Action<int> Poured;

        sealed class Pour
        {
            public FoundView View;
            public Vector3 InLining;                    // where it lay, local to the lining: it tilts with the bag until it leaves
            public List<Pour> Ahead;                    // the pebbles of its column nearer the mouth: as each leaves, it slides down a row
            public Vector3 From; public Quaternion FromRotation;   // world pose as it leaves
            public Vector3 OnSand; public Quaternion Landing;
            public bool Left, Landed;
        }

        readonly HoldToTip bKey = new HoldToTip();
        readonly List<Pour> pours = new List<Pour>();
        readonly System.Random spotRng = new System.Random();
        SatchelData data;
        Func<SatchelData, bool> save;
        Vector3 restPosition; Quaternion restRotation; bool restKept;
        Vector3 leanPosition; Quaternion leanRotation;   // over the upright bag: kept while it tilts, so the camera does not follow the lean
        bool pressVoid, tipVoid;   // this press saw the bag refused (both), or the tip refused (tipVoid): it does nothing until B is up
        float holdLean, tipT, tipFromDegrees;
        bool pouredRaised;

        /// <summary>The collection the bag shows and how to save it; the camera's pose now is the one it comes back to when the bag closes.</summary>
        public void Bind(SatchelData data, Func<SatchelData, bool> save)
        {
            this.data = data; this.save = save;
            if (Camera != null) { restPosition = Camera.transform.position; restRotation = Camera.transform.rotation; restKept = true; }
            if (View != null) { View.ShowKept(data, State); WarmRows(); }   // the pebbles are baked before the bag is first opened (plan 14)
        }

        /// <summary>The rows the opening glide passes through and the three in view: built while the bag is closed.</summary>
        void WarmRows() => View.Warm(0, (int)SatchelLogic.MaxGlideRows + SatchelLogic.VisibleRows);

        /// <summary>Closed → opening, open → closing, when allowed; false when refused, mid-move or tipping.</summary>
        public bool Toggle(bool allowed) => !Tipping && State.Toggle(allowed, ReadableCount());

        /// <summary>The records the bag can show (a kind this build does not know is kept but not shown): what rows are counted from.</summary>
        int ReadableCount()
        {
            if (data == null) return 0;
            int n = 0; foreach (var r in data.kept) if (r.TryGetKey(out _)) n++;
            return n;
        }

        /// <summary>Closes an open bag whatever the gates say (a kept pebble is on its way to the sand); false when not open.</summary>
        public bool Close() => !Tipping && State.Current == SatchelLogic.State.Open && State.Toggle(true, 0);

        public void Tick(float dt, bool toggleAllowed, bool tipAllowed, bool handEmpty, in SatchelInput input)
        {
            ReadB(input.BHeld, dt, toggleAllowed, tipAllowed);
            if (bKey.Tapped) Toggle(toggleAllowed);   // on release, so a long press can mean something else
            if (bKey.Fired && tipAllowed && !tipVoid) Tip(DateTime.UtcNow);
            if (input.ClickedBody && toggleAllowed && State.Current == SatchelLogic.State.Closed) Toggle(true);   // the first thing under the cursor decides: a pebble in front wins

            bool wasGliding = State.Gliding;
            State.Tick(dt);
            if (View == null) return;
            if (!Tipping && View.BuiltRevision != (data != null ? data.Revision : 0)) View.ShowKept(data, State);   // the collection changed, in any state: only the new pebble is baked, the others keep their views (a tip clears the bag itself)
            else if (State.JustOpened) View.ApplyLayout(State);
            if (!Tipping && State.Current == SatchelLogic.State.Closed) WarmRows();   // an opening bag finds its pebbles landed
            if (wasGliding || State.Gliding) View.ApplyLayout(State);   // after the rebuild: the pebbles follow the glide, and the frame it ends
            float tipFlap = Tipping ? StepTip(dt) : 0f;
            if (!Tipping) HoldLean(dt, tipAllowed);
            View.SetOpen(Mathf.Max(State.Open01, Mathf.Max(KeepFlap, tipFlap)));   // the bag closes for the camera while it pours, the flap stays open
            View.SetContentVisible(State.Open01 > 0.3f, State);   // under the flap until it has lifted; the pebbles pouring out are in transit, left alone
            if (State.Current == SatchelLogic.State.Open && handEmpty)
            {
                bool scrolled = false;
                if (input.DragDeltaY != 0f) { State.ScrollBy(-input.DragDeltaY / ScrollPixelsPerRow); scrolled = true; }   // drag down: the content comes down, older rows forward
                if (input.WheelY != 0f) { State.ScrollBy(input.WheelY * WheelRowsPerUnit); scrolled = true; }   // a positive scroll.y moves content down (toward the viewer) as the drag does
                if (scrolled) View.ApplyLayout(State);
            }
            Lean();
        }

        /// <summary>
        /// B: a tap toggles the bag, a long press tips it. A press that met a refused gate (a pebble in hand, the overlay, a
        /// switch, the bag not yet open) is void until B is up: refused then, it never fires later when the gate opens.
        /// </summary>
        void ReadB(bool held, float dt, bool toggleAllowed, bool tipAllowed)
        {
            if (held && !toggleAllowed) { pressVoid = true; tipVoid = true; }
            if (held && !tipAllowed) tipVoid = true;
            if (pressVoid || (!held && !toggleAllowed)) bKey.Reset();   // never a tap nor a tip from it
            else bKey.Step(held, dt);
            if (!held) { pressVoid = false; tipVoid = false; }
        }

        /// <summary>While B is held over the open bag, the bag leans by HoldLeanDegrees × Progress01; let go, it settles back.</summary>
        void HoldLean(float dt, bool tipAllowed)
        {
            float target = tipAllowed && !tipVoid ? HoldLeanDegrees * bKey.Progress01 : 0f;
            holdLean = target >= holdLean ? target : Mathf.MoveTowards(holdLean, target, SettleDegreesPerSecond * dt);
            if (holdLean != View.Tilt) View.SetTilt(holdLean);
        }

        /// <summary>
        /// Tips the open bag out (the long press calls it; scripted checks may too). Every kept record is released and saved on
        /// this frame, before anything moves (a quit mid-pour loses nothing); the views that exist and are seen, newest first,
        /// at most <see cref="TipChoreography.MaxPoured"/>, pour out onto free spots of the sand; the others go with the bag's
        /// bookkeeping. False when the bag is not open or already tipping; the other gates (the hand empty above all) are the
        /// caller's, <see cref="SessionGates.TipAllowed"/>, as Tick applies them to the long press.
        /// Saved before anything moves, unlike <see cref="Release"/>: a quit mid-pour loses nothing.
        /// </summary>
        public bool Tip(DateTime utcNow)
        {
            if (Tipping || View == null || State.Current != SatchelLogic.State.Open) return false;
            var poured = new List<FoundView>();
            if (Layout != null)
                foreach (var v in View.Views)   // display order: the front rows first, as from a bag tipped forward
                {
                    if (poured.Count >= TipChoreography.MaxPoured) break;
                    var r = v.GetComponent<Renderer>();
                    if (r != null && r.enabled) poured.Add(v);   // seen: a row scrolled out lies outside the cavity, it would come out through the wall
                }
            if (data != null && Satchel.ReleaseAll(data, utcNow) > 0) Save("tipping the bag out");
            View.ClearExcept(poured);

            pours.Clear();
            var promised = new List<Vector3>();
            foreach (var v in poured)
            {
                View.SetInTransit(v, true);
                var col = v.GetComponent<Collider>(); if (col != null) col.enabled = false;   // not pickable in the air
                var spot = LandingSpot(promised); promised.Add(spot);
                pours.Add(new Pour
                {
                    View = v, InLining = v.transform.localPosition,
                    OnSand = spot + Vector3.up * (v.RestHeight),   // rests on the sand as BeachLayout.Build lays them (a poured view is seen, hence landed)
                    Landing = Quaternion.Euler(0f, (float)(spotRng.NextDouble() * 360.0), 0f),
                });
            }
            foreach (var p in pours)
                p.Ahead = pours.FindAll(o => Mathf.Abs(o.InLining.x - p.InLining.x) < SatchelLogic.ColumnPitch * 0.5f && o.InLining.z < p.InLining.z - 1e-4f);
            Tipping = true; tipT = 0f; pouredRaised = false;
            tipFromDegrees = View.Tilt; holdLean = 0f;
            State.Toggle(true, 0);   // closes for the camera: it comes back up while the bag pours
            return true;
        }

        /// <summary>
        /// Where a pebble leaving the bag lands (poured out, or released with R): the free spot of <see cref="Layout"/> nearest
        /// the bag's mouth among SpotDraws, preferring those well in view once the camera is back at rest (<see cref="SpotViewMargin"/>: the layout only tests the
        /// frame itself, and a pebble set down at its edge is hard to see or click), clear of <paramref name="promised"/>.
        /// </summary>
        public Vector3 LandingSpot(IReadOnlyList<Vector3> promised = null)
        {
            var mouth = View.Lip(0f);
            Vector3 best = default; float bestDistance = float.PositiveInfinity; bool bestSeen = false;
            for (int i = 0; i < Mathf.Max(1, SpotDraws); i++)
            {
                var s = Layout.FreeSpot(spotRng, 0.06f, promised);
                bool seen = SeenFromRest(s);
                float d = new Vector2(s.x - mouth.x, s.z - mouth.z).sqrMagnitude;
                if ((seen && !bestSeen) || (seen == bestSeen && d < bestDistance)) { bestDistance = d; best = s; bestSeen = seen; }
            }
            return best;
        }

        /// <summary>Inside the frame, by SpotViewMargin, as the camera sees it at rest; true without a camera.</summary>
        bool SeenFromRest(Vector3 p)
        {
            var frame = RestFrame;
            return frame == null || frame.Value.Contains(p, SpotViewMargin);
        }

        /// <summary>The frame as the camera sees it at rest (the pose <see cref="Bind"/> kept; the camera's own before that), at its current aspect; null without a camera.</summary>
        public RestFrame? RestFrame
        {
            get
            {
                if (Camera == null) return null;
                return restKept ? new RestFrame(restPosition, restRotation, Camera.fieldOfView, Camera.aspect) : LaisseLeLisse.RestFrame.Of(Camera);
            }
        }

        /// <summary>One frame of the tip; returns how open it holds the flap.</summary>
        float StepTip(float dt)
        {
            tipT += dt;
            float phase = Mathf.Clamp01(tipT / TipChoreography.Seconds);
            View.SetTilt(TipChoreography.Degrees(phase, tipFromDegrees));
            int n = pours.Count;
            for (int i = 0; i < n; i++)
            {
                var p = pours[i];
                if (p.Landed) continue;
                var t = p.View.transform;
                if (phase < TipChoreography.Leaves(i, n))
                {
                    // Still in the bag, tilting with it (a child of the lining); it slides down into the place of each one ahead that left.
                    int gone = 0; foreach (var o in p.Ahead) if (o.Left) gone++;
                    var place = p.InLining - new Vector3(0f, 0f, gone * SatchelLogic.RowPitch);
                    t.localPosition = Vector3.MoveTowards(t.localPosition, place, SatchelLogic.RowPitch / SlideSeconds * dt);
                    continue;
                }
                if (!p.Left)
                {
                    p.Left = true; p.From = t.position; p.FromRotation = t.rotation;
                    if (!pouredRaised) { pouredRaised = true; Poured?.Invoke(n); }
                }
                float leaves = TipChoreography.Leaves(i, n), lands = TipChoreography.Lands(i, n);
                t.position = TipChoreography.Position(phase, i, n, p.From, View.Lip(p.InLining.x), p.OnSand);
                t.rotation = Quaternion.Slerp(p.FromRotation, p.Landing, Mathf.SmoothStep(0f, 1f, (phase - leaves) / (lands - leaves)));
                if (phase >= lands) Land(p);
            }
            if (phase >= 1f) EndTip();
            return phase >= 1f ? 0f : TipChoreography.Flap(phase);
        }

        /// <summary>On its spot: out of the bag's bookkeeping, a beach pebble again (workable, smoothness as it was), cleared by the next tide.</summary>
        void Land(Pour p)
        {
            p.Landed = true;
            p.View.transform.SetPositionAndRotation(p.OnSand, p.Landing);
            View.Remove(p.View);
            Layout.Adopt(p.View);
            var r = p.View.GetComponent<Renderer>(); if (r != null) r.enabled = true;
            var col = p.View.GetComponent<Collider>(); if (col != null) col.enabled = true;
        }

        void EndTip()
        {
            foreach (var p in pours) if (!p.Landed) Land(p);
            pours.Clear();
            Tipping = false;
            View.SetTilt(0f);
            View.Clear();   // empty: the next opening rebuilds from the collection (Revision moved on)
        }

        /// <summary>
        /// Over the open bag the camera aims at the middle row from LeanHeight above, set back toward the viewer, with the
        /// bag's forward as its up: the rows lie horizontal on screen, the older ones (further in) toward the top. The target
        /// is taken from the upright bag only: tilted (a long press, a tip), the camera keeps it and does not follow the bag.
        /// </summary>
        void Lean()
        {
            if (Camera == null || View.Lining == null) return;
            if (State.Current == SatchelLogic.State.Closed && !State.JustClosed) return;   // the closing frame puts the camera back exactly
            if (View.Tilt == 0f)
            {
                var forward = View.transform.forward;
                var target = View.Lining.TransformPoint(0f, 0f, SatchelLogic.RowPitch) + Vector3.up * 0.02f;
                float towardViewer = Vector3.Dot(restPosition - target, forward) >= 0f ? 1f : -1f;
                leanPosition = target + Vector3.up * LeanHeight + forward * (towardViewer * LeanSetBack);
                leanRotation = Quaternion.LookRotation(target - leanPosition, forward);
            }
            Camera.transform.SetPositionAndRotation(Vector3.Lerp(restPosition, leanPosition, State.Open01), Quaternion.Slerp(restRotation, leanRotation, State.Open01));
        }

        /// <summary>
        /// A kept pebble leaves the bag for good: its record moves to released (Revision bumped), the data is saved, the view
        /// leaves the bag's bookkeeping (the caller owns its GameObject). True even when the save fails: the release holds
        /// in memory and the next save writes it; the failure is logged once. False when the view is not the bag's.
        /// It saves itself, at once, inside this call (<see cref="Save"/>), unlike <see cref="Tip"/> which saves before anything moves
        /// but for all records. The callers rely on that: the session's R release calls it when the pebble lands, and a flick's throw
        /// calls it before the flight, so that a quit in mid-flight loses nothing.
        /// </summary>
        public bool Release(FoundView view, DateTime utcNow)
        {
            var record = View != null ? View.RecordOf(view) : null;
            if (record == null || data == null || !Satchel.Release(data, record.id, utcNow)) return false;
            View.Remove(view);
            Save("a release");
            return true;
        }

        /// <summary>
        /// The hand takes a pebble out of the bag: returns its record (null when the view is not the bag's, which is left
        /// alone) and marks it in transit, so the layout (the opening glide, a scroll, the flap coming down) never moves,
        /// hides or re-enables it while it is held. <see cref="PutBackIn"/> or <see cref="Release"/> ends the mark.
        /// </summary>
        public FoundRecord TakeOut(FoundView view)
        {
            var record = View != null ? View.RecordOf(view) : null;
            if (record != null) View.SetInTransit(view, true);
            return record;
        }

        /// <summary>The hand put the pebble back in the bag: the layout takes it again, in the slot it has now.</summary>
        public void PutBackIn(FoundView view) { if (View != null) View.SetInTransit(view, false); }

        void Save(string after)
        {
            try { if (save != null && !save(data)) Debug.LogError("Satchel not saved after " + after + " (the file is read-only this session); the change holds in memory only."); }
            catch (Exception e) { Debug.LogError("Satchel save failed after " + after + ", the data stays in memory and is saved at the next change: " + e.Message); }
        }
    }
}
