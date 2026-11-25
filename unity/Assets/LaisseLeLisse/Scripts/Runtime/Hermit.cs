using System;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The life of one hermit crab (plan 23): it lives in one coiled shell, a view of the layout. <see cref="Begin"/> binds the body to the shell and
    /// subscribes to the session; the orchestrator calls <see cref="Tick"/>. The crab comes out and peeks, hides when the shell is picked up or
    /// rubbed or licked, and once set down on the sand walks the shell seaward until the swash covers it, when the shell sinks and goes: the first
    /// resting thing of the beach that moves, so it keeps the layout's list true, keeps off the other things and the bag, and does nothing while
    /// the shell is held, falling, carried or carries. No collider of its own; the shell's is disabled once it has left the field.
    /// </summary>
    public sealed class Hermit : MonoBehaviour
    {
        const float DefaultPeak = 0.07f, ShoreMinZ = 1.5f;
        const float HeadingEvery = 0.25f, Ahead = 0.06f, ClearMargin = 0.01f, ApproachEpsilon = 0.001f, TurnDegreesPerSecond = 360f, RockDegrees = 4f, RockEase = 20f;
        static readonly float[] Offsets = { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f };

        public BeachSession Session;
        public HermitBody Body;
        /// <summary>The surge's peak of the beach; null is la grève's value. Task 8 wires it to the dresser's.</summary>
        public Func<float> Peak;

        // Seams: what the component reads from the session unless a test says otherwise.
        internal BeachLayout Layout;
        internal Stacks Stacks;
        internal Func<FoundView> HeldView;
        internal Func<FoundView, bool> Falling;
        internal Func<bool> Busy;                 // the hand licks or carries
        internal Func<Vector3, bool> Bag;         // the bag's ground
        internal Func<FoundView, bool> Targeted;  // a stone is being set onto it

        FoundView view;
        Collider shellCollider;
        CoilMouth mouth;
        HermitPose.Frame frame;
        BeachSession subscribed;
        bool rubbed, flying, haveBase, outValid, pathClear;
        Quaternion baseRot;
        float outAngle, yaw, rockAmp, headingTimer, heading;

        /// <summary>The shell it lives in; null when none (never begun, forgotten, or the shell was destroyed).</summary>
        public FoundView View => view != null ? view : null;
        internal HermitLogic Logic { get; private set; }
        /// <summary>Degrees from +z toward +x, the way it walks.</summary>
        internal float HeadingDegrees => heading;

        BeachLayout Lay => Layout != null ? Layout : (Session != null ? Session.Layout : null);
        Stacks StackOf => Stacks ?? (Session != null ? Session.Stacks : null);

        void OnDestroy() => Forget();

        /// <summary>Binds the body to the shell (a coil with a mouth, else nothing is bound and <see cref="View"/> stays null). It is hidden until it peeks.</summary>
        public void Begin(FoundView shell, int seed)
        {
            Forget();
            if (shell == null) return;
            if (Body == null) { Body = GetComponent<HermitBody>(); if (Body == null) Body = gameObject.AddComponent<HermitBody>(); }
            if (!Body.Bind(shell)) return;
            var renderer = shell.GetComponent<SkinnedMeshRenderer>();
            if (renderer == null || renderer.sharedMesh == null || !CoilMouth.TryOf(renderer.sharedMesh.vertices, out mouth)) { Body.Unbind(); return; }
            frame = HermitPose.Of(mouth);
            view = shell;
            shellCollider = shell.GetComponent<Collider>();
            Logic = new HermitLogic(seed);
            Logic.PulledIn += OnPulledIn;
            rubbed = false; flying = false; haveBase = false; pathClear = true; headingTimer = 0f; heading = 0f;
            subscribed = Session;
            if (subscribed != null)
            {
                subscribed.Picked -= OnPicked; subscribed.Picked += OnPicked;
                subscribed.Landed -= OnLanded; subscribed.Landed += OnLanded;
                subscribed.ThrownAway -= OnThrownAway; subscribed.ThrownAway += OnThrownAway;
                subscribed.Rubbed -= OnRubbed; subscribed.Rubbed += OnRubbed;
            }
        }

        /// <summary>The shell is this tide's live crab's (false once gone, forgotten or destroyed).</summary>
        public bool Lives(FoundView v) => v != null && view != null && v == view && Logic != null && Logic.Current != HermitLogic.Mood.Gone;

        /// <summary>Unbinds: the body goes, <see cref="View"/> is null, the session is let go.</summary>
        public void Forget()
        {
            if (subscribed != null)
            {
                subscribed.Picked -= OnPicked;
                subscribed.Landed -= OnLanded;
                subscribed.ThrownAway -= OnThrownAway;
                subscribed.Rubbed -= OnRubbed;
            }
            subscribed = null;
            if (Logic != null) Logic.PulledIn -= OnPulledIn;
            Logic = null;
            if (Body != null) Body.Unbind();
            view = null; shellCollider = null;
        }

        void OnPulledIn() { if (Session != null && Session.Sound != null) Session.Sound.Twitch(); }

        internal void OnPicked(FoundView v)
        {
            if (Logic == null || view == null || v != view) return;
            haveBase = false; flying = false;
            Logic.Picked();
        }

        internal void OnLanded(FoundView v, Vector3 at)
        {
            if (Logic == null || view == null || v != view) return;
            flying = false; haveBase = false;
            Logic.SetDown(OnSand());
        }

        internal void OnThrownAway(FoundView v)
        {
            if (Logic == null || view == null || v != view) return;
            flying = true;   // nothing until it lands (a sink destroys the view)
            Logic.Disturbed();   // a crab half out in the hand is pulled in as it leaves it
        }

        internal void OnRubbed() => rubbed = true;

        bool OnSand() { var s = StackOf; return s == null || s.SupportOf(view) == null; }

        FoundView Held()
        {
            if (HeldView != null) return HeldView();
            return Session != null && Session.Held != null ? Session.Held.View : null;
        }

        bool IsBusy()
        {
            if (Busy != null) return Busy();
            if (Session == null) return false;
            var s = Session.Logic.Current;
            return s == SessionLogic.State.Licking || s == SessionLogic.State.Carrying;
        }

        bool IsFalling(FoundView v)
        {
            if (Falling != null) return Falling(v);
            return Session != null && Session.Stack != null && Session.Stack.IsFalling(v);
        }

        bool IsTargeted(FoundView v)
        {
            if (Targeted != null) return Targeted(v);
            return Session != null && Session.Held != null && Session.Held.SetOn == v;
        }

        Func<Vector3, bool> BagRule => Bag ?? (Session != null ? Session.BagForbidden : null);

        public void Tick(float dt, float time)
        {
            if (Logic == null) return;
            if (view == null) { Forget(); return; }   // destroyed under us: a sink, a tide
            var t = view.transform;
            bool isHeld = Held() == view;
            if (rubbed) { rubbed = false; if (isHeld) Logic.Disturbed(); }
            if (isHeld && IsBusy()) Logic.Disturbed();
            var stacks = StackOf;
            bool onSand = stacks == null || stacks.SupportOf(view) == null;
            // Put down on a stone by the session, which raises no event for a seat: it has stopped being held, so it has landed.
            if (!isHeld && !flying && (Logic.Current == HermitLogic.Mood.Held || Logic.Current == HermitLogic.Mood.HeldOut)) { haveBase = false; Logic.SetDown(onSand); }

            // A support that appeared while it waited (it came to rest leaning on a stone): on a stone it waits for good.
            if (!onSand && (Logic.Current == HermitLogic.Mood.Waiting || Logic.Current == HermitLogic.Mood.Emerging) && Logic.Walkable) Logic.SetDown(false);

            bool falling = IsFalling(view);
            bool free = !isHeld && !flying && !falling && onSand;
            var pos = t.position;
            bool covered = free && pos.z >= ShoreMinZ && ShoreFront.Z(pos.x, time, Peak != null ? Peak() : DefaultPeak) <= pos.z;
            bool carrying = stacks != null && stacks.CarriesAny(view);   // allocation-free: asked every frame
            bool mayWalk = free && !carrying && !IsTargeted(view);   // a stone being lowered onto it, or resting on it, keeps it still

            var mood = Logic.Current;
            bool walkingKind = mood == HermitLogic.Mood.Walking || mood == HermitLogic.Mood.Pausing;
            if (walkingKind)
            {
                headingTimer -= dt;
                if (headingTimer <= 0f) { headingTimer = HeadingEvery; pathClear = ChooseHeading(pos); }
            }
            Logic.Step(dt, mayWalk && (!walkingKind || pathClear), covered);
            if (Logic.Current == HermitLogic.Mood.Gone) { Finish(); return; }
            if (Logic.Current == HermitLogic.Mood.Walking && !walkingKind) { headingTimer = HeadingEvery; pathClear = ChooseHeading(pos); }

            if (!isHeld && !falling && !flying)
            {
                if (Logic.Current == HermitLogic.Mood.Walking && pathClear && mayWalk)
                {
                    float a = heading * Mathf.Deg2Rad;
                    pos.x += Mathf.Sin(a) * HermitLogic.Speed * dt;
                    pos.z += Mathf.Cos(a) * HermitLogic.Speed * dt;
                    pos.y = SandRelief.Height(pos.x, pos.z) + view.RestHeight;
                    t.position = pos;
                }
                else if (Logic.Current == HermitLogic.Mood.Taken)
                {
                    pos.y = SandRelief.Height(pos.x, pos.z) + view.RestHeight * (1f - Logic.Sunk);
                    t.position = pos;
                }
                if (mayWalk && (Logic.Current == HermitLogic.Mood.Walking || Logic.Current == HermitLogic.Mood.Pausing)) Turn(dt);
                var lay = Lay;
                if (shellCollider != null && lay != null)
                {
                    bool inField = lay.InField(pos);
                    if (shellCollider.enabled != inField) shellCollider.enabled = inField;   // out of the field it cannot be picked; back in, it can
                }
            }
            Body.Show(Logic.Emerge, Logic.Gait, Logic.Feel, isHeld ? float.NaN : GroundY());
        }

        /// <summary>The y of the sand in the crab's frame (metres, negative: below the mouth), along the frame's own up.</summary>
        float GroundY()
        {
            var t = view.transform;
            var origin = t.TransformPoint(frame.Origin);
            var up = t.rotation * frame.Rotation * Vector3.up;
            return (SandRelief.Height(origin.x, origin.z) - origin.y) / Mathf.Max(0.3f, up.y);
        }

        void Finish()
        {
            var v = view;
            Lay?.Remove(v);
            Forget();
            if (v == null) return;
            if (Application.isPlaying) Destroy(v.gameObject); else DestroyImmediate(v.gameObject);
        }

        /// <summary>The shell turns its mouth toward the heading (yaw only, over half a second) and rocks about the heading with the gait.</summary>
        void Turn(float dt)
        {
            var t = view.transform;
            if (!haveBase)
            {
                haveBase = true;
                baseRot = t.rotation; yaw = 0f; rockAmp = 0f;
                var o = baseRot * mouth.Out;
                outValid = new Vector2(o.x, o.z).sqrMagnitude > 0.01f;
                outAngle = Mathf.Atan2(o.x, o.z) * Mathf.Rad2Deg;
            }
            float target = outValid ? Mathf.DeltaAngle(outAngle, heading) : 0f;
            yaw = Mathf.MoveTowardsAngle(yaw, target, TurnDegreesPerSecond * dt);
            rockAmp = Mathf.MoveTowards(rockAmp, Logic.Current == HermitLogic.Mood.Walking ? RockDegrees : 0f, RockEase * dt);
            float a = heading * Mathf.Deg2Rad;
            var along = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            t.rotation = Quaternion.AngleAxis(rockAmp * Mathf.Sin(Logic.Gait * 2f * Mathf.PI), along) * Quaternion.AngleAxis(yaw, Vector3.up) * baseRot;
        }

        /// <summary>The first offset around the course whose way ahead is clear sets the heading; false (heading unchanged but the course) when none is.</summary>
        bool ChooseHeading(Vector3 pos)
        {
            for (int i = 0; i < Offsets.Length; i++)
            {
                float a = (Logic.Course + Offsets[i]) * Mathf.Deg2Rad;
                if (!Clear(pos, new Vector2(Mathf.Sin(a), Mathf.Cos(a)))) continue;
                heading = Logic.Course + Offsets[i];
                return true;
            }
            heading = Logic.Course;
            return false;
        }

        bool Clear(Vector3 pos, Vector2 dir)
        {
            var from = new Vector2(pos.x, pos.z);
            var to = from + dir * Ahead;
            var bag = BagRule;
            if (bag != null)
            {
                for (int k = 1; k <= 2; k++)
                {
                    var p = from + dir * (Ahead * 0.5f * k);
                    if (bag(new Vector3(p.x, SandRelief.Height(p.x, p.y), p.y))) return false;
                }
            }
            var lay = Lay;
            if (lay == null) return true;
            var held = Held();
            float own = 0.5f * Mathf.Max(view.Size.x, view.Size.z);
            var list = lay.Pebbles;
            for (int i = 0; i < list.Count; i++)
            {
                var other = list[i];
                if (other == null || other == view || other == held) continue;
                var s = other.Size;
                float reach = 0.5f * Mathf.Max(s.x, s.z) + own + ClearMargin;   // edge to edge: the other's radius, ours, a margin
                var q = new Vector2(other.transform.position.x, other.transform.position.z);
                float nearest = SegmentDistance(q, from, to);
                // Block a step only when it brings the shell nearer and it comes within reach; a step away is always allowed (a shell set down
                // within reach of a long stone's side must still be able to walk off).
                if (nearest < reach && nearest < (q - from).magnitude - ApproachEpsilon) return false;
            }
            return true;
        }

        static float SegmentDistance(Vector2 q, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            float u = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / len2) : 0f;
            return (q - (a + ab * u)).magnitude;
        }
    }
}
