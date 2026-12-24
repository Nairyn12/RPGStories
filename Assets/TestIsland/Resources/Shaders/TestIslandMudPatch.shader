Shader "TestIsland/MudPatch"
{
    Properties
    {
        _BaseMap ("Mud Albedo", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (0.82, 0.78, 0.70, 1)
        _MudMask ("Mud Deform Mask", 2D) = "black" {}
        _PatchMin ("Patch Min XZ", Vector) = (0, 0, 0, 0)
        _PatchSize ("Patch Size", Float) = 16
        _MaskTexel ("Mask Texel", Float) = 0.001953125
        _TileSize ("World Tile Size", Float) = 7
        _DeformDepth ("Deform Depth", Float) = 0.14
        _RimHeight ("Rim Height", Float) = 0.04
        _DepthLift ("Depth Lift", Float) = 0.26
        _EdgeFade ("Edge Fade (0..0.5)", Range(0.01, 0.5)) = 0.13
        _Opacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest+10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "MudPatch"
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MudMask);
            SAMPLER(sampler_MudMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float4 _PatchMin;
                float _PatchSize;
                float _MaskTexel;
                float _TileSize;
                float _DeformDepth;
                float _RimHeight;
                float _DepthLift;
                float _EdgeFade;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 maskUV : TEXCOORD2;
            };

            float2 SampleMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_MudMask, sampler_MudMask, saturate(uv), 0).rg;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 maskUV = (positionWS.xz - _PatchMin.xy) / max(0.001, _PatchSize);
                output.maskUV = maskUV;

                float2 mask = SampleMask(maskUV);
                float h = mask.g * _RimHeight - mask.x * _DeformDepth;

                float texel = max(0.0001, _MaskTexel);
                float2 mL = SampleMask(maskUV - float2(texel, 0));
                float2 mR = SampleMask(maskUV + float2(texel, 0));
                float2 mD = SampleMask(maskUV - float2(0, texel));
                float2 mU = SampleMask(maskUV + float2(0, texel));
                float hL = mL.g * _RimHeight - mL.x * _DeformDepth;
                float hR = mR.g * _RimHeight - mR.x * _DeformDepth;
                float hD = mD.g * _RimHeight - mD.x * _DeformDepth;
                float hU = mU.g * _RimHeight - mU.x * _DeformDepth;

                float worldTexel = max(0.001, _PatchSize * texel);
                float3 normalWS = normalize(float3(-(hR - hL) / (2.0 * worldTexel), 1.0, -(hU - hD) / (2.0 * worldTexel)));

                positionWS.y += h;
                output.positionWS = positionWS;
                output.normalWS = normalWS;

                // Приподнимаем глубину только в clip-space, чтобы дно вмятин не срезалось
                // плоским террейном под заплатой и при этом не плыло по экрану.
                float3 positionVS = TransformWorldToView(positionWS);
                float eyeDepth = max(0.05, -positionVS.z);
                float lifted = max(0.02, eyeDepth - _DepthLift);
                positionVS.xy *= lifted / eyeDepth;
                positionVS.z = -lifted;
                output.positionCS = TransformWViewToHClip(positionVS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 maskUV = saturate(input.maskUV);
                float2 edgeDist = min(maskUV, 1.0 - maskUV);
                float edge = smoothstep(0.0, max(0.001, _EdgeFade), min(edgeDist.x, edgeDist.y));
                if (edge <= 0.001) discard;

                float2 baseUV = input.positionWS.xz / max(0.01, _TileSize);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, baseUV);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;

                float2 mask = SAMPLE_TEXTURE2D(_MudMask, sampler_MudMask, maskUV).rg;
                half depth = saturate(mask.x);
                half rim = saturate(mask.y);
                half wet = saturate(depth * 1.55 + rim * 0.2);

                albedo = lerp(albedo, albedo * half3(0.42, 0.35, 0.27), saturate(depth * 1.5));
                albedo = lerp(albedo, half3(0.075, 0.09, 0.095), saturate((depth - 0.62) * 2.4) * 0.6);
                albedo = lerp(albedo, albedo * half3(1.12, 1.05, 0.92), rim * 0.35);

                half3 normalWS = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(normalWS, mainLight.direction));
                half3 ambient = SampleSH(normalWS);
                half3 col = albedo * (mainLight.color * ndl * mainLight.shadowAttenuation + ambient);

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float3 halfDir = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(normalWS, halfDir)), 72.0) * wet;
                col += mainLight.color * spec * 0.85;

                half alpha = saturate(edge * _Opacity);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
