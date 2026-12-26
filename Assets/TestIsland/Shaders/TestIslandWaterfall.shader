Shader "TestIsland/Waterfall"
{
    Properties
    {
        _Color ("Water Color", Color) = (0.66, 0.82, 0.90, 0.82)
        _FoamColor ("Foam Color", Color) = (0.96, 0.99, 1.0, 1)
        _FloatSpeed ("Flow Speed", Float) = 1.25
        _FoamAmount ("Foam Amount", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+2"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "Waterfall"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _FoamColor;
                float _FloatSpeed;
                float _FoamAmount;
            CBUFFER_END

            float4 _TI_WaterLight;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 wp = TransformObjectToWorld(input.positionOS.xyz);
                output.worldPos = wp;
                output.positionCS = TransformWorldToHClip(wp);
                output.uv = input.uv;
                return output;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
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
                    p = p * 2.05 + float2(11.3, 7.7);
                    amp *= 0.5;
                }
                return saturate(sum / 0.875);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float t = _Time.y * _FloatSpeed;

                // Two scrolling streak layers falling down the sheet (v grows downward).
                float n1 = Fbm(float2(uv.x * 5.5, uv.y * 2.6 - t * 0.85));
                float n2 = Fbm(float2(uv.x * 11.0 + 2.3, uv.y * 4.6 - t * 1.45));
                float warp = (n2 - 0.5) * 0.22;

                float streaks = Fbm(float2(uv.x * 8.5 + warp * 4.0, uv.y * 2.0 - t * 1.1));
                float foam = smoothstep(0.42, 0.78, n1 * 0.55 + streaks * 0.55);
                float sheet = smoothstep(0.0, 0.18, uv.x) * smoothstep(1.0, 0.82, uv.x);
                sheet *= smoothstep(0.0, 0.07, uv.y);

                float3 light = max(_TI_WaterLight.rgb, float3(0.34, 0.38, 0.42));
                float3 water = _Color.rgb * light;
                float3 foamCol = _FoamColor.rgb * light;
                float3 col = lerp(water, foamCol, saturate(foam * _FoamAmount));

                // Thicker foam and opacity toward the base of the fall.
                float baseBoost = smoothstep(0.55, 1.0, uv.y);
                col = lerp(col, foamCol, baseBoost * 0.35);
                float alpha = saturate((0.58 + foam * 0.36 + baseBoost * 0.25) * sheet * _Color.a);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
