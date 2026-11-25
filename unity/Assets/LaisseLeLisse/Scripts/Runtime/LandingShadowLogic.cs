using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The pure side of the landing shadow (plan 22b): how its alpha fades, how large it is drawn.</summary>
    public static class LandingShadowLogic
    {
        public const float FadeSeconds = 0.15f;
        public const float MaxAlpha = 0.6f;
        /// <summary>Of the thing's footprint: a little wider, so the shadow shows around it.</summary>
        public const float Grow = 1.3f;
        /// <summary>Metres: the smallest side drawn, so that a shell or a seed still has a visible shadow.</summary>
        public const float MinSize = 0.02f;
        /// <summary>Metres: the quad lies this far above what it is drawn on, against z-fighting.</summary>
        public const float Lift = 0.0015f;

        /// <summary>The alpha moved toward <see cref="MaxAlpha"/> (shown) or 0 at MaxAlpha per FadeSeconds, within 0..MaxAlpha.</summary>
        public static float Step(float alpha, bool shown, float dt)
        {
            float target = shown ? MaxAlpha : 0f;
            float delta = MaxAlpha / FadeSeconds * Mathf.Max(0f, dt);
            alpha = alpha < target ? Mathf.Min(target, alpha + delta) : Mathf.Max(target, alpha - delta);
            return Mathf.Clamp(alpha, 0f, MaxAlpha);
        }

        /// <summary>The quad's width and depth: the thing's x and z, grown, each at least <see cref="MinSize"/>.</summary>
        public static Vector2 Size(Vector3 thingSize) =>
            new Vector2(Mathf.Max(MinSize, thingSize.x * Grow), Mathf.Max(MinSize, thingSize.z * Grow));
    }
}
