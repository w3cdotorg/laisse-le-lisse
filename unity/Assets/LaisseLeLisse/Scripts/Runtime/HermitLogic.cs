using System;

namespace LaisseLeLisse
{
    /// <summary>
    /// A hermit crab's moods (plan 23), pure: no Unity object. Hidden it peeks now and then; picked up it pulls in at once, comes half out when
    /// the hand is still, and pulls in again when it is rubbed or licked; set down on the sand it waits, comes out, and walks and pauses in turn
    /// until the sea takes it; set down on a stone, or under something, it waits for good. The component says what is true of the world at every step
    /// (<c>mayWalk</c>, <c>covered</c>); the logic owns its own <see cref="Random"/>, one draw per timer, so a seed gives one life.
    /// </summary>
    public sealed class HermitLogic
    {
        public enum Mood { Hidden, Peeking, Held, HeldOut, Waiting, Emerging, Walking, Pausing, Taken, Gone }

        public const float PeekEveryMin = 35f, PeekEveryMax = 80f, PeekHoldMin = 3f, PeekHoldMax = 6f, PeekEmerge = 0.45f;
        public const float PullInSeconds = 0.12f, StillMin = 6f, StillMax = 10f, HeldEmerge = 0.6f;
        public const float WaitMin = 6f, WaitMax = 12f, EmergeSeconds = 1.2f, Speed = 0.025f, WalkMin = 4f, WalkMax = 9f, PauseMin = 1f, PauseMax = 3f, TakenSeconds = 3f;
        /// <summary>Seconds to come out for a peek, and to go back in; to come half out in the hand; cycles a second in the hand; degrees of course either side of seaward.</summary>
        public const float PeekOutSeconds = 1.5f, PeekBackSeconds = 0.6f, HeldOutSeconds = 2f, HeldCyclesPerSecond = 1.5f, CourseDegrees = 40f;
        /// <summary>Two cycles of the legs per six centimetres walked.</summary>
        public const float CyclesPerMetre = 2f / 0.06f;
        const float WaitingPullSeconds = 0.4f, FeelPerSecond = 3f;

        readonly Random rng;
        float timer, pullRate, feelTarget, takenFor;
        int peekPhase;      // 0 coming out, 1 held, 2 going back
        bool pulling;       // emerge falls to 0 at pullRate
        bool walkable;      // set down on the sand

        public HermitLogic(int seed)
        {
            rng = new Random(seed);
            timer = Draw(PeekEveryMin, PeekEveryMax);
        }

        public Mood Current { get; private set; } = Mood.Hidden;
        /// <summary>Set down on the sand (it may walk), not on a stone or under something (it waits for good).</summary>
        public bool Walkable => walkable;
        public float Emerge { get; private set; }
        public float Gait { get; private set; }
        public float Feel { get; private set; }
        /// <summary>Degrees from seaward (+z), drawn at the start of every walk.</summary>
        public float Course { get; private set; }
        /// <summary>0 to 1 while <see cref="Mood.Taken"/>: how far down into the sand it has sunk.</summary>
        public float Sunk => Current == Mood.Taken || Current == Mood.Gone ? Math.Min(1f, takenFor / TakenSeconds) : 0f;

        /// <summary>Every quick withdrawal: the click.</summary>
        public event Action PulledIn;

        float Draw(float min, float max) => min + (float)rng.NextDouble() * (max - min);

        void PullIn(bool click)
        {
            pulling = true;
            pullRate = Emerge > 0f ? Emerge / PullInSeconds : 0f;
            feelTarget = 0f;
            if (click) PulledIn?.Invoke();
        }

        public void Picked()
        {
            if (Current == Mood.Gone) return;
            PullIn(true);
            Current = Mood.Held;
            timer = Draw(StillMin, StillMax);
        }

        public void Disturbed()
        {
            if (Current == Mood.Held) timer = Draw(StillMin, StillMax);
            else if (Current == Mood.HeldOut)
            {
                PullIn(true);
                Current = Mood.Held;
                timer = Draw(StillMin, StillMax);
            }
        }

