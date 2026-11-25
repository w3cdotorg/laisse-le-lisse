using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// Changing beach (spec §3.2, keys 1/2/3 or the overlay): a fade to black, the scene is dressed
    /// behind it, a fade back. Pure; BeachSession drives it and applies the preset on the Dressing tick.
    /// </summary>
    public sealed class BeachSwitchLogic
    {
        public enum Phase { Idle, FadingOut, Dressing, FadingIn }

        public float FadeSeconds = 0.6f;
        public bool OpeningDone;
        public Beach Current { get; private set; } = Beach.GreveDuSoir;
        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public float Alpha { get; private set; }

        Beach target;
        float t;

        /// <summary>Starts a switch; false when refused: not on the beach, same beach, the opening still running, a switch already running.</summary>
        public bool Request(Beach beach, bool holdingNothing)
        {
            if (!holdingNothing || !OpeningDone || CurrentPhase != Phase.Idle || beach == Current) return false;
            target = beach; t = 0f; CurrentPhase = Phase.FadingOut;
            return true;
        }

        /// <summary>
        /// Advances the switch; true on the one tick that reaches Dressing (apply the preset then, behind black). Dressing holds,
        /// black, while <paramref name="dressed"/> is false: the new tide has not all landed yet (plan 14).
        /// </summary>
        public bool Tick(float dt, bool dressed = true)
        {
            switch (CurrentPhase)
            {
                case Phase.FadingOut:
                    t += dt; Alpha = Mathf.Clamp01(t / FadeSeconds);
                    if (t >= FadeSeconds) { CurrentPhase = Phase.Dressing; Current = target; return true; }
                    return false;
                case Phase.Dressing:
                    if (!dressed) return false;
                    CurrentPhase = Phase.FadingIn; t = 0f;
                    return false;
                case Phase.FadingIn:
                    t += dt; Alpha = 1f - Mathf.Clamp01(t / FadeSeconds);
                    if (t >= FadeSeconds) { CurrentPhase = Phase.Idle; Alpha = 0f; }
                    return false;
                default:
                    return false;
            }
        }
    }
}
