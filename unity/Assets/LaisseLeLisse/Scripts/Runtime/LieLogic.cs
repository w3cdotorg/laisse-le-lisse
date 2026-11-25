namespace LaisseLeLisse
{
    /// <summary>
    /// The phases of lying down to look at the sky (plan 25). Pure: no Unity object, no allocation. It is a clock with a direction:
    /// <see cref="Down01"/> goes 0 to 1 in <see cref="DownSeconds"/> and back in <see cref="UpSeconds"/>, linear in time (<see cref="LiePose.Ease"/>
    /// shapes it), and a reversal at any moment goes on from where the move is, so pressing L twice never makes the eye jump.
    /// </summary>
    public sealed class LieLogic
    {
        public enum Phase { Sitting, GoingDown, Lying, GettingUp }

        public const float DownSeconds = 3.2f, UpSeconds = 2.4f;
        const float Arrived = 1e-4f;   // float sums of 0.1 s ticks must not stop a hair short of the end

        Phase phase = Phase.Sitting;
        float down01;

        public Phase Current => phase;

        /// <summary>0 sitting, 1 lying; linear in time.</summary>
        public float Down01 => down01;

        /// <summary>Sitting or GettingUp: goes down if allowed. GoingDown or Lying: gets up, always. True when the phase changed.</summary>
        public bool Toggle(bool allowed)
        {
            if (phase == Phase.GoingDown || phase == Phase.Lying) return SitUp();
            if (!allowed) return false;
            phase = Phase.GoingDown;
            return true;
        }

        /// <summary>GoingDown or Lying: gets up. True when the phase changed.</summary>
        public bool SitUp()
        {
            if (phase != Phase.GoingDown && phase != Phase.Lying) return false;
            phase = Phase.GettingUp;
            return true;
        }

        /// <summary>dt of 0 or less, or NaN: nothing.</summary>
        public void Tick(float dt)
        {
            if (!(dt > 0f)) return;
            if (phase == Phase.GoingDown)
            {
                down01 += dt / DownSeconds;
                if (down01 >= 1f - Arrived) { down01 = 1f; phase = Phase.Lying; }
            }
            else if (phase == Phase.GettingUp)
            {
                down01 -= dt / UpSeconds;
                if (down01 <= Arrived) { down01 = 0f; phase = Phase.Sitting; }
            }
        }

        /// <summary>Sitting, 0.</summary>
        public void Reset() { phase = Phase.Sitting; down01 = 0f; }
    }
}
