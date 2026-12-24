Shader "TestIsland/WaterInteractionOverlay"
{
    Properties
    {
        _WaveColor ("Wave Highlight Color", Color) = (0.68, 0.80, 0.88, 1)
        _FoamColor ("Foam Color", Color) = (0.86, 0.92, 0.96, 1)
        _DarkColor ("Wave Shadow Color", Color) = (0.04, 0.08, 0.10, 1)
        _WaveIntensity ("Wave Intensity", Range(0, 1.5)) = 0.5
        _FoamIntensity ("Foam Intensity", Range(0, 1.5)) = 0.7
        _RainIntensityMul ("Rain Ripples Intensity", Range(0, 1.5)) = 0.85
        _TroughIntensity ("Wave Shadow Intensity", Range(0, 1)) = 0.32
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

        Blend One OneMinusSrcAlpha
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
            float4 _RippleDir[MAX_RIPPLES];     // xy = movement direction, z = trailing arc bias
            float _RippleCount;
            float4 _FoamData[MAX_FOAM];         // xy = world xz, z = radius, w = strength
            float _FoamCount;

            // Globals pushed by TestIslandWaterInteraction.
            float4 _TI_WaterLight;
            float4 _TI_WaterLightDir;           // xy = horizontal direction toward the sun/moon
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

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    sum += ValueNoise(p) * amp;
                    p = p * 2.03 + float2(17.1, 9.2);
                    amp *= 0.5;
                }
                return saturate(sum / 0.875);
            }

            // Procedural rain drops: small, short-lived capillary rings, mostly read as
            // a thin highlight facing the light plus a faint shadow, broken by noise.
            float4 EvaluateRainRings(float2 p, float rain, float2 lightDir)
            {
                rain = saturate(rain);
                if (rain <= 0.01)
                    return float4(0, 0, 0, 0);

                float crest = 0.0;
                float trough = 0.0;

                for (int layer = 0; layer < 2; layer++)
                {
                    float cellSize = (layer == 0 ? 0.72 : 1.18) * max(0.35, _RainCellScale);
                    float2 offset = layer == 0 ? float2(0.37, 0.19) : float2(2.71, 4.13);
                    float2 uv = p / cellSize + offset;
                    float2 id = floor(uv);
                    float2 f = frac(uv) - 0.5;

                    float h = Hash21(id + layer * 13.7);
                    float h2 = Hash21(id * 1.37 + 5.1 + layer * 9.3);
                    float2 jitter = (Hash22(id + layer * 3.7) - 0.5) * 0.52;

                    float2 rel = f - jitter;
                    float d = length(rel);
                    float2 dir = rel / max(d, 0.0001);

                    float active = step(h2, lerp(0.06, 0.82, rain));
                    float period = lerp(2.4, 1.15, rain);
                    float phase = frac(_Time.y / period + h * 9.0);
                    float maxR = lerp(0.16, 0.36, h);
                    float r = maxR * phase;
                    float width = lerp(0.016, 0.036, phase);

                    float band = d - r;
                    float crestRing = exp(-(band / width) * (band / width));
                    float innerRing = exp(-((band + width * 2.4) / (width * 1.25)) *
                                           ((band + width * 2.4) / (width * 1.25))) * 0.32;
                    float troughRing = exp(-((band - width * 1.6) / (width * 1.6)) *
                                           ((band - width * 1.6) / (width * 1.6)));

                    float fade = active * (1.0 - phase) * (1.0 - phase) * smoothstep(0.0, 0.07, phase);
                    float facing = 0.62 + 0.38 * dot(dir, lightDir);
                    float layerWeight = layer == 0 ? 0.86 : 0.56;

                    crest += (crestRing + innerRing) * facing * fade * layerWeight * rain;
                    trough += troughRing * fade * layerWeight * 0.42 * rain;
                }

                float foam = saturate((crest - 0.52) * 0.32) * rain;
                return float4(crest, foam, trough, 0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.worldPos.xz;
                float2 lightDir = _TI_WaterLightDir.xy;
                float lightLen = length(lightDir);
                lightDir = lightLen > 0.0001 ? lightDir / lightLen : float2(0.35, 0.94);

                float crest = 0.0;
                float trough = 0.0;
                float foam = 0.0;

                int rippleCount = (int)clamp(_RippleCount, 0, MAX_RIPPLES);
                for (int k = 0; k < MAX_RIPPLES; k++)
                {
                    if (k >= rippleCount)
                        break;

                    float4 rp = _RipplePos[k];
                    float4 pr = _RippleParams[k];
                    float4 rd = _RippleDir[k];

                    float2 rel = p - rp.xy;
                    float dist = length(rel);
                    float width = max(pr.x, 0.012);
                    float radius = rp.z;
                    float fade = saturate(rp.w);
                    float seed = pr.w;

                    if (abs(dist - radius) > width * 7.0)
                        continue;

                    float2 dir = rel / max(dist, 0.0001);
                    float ang = atan2(rel.y, rel.x);

                    // Warp the ring radius with smooth noise over the angle so that the
                    // wave never reads as a mathematically perfect circle.
                    float wob = (ValueNoise(float2(ang * 1.3 + seed, radius * 0.7)) - 0.5) * width * 2.6
                              + (ValueNoise(float2(ang * 3.1 - seed * 1.7, radius * 1.9)) - 0.5) * width * 1.3;
                    float band = dist - (radius + wob);

                    float crestRing = exp(-(band / width) * (band / width));
                    float secondary = exp(-((band + width * 2.1) / (width * 1.25)) *
                                          ((band + width * 2.1) / (width * 1.25))) * 0.38;
                    float shadowRing = exp(-((band - width * 1.5) / (width * 1.6)) *
                                           ((band - width * 1.5) / (width * 1.6)));

                    // Break the crest into drifting segments so it blends into the surface.
                    float breakup = Fbm(p * 2.4 + float2(seed * 3.1, radius * 0.9)
                                              + float2(_Time.y * 0.35, -_Time.y * 0.22));
                    float mask = smoothstep(0.22, 0.78, breakup);
                    float ring = (crestRing + secondary) * lerp(0.22, 1.0, mask);
                    float facing = 0.68 + 0.32 * dot(dir, lightDir);

                    // Wake arcs trail behind a moving body instead of closing into full circles.
                    float rear = dot(dir, -rd.xy);
                    float dirMask = lerp(1.0, smoothstep(-0.30, 0.50, rear), rd.z);

                    crest += ring * facing * dirMask * fade * pr.y;
                    trough += shadowRing * lerp(0.55, 1.0, mask) * dirMask * fade * pr.y;

                    // Sparse foam flecks only on the strongest crest fragments.
                    float fleck = smoothstep(0.64, 0.92, breakup) * crestRing;
                    foam += fleck * dirMask * fade * pr.z * saturate(pr.y);
                }

                int foamCount = (int)clamp(_FoamCount, 0, MAX_FOAM);
                for (int f = 0; f < MAX_FOAM; f++)
                {
                    if (f >= foamCount)
                        break;

                    float4 fd = _FoamData[f];
                    float2 rel = p - fd.xy;
                    float dist = length(rel);
                    float radius = max(fd.z, 0.05);
                    if (dist > radius * 1.65 || dist < radius * 0.12)
                        continue;

                    float ang = atan2(rel.y, rel.x);
                    float seed = fd.x * 0.73 + fd.z * 3.17;

                    // Irregular, broken foam contour hugging the wading body.
                    float radiusNoise = Fbm(float2(ang * 1.1 + seed, _Time.y * 0.22 + fd.z)) - 0.5;
                    float contourRadius = radius * (1.0 + radiusNoise * 0.26);

                    float thickness = 0.016 + 0.028 * Fbm(float2(ang * 2.3 + seed * 1.9, _Time.y * 0.3));
                    float edge = smoothstep(thickness, thickness * 0.1, abs(dist - contourRadius));

                    float arcNoise = Fbm(float2(ang * 1.7 + seed * 2.3, _Time.y * 0.35 + fd.z * 5.0));
                    float arcs = smoothstep(0.44, 0.74, arcNoise);

                    float grain = Fbm(p * (4.2 / max(0.35, radius))
                                       + float2(_Time.y * 0.5 + seed, fd.z));
                    grain = saturate(grain * 1.9 - 0.55);

                    foam += edge * arcs * grain * fd.w * 0.95;

                    // Thin aerated band right around the body, also patchy.
                    float innerBand = (1.0 - smoothstep(radius * 0.72, radius * 0.98, dist))
                                    * smoothstep(radius * 0.34, radius * 0.64, dist);
                    float innerNoise = saturate(Fbm(p * 5.0 + float2(seed * 1.7 + _Time.y * 0.4, fd.z * 2.0))
                                                * 2.0 - 0.62);
                    foam += innerBand * innerNoise * fd.w * 0.55;
                }

                float4 rain = EvaluateRainRings(p, _TI_WaterRain, lightDir) * _RainIntensityMul;
                crest += rain.x;
                trough += rain.z;
                foam += rain.y;

                crest = saturate(crest);
                trough = saturate(trough);
                foam = saturate(foam);

                // Use the island atmosphere (ambient + sun/moon + lightning light), with a
                // modest sky-reflection floor so glints stay readable in overcast storms.
                float3 lighting = max(_TI_WaterLight.rgb, float3(0.24, 0.27, 0.31));
                float3 waveCol = _WaveColor.rgb * lighting;
                float3 foamCol = _FoamColor.rgb * lighting;
                float3 darkCol = _DarkColor.rgb * lighting;

                // Premultiplied, low-opacity weights keep the underlying water texture visible.
                float waveWeight = crest * _WaveIntensity * 0.95;
                float foamWeight = foam * _FoamIntensity * 1.10;
                float darkWeight = trough * _TroughIntensity * 0.50;

                float alpha = saturate(waveWeight + foamWeight + darkWeight);
                if (alpha <= 0.002)
                    discard;

                float3 rgb = waveCol * waveWeight + foamCol * foamWeight + darkCol * darkWeight;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
