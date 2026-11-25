using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What the hand holds (plan 13, roadmap audit item 5): the view, the satchel record when it was taken out of the bag,
    /// and where it goes when the hand lets it down (where it was picked, or a free spot on the sand for a released pebble).
    /// </summary>
    public sealed class HeldObject
    {
        public FoundView View;
        /// <summary>The satchel record of a pebble taken out of the bag; null for a beach pebble.</summary>
        public FoundRecord Record;
        public Vector3 ReturnPosition;
        public Quaternion ReturnRotation;
        /// <summary>What the thing rested on when it was picked (plan 22); null: the sand.</summary>
        public FoundView WasOn;
        /// <summary>It was falling when picked: a tap of R sets it down by the seat rule.</summary>
        public bool WasFalling;
        /// <summary>Where the running return will seat it; null: the sand, or a fall.</summary>
        public FoundView SetOn;
        /// <summary>The running return ends in a fall.</summary>
        public bool Falls;
        public bool FromSatchel => Record != null;
        /// <summary>A kept pebble on its way onto the sand: released from the bag when it lands.</summary>
        public bool ReturnsToSand;
    }
}
