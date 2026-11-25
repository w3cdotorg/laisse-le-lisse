using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// What is up there in the light of a moment (plan 25): the four opacities of HDRP's cloud map, the look of the layer and its
    /// wind. Pure data, written to the volume's CloudLayer by <see cref="BeachDresser.ApplyLight"/>. Note that a default struct is
    /// not <see cref="None"/> (its tint is black): build states from <see cref="None"/>.
    /// </summary>
    public struct CloudState
    {
        /// <summary>
        /// The map's R, G, B and A opacities, 0..1: cumulus, stratus, cirrus, a veil. They are a mix, not four independent layers: HDRP weights
        /// each channel by <c>opacity / max(sum of the four, 1)</c>, so cumulus 1 with cirrus 0.6 is 0.625 and 0.375 of the sky's cover, not full
        /// cumulus plus cirrus on top.
        /// </summary>
        public float Cumulus, Stratus, Cirrus, Veil;
        /// <summary>
        /// CloudLayer.layerA.tint and .exposure (EV). Both scale the sunlit part of a cloud only: its ambient part is neither tinted nor scaled.
        /// </summary>
        public Color Tint; public float Ev;
        /// <summary>
        /// The layer's scroll: km/h, and the direction the clouds drift TOWARD. HDRP's cloud layer scrolls so that they move along (cos θ, sin θ)
        /// in (x, z), θ in degrees from world +X toward +Z. The eye looks along +z: 90 drifts the clouds away over the sea, 270 toward the land
        /// behind, 0 to the right.
        /// </summary>
        public float WindKmh, WindTowardDeg;
        /// <summary>HDRP's ray-marched lighting by the sun. Off, a cloud is its opacity with no sun shading.</summary>
        public bool Lit;

        /// <summary>True when any opacity is above 0.</summary>
        public readonly bool Any => Cumulus > 0f || Stratus > 0f || Cirrus > 0f || Veil > 0f;

        /// <summary>No cloud: zeros, a white tint, lit.</summary>
        public static CloudState None => new CloudState { Tint = Color.white, Lit = true };

        /// <summary>
        /// Blends two states; t is clamped. Lit stays a's until t reaches 1. When exactly one side has no cloud, the look of the other
        /// (tint, Ev, wind, Lit) is kept from the first instant and only the opacities blend: the clouds fade in or out, they do not
        /// turn from white to their tint on the way.
        /// </summary>
        public static CloudState Lerp(in CloudState a, in CloudState b, float t)
        {
            t = Mathf.Clamp01(t);
            CloudState look;
            if (a.Any && !b.Any) look = a;
            else if (!a.Any && b.Any) look = b;
            else
            {
                look = new CloudState
                {
                    Tint = Color.Lerp(a.Tint, b.Tint, t), Ev = Mathf.Lerp(a.Ev, b.Ev, t),
                    WindKmh = Mathf.Lerp(a.WindKmh, b.WindKmh, t),
                    WindTowardDeg = Mathf.Repeat(Mathf.LerpAngle(a.WindTowardDeg, b.WindTowardDeg, t), 360f),
                    Lit = t >= 1f ? b.Lit : a.Lit,
                };
            }
            return new CloudState
            {
                Cumulus = Mathf.Lerp(a.Cumulus, b.Cumulus, t), Stratus = Mathf.Lerp(a.Stratus, b.Stratus, t),
                Cirrus = Mathf.Lerp(a.Cirrus, b.Cirrus, t), Veil = Mathf.Lerp(a.Veil, b.Veil, t),
                Tint = look.Tint, Ev = look.Ev, WindKmh = look.WindKmh, WindTowardDeg = look.WindTowardDeg, Lit = look.Lit,
            };
        }
    }
}
