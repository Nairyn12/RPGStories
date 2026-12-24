Shader "TestIsland/ProceduralSkyClouds"
{
    Properties
    {
        _NoiseTex ("Cloud Noise (RGB)", 2D) = "white" {}
        _Exposure ("Exposure", Range(0.25, 2.5)) = 1

        _CloudSpeed ("Cloud Speed", Range(0, 4)) = 1
        _CloudEvolution ("Cloud Evolution", Range(0, 2)) = 1
        _WindDirection ("Wind Direction (deg)", Range(0, 360)) = 25
        _BankMix ("Weather Bank Transition", Range(0, 1)) = 0

        _A_CloudCoverage ("A Cloud Coverage", Range(0, 1.3)) = 0.42
        _A_CloudDensity ("A Cloud Density", Range(0, 1.6)) = 1.0
        _A_CloudSoftness ("A Cloud Softness", Range(0.01, 0.6)) = 0.16
        _A_CloudOpacity ("A Cloud Opacity", Range(0, 1)) = 0.96
        _A_CloudScale ("A Cloud Scale", Range(0.05, 3)) = 0.55
        _A_CloudDetail ("A Cloud Detail", Range(0, 1)) = 0.75
        _A_CirrusAmount ("A Cirrus Amount", Range(0, 1)) = 0.16
        _A_SilverLining ("A Silver Lining", Range(0, 2)) = 0.8
        _A_MammatusAmount ("A Mammatus Amount", Range(0, 1)) = 0
        _A_PuffAmount ("A Isolated Rain Puffs", Range(0, 1)) = 0
        _A_LayerAmount ("A Layer Cloud Amount", Range(0, 1)) = 1
        _A_CumulusAmount ("A Fair Weather Cumulus Amount", Range(0, 1)) = 0
        _A_AltocumulusAmount ("A Altocumulus Amount", Range(0, 1)) = 0
        _A_SlotCloudDark ("A Cloud Dark Color", Color) = (0.52, 0.60, 0.70, 1)
        _A_SlotCloudLight ("A Cloud Light Color", Color) = (1.0, 0.99, 0.96, 1)

        _B_CloudCoverage ("B Cloud Coverage", Range(0, 1.3)) = 0.42
        _B_CloudDensity ("B Cloud Density", Range(0, 1.6)) = 1.0
        _B_CloudSoftness ("B Cloud Softness", Range(0.01, 0.6)) = 0.16
        _B_CloudOpacity ("B Cloud Opacity", Range(0, 1)) = 0.96
        _B_CloudScale ("B Cloud Scale", Range(0.05, 3)) = 0.55
        _B_CloudDetail ("B Cloud Detail", Range(0, 1)) = 0.75
        _B_CirrusAmount ("B Cirrus Amount", Range(0, 1)) = 0.16
        _B_SilverLining ("B Silver Lining", Range(0, 2)) = 0.8
        _B_MammatusAmount ("B Mammatus Amount", Range(0, 1)) = 0
        _B_PuffAmount ("B Isolated Rain Puffs", Range(0, 1)) = 0
        _B_LayerAmount ("B Layer Cloud Amount", Range(0, 1)) = 1
        _B_CumulusAmount ("B Fair Weather Cumulus Amount", Range(0, 1)) = 0
        _B_AltocumulusAmount ("B Altocumulus Amount", Range(0, 1)) = 0
        _B_SlotCloudDark ("B Cloud Dark Color", Color) = (0.52, 0.60, 0.70, 1)
        _B_SlotCloudLight ("B Cloud Light Color", Color) = (1.0, 0.99, 0.96, 1)

        _SunDirection ("Sun Direction", Vector) = (0.3, 0.8, 0.2, 0)
        _MoonDirection ("Moon Direction", Vector) = (-0.3, -0.8, -0.2, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.95, 0.86, 1)
        _MoonColor ("Moon Color", Color) = (0.72, 0.80, 0.95, 1)
        _ZenithColor ("Zenith Color", Color) = (0.17, 0.42, 0.78, 1)
        _HorizonColor ("Horizon Color", Color) = (0.66, 0.82, 0.94, 1)
        _GroundColor ("Ground/Haze Color", Color) = (0.50, 0.58, 0.62, 1)
        _SunsetColor ("Sunset Glow Color", Color) = (1.0, 0.42, 0.18, 1)
        _SunsetAccentColor ("Sunset Accent Color", Color) = (0.90, 0.32, 0.42, 1)
        _SunsetHighCloudColor ("Sunset High Cloud Color", Color) = (1.0, 0.42, 0.58, 1)
        _SunsetLowCloudColor ("Sunset Low Cloud Color", Color) = (1.0, 0.60, 0.28, 1)
        _SunsetCloudShadowColor ("Sunset Cloud Shadow Color", Color) = (0.28, 0.24, 0.44, 1)
        _SunIntensity ("Sun Intensity", Range(0, 3)) = 1
        _SunVisibility ("Sun Visibility", Range(0, 1)) = 1
        _SunRayStrength ("Sun Rays Strength", Range(0, 2)) = 0
        _SunsetAmount ("Sunset Amount", Range(0, 1)) = 0
        _DayAmount ("Day Amount", Range(0, 1)) = 1
        _NightAmount ("Night Amount", Range(0, 1)) = 0
        _StarsIntensity ("Stars Intensity", Range(0, 2)) = 0
        _HazeStrength ("Horizon Haze", Range(0, 1)) = 0.35
        _CloudLightning ("Lightning Flash", Range(0, 1)) = 0
        _MilkyWayIntensity ("Milky Way Intensity (Night)", Range(0, 1)) = 0.24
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
            float _CloudSpeed;
            float _CloudEvolution;
            float _WindDirection;
            float _BankMix;

            float _A_CloudCoverage;
            float _A_CloudDensity;
            float _A_CloudSoftness;
            float _A_CloudOpacity;
            float _A_CloudScale;
            float _A_CloudDetail;
            float _A_CirrusAmount;
            float _A_SilverLining;
            float _A_MammatusAmount;
            float _A_PuffAmount;
            float _A_LayerAmount;
            float _A_CumulusAmount;
            float _A_AltocumulusAmount;
            float4 _A_SlotCloudDark;
            float4 _A_SlotCloudLight;

            float _B_CloudCoverage;
            float _B_CloudDensity;
            float _B_CloudSoftness;
            float _B_CloudOpacity;
            float _B_CloudScale;
            float _B_CloudDetail;
            float _B_CirrusAmount;
            float _B_SilverLining;
            float _B_MammatusAmount;
            float _B_PuffAmount;
            float _B_LayerAmount;
            float _B_CumulusAmount;
            float _B_AltocumulusAmount;
            float4 _B_SlotCloudDark;
            float4 _B_SlotCloudLight;

            float4 _SunDirection;
            float4 _MoonDirection;
            float4 _SunColor;
            float4 _MoonColor;
            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunsetColor;
            float4 _SunsetAccentColor;
            float4 _SunsetHighCloudColor;
            float4 _SunsetLowCloudColor;
            float4 _SunsetCloudShadowColor;
            float _SunIntensity;
            float _SunVisibility;
            float _SunRayStrength;
            float _SunsetAmount;
            float _DayAmount;
            float _NightAmount;
            float _StarsIntensity;
            float _HazeStrength;
            float _CloudLightning;
            float _MilkyWayIntensity;

            struct appdata_t
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            struct CloudBankResult
            {
                float alpha;
                float3 color;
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.45);
                return frac(p.x * p.y);
            }

            void CompositeCloud(inout float dstAlpha, inout float3 dstColor, float srcAlpha, float3 srcColor)
            {
                srcAlpha = saturate(srcAlpha);
                float outAlpha = srcAlpha + dstAlpha * (1.0 - srcAlpha);
                dstColor = (srcColor * srcAlpha + dstColor * dstAlpha * (1.0 - srcAlpha)) / max(outAlpha, 0.0001);
                dstAlpha = outAlpha;
            }

            // Один облачный «банк» погоды. Оба банка используют общий ветер и время,
            // поэтому при смене погоды старые и новые облака просто сносятся ветром.
            // Внутри банка совмещаются разные морфологии: слоистые/фронтальные облака,
            // перистые пряди, высококучевая рябь и отдельные кучевые.
            CloudBankResult EvaluateCloudBank(
                float3 dir, float2 baseUV, float2 windOffset, float evolve,
                float3 sunDir, float3 moonDir, float3 sunColor, float3 moonColor,
                float sunsetAmount, float sunIntensity, float lightning, float sunVisible, float moonVisible,
                float coverageIn, float densityIn, float softnessIn, float opacityIn, float scaleIn, float detailIn,
                float cirrusIn, float silverIn, float mammatusIn, float puffsIn,
                float layerIn, float cumulusIn, float altocumulusIn,
                float3 cloudDark, float3 cloudLight)
            {
                CloudBankResult res;
                res.alpha = 0.0;
                res.color = cloudLight;

                float2 planeUV = baseUV * scaleIn;
                float2 uv1 = planeUV + windOffset;

                float4 n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1 * 0.62);
                // Локальное поле искажения движется вместе с облаками.
                float2 morphField = float2(n1.a, n1.g) - 0.5;
                float2 uvWarp = uv1 + morphField * (0.12 * evolve);
                float4 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvWarp * 1.45 + float2(0.37, 0.11) + windOffset * 0.07);
                float4 n3 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvWarp * 3.1 + float2(0.71, 0.43) - windOffset * 0.05);

                float baseNoise = n1.r * 0.56 + n2.g * 0.32 + n3.b * 0.12;
                float detailNoise = lerp(0.5, n2.b * 0.58 + n3.g * 0.42, saturate(detailIn));
                float densityNoise = baseNoise * 0.72 + detailNoise * 0.28;
                float shapeNoise = saturate((densityNoise - 0.45) * 3.2 + 0.5);

                float topLight = saturate(dot(dir, sunDir));
                float sunFacing = saturate(dot(dir, sunDir));
                float2 sunOffset = normalize(sunDir.xz + float2(0.0001, 0.0001)) * 0.075;
                float sunSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1 * 0.62 + sunOffset).r;
                float lightGrad = saturate((baseNoise - sunSample) * 4.5 + 0.55);

                float horizonFade = smoothstep(0.008, 0.11, dir.y);

                float outAlpha = 0.0;
                float3 outColor = 0.0;

                // ============================================================
                // 1. Высокие перистые/перисто-слоистые пряди.
                // ============================================================
                if (cirrusIn > 0.001)
                {
                    float2 cUV = float2(uv1.x * 0.42 + uv1.y * 0.14, uv1.y * 1.95);
                    float4 c1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, cUV * 0.40 + float2(0.13, 0.27) + windOffset * 0.06);
                    float4 c2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, (cUV + morphField * (0.16 * evolve)) * 1.15 + float2(0.63, 0.17) + windOffset * 0.10);
                    float4 c3 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, cUV * 3.3 + morphField * 0.5 + float2(0.31, 0.73));

                    float strand = c1.r * 0.40 + c2.b * 0.30 + c3.g * 0.22 + c2.r * 0.08;
                    float envelope = c1.g * 0.55 + c2.r * 0.45;
                    float cirrusShape = smoothstep(0.34, 0.68, strand + (envelope - 0.5) * 0.22);
                    cirrusShape *= smoothstep(0.28, 0.72, envelope + cirrusIn * 0.12);
                    cirrusShape *= saturate(cirrusIn);

                    float cirrusAlpha = saturate(cirrusShape * saturate(opacityIn) * 0.86) * horizonFade;
                    float cirrusLit = saturate(0.42 + 0.40 * envelope + 0.28 * topLight + 0.18 * (strand - 0.5));
                    float3 cirrusCol = lerp(cloudDark, cloudLight, cirrusLit);
                    cirrusCol = lerp(cirrusCol, _SunsetHighCloudColor.rgb * (0.80 + 0.35 * cirrusLit), sunsetAmount * 0.88);
                    cirrusCol += _SunsetLowCloudColor.rgb * sunsetAmount * pow(sunFacing, 3.0) * 0.16;
                    CompositeCloud(outAlpha, outColor, cirrusAlpha, cirrusCol);
                }

                // ============================================================
                // 2. Высококучевые/перисто-кучевые «стада» — округлая рябь в пятнах.
                // ============================================================
                if (altocumulusIn > 0.001)
                {
                    float2 aUV = uv1 * 6.8 + float2(9.3, 4.1);
                    aUV += morphField * 1.9;
                    float2 cellId = floor(aUV);
                    float2 lf = frac(aUV) - 0.5;
                    float hCell = Hash21(cellId + 11.7);
                    float activeFrac = saturate(coverageIn * 0.85 + altocumulusIn * 0.25);
                    float activeCell = smoothstep(1.0 - activeFrac - 0.06, 1.0 - activeFrac + 0.04, hCell);
                    float altCluster = smoothstep(0.34, 0.66, n1.r * 0.52 + n2.g * 0.48 + (altocumulusIn - 0.5) * 0.18);
                    float2 jitter = (float2(Hash21(cellId + 17.3), Hash21(cellId + 53.7)) - 0.5) * 0.26;
                    float2 q = lf - jitter;
                    float radius = lerp(0.20, 0.33, Hash21(cellId + 91.1));
                    float fld = 1.0 - length(q * float2(0.88, 1.06)) / radius;
                    fld = max(fld, 1.0 - length(q - float2(-0.09, 0.04)) / (radius * 0.64));
                    fld = max(fld, 1.0 - length(q - float2(0.10, -0.02)) / (radius * 0.60));
                    fld += (shapeNoise - 0.5) * 0.42;

                    float lobes = smoothstep(0.0, 0.30, fld);
                    float altAlpha = saturate(lobes * activeCell * altCluster * saturate(altocumulusIn) * saturate(opacityIn)) * horizonFade;
                    float cellCore = smoothstep(0.0, 0.85, fld);
                    float cellSurface = saturate(0.06 + 0.48 * cellCore + 0.08 * topLight + 0.24 * (shapeNoise - 0.5) + 0.32 * (0.5 - q.y));

                    float3 cellCol = lerp(cloudDark, cloudLight, cellSurface);
                    cellCol = lerp(cellCol, lerp(_SunsetCloudShadowColor.rgb, _SunsetHighCloudColor.rgb, cellSurface), sunsetAmount * 0.86);
                    float rim = smoothstep(0.0, 0.28, lobes) * (1.0 - smoothstep(0.28, 0.80, lobes));
                    cellCol += _SunsetLowCloudColor.rgb * rim * sunsetAmount * 0.36;
                    cellCol += sunColor * rim * silverIn * sunVisible * 0.38;
                    CompositeCloud(outAlpha, outColor, altAlpha, cellCol);
                }

                // ============================================================
                // 3. Слоистые/фронтальные облака (пасмурно, дождь, гроза, тонкая вуаль).
                // ============================================================
                if (layerIn > 0.001)
                {
                    float threshold = 1.0 - coverageIn;
                    float soft = max(softnessIn, 0.01);
                    float mainCloud = smoothstep(threshold - soft, threshold + soft * 0.65, shapeNoise);
                    mainCloud *= saturate(densityIn);

                    float lighting = saturate(0.20 + lightGrad * 0.52 + topLight * 0.28 + (shapeNoise - 0.5) * 0.28);
                    float selfShadow = saturate((densityIn - 0.85) * 0.75) * smoothstep(0.24, 0.72, shapeNoise) * saturate(mainCloud);
                    lighting *= lerp(1.0, 0.52, selfShadow);

                    float edge = smoothstep(0.0, 0.30, mainCloud) * (1.0 - smoothstep(0.30, 0.88, mainCloud));
                    float sunSilver = edge * pow(sunFacing, 4.0) * silverIn * sunVisible;
                    float3 layerCol = lerp(cloudDark, cloudLight, lighting);
                    layerCol += sunColor * sunSilver * sunIntensity;

                    // Плотная слоистая шапка почти не пропускает тёплый закат; он остаётся
                    // только на тонких краях/вуали и полностью гаснет при плохой погоде.
                    float warmMask = sunsetAmount * saturate(1.0 - mainCloud * 0.75) * saturate(1.0 - densityIn * 0.35);
                    float3 layerWarm = lerp(_SunsetHighCloudColor.rgb, _SunsetLowCloudColor.rgb, 0.55);
                    layerCol = lerp(layerCol, layerCol * 0.45 + layerWarm * (0.55 + lighting * 0.45), saturate(warmMask * 0.65));
                    layerCol += _SunsetCloudShadowColor.rgb * sunsetAmount * (1.0 - lighting) * 0.20 * saturate(1.0 - mainCloud * 0.60);

                    float layerAlpha = saturate(mainCloud * saturate(layerIn) * saturate(opacityIn)) * horizonFade;
                    CompositeCloud(outAlpha, outColor, layerAlpha, layerCol);
                }

                // ============================================================
                // 4. Отдельные кучевые облака ясной/солнечной погоды.
                // ============================================================
                if (cumulusIn > 0.001)
                {
                    float2 cUV = uv1 * 2.15 + float2(3.7, 8.2);
                    float2 cellId = floor(cUV);
                    float2 lf = frac(cUV) - 0.5;
                    float activeFrac = saturate(coverageIn * 1.15 + cumulusIn * 0.10 - 0.02);
                    float activeCell = smoothstep(1.0 - activeFrac - 0.07, 1.0 - activeFrac + 0.03, Hash21(cellId + 19.7));
                    float cumCluster = smoothstep(0.20, 0.66, n1.r * 0.48 + n2.g * 0.52 + (cumulusIn - 0.5) * 0.15);
                    float2 jitter = (float2(Hash21(cellId + 17.3), Hash21(cellId + 53.7)) - 0.5) * 0.18;
                    float2 q = lf - jitter;
                    float sizeVar = lerp(0.16, 0.23, Hash21(cellId + 91.1));
                    sizeVar *= lerp(0.90, 1.08, saturate(detailIn));

                    // Несколько округлых верхушек и пологое плоское основание.
                    float fld = 1.0 - length(q * float2(1.0, 1.16) - float2(0.0, 0.03)) / sizeVar;
                    fld = max(fld, 1.0 - length(q - float2(-0.38, 0.40) * sizeVar) / (sizeVar * 0.68));
                    fld = max(fld, 1.0 - length(q - float2(0.34, 0.34) * sizeVar) / (sizeVar * 0.74));
                    fld = max(fld, 1.0 - length(q - float2(-0.52, -0.10) * sizeVar) / (sizeVar * 0.58));
                    fld = max(fld, 1.0 - length(q - float2(0.55, -0.14) * sizeVar) / (sizeVar * 0.60));
                    fld = max(fld, 1.0 - length(q - float2(0.00, 0.66) * sizeVar) / (sizeVar * 0.56));
                    fld += (shapeNoise - 0.5) * 0.55;

                    float baseY = -sizeVar * 0.46;
                    float bottomCut = smoothstep(baseY - 0.03, baseY + 0.035, q.y);
                    float cumulusShape = smoothstep(0.0, 0.24, fld) * bottomCut;
                    float cumulusAlpha = saturate(cumulusShape * activeCell * cumCluster * saturate(cumulusIn) * saturate(opacityIn)) * horizonFade;

                    float topness = saturate((q.y / max(sizeVar, 0.001)) * 0.55 + 0.52);
                    float body = smoothstep(0.0, 0.65, fld);
                    float lit = saturate(0.14 + 0.46 * topness + 0.26 * body + 0.26 * (shapeNoise - 0.5) + 0.14 * topLight + 0.14 * lightGrad);
                    float3 dayCol = lerp(cloudDark, cloudLight, lit);
                    float duskLit = saturate(0.02 + 0.26 * body + 0.20 * (shapeNoise - 0.5) + 0.16 * topness + 0.10 * lightGrad);
                    float3 duskCol = lerp(_SunsetCloudShadowColor.rgb, _SunsetLowCloudColor.rgb, duskLit * duskLit);
                    duskCol = lerp(duskCol, _SunsetHighCloudColor.rgb, 0.10 * topness);
                    float3 cumCol = lerp(dayCol, duskCol, sunsetAmount * 0.88);
                    float rim = cumulusShape * (1.0 - smoothstep(0.30, 0.92, body));
                    cumCol += _SunsetLowCloudColor.rgb * pow(sunFacing, 2.4) * rim * sunsetAmount * 0.62;
                    cumCol += sunColor * rim * sunVisible * 0.10;
                    CompositeCloud(outAlpha, outColor, cumulusAlpha, cumCol);
                }

                // ============================================================
                // 5. Пара небольших одиночных дождевых тучек («грибной дождь»).
                // ============================================================
                if (puffsIn > 0.001)
                {
                    float2 pUV = uv1 * 1.05 + float2(7.1, 2.4);
                    float2 cellId = floor(pUV);
                    float2 lf = frac(pUV) - 0.5;
                    float active = smoothstep(0.30, 0.42, Hash21(cellId));
                    float2 off = (float2(Hash21(cellId + 17.3), Hash21(cellId + 53.7)) - 0.5) * 0.14;
                    float2 q = lf - off;
                    float sizeVar = lerp(0.115, 0.170, Hash21(cellId + 91.1));
                    float fld = 1.0 - length(q) / sizeVar;
                    fld = max(fld, 1.0 - length(q - float2(-0.085, -0.025)) / (sizeVar * 0.68));
                    fld = max(fld, 1.0 - length(q - float2(0.085, -0.020)) / (sizeVar * 0.70));
                    fld = max(fld, 1.0 - length(q - float2(-0.030, 0.085)) / (sizeVar * 0.72));
                    fld = max(fld, 1.0 - length(q - float2(0.040, 0.078)) / (sizeVar * 0.66));
                    fld += (shapeNoise - 0.5) * 0.55;
                    float puffMask = smoothstep(0.0, 0.24, fld) * active * saturate(puffsIn);
                    float puffAlpha = puffMask * saturate(max(opacityIn, 0.92)) * horizonFade;
                    float puffLight = saturate(0.08 + shapeNoise * 0.34 + smoothstep(-0.16, 0.18, q.y) * 0.22 + topLight * 0.10);
                    float3 puffCol = lerp(cloudDark, cloudLight, puffLight);
                    puffCol += sunColor * topLight * sunIntensity * 0.02 * sunVisible;
                    CompositeCloud(outAlpha, outColor, puffAlpha, puffCol);
                }

                // ============================================================
                // 6. Вымеобразные облака (mammatus) как отдельный узор банка.
                // ============================================================
                if (mammatusIn > 0.001)
                {
                    float2 mp = float2(uv1.x * 1.25, uv1.y * 1.75) * 2.2;
                    mp += (float2(n1.a, n1.g) - 0.5) * 0.58;
                    mp.x += 0.32 * (frac(mp.y * 0.5) - 0.25);
                    float2 mcell = frac(mp) - 0.5;
                    float lobe = saturate(1.0 - length(mcell * float2(0.92, 1.30)) * 2.15);
                    lobe = smoothstep(0.06, 0.52, lobe);
                    float mpatch = smoothstep(0.24, 0.58, n1.r * 0.55 + n2.g * 0.45);
                    float mAlpha = saturate(mammatusIn) * lobe * (0.50 + 0.50 * mpatch);
                    mAlpha *= smoothstep(0.015, 0.12, dir.y) * saturate(opacityIn);
                    float shade = saturate(0.18 + 0.72 * lobe + (mcell.y + 0.12) * 0.35 + (shapeNoise - 0.5) * 0.20);
                    float3 mCol = lerp(cloudDark, cloudLight, shade);
                    mCol += float3(0.75, 0.83, 1.0) * lightning * 2.2;
                    CompositeCloud(outAlpha, outColor, mAlpha, mCol);
                }

                res.alpha = saturate(outAlpha);
                res.color = outColor;
                return res;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float up = saturate(dir.y);
                float3 sunDir = normalize(_SunDirection.xyz + float3(0.0, 0.0001, 0.0));
                float3 moonDir = normalize(_MoonDirection.xyz + float3(0.0, 0.0001, 0.0));

                // --- Базовый градиент неба + закатное свечение у горизонта ---
                // Горизонт тёплый только в узкой приземной полосе, выше — глубокий цвет зенита.
                float horizonMix = pow(saturate(1.0 - up), 3.6);
                float3 sky = lerp(_ZenithColor.rgb, _HorizonColor.rgb, horizonMix);
                float2 dirXZ = normalize(dir.xz + float2(0.00001, 0.00001));
                float2 sunXZ = normalize(sunDir.xz + float2(0.00001, 0.00001));
                float sunAlign = saturate(dot(dirXZ, sunXZ));
                float awayAlign = saturate(dot(dirXZ, -sunXZ));

                // Противосолнечный розово-лиловый пояс на средней высоте.
                float belt = smoothstep(0.0, 0.08, up) * (1.0 - smoothstep(0.18, 0.48, up));
                sky = lerp(sky, _SunsetAccentColor.rgb, belt * pow(awayAlign, 1.4) * 0.22 * _SunsetAmount);

                // Тёплое свечение у горизонта и вокруг солнца.
                float sunsetGlow = pow(sunAlign, 3.0) * pow(1.0 - up, 4.0) * _SunsetAmount;
                sky += _SunsetColor.rgb * sunsetGlow * 1.15;
                sky += _SunsetAccentColor.rgb * pow(sunAlign, 2.0) * pow(1.0 - up, 2.5) * _SunsetAmount * 0.12;

                // --- Солнце ---
                float sunVisible = saturate(sunDir.y * 10.0 + 0.18) * saturate(_SunVisibility);
                float sd = saturate(dot(dir, sunDir));
                float sunHalo = pow(sd, 48.0) * 0.42 + pow(sd, 8.0) * 0.10;
                sky += _SunColor.rgb * sunHalo * _SunIntensity * sunVisible;
                float sunDisk = smoothstep(0.99955, 0.99985, sd) * sunVisible;
                sky += _SunColor.rgb * sunDisk * _SunIntensity * 3.5;

                // --- Лучи от низкого солнца сквозь разрывы облаков ---
                if (_SunRayStrength > 0.001 && sunVisible > 0.001)
                {
                    float3 sRight = normalize(cross(float3(0.0, 1.0, 0.0), sunDir + float3(0.0001, 0.0, 0.0)));
                    float3 sUp = cross(sunDir, sRight);
                    float facing = dot(dir, sunDir);
                    float2 rUV = float2(dot(dir, sRight), dot(dir, sUp)) / max(facing, 0.18);
                    float ang = atan2(rUV.y, rUV.x);
                    float rn = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(ang * 0.15915 + _Time.y * 0.002, 0.137)).r;
                    float rn2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(ang * 0.31830 - _Time.y * 0.001, 0.613)).g;
                    float rays = pow(saturate(sin(ang * 9.0 + rn * 3.2 + rn2 * 1.4) * 0.5 + 0.5), 5.0);
                    rays *= smoothstep(0.34, 0.76, rn * 0.60 + rn2 * 0.40);
                    rays *= smoothstep(0.02, 0.24, facing);
                    float rayMask = pow(saturate(facing), 7.0);
                    sky += _SunColor.rgb * rays * rayMask * _SunRayStrength * sunVisible * 0.30;
                }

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

                // --- Млечный Путь (только ночью, деликатная полоса) ---
                if (_MilkyWayIntensity > 0.001 && _NightAmount > 0.02 && dir.y > 0.0)
                {
                    float3 mwNormal = normalize(float3(0.42, 0.20, -0.88));
                    float3 mwU = normalize(cross(mwNormal, float3(0.0, 1.0, 0.0)));
                    float3 mwV = cross(mwNormal, mwU);
                    float mwBand = saturate(1.0 - abs(dot(dir, mwNormal)) * 2.7);
                    mwBand = mwBand * mwBand * (3.0 - 2.0 * mwBand);
                    float2 mwUV = float2(dot(dir, mwU), dot(dir, mwV)) * 1.7;
                    float4 q1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, mwUV * 0.55 + float2(0.13, 0.47));
                    float4 q2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, mwUV * 1.35 + float2(0.63, 0.21));
                    float mwCloud = q1.r * 0.62 + q2.g * 0.38;
                    float mwDetail = smoothstep(0.36, 0.78, mwCloud + mwBand * 0.16);
                    float mwDust = smoothstep(0.44, 0.72, q2.b) * mwBand;
                    float mwGlow = mwBand * (0.30 + 0.70 * mwDetail) * (1.0 - mwDust * 0.4);
                    float mwHorizon = smoothstep(0.015, 0.22, dir.y);
                    float mwClear = saturate(1.0 - _A_CloudCoverage * 0.9);
                    sky += float3(0.46, 0.55, 0.84) * mwGlow * _MilkyWayIntensity * _NightAmount * mwHorizon * mwClear;
                }

                // --- Облака двух погодных банков ---
                float cloudAlpha = 0.0;
                float3 cloudColor = _A_SlotCloudLight.rgb;
                if (dir.y > 0.006)
                {
                    float2 baseUV = dir.xz / max(dir.y + 0.22, 0.08);
                    float windRad = radians(_WindDirection);
                    float2 windDir = float2(cos(windRad), sin(windRad));
                    float t = _Time.y * max(_CloudSpeed, 0.0001);
                    float evolve = _CloudEvolution;
                    float2 windOffset = windDir * (t * 0.026);

                    CloudBankResult bank = EvaluateCloudBank(
                        dir, baseUV, windOffset, evolve, sunDir, moonDir, _SunColor.rgb, _MoonColor.rgb,
                        _SunsetAmount, _SunIntensity, _CloudLightning, sunVisible, moonVisible,
                        _A_CloudCoverage, _A_CloudDensity, _A_CloudSoftness, _A_CloudOpacity, _A_CloudScale, _A_CloudDetail,
                        _A_CirrusAmount, _A_SilverLining, _A_MammatusAmount, _A_PuffAmount,
                        _A_LayerAmount, _A_CumulusAmount, _A_AltocumulusAmount, _A_SlotCloudDark.rgb, _A_SlotCloudLight.rgb);

                    if (_BankMix > 0.001)
                    {
                        CloudBankResult nextBank = EvaluateCloudBank(
                            dir, baseUV, windOffset, evolve, sunDir, moonDir, _SunColor.rgb, _MoonColor.rgb,
                            _SunsetAmount, _SunIntensity, _CloudLightning, sunVisible, moonVisible,
                            _B_CloudCoverage, _B_CloudDensity, _B_CloudSoftness, _B_CloudOpacity, _B_CloudScale, _B_CloudDetail,
                            _B_CirrusAmount, _B_SilverLining, _B_MammatusAmount, _B_PuffAmount,
                            _B_LayerAmount, _B_CumulusAmount, _B_AltocumulusAmount, _B_SlotCloudDark.rgb, _B_SlotCloudLight.rgb);

                        // Линия смены погоды набегает со стороны горизонта +windDir (откуда дует ветер)
                        // и проходит через зенит к противоположному горизонту.
                        float front = lerp(1.35, -1.35, _BankMix);
                        float s = dot(normalize(dir.xz + float2(0.00001, 0.00001)), windDir);
                        float maskB = smoothstep(front - 0.20, front + 0.20, s);
                        float aA = bank.alpha * (1.0 - maskB);
                        float aB = nextBank.alpha * maskB;
                        float outA = aB + aA * (1.0 - aB);
                        float3 outC = (nextBank.color * aB + bank.color * aA * (1.0 - aB)) / max(outA, 0.0001);
                        bank.alpha = outA;
                        bank.color = outC;
                    }

                    cloudAlpha = bank.alpha;
                    cloudColor = bank.color;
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
