using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// How the tongue's skin is lit (plan 27): the numbers of the look, in one place, written on the material by the builder
    /// AND on the live material when the tongue wakes. An asset keeps the values of the day it was made (plan 25b: the
    /// star dome's material kept the shader's first values), so nothing of the look is left to the asset alone. The maps
    /// (colour, normal, mask) come from <c>TongueSkinBuilder</c>; the mask's alpha is the smoothness, matt on the pile of the
    /// middle, glossy on the edges, the tip and the underside.
    /// </summary>
    public static class TongueLook
    {
        // By eye, 2026-11-24, beside photographs of tongues in daylight (refs/tongue-src).
        public static readonly Color Tint = new Color(1f, 1f, 1f, 1f);   // the map carries the colour
        public const float SmoothnessMin = 0.30f, SmoothnessMax = 0.92f; // the mask's 0..1 spread over this range: a wet film even on the pile
        public const float NormalScale = 0.7f;                           // 1 glittered like wet sandpaper against the low sun of la grève
        public const float Coat = 0.55f;                                  // saliva: a clear film over the skin
        public const float SubsurfaceMask = 1f, Thickness = 0.6f;

        /// <summary>The float and colour properties this writes (a test checks each exists on HDRP/Lit).</summary>
        public static readonly string[] Properties =
        {
            "_BaseColor", "_SmoothnessRemapMin", "_SmoothnessRemapMax", "_NormalScale", "_CoatMask", "_SubsurfaceMask", "_Thickness", "_Metallic",
        };

        public static void Write(Material m)
        {
            if (m == null) return;
            Set(m, "_BaseColor", Tint);
            Set(m, "_SmoothnessRemapMin", SmoothnessMin);
            Set(m, "_SmoothnessRemapMax", SmoothnessMax);
            Set(m, "_NormalScale", NormalScale);
            Set(m, "_CoatMask", Coat);
            Set(m, "_SubsurfaceMask", SubsurfaceMask);
            Set(m, "_Thickness", Thickness);
            Set(m, "_Metallic", 0f);
        }

        static void Set(Material m, string name, float value) { if (m.HasProperty(name)) m.SetFloat(name, value); }
        static void Set(Material m, string name, Color value) { if (m.HasProperty(name)) m.SetColor(name, value); }
    }
}
