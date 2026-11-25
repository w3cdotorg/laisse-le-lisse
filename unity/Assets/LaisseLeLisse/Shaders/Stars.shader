// The stars, one small disc of light each (plan 25b). Drawn by StarsPass between HDRP's sky and its cloud layer.
// A vertex carries its star's direction in the equatorial frame (x to the vernal equinox, y to the north pole), its corner of the quad,
// its magnitude and its tint: the rotation of the moment, the size on screen and the air's dimming are worked out here, so one mesh
// serves every sky and nothing is rebuilt when the sky turns.
Shader "LaisseLeLisse/Stars"
{
    Properties
    {
        _StarGain("Gain (nits of a magnitude 0 star's centre)", Float) = 1
        _PlanetGain("Planet gain", Float) = 0
        _Faintest("Faintest magnitude drawn", Float) = 6.5
        _Contrast("Brightness per magnitude (exponent on flux)", Float) = 0.55
        _Pixels("Disc radius of a faint star, pixels of a 1080-line screen", Float) = 2.4
        _Grow("How much a bright star's disc grows", Float) = 1.4
        _Halo("Glare round a bright star (0: none)", Float) = 0.5
        _Twinkle("Twinkle depth (0: none)", Float) = 0.3
        _AirDepth("The air's optical depth at the zenith (rgb)", Vector) = (0.04, 0.06, 0.10, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Stars"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            float4x4 _StarRotation;
            float _StarGain, _PlanetGain, _Faintest, _Contrast, _Pixels, _Grow, _Halo, _Twinkle;
            float4 _AirDepth;

            struct Attributes
            {
                float3 positionOS : POSITION;   // the star's direction, equatorial
                float4 color : COLOR;           // its tint
                float2 corner : TEXCOORD0;      // -1..1
                float2 star : TEXCOORD1;        // x: magnitude, y: 1 for the planet
                float2 phase : TEXCOORD2;       // x: 0..1, its own
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 core : TEXCOORD0;        // the corner in units of the disc's own radius
                float3 radiance : TEXCOORD1;
                float2 glare : TEXCOORD2;       // x: the glare's weight, y: 1 / (its radius in disc radii, squared)
            };

            // Kasten and Young's air mass (1989), from the sine of the altitude.
            float AirMass(float sinAltitude)
            {
                float h = degrees(asin(saturate(sinAltitude)));
                return 1.0 / (saturate(sinAltitude) + 0.50572 * pow(h + 6.07995, -1.6364));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 dir = normalize(mul((float3x3)_StarRotation, v.positionOS));
                float magnitude = v.star.x;
                float planet = v.star.y;
                float flux = pow(10.0, -0.4 * magnitude);
                float shown = planet > 0.5 ? _PlanetGain : saturate((_Faintest - magnitude) * 2.0);   // the last half magnitude fades in
                float mass = AirMass(dir.y);
                float3 air = exp(-_AirDepth.rgb * (mass - 1.0));
                // The twinkle: two slow sines of the star's own (by eye on stills and numbers, 2026-11-24; nobody has judged it in motion),
                // a quarter of its depth at the zenith and all of it under 5 degrees. The time is wrapped: after a night left running,
                // a sine of a hundred thousand radians is no longer a sine (one frame's jump an hour is the price).
                float t = fmod(_Time.y, 3600.0);
                float p = v.phase.x;
                float shimmer = sin(t * (5.0 + 4.0 * p) + 61.0 * p) * sin(t * (2.3 + 3.0 * p) + 17.0 * p);
                float twinkle = 1.0 + _Twinkle * saturate(0.25 + 0.06 * mass) * shimmer;

                float grown = 1.0 + _Grow * pow(flux, 0.33);
                float radius = max(_Pixels * _ScreenSize.y / 1080.0, 2.0) * grown;   // pixels of what is rendered; never under 2: a smaller disc flickers under TAA
                float glare = saturate(_Halo * pow(flux, 0.5));                      // every star has some, and only the brightest enough to see: 0.5 at magnitude 0, 0.03 at 6
                float reach = 1.0 + 4.0 * glare;                                     // the quad, in disc radii: up to five (by eye, 2026-11-24, as the 0.12 below)
                o.radiance = v.color.rgb * air * (_StarGain * pow(flux, _Contrast) * shown * twinkle);

                float4 cs = mul(UNITY_MATRIX_VP, float4(dir * 100.0, 1.0));   // camera-relative: the eye is the origin
                cs.xy += v.corner * radius * reach * 2.0 * _ScreenSize.zw * cs.w;
                cs.z = UNITY_RAW_FAR_CLIP_VALUE * cs.w;                        // on the far plane: behind everything but the sky
                if (dir.y <= 0.0 || shown <= 0.0) cs = float4(0.0, 0.0, 0.0, 0.0);   // under the horizon, or too faint: no triangle
                o.positionCS = cs;
                o.core = v.corner * reach;
                o.glare = float2(0.12 * glare, 1.0 / (reach * reach));
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float r2 = dot(i.core, i.core);
                // The disc, and a wide faint glare that reaches zero at the middle of the quad's edges. The disc itself is cut there at
                // exp(-4.5 reach^2): a hundredth of its centre at most (a star with no glare at all), far less for any star one notices.
                float disc = exp(-4.5 * r2) + i.glare.x * (exp(-4.5 * r2 * i.glare.y) - 0.0111);
                clip(disc);
                return float4(i.radiance * disc * GetCurrentExposureMultiplier(), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
