namespace LaisseLeLisse
{
    /// <summary>How many bakes may land on the main thread in one frame. Main thread only.</summary>
    public sealed class LandingBudget
    {
        readonly int perFrame;
        int frame = int.MinValue;
        int taken;

        public LandingBudget(int perFrame) { this.perFrame = perFrame; }

        /// <summary>True at most perFrame times for one frame number; a new frame number refills it.</summary>
        public bool Take(int frame)
        {
            if (frame != this.frame) { this.frame = frame; taken = 0; }
            if (taken >= perFrame) return false;
            taken++;
            return true;
        }
    }
}
