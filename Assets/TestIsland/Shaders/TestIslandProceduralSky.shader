Shader "TestIsland/ProceduralSkyClouds"
{
    Properties
    {
        _NoiseTex ("Cloud Noise (RGB)", 2D) = "white" {}
        _Exposure ("Exposure", Range(0.25, 2.5)) = 1

        _CloudCoverage ("Cloud Coverage", Range(0, 1.3)) = 0.42
        _CloudDensity ("Cloud Density", Range(0, 1.6)) = 1.0
        _CloudSoftness ("Cloud Softness", Range(0.01, 0.6)) = 0.16
        _CloudOpacity ("Cloud Opacity", Range(0, 1)) = 0.96
        _CloudScale ("Cloud Scale", Range(0.05, 3)) = 0.55
        _CloudDetail ("Cloud Detail", Range(0, 1)) = 0.75
        _CirrusAmount ("Cirrus Amount", Range(0, 1)) = 0.16
        _CloudSpeed ("Cloud Speed", Range(0, 4)) = 1
        _WindDirection ("Wind Direction (deg)", Range(0, 360)) = 25
        _SilverLining ("Silver Lining", Range(0, 2)) = 0.8
        _SlotCloudDark ("Cloud Dark Color", Color) = (0.52, 0.60, 0.70, 1)
        _SlotCloudLight ("Cloud Light Color", Color) = (1.0, 0.99, 0.96, 1)

        _SunDirection ("Sun Direction", Vector) = (0.3, 0.8, 0.2, 0)
        _MoonDirection ("Moon Direction", Vector) = (-0.3, -0.8, -0.2, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.86, 1)
        _MoonColor ("Moon Color", Color) = (0.72, 0.80, 0.95, 1)
        _ZenithColor ("Zenith Color", Color) = (0.17, 0.42, 0.78, 1)
        _HorizonColor ("Horizon Color", Color) = (0.66, 0.82, 0.94, 1)
        _GroundColor ("Ground/Haze Color", Color) = (0.50, 0.58, 0.62, 1)
        _SunsetColor ("Sunset Color", Color) = (1.0, 0.42, 0.18, 1)
        _SunIntensity ("Sun Intensity", Range(0, 3)) = 1
        _SunsetAmount ("Sunset Amount", Range(0, 1)) = 0
        _DayAmount ("Day Amount", Range(0, 1)) = 1
        _NightAmount ("Night Amount", Range(0, 1)) = 0
        _StarsIntensity ("Stars Intensity", Range(0, 2)) = 0
        _HazeStrength ("Horizon Haze", Range(0, 1)) = 0.35
        _CloudLightning ("Lightning Flash", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            float _Exposure;
            float _CloudCoverage;
            float _CloudDensity;
            float _CloudSoftness;
            float _CloudOpacity;
            float _CloudScale;
            float _CloudDetail;
            float _CirrusAmount;
            float _CloudSpeed;
            float _WindDirection;
            float _SilverLining;
            float4 _SlotCloudDark;
            float4 _SlotCloudLight;

            float4 _SunDirection;
            float4 _MoonDirection;
            float4 _SunColor;
            float4 _MoonColor;
            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunsetColor;
            float _SunIntensity;
            float _SunsetAmount;
            float _DayAmount;
            float _NightAmount;
            float _StarsIntensity;
            float _HazeStrength;
            float _CloudLightning;

            struct appdata_t
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.dir = v.vertex.xyz;
                return o;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);
                float3 sunDir = normalize(_SunDirection.xyz + float3(0.0, 0.0001, 0.0));
                float3 moonDir = normalize(_MoonDirection.xyz + float3(0.0, 0.0001, 0.0));

                // --- Базовый градиент неба + закатное свечение у горизонта ---
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.55));
                float2 dirXZ = normalize(dir.xz + float2(0.00001, 0.00001));
                float2 sunXZ = normalize(sunDir.xz + float2(0.00001, 0.00001));
                float sunAlign = saturate(dot(dirXZ, sunXZ));
                float sunsetGlow = pow(sunAlign, 3.0) * pow(1.0 - up, 4.0) * _SunsetAmount;
                sky += _SunsetColor.rgb * sunsetGlow * 1.15;

                // --- Солнце ---
                float sunVisible = saturate(sunDir.y * 10.0 + 0.18);
                float sd = saturate(dot(dir, sunDir));
                float sunHalo = pow(sd, 48.0) * 0.42 + pow(sd, 8.0) * 0.10;
                sky += _SunColor.rgb * sunHalo * _SunIntensity * sunVisible;
                float sunDisk = smoothstep(0.99955, 0.99985, sd) * sunVisible;
                sky += _SunColor.rgb * sunDisk * _SunIntensity * 3.5;

                // --- Луна ---
                float moonVisible = saturate(moonDir.y * 8.0 + 0.25) * saturate(_NightAmount * 1.2);
                float md = saturate(dot(dir, moonDir));
                float moonDisk = smoothstep(0.9988, 0.9995, md);
                float moonHalo = pow(md, 90.0) * 0.55 + pow(md, 12.0) * 0.12;
                sky += _MoonColor.rgb * (moonDisk * 1.5 + moonHalo) * moonVisible;

                // --- Звёзды (только ночью) ---
                if (_StarsIntensity > 0.001 && dir.y > 0.0)
                {
                    float3 sdir = dir * 140.0;
                    float3 cell = floor(sdir);
                    float3 f = frac(sdir) - 0.5;
                    float h = Hash31(cell);
                    float star = smoothstep(0.996, 1.0, h) * saturate(1.0 - length(f) * 3.2);
                    float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.2 + h * 2.5) + h * 37.0);
                    sky += star * twinkle * _StarsIntensity * 0.7 * saturate(dir.y * 4.0);
                }

                // --- Облака ---
                float cloudAlpha = 0.0;
                float3 cloudColor = _SlotCloudLight.rgb;
                if (dir.y > 0.006)
                {
                    float horizonFade = smoothstep(0.008, 0.11, dir.y);
                    float2 planeUV = dir.xz / max(dir.y + 0.22, 0.08) * _CloudScale;
                    float windRad = radians(_WindDirection);
                    float2 windDir = float2(cos(windRad), sin(windRad));
                    float2 windOffset = windDir * (_Time.y * 0.018 * _CloudSpeed);

                    float2 uv1 = planeUV + windOffset;
                    float4 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1 * 0.62);
                    float4 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1 * 1.45 + float2(0.37, 0.11) + windOffset * 0.25);
                    float4 n3 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1 * 3.1 + float2(0.71, 0.43) - windOffset * 0.08);

                    float baseNoise = n1.r * 0.56 + n2.g * 0.32 + n3.b * 0.12;
                    float detailNoise = lerp(0.5, n2.b * 0.58 + n3.g * 0.42, saturate(_CloudDetail));
                    float densityNoise = baseNoise * 0.72 + detailNoise * 0.28;
                    // Нормализуем к среднему ~0.5 с сильным контрастом, чтобы пресеты перекрытия работали предсказуемо.
                    float shapeNoise = saturate((densityNoise - 0.45) * 3.2 + 0.5);

                    float threshold = 1.0 - _CloudCoverage;
                    float soft = max(_CloudSoftness, 0.01);
                    float mainCloud = smoothstep(threshold - soft, threshold + soft * 0.65, shapeNoise);
                    mainCloud *= saturate(_CloudDensity);

                    // Перистые/дымчатые полосы: вытянутая отдельная выборка
                    float2 cirrusUV = float2(uv1.x * 0.55 + uv1.y * 0.17, uv1.y * 1.85) + windOffset * 0.35;
                    float4 c1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, cirrusUV * 0.42 + float2(0.13, 0.27));
                    float4 c2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, cirrusUV * 1.15 + float2(0.63, 0.17));
                    float cirrusNoise = c1.r * 0.65 + c2.b * 0.35;
                    float cirrus = smoothstep(0.40, 0.68, cirrusNoise + _CirrusAmount * 0.10);
                    cirrus *= saturate(_CirrusAmount) * 0.78;

                    float coverage = saturate(max(mainCloud, cirrus * (1.0 - mainCloud * 0.55)));

                    // Освещение облаков: разница плотности в сторону солнца + верхний свет + рельеф плотности
                    float2 sunOffset = normalize(sunDir.xz + float2(0.0001, 0.0001)) * 0.075;
                    float sunSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1 * 0.62 + sunOffset).r;
                    float lightGrad = saturate((baseNoise - sunSample) * 4.5 + 0.55);
                    float topLight = saturate(dot(dir, sunDir));
                    float lighting = saturate(0.20 + lightGrad * 0.52 + topLight * 0.28 + (shapeNoise - 0.5) * 0.28);
                    // В тяжёлых/грозовых облаках плотные участки темнее, а просветы светлее — видны биллоу
                    float selfShadow = saturate((_CloudDensity - 0.85) * 0.75) * smoothstep(0.24, 0.72, shapeNoise) * saturate(mainCloud);
                    lighting *= lerp(1.0, 0.52, selfShadow);

                    float edge = smoothstep(0.0, 0.30, coverage) * (1.0 - smoothstep(0.30, 0.88, coverage));
                    float sunSilver = edge * pow(saturate(dot(dir, sunDir)), 4.0) * _SilverLining * sunVisible;
                    float moonSilver = edge * pow(saturate(dot(dir, moonDir)), 4.0) * _SilverLining * moonVisible * 0.45;

                    float3 cCol = lerp(_SlotCloudDark.rgb, _SlotCloudLight.rgb, lighting);
                    cCol += _SunColor.rgb * sunSilver * _SunIntensity;
                    cCol += _MoonColor.rgb * moonSilver;
                    cCol += _SunsetColor.rgb * _SunsetAmount * (lighting * 0.25 + edge * 0.36);
                    cCol += float3(0.75, 0.83, 1.0) * _CloudLightning * coverage * 2.4;

                    cloudColor = cCol;
                    cloudAlpha = saturate(coverage * _CloudOpacity) * horizonFade;
                }

                float3 col = lerp(sky, cloudColor, cloudAlpha);

                // Дымка у горизонта и цвет «земли» ниже горизонта
                float haze = pow(saturate(1.0 - abs(dir.y)), 8.0) * _HazeStrength;
                col = lerp(col, _GroundColor.rgb, haze * (1.0 - cloudAlpha * 0.4));
                if (dir.y < 0.0)
                    col = lerp(col, _GroundColor.rgb, saturate(-dir.y * 10.0));

                col *= _Exposure;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
