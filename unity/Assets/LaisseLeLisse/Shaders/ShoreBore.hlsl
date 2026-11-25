#ifndef LAISSE_SHORE_BORE_H
#define LAISSE_SHORE_BORE_H

// HDRP's decal helpers (EvaluateBoxAmplitude, EvaluateBowWaveAmplitude, the shore-wave shapes) are reused as is; this
// file adds a shore wave whose water stays up behind its crest (plan 8b, 2026-11-06).
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/Water/Shaders/WaterDecalUtilities.hlsl"

// HDRP's shore wave is one narrow bell (about a metre) every skippedWaves bells, flat water in between: running up the
// beach it was a lens of water cut off from the sea by bare sand, the basins seen there. A bore keeps the steep
// front of HDRP's breaking lobe, then the water stays raised behind it and drains toward the next active crest.
#define LAISSE_BORE_FRONT 0.2       // bell fraction over which the front rises (HDRP's breaking lobe: 0.2)
#define LAISSE_BORE_EXPONENT 1.5    // how the water drains behind the front (1 = linear)
// Bells behind the front over which the water drains back to the still level. Down to the next crest (6 bells) the
// sea stayed up between waves and the backwash was lost (2026-11-06: less of a surf feel was wanted); a run-up
// reaches about 2.3 m above the still line, so 2.5 bells (~2.7 m) keep it joined to the sea and the surf comes and goes.
#define LAISSE_BORE_DRAIN 2.5

void EvaluateShoreBoreDecal_float(float2 uv, float waveLength, uint skippedWaves, float2 waveBlend,
    float waveOffset, float2 breakingRange, float2 deepFoamRange, out float amplitude, out float2 foam)
{
    float t = ((uv.x * 2 - 1) - waveOffset) / waveLength;
    float n = max(1.0, (float)skippedWaves);

    // Bell k spans t in [k, k + 1) and its front is at t -> k + 1 (the landward end). The active bells are the multiples
    // of n; D is the distance behind the front of the nearest active bell ahead, in bells: (0, n].
    float k = floor(t);
    float kActive = ceil(k / n) * n;
    float activation = kActive == k ? 1.0 : 0.0;
    float D = kActive + 1.0 - t;

    WaveData waveData = EvaluateWaveData(t);
    float attenuation = EvaluateWaveBlendAttenuation(waveBlend, breakingRange, uv);
    float noise2D = DeformerNoise2D(uv * 0.25);

    // Out at sea, HDRP's round lobe, on the active bells only; nearer the shore, the bore.
    float firstShape = ShoreWaveFirstShape(waveData) * activation;
    float bore = D < LAISSE_BORE_FRONT
        ? (D / LAISSE_BORE_FRONT) * (D / LAISSE_BORE_FRONT)
        : pow(saturate(1.0 - (D - LAISSE_BORE_FRONT) / max(min(n, LAISSE_BORE_DRAIN) - LAISSE_BORE_FRONT, 0.001)), LAISSE_BORE_EXPONENT);

    amplitude = (0.8 + 0.2 * noise2D) * 0.5;
    amplitude *= ShoreWaveBlendShapes(firstShape, bore, breakingRange, uv.x);
    amplitude *= attenuation;

    // Foam as HDRP draws it, on the crest of the active bells.
    float surfacefoamWaveLocation = saturate((waveData.position - 0.1) / 0.1) * (1.0 - saturate((waveData.position - 0.5) / 0.02));
    float deepFoamWaveLocation = saturate((waveData.position - 0.1) / 0.1) * (1.0 - saturate((waveData.position - 0.3) / 0.1));
    float deepfoamAmount = EvaluateDeepFoamAmount(deepFoamRange, uv.x);
    float surfaceFoamAmount = EvaluateSurfaceFoamAmount(waveBlend, breakingRange, uv);
    float perlinNoise = 0.2 + noise2D;
    foam.x = surfaceFoamAmount * surfacefoamWaveLocation * 4;
    foam.y = deepfoamAmount * deepFoamWaveLocation * 2;
    foam *= perlinNoise * activation * attenuation;
}

#endif // LAISSE_SHORE_BORE_H
