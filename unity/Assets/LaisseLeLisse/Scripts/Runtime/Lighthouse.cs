using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>The lamp's rhythm: a faint loom between flashes and a raised cosine to full, once in <see cref="PeriodSeconds"/>.</summary>
    public static class LighthouseLaw
    {
        public const float PeriodSeconds = 5f, FlashSeconds = 0.7f, Loom = 0.05f;

        /// <summary>Loom between flashes; a raised cosine up to 1, FlashSeconds wide, centred on each multiple of the period.</summary>
        public static float Brightness(float seconds)
        {
            var t = Mathf.Repeat(seconds, PeriodSeconds);
            var phase = Mathf.Min(t, PeriodSeconds - t);   // distance to the nearest multiple of the period
            if (phase >= FlashSeconds * 0.5f) return Loom;
            return Loom + (1f - Loom) * 0.5f * (1f + Mathf.Cos(2f * Mathf.PI * phase / FlashSeconds));
        }
    }

    /// <summary>
    /// The lighthouse lamp: a quad (HDRP/Unlit, additive) whose emissive is written through a property block. It has no Update:
    /// the <see cref="BeachDresser"/> sets <see cref="Lit01"/> and ticks it, so edit-mode tests drive it.
    /// </summary>
    public sealed class Lighthouse : MonoBehaviour
    {
        public Renderer Lamp;
        public float Lit01;
        public float PeakNits = 500f;
        public Color Colour = new Color(1f, 0.93f, 0.78f);

        static readonly int EmissiveColor = Shader.PropertyToID("_EmissiveColor");
        MaterialPropertyBlock block;

        void Awake() => Ensure();

        public void Ensure()
        {
            if (block == null) block = new MaterialPropertyBlock();
        }

        public void Tick(float seconds)
        {
            if (Lamp == null) return;
            Ensure();
            var lit = Lit01 * LighthouseLaw.Brightness(seconds);
            Lamp.enabled = Lit01 > 0f;
            var c = Colour * (PeakNits * lit);
            c.a = 1f;
            Lamp.GetPropertyBlock(block);
            block.SetColor(EmissiveColor, c);
            Lamp.SetPropertyBlock(block);
        }
    }
}
