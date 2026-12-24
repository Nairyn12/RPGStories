Shader "TestIsland/AtmosphericFogPuff"
{
    Properties
    {
        _BaseMap ("Fog Texture", 2D) = "white" {}
        _BaseColor ("Tint (RGB) and Opacity (A)", Color) = (1, 1, 1, 1)
        _Opacity ("Opacity", Range(0, 2)) = 1
        _ScatterStrength ("Sun/Moon Scatter Strength", Range(0, 2)) = 0.55
        _EdgeScatter ("Edge Rim Scatter", Range(0, 1)) = 0.45
        _SoftFadeDistance ("Soft Particle Fade Distance", Range(0.01, 5)) = 0.8
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "AtmosphericFog"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Opacity;
                half _ScatterStrength;
                half _EdgeScatter;
                half _SoftFadeDistance;
                half _SrcBlend;
                half _DstBlend;
            CBUFFER_END

            // Глобальные параметры атмосферы (каждый кадр задаёт TestIslandSkyWeather).
            half4 _TI_FogColor;
            half4 _TI_FogRimColor;
            half4 _TI_LightDirection;
            float _TI_FogDensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half density = tex.a * input.color.a * _BaseColor.a * _Opacity * max(_TI_FogDensity, 0.01);
                if (density <= 0.0005)
                    discard;

                // Мягкое растворение у геометрии по буферу глубины.
                float2 screenUV = input.positionCS.xy / _ScaledScreenParams.xy;
                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float eyeDepth = -TransformWorldToView(input.positionWS).z;
                half soft = saturate((sceneEyeDepth - eyeDepth) / max(_SoftFadeDistance, 0.001));
                density *= soft;
                if (density <= 0.0005)
                    discard;

                // Цвет мглы уже включает ambient + диффузный солнечный/лунный свет из C#.
                half3 baseColor = _TI_FogColor.rgb * tex.rgb * input.color.rgb * _BaseColor.rgb;

                // Контровой свет: смотрим в сторону солнца/луны — туман светлеет,
                // особенно по мягкой кромке частицы. Ночью это холодный лунный ореол,
                // на закате — тёплый, в грозу — вспышка молнии.
                half3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                half3 lightDir = normalize(_TI_LightDirection.xyz + half3(0.0001, 0.0001, 0.0001));
                half forwardPhase = saturate(dot(viewDir, -lightDir));
                half phase = 0.22 + 0.78 * pow(forwardPhase, 3.0);
                half edgeMask = smoothstep(0.02, 0.30, tex.a) * (1.0 - smoothstep(0.30, 0.80, tex.a));
                half scatter = _ScatterStrength * phase * (1.0 - _EdgeScatter + _EdgeScatter * edgeMask * 2.0);

                half3 color = baseColor + _TI_FogRimColor.rgb * scatter * input.color.rgb;
                return half4(color, saturate(density));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
