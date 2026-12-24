Shader "TestIsland/MudFootprint"
{
    Properties
    {
        _MainTex ("Footprint Mask", 2D) = "white" {}
        _MudDark ("Wet Mud Color", Color) = (0.10, 0.07, 0.045, 1)
        _MudRim ("Mud Rim Color", Color) = (0.30, 0.22, 0.14, 1)
        _WetTint ("Puddle Tint", Color) = (0.16, 0.20, 0.21, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.95
        _Lifetime ("Lifetime", Float) = 30
        _CurrentTime ("Current Time", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest+25"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "MudFootprint"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _MudDark;
                half4 _MudRim;
                half4 _WetTint;
                half _Opacity;
                float _Lifetime;
                float _CurrentTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float birth : TEXCOORD1;
                half4 color : TEXCOORD2;
                float depthScale : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.birth = input.uv2.x;
                output.color = input.color;
                output.depthScale = input.uv2.y;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 stamp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float age = max(0.0, _CurrentTime - input.birth);
                half fade = saturate(1.0 - age / max(0.01, _Lifetime));
                fade = fade * fade * (3.0 - 2.0 * fade);

                half mask = stamp.g;
                half depth = saturate(stamp.r * (0.78 + saturate(input.depthScale) * 0.38));
                half rim = stamp.b;

                half3 baseCol = lerp(_MudRim.rgb, _MudDark.rgb, saturate(depth * 0.9 + 0.1));
                half wet = saturate((depth - 0.55) * 1.6);
                baseCol = lerp(baseCol, _WetTint.rgb, wet * 0.45);

                Light mainLight = GetMainLight();
                half3 normalWS = half3(0.0, 1.0, 0.0);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS);
                half3 lit = baseCol * (mainLight.color * (0.35 + 0.65 * ndl) + ambient);

                // Подсветка приподнятого края вмятины.
                lit += _MudRim.rgb * rim * 0.22 * (mainLight.color * 0.55 + 0.45);

                half alpha = saturate(mask * _Opacity * fade * input.color.r);
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
}
