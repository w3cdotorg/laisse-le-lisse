using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace LaisseLeLisse
{
    /// <summary>
    /// The water over the swash band (the wet mask every other frame, the sheet every frame): the sea level (<see cref="SeaSurge"/> moves the whole surface) plus
    /// the base swell sampled on the CPU. It marks the wet sand (<see cref="ShoreWetness"/>, uploaded as the sand material's
    /// layer mask) and feeds the swash sheet (<see cref="ShoreFilmView"/>). Until plan 8c the shore-wave decal ran up the
    /// sand and was read back from HDRP's deformation buffer; its waves now die out at the still line, so the readback
    /// only returned zeros over the band and was dropped (review of plan 8c).
    /// </summary>
    public sealed class ShoreWetnessUpdater : MonoBehaviour
    {
        public WaterSurface Water;
        public Renderer Sand;
        public int Size = 256;
        public float SandSize = 30f;
        public float SandCentreZ = SandRelief.WaterlineZ;
        /// <summary>The scanned z band: from where the flat reach ends (the relief ramps in at 1.5) to well under the still water.</summary>
        public float BandMinZ = 1.4f, BandMaxZ = 11f;
        /// <summary>
        /// Metres above the water that still count as wet, for the sand and the sheet alike. It stood for the swash the
        /// deformation buffer did not carry (7-9 cm, plan 6b); since the whole sea surges the water itself reaches there,
        /// and a wide fixed band read as a basin.
        /// </summary>
        public float Allowance = SurgeAllowance;
        public const float SurgeAllowance = 0.005f;
        /// <summary>The wet-sand mask is slow by nature: marked and uploaded every Nth frame.</summary>
        public int EveryNthFrame = 2;
        /// <summary>The swash sheet is refreshed whole every Nth frame: 1, each column moves with the frame (plan 17b; at 2 columns and frames both halved, the foam stuttered at 15 Hz).</summary>
        public int FilmEveryNthFrame = 1;
        public float DrySeconds = 50f;
        /// <summary>The swash sheet (plan 8).</summary>
        public ShoreFilmView Film;

        public ShoreWetness Wetness { get; private set; }

        static readonly int LayerMaskMap = Shader.PropertyToID("_LayerMaskMap");
        Texture2D mask;
        Renderer sandOwned;   // the renderer whose runtime material this component holds
        byte[] bytes;
        int frame;
        float seaLevel;
        System.Func<float, float, float> waterAt;
        // The base swell (flattened near the shore by the water mask, plan 8c), on a coarse grid of CPU queries, one row per
        // frame: a full grid at once took 2.2 ms (2026-11-06).
        CoarseHeightGrid swell;
        int swellRow;
        bool swellOff;
        WaterSearchParameters search;

        void Awake()
        {
            Wetness = new ShoreWetness(Size, DrySeconds, SandSize, SandCentreZ);
            Wetness.SetSandHeights(SandRelief.Height);
            swell = new CoarseHeightGrid(-SandSize * 0.5f, SandSize * 0.5f, BandMinZ, BandMaxZ, 31, 20);
            if (Water != null) Water.scriptInteractions = true;   // the CPU simulation the queries read
            waterAt = (x, z) => seaLevel + swell.Sample(x, z);
            bytes = new byte[Size * Size];
            mask = new Texture2D(Size, Size, TextureFormat.R8, false, true) { name = "ShoreWetMask", wrapMode = TextureWrapMode.Clamp };
            mask.SetPixelData(bytes, 0);
            mask.Apply(false, false);
            if (Sand != null)
            {
                sandOwned = Sand;
                RuntimeMaterial.Acquire(sandOwned);   // the one runtime instance, also the dresser's SandMaterial, whichever wakes first
                sandOwned.sharedMaterial.SetTexture(LayerMaskMap, mask);
            }
        }

        void OnDestroy()
        {
            if (!ReferenceEquals(sandOwned, null)) RuntimeMaterial.Release(sandOwned);   // not != null: the renderer may be destroyed already (plan 13)
            if (mask == null) return;
            if (Application.isPlaying) Destroy(mask); else DestroyImmediate(mask);
        }

        void Update()
        {
            if (Water == null) return;
            if (!swellOff) { SampleSwellRow(swellRow); swellRow = (swellRow + 1) % swell.CountZ; }
            frame++;
            seaLevel = Water.transform.position.y;
            float now = Time.time;
            if (Due(frame, EveryNthFrame))
            {
                Wetness.MarkUnderWater(waterAt, BandMinZ, BandMaxZ, Allowance, now);
                Wetness.WriteR8(now, bytes);
                mask.SetPixelData(bytes, 0);
                mask.Apply(false, false);
            }
            if (Film != null && Due(frame, FilmEveryNthFrame)) Film.Refresh(waterAt, Allowance, now);
        }

        /// <summary>True when <paramref name="frame"/> is one of every <paramref name="every"/>; a count of 1 or less is every frame.</summary>
        internal static bool Due(int frame, int every) => every <= 1 || frame % every == 0;

        /// <summary>Stops sampling the swell and HDRP's CPU simulation (fps diagnostics): the water is then the sea level alone.</summary>
        public void DisableSwell()
        {
            for (int j = 0; j < swell.CountZ; j++) for (int i = 0; i < swell.CountX; i++) swell.Set(i, j, 0f);
            swellOff = true;
            if (Water != null) Water.scriptInteractions = false;
        }

        void SampleSwellRow(int j)
        {
            search.error = 0.01f; search.maxIterations = 8;
            for (int i = 0; i < swell.CountX; i++)
            {
                var p = new Vector3(swell.NodeX(i), 0f, swell.NodeZ(j));
                search.startPositionWS = p; search.targetPositionWS = p;
                swell.Set(i, j, Water.ProjectPointOnWaterSurface(search, out var r) ? r.projectedPositionWS.y - Water.transform.position.y : 0f);
            }
        }
    }
}
