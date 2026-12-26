Shader "TestIsland/StreamWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.28, 0.52, 0.54, 0.58)
        _DeepColor ("Deep Color", Color) = (0.07, 0.22, 0.26, 0.90)
        _FoamColor ("Foam Color", Color) = (0.88, 0.96, 0.99, 1)
        _FlowSpeed ("Flow Speed", Float) = 0.85
        _StreakScale ("Streak Scale", Float) = 0.32
        _FoamAmount ("Foam Amount", Range(0, 1)) = 0.48
        _Alpha ("Base Alpha", Range(0, 1)) = 0.66
        _FlowDir ("Flow Direction XZ", Vector) = (1, 0.1, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        Pass
        {
            Name "StreamWater"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float _FlowSpeed;
                float _StreakScale;
                float _FoamAmount;
                float _Alpha;
                float4 _FlowDir;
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
                float3 worldPos : TEXCOORD0;
                float2 uv : TEXCOORD1;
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
                p = frac(p * float2(123.34, 456.21));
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
                    p = p * 2.03 + float2(17.1, 9.2);
                    amp *= 0.5;
                }
                return saturate(sum / 0.875);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 flow = _FlowDir.xy;
                float fl = length(flow);
                flow = fl > 0.0001 ? flow / fl : float2(1.0, 0.0);

                float2 p = input.worldPos.xz * _StreakScale;
                float along = dot(p, flow) - _Time.y * _FlowSpeed;
                float across = dot(p, float2(-flow.y, flow.x));

                // Elongated whitewater streaks drifting downstream.
                float n1 = Fbm(float2(across * 2.3, along * 0.7));
                float n2 = Fbm(float2(across * 4.8 + 3.7, along * 1.25 + 5.1 + _Time.y * 0.15));
                float streak = smoothstep(0.53, 0.78, n1 * 0.62 + n2 * 0.55);

                // Small glints dancing on the surface.
                float glint = pow(saturate(0.5 + 0.5 * sin(across * 34.0 + n2 * 7.0 - _Time.y * 3.2)), 4.0) * 0.14;

                float3 light = max(_TI_WaterLight.rgb, float3(0.28, 0.32, 0.36));
                float3 shallow = _ShallowColor.rgb * light;
                float3 deep = _DeepColor.rgb * light;
                float3 foamCol = _FoamColor.rgb * light;

                float3 baseCol = lerp(shallow, deep, saturate(n1 * 0.85 + 0.15));
                float foamMix = saturate(streak * _FoamAmount + glint);
                float3 col = lerp(baseCol, foamCol, foamMix);
                float alpha = saturate(_Alpha + streak * _FoamAmount * 0.55 + glint * 0.4);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
