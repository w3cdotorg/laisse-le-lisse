using System.Collections.Generic;
using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The small lives of a tide (plan 23), brought into play: sandhoppers under a thing lifted off the sand, a flock of sanderlings on the swash, a
    /// sail on the horizon, a hermit crab in one coiled shell. The session tells it of every tide (<see cref="NewTide"/>, <see cref="Forget"/>); it
    /// drives the four creatures from its own Update (they have none), on the clocks they were made for: the surge's (<c>Time.time</c>) for the
    /// hoppers, the flock and the crab, real time for the sail. It takes no draw from the layout's streams: the plan is <see cref="LifeDraw"/>'s.
    /// Every creature may be null (older scenes and tests).
    /// </summary>
    public sealed class SmallLives : MonoBehaviour
    {
        const float MaxTickSeconds = 0.05f, DefaultPeak = 0.07f;

        public BeachSession Session;
        public Sandhoppers Hoppers;
        public Sanderlings Birds;
        public Sail Sail;
        public Hermit Hermit;

        /// <summary>Smoke and tests only: every lift off the sand lets the hoppers out, whatever the chance (the roll is skipped, not won).</summary>
        public static bool ForceHops;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ForceHops = false;

        /// <summary>This tide's plan (the default struct before the first tide).</summary>
        public LifeDraw.Plan Plan { get; private set; }

        System.Random hopRng;
        bool hermitPending;
        FoundView thrownSeen;
        BeachSession wired;
        ThrownThings wiredThrown;
        readonly List<bool> coiled = new List<bool>();

        /// <summary>True from a tide's start until the crab has been looked for (the layout must have landed first).</summary>
        internal bool HermitPending => hermitPending;

        void Start() => Wire();

        void OnDestroy() => Unwire();

        void Update() => Step(Mathf.Min(Time.deltaTime, MaxTickSeconds), Time.time, Time.unscaledTimeAsDouble);

        /// <summary>One frame: the hermit's search while it waits, then every creature on its clock.</summary>
        internal void Step(float dt, float time, double unscaled)
        {
            if (hermitPending) TryBeginHermit();
            if (Hoppers != null) Hoppers.Tick(time);
            if (Birds != null)
            {
                var bed = Session != null && Session.Dresser != null ? Session.Dresser.Ambient : null;
                Birds.Level = bed != null ? bed.Volume : 1f;   // the gulls' level: master, the opening and the black of a switch
                Birds.Tick(dt, time);
            }
            if (Sail != null) Sail.Tick(unscaled);
            if (Hermit != null) Hermit.Tick(dt, time);
        }

        /// <summary>
        /// Subscribes to the session and its thrown things, and gives the creatures what they read from the scene (the surge's peak, la grève's evening).
        /// Idempotent: Start calls it, and so do the tests, which do not run Start.
        /// </summary>
        public void Wire()
        {
            Unwire();
            if (Session == null) return;
            wired = Session;
            wired.Picked += OnPicked;
            wired.ThrownAway += OnThrownAway;
            wired.Landed += OnLanded;
            wiredThrown = Session.Thrown;
            if (wiredThrown != null) { wiredThrown.Skipped += OnSkipped; wiredThrown.Sank += OnSank; }
            if (Hermit != null && Hermit.Session == null) Hermit.Session = Session;
            System.Func<float> peak = PeakNow;
            if (Birds != null && Birds.Peak == null) Birds.Peak = peak;
            if (Hermit != null && Hermit.Peak == null) Hermit.Peak = peak;
            System.Func<float?> evening = EveningNow;
            if (Birds != null && Birds.EveningMinutes == null) Birds.EveningMinutes = evening;
            if (Sail != null && Sail.EveningMinutes == null) Sail.EveningMinutes = evening;
        }

        void Unwire()
        {
            if (wired != null) { wired.Picked -= OnPicked; wired.ThrownAway -= OnThrownAway; wired.Landed -= OnLanded; }
            if (wiredThrown != null) { wiredThrown.Skipped -= OnSkipped; wiredThrown.Sank -= OnSank; }
            wired = null; wiredThrown = null;
        }

        float PeakNow()
        {
            var d = Session != null ? Session.Dresser : null;
            return d != null && d.Surge != null ? d.Surge.Peak : DefaultPeak;
        }

        float? EveningNow()
        {
            var d = Session != null ? Session.Dresser : null;
            return d != null && d.OnEvening ? d.Evening.Minutes : (float?)null;
        }

        /// <summary>A new tide of <paramref name="beach"/> for the launch seed: everything of the old one goes, the plan is drawn, the flock and the sail are there at once, the crab once the layout has landed.</summary>
        public void NewTide(Beach beach, int launchSeed)
        {
            Wire();   // idempotent: the session's Start may have run before or after ours
            Forget();
            Plan = LifeDraw.For(beach, launchSeed);
            hopRng = new System.Random(Plan.HopperSeed);
            Birds?.NewTide(beach, Plan);
            Sail?.Visit(beach, Plan, Time.unscaledTimeAsDouble);
            hermitPending = Hermit != null && Session != null && Session.Layout != null;
            if (hermitPending) TryBeginHermit();
        }

        /// <summary>Nothing of the old tide stays: no hopper, no bird, no sail, no crab, no wait for one.</summary>
        public void Forget()
        {
            hermitPending = false; thrownSeen = null;
            Hoppers?.Forget();
            Birds?.Forget();
            Sail?.Forget();
            Hermit?.Forget();
        }

        /// <summary>The shell houses a live crab this tide.</summary>
        public bool Lives(FoundView v) => Hermit != null && Hermit.Lives(v);

        /// <summary>Smoke and tests: that shell houses the crab (it must be coiled, else nothing is bound).</summary>
        public void ForceHermit(FoundView shell)
        {
            if (Hermit == null || shell == null) return;
            hermitPending = false;
            Hermit.Begin(shell, unchecked(Plan.LaunchSeed ^ shell.Key.Seed));
        }

        void TryBeginHermit()
        {
            var layout = Session != null ? Session.Layout : null;
            if (layout == null || Hermit == null) { hermitPending = false; return; }
            if (!layout.Ready) return;   // the tide is still landing: never a draw from the layout, only a wait
            hermitPending = false;
            CoiledFlags(layout, coiled);
            int index = LifeDraw.HermitIndex(Plan.Beach, Plan.LaunchSeed, coiled);
            if (index < 0 || index >= layout.Pebbles.Count) return;
            var shell = layout.Pebbles[index];
            if (shell != null) Hermit.Begin(shell, unchecked(Plan.LaunchSeed ^ shell.Key.Seed));
        }

        /// <summary>
        /// For each of the tide's own things (<c>Pebbles[0 .. Count - 1]</c>: a cairn's stones and what the bag pours out come after), whether it is a coiled
        /// shell, a periwinkle or a dog whelk. <paramref name="into"/> is cleared and refilled.
        /// </summary>
        internal void CoiledFlags(BeachLayout layout, List<bool> into)
        {
            into.Clear();
            var list = layout.Pebbles;
            int n = Mathf.Min(layout.Count, list.Count);
            for (int i = 0; i < n; i++)
            {
                var v = list[i];
                bool coil = false;
                if (v != null && BeachSession.KindOf(v) == FoundKind.Shell && FoundGenerators.TryGet(v.Key.Version, out var g) && g is IShellGenerator shells)
                {
                    var species = shells.SpeciesOf(v.Key);
                    coil = species == ShellSpecies.Periwinkle || species == ShellSpecies.DogWhelk;
                }
                into.Add(coil);
            }
        }

        /// <summary>A thing taken off the sand (not out of the bag, not from a pile, not in the air) may have hoppers under it.</summary>
        internal static bool MayHop(HeldObject held) => held != null && !held.FromSatchel && held.WasOn == null && !held.WasFalling;

        internal void OnPicked(FoundView view)
        {
            var held = Session != null ? Session.Held : null;
            if (view == null || held == null || held.View != view || !MayHop(held)) return;
            if (hopRng == null) hopRng = new System.Random(Plan.HopperSeed);
            if (!ForceHops && hopRng.NextDouble() >= LifeTables.HopChance(Plan.Beach)) return;
            var at = held.ReturnPosition;
            at.y = SandRelief.Height(at.x, at.z);
            Hoppers?.Scatter(at, Plan.Beach, hopRng);
        }

        internal void OnSkipped(Vector3 at, int index, float speed) => Birds?.Scare(at);

        internal void OnSank(Vector3 at, int skips, float speed) => Birds?.Scare(at);

        internal void OnThrownAway(FoundView view) => thrownSeen = view;

        /// <summary>A thing thrown away that comes down on the sand (the point is the sand's) scares what stands near.</summary>
        internal void OnLanded(FoundView view, Vector3 at)
        {
            if (view == null || view != thrownSeen) return;
            thrownSeen = null;
            Birds?.Scare(at);
        }
    }
}
