Shader "Hidden/TestIsland/MudStamp"
{
    Properties
    {
        _MainTex ("Footprint Mask", 2D) = "white" {}
        _DepthStrength ("Depth Strength", Float) = 1
        _RimStrength ("Rim Strength", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Blend One One
            BlendOp Add
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _DepthStrength;
                float _RimStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 stamp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                return half4(stamp.r * _DepthStrength, stamp.b * _RimStrength, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
