using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>A star's colour from its B-V index: Ballesteros' temperature, Tanner Helland's blackbody fit. Pure.</summary>
    public static class StarLook
    {
        const float DefaultBv = 0.65f;

        public static Color Tint(float bv)
        {
            if (float.IsNaN(bv)) bv = DefaultBv;
            bv = Mathf.Clamp(bv, -0.4f, 2f);
            var kelvin = 4600f * (1f / (0.92f * bv + 1.7f) + 1f / (0.92f * bv + 0.62f));
            var t = kelvin / 100f;
            float r, g, b;
            if (t <= 66f)
            {
                r = 255f;
                g = 99.4708025861f * Mathf.Log(t) - 161.1195681661f;
                b = t <= 19f ? 0f : 138.5177312231f * Mathf.Log(t - 10f) - 305.0447927307f;
            }
            else
            {
                r = 329.698727446f * Mathf.Pow(t - 60f, -0.1332047592f);
                g = 288.1221695283f * Mathf.Pow(t - 60f, -0.0755148492f);
                b = 255f;
            }
            r = Lin(r); g = Lin(g); b = Lin(b);
            var m = Mathf.Max(r, g, b);
            var c = new Color(r / m, g / m, b / m, 1f);
            return Color.Lerp(c, Color.white, 0.5f);
        }

        static float Lin(float v) => Mathf.GammaToLinearSpace(Mathf.Clamp(v, 0f, 255f) / 255f);
    }
}
