using UnityEngine;

namespace LaisseLeLisse
{
    /// <summary>
    /// The stars of the sky (plan 25b): one mesh, a quad a star, drawn by <see cref="StarsPass"/> between HDRP's sky and its clouds.
    /// The dresser gives it the gain and the rotation of the moment; nothing is drawn while the gain is 0. Null-safe: without a
    /// catalogue there is only the planet, without a material nothing.
    /// </summary>
    public class StarDome : MonoBehaviour
    {
        public TextAsset Catalog;
        public Material Material;   // the shared asset; play writes to an instance of its own, so the asset on disk never changes

        /// <summary>The faintest star the mesh holds: the naked eye's limit under a dark sky.</summary>
        public const float FaintestMagnitude = 6.5f;

        // The look, by eye, 2026-11-24, on the night beach lying and sitting and on la greve's dusk. Written to the live material: a
        // material asset keeps the values its shader had the day it was made, so the shader's defaults alone decide nothing.
        /// <summary>Brightness per magnitude, as an exponent on the flux: at 1 only twenty stars show, at 0.45 they are dots of one size.</summary>
        public const float Contrast = 0.55f;
        /// <summary>A faint star's disc, its radius in pixels of a 1080-line screen; how much a bright one's grows; the glare round the few brightest.</summary>
        public const float Pixels = 2.4f, Grow = 1.4f, Halo = 0.5f;
        /// <summary>How deep a star's light wavers, more near the horizon; 0 is a still sky. Not judged in motion by anyone yet.</summary>
        public const float Twinkle = 0.3f;
        /// <summary>The air's optical depth at the zenith, red green blue: stars thin out in the last degrees and are gone on the horizon (the true (0.10, 0.16, 0.28) left the sitting frame's six degrees empty).</summary>
        public static readonly Vector4 AirDepth = new Vector4(0.04f, 0.06f, 0.10f, 0f);

        static readonly int ContrastId = Shader.PropertyToID("_Contrast"), PixelsId = Shader.PropertyToID("_Pixels"), GrowId = Shader.PropertyToID("_Grow"),
            HaloId = Shader.PropertyToID("_Halo"), TwinkleId = Shader.PropertyToID("_Twinkle"), FaintestId = Shader.PropertyToID("_Faintest"), AirDepthId = Shader.PropertyToID("_AirDepth");

        public float Gain { get; private set; }
        public float PlanetGain { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public bool Visible => isActiveAndEnabled && Gain > 0f;

        static readonly int GainId = Shader.PropertyToID("_StarGain"), PlanetId = Shader.PropertyToID("_PlanetGain"), RotationId = Shader.PropertyToID("_StarRotation");

        Mesh mesh; bool meshTried;
        Material live;

        /// <summary>Built on first use (9 000 quads: under a millisecond); <see cref="Warm"/> does it at a moment of one's choosing.</summary>
        public Mesh Mesh
        {
            get
            {
                if (meshTried) return mesh;
                meshTried = true;
                var catalog = StarCatalog.Empty;
                if (Catalog != null)
                {
                    try { catalog = StarCatalog.Parse(Catalog.bytes); }
                    catch (System.FormatException e) { Debug.LogError("The star catalogue cannot be read, the sky has no stars: " + e.Message); }
                }
                mesh = StarMesh.Build(catalog, FaintestMagnitude, SkyFrame.EveningStar);
                mesh.hideFlags = HideFlags.HideAndDontSave;
                return mesh;
            }
        }

        /// <summary>The material the pass draws with: an instance of <see cref="Material"/>, null without one.</summary>
        public Material Live
        {
            get
            {
                if (live == null && Material != null)
                {
                    live = new Material(Material) { name = "Stars (live)", hideFlags = HideFlags.HideAndDontSave };
                    WearLook(live);
                }
                return live;
            }
        }

        /// <summary>Writes the look's constants to a material; true when one of them was not there already.</summary>
        public static bool WearLook(Material m)
        {
            if (m == null) return false;
            bool same = m.GetFloat(ContrastId) == Contrast && m.GetFloat(PixelsId) == Pixels && m.GetFloat(GrowId) == Grow && m.GetFloat(HaloId) == Halo
                && m.GetFloat(TwinkleId) == Twinkle && m.GetFloat(FaintestId) == FaintestMagnitude && m.GetVector(AirDepthId) == AirDepth;
            if (same) return false;
            m.SetFloat(ContrastId, Contrast); m.SetFloat(PixelsId, Pixels); m.SetFloat(GrowId, Grow); m.SetFloat(HaloId, Halo);
            m.SetFloat(TwinkleId, Twinkle); m.SetFloat(FaintestId, FaintestMagnitude); m.SetVector(AirDepthId, AirDepth);
            return true;
        }

        /// <summary>There is something to draw the stars with and more than the evening star to draw: <see cref="Visible"/> alone says neither.</summary>
        public bool HasStars => Material != null && Mesh != null && Mesh.vertexCount > 4;

        public void Warm() { _ = Mesh; _ = Live; }

        /// <summary>The light of a moment: how bright, how the sky stands, whether the evening star is there (0 or 1).</summary>
        public void Set(float gain, Quaternion rotation, float planetGain)
        {
            Gain = float.IsNaN(gain) ? 0f : Mathf.Max(0f, gain);
            PlanetGain = float.IsNaN(planetGain) ? 0f : Mathf.Clamp01(planetGain);
            var m = Live;
            if (m != null) { m.SetFloat(GainId, Gain); m.SetFloat(PlanetId, PlanetGain); }
            Turn(rotation);
        }

        /// <summary>The sky's rotation alone: every frame of a night that turns. What is given is made a rotation (unit length); a zero or NaN one is left out.</summary>
        public void Turn(Quaternion rotation)
        {
            var n = rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w;
            if (float.IsNaN(n) || n < 1e-6f) return;
            if (Mathf.Abs(n - 1f) > 1e-4f) rotation = Quaternion.Normalize(rotation);   // a longer quaternion would scale the matrix and skew every star; a good one is kept bit for bit
            Rotation = rotation;
            var m = Live;
            if (m != null) m.SetMatrix(RotationId, Matrix4x4.Rotate(rotation));
        }

        void OnDestroy()
        {
            if (live != null) { if (Application.isPlaying) Destroy(live); else DestroyImmediate(live); live = null; }
            if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); mesh = null; }
            meshTried = false;
        }
    }
}
