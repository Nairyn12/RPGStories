Shader "TestIsland/WaterInteractionOverlay"
{
    Properties
    {
        _WaveColor ("Wave Crest Color", Color) = (0.62, 0.80, 0.92, 1)
        _FoamColor ("Foam Color", Color) = (0.92, 0.97, 1.0, 1)
        _DarkColor ("Wave Trough Color", Color) = (0.03, 0.09, 0.13, 1)
        _WaveIntensity ("Wave Intensity", Range(0, 2)) = 0.65
        _FoamIntensity ("Foam Intensity", Range(0, 2)) = 1.0
        _RainIntensityMul ("Rain Ripples Intensity", Range(0, 2)) = 1.0
        _TroughIntensity ("Trough Intensity", Range(0, 1)) = 0.45
        _RainCellScale ("Rain Cell Scale", Range(0.4, 2.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+5"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "WaterInteraction"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_RIPPLES 40
            #define MAX_FOAM 16

            CBUFFER_START(UnityPerMaterial)
                float4 _WaveColor;
                float4 _FoamColor;
                float4 _DarkColor;
                float _WaveIntensity;
                float _FoamIntensity;
                float _RainIntensityMul;
                float _TroughIntensity;
                float _RainCellScale;
            CBUFFER_END

            // Per-water-body arrays, pushed through MaterialPropertyBlock.
            float4 _RipplePos[MAX_RIPPLES];     // xy = world xz, z = current radius, w = fade 0..1
            float4 _RippleParams[MAX_RIPPLES];  // x = width, y = amplitude, z = foam strength, w = seed
            float _RippleCount;
            float4 _FoamData[MAX_FOAM];         // xy = world xz, z = radius, w = strength
            float _FoamCount;

            // Globals pushed by TestIslandWaterInteraction.
            float4 _TI_WaterLight;
            float _TI_WaterRain;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                output.worldPos = worldPos;
                output.positionCS = TransformWorldToHClip(worldPos);
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float n = Hash21(p);
                return float2(n, Hash21(p + n * 17.17));
            }

            // Procedural rain drops expanding into rings on the water surface.
            float4 EvaluateRainRings(float2 p, float rain)
            {
                rain = saturate(rain);
                if (rain <= 0.015)
                    return float4(0, 0, 0, 0);

                float crest = 0;
                float trough = 0;

                for (int layer = 0; layer < 2; layer++)
                {
                    float cellSize = (layer == 0 ? 0.95 : 1.55) * max(0.35, _RainCellScale);
                    float2 offset = layer == 0 ? float2(0.37, 0.19) : float2(2.71, 4.13);
                    float2 uv = p / cellSize + offset;
                    float2 id = floor(uv);
                    float2 f = frac(uv) - 0.5;

                    float h = Hash21(id + layer * 13.7);
                    float h2 = Hash21(id * 1.37 + 5.1 + layer * 9.3);
                    float2 jitter = (Hash22(id + layer * 3.7) - 0.5) * 0.46;

                    float2 rel = f - jitter;
                    float d = length(rel);

                    float period = lerp(1.9, 0.95, rain);
                    float phase = frac(_Time.y / period + h * 7.0);
                    float active = step(h2, lerp(0.10, 0.92, rain));

                    float maxR = lerp(0.24, 0.45, h);
                    float r = maxR * phase;
                    float width = lerp(0.030, 0.070, phase);

                    float xCrest = (d - r) / width;
                    float ringCrest = exp(-xCrest * xCrest);
                    float xTrough = (d - r + 0.14) / width;
                    float ringTrough = exp(-xTrough * xTrough);

                    float fade = active * (1.0 - phase) * (1.0 - phase) * smoothstep(0.0, 0.06, phase);
                    float layerWeight = layer == 0 ? 0.62 : 0.44;
                    crest += ringCrest * fade * layerWeight * rain;
                    trough += ringTrough * fade * layerWeight * 0.75 * rain;
                }

                // A soft speckled foam shimmer in really heavy rain.
                float foam = saturate((crest - 0.55) * 0.6) * rain;
                return float4(crest, foam, trough, 0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.worldPos.xz;

                float crest = 0;
                float trough = 0;
                float foam = 0;

                int rippleCount = (int)clamp(_RippleCount, 0, MAX_RIPPLES);
                for (int k = 0; k < MAX_RIPPLES; k++)
                {
                    if (k >= rippleCount)
                        break;

                    float4 rp = _RipplePos[k];
                    float4 pr = _RippleParams[k];

                    float2 rel = p - rp.xy;
                    float d = length(rel);
                    float width = max(pr.x, 0.015);
                    float radius = rp.z;
                    float fade = saturate(rp.w);

                    if (abs(d - radius) > width * 4.5)
                        continue;

                    float xCrest = (d - radius) / width;
                    float ringCrest = exp(-xCrest * xCrest);

                    float xTrough = (d - radius + width * 1.75) / width;
                    float ringTrough = exp(-xTrough * xTrough);

                    crest += ringCrest * fade * pr.y;
                    trough += ringTrough * fade * pr.y;
                    foam += ringCrest * ringCrest * fade * pr.z * saturate(pr.y);
                }

                int foamCount = (int)clamp(_FoamCount, 0, MAX_FOAM);
                for (int f = 0; f < MAX_FOAM; f++)
                {
                    if (f >= foamCount)
                        break;

                    float4 fd = _FoamData[f];
                    float2 rel = p - fd.xy;
                    float d = length(rel);
                    float radius = max(fd.z, 0.05);
                    float maxReach = radius + 0.45;

                    if (d > maxReach)
                        continue;

                    float ang = atan2(rel.y, rel.x);
                    float wobble = 0.032 * sin(ang * 5.0 + _Time.y * 1.8 + fd.x * 1.3)
                                 + 0.020 * sin(ang * 11.0 - _Time.y * 2.3 + fd.z * 9.0);
                    float contourRadius = radius + wobble;
                    float band = abs(d - contourRadius);

                    float edge = smoothstep(0.075, 0.0, band);
                    float mottled = 0.62 + 0.38 * sin(ang * 17.0 + _Time.y * 3.1 + fd.x * 7.0);
                    foam += edge * fd.w * mottled;

                    // Soft churned foam right around the wading body.
                    float inner = smoothstep(radius * 1.12, radius * 0.55, d)
                                * smoothstep(radius * 0.18, radius * 0.58, d);
                    foam += inner * fd.w * 0.24;
                }

                float4 rain = EvaluateRainRings(p, _TI_WaterRain) * _RainIntensityMul;
                crest += rain.x;
                trough += rain.z;
                foam += rain.y;

                crest = saturate(crest);
                trough = saturate(trough);
                foam = saturate(foam);

                // Use the island atmosphere (ambient + sun/moon + lightning light).
                float3 lighting = max(_TI_WaterLight.rgb, float3(0.11, 0.13, 0.17));
                float3 waveCol = _WaveColor.rgb * lighting;
                float3 foamCol = _FoamColor.rgb * lighting;
                float3 darkCol = _DarkColor.rgb * lighting;

                float waveWeight = crest * _WaveIntensity;
                float foamWeight = foam * _FoamIntensity;
                float darkWeight = trough * _TroughIntensity;

                float total = waveWeight + foamWeight + darkWeight;
                if (total <= 0.0005)
                    discard;

                float3 color = (waveCol * waveWeight + foamCol * foamWeight + darkCol * darkWeight) / max(total, 0.0001);
                float alpha = saturate(total);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