        /// <summary>On the sand it waits, then walks; on a stone or under something it waits for good.</summary>
        public void SetDown(bool onSand)
        {
            if (Current == Mood.Gone) return;
            pulling = false;
            feelTarget = 0f;
            Current = Mood.Waiting;
            walkable = onSand;
            timer = onSand ? Draw(WaitMin, WaitMax) : float.PositiveInfinity;
        }

        public void Step(float dt, bool mayWalk, bool covered)
        {
            if (Current == Mood.Gone) return;
            if (covered && Current != Mood.Held && Current != Mood.HeldOut && Current != Mood.Taken)
            {
                PullIn(Emerge > 0.05f);
                Current = Mood.Taken;
                takenFor = 0f;
            }
            switch (Current)
            {
                case Mood.Hidden:
                    timer -= dt;
                    if (timer <= 0f) { Current = Mood.Peeking; peekPhase = 0; feelTarget = 0f; }
                    break;
                case Mood.Peeking:
                    StepPeek(dt);
                    break;
                case Mood.Held:
                    Fall(dt);
                    timer -= dt;
                    if (timer <= 0f) { Current = Mood.HeldOut; pulling = false; feelTarget = 1f; }
                    break;
                case Mood.HeldOut:
                    Emerge = Math.Min(HeldEmerge, Emerge + HeldEmerge / HeldOutSeconds * dt);
                    Gait += HeldCyclesPerSecond * dt;
                    break;
                case Mood.Waiting:
                    Emerge = Math.Max(0f, Emerge - dt / WaitingPullSeconds);
                    if (walkable && mayWalk)
                    {
                        timer -= dt;
                        if (timer <= 0f) Current = Mood.Emerging;
                    }
                    break;
                case Mood.Emerging:
                    if (!mayWalk) { Current = Mood.Waiting; timer = Draw(WaitMin, WaitMax); break; }
                    Emerge = Math.Min(1f, Emerge + dt / EmergeSeconds);
                    if (Emerge >= 1f) BeginWalk();
                    break;
                case Mood.Walking:
                    if (!mayWalk) { Current = Mood.Pausing; timer = Draw(PauseMin, PauseMax); break; }
                    Gait += Speed * CyclesPerMetre * dt;
                    timer -= dt;
                    if (timer <= 0f) { Current = Mood.Pausing; timer = Draw(PauseMin, PauseMax); }
                    break;
                case Mood.Pausing:
                    timer -= dt;
                    if (timer <= 0f) { timer = 0f; if (mayWalk) BeginWalk(); }
                    break;
                case Mood.Taken:
                    Fall(dt);
                    takenFor += dt;
                    if (takenFor >= TakenSeconds) Current = Mood.Gone;
                    break;
            }
            Feel = MoveTowards(Feel, feelTarget, FeelPerSecond * dt);
        }

        void BeginWalk()
        {
            Current = Mood.Walking;
            timer = Draw(WalkMin, WalkMax);
            Course = Draw(-CourseDegrees, CourseDegrees);
        }

        void Fall(float dt)
        {
            if (!pulling) return;
            Emerge = Math.Max(0f, Emerge - pullRate * dt);
            if (Emerge <= 0f) pulling = false;
        }

        void StepPeek(float dt)
        {
            switch (peekPhase)
            {
                case 0:
                    Emerge = Math.Min(PeekEmerge, Emerge + PeekEmerge / PeekOutSeconds * dt);
                    if (Emerge >= PeekEmerge) { peekPhase = 1; timer = Draw(PeekHoldMin, PeekHoldMax); feelTarget = 1f; }
                    break;
                case 1:
                    timer -= dt;
                    if (timer <= 0f) { peekPhase = 2; feelTarget = 0f; }
                    break;
                default:
                    Emerge = Math.Max(0f, Emerge - PeekEmerge / PeekBackSeconds * dt);
                    if (Emerge <= 0f) { Current = Mood.Hidden; timer = Draw(PeekEveryMin, PeekEveryMax); }
                    break;
            }
        }

        static float MoveTowards(float from, float to, float maxDelta) => Math.Abs(to - from) <= maxDelta ? to : from + Math.Sign(to - from) * maxDelta;
    }
}
