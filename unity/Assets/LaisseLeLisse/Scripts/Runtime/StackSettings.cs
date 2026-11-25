using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The numbers of a falling thing (plan 22). Metres, kilograms, seconds.</summary>
    public static class StackSettings
    {
        public const float Step = 1f / 120f;
        public const int MaxStepsPerTick = 6;
        public const float SlowAfterSeconds = 4f;
        public const float SlowSpeed = 0.05f;
        public const float MaxFallSeconds = 8f;

        public const float Density = 2600f;
        /// <summary>Of the bounding box: a stone is not a brick.</summary>
        public const float Fill = 0.5f;

        public const float StaticFriction = 0.9f, DynamicFriction = 0.7f, Bounciness = 0.05f;
        public const float LinearDamping = 0.1f, AngularDamping = 1.5f;

        static PhysicsMaterial stone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => stone = null;

        /// <summary>Density * Fill * the volume of the box, clamped to 5 g .. 2 kg.</summary>
        public static float Mass(Vector3 size) => Mathf.Clamp(Density * Fill * size.x * size.y * size.z, 0.005f, 2f);

        /// <summary>Asleep, or slow for long enough, or falling for too long.</summary>
        public static bool ShouldRest(bool sleeping, float awakeSeconds, float speed) =>
            sleeping || (awakeSeconds > SlowAfterSeconds && speed < SlowSpeed) || awakeSeconds > MaxFallSeconds;

        /// <summary>One shared material for every stone that falls, made on demand.</summary>
        public static PhysicsMaterial Stone
        {
            get
            {
                if (stone == null)
                {
                    stone = new PhysicsMaterial("Stone")
                    {
                        staticFriction = StaticFriction, dynamicFriction = DynamicFriction, bounciness = Bounciness,
                        hideFlags = HideFlags.HideAndDontSave,
                    };
                }
                return stone;
            }
        }
    }
}
