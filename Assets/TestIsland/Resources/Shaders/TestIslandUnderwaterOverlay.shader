Shader "TestIsland/UnderwaterOverlay"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _SkyTint ("Sky Tint", Color) = (0.35, 0.58, 0.78, 1)
        _FogTint ("Fog Tint", Color) = (0.25, 0.42, 0.5, 1)
        _DeepTint ("Deep Tint", Color) = (0.03, 0.08, 0.11, 1)
        _Depth01 ("Depth01", Range(0, 1)) = 0
        _Murk ("Murk", Range(0, 1)) = 0.5
        _TimeX ("Time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _SkyTint;
            fixed4 _FogTint;
            fixed4 _DeepTint;
            float _Depth01;
            float _Murk;
            float _TimeX;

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
                float v = 0.0;
                v += ValueNoise(p) * 0.55;
                p = p * 2.03 + float2(13.7, 7.1);
                v += ValueNoise(p) * 0.30;
                p = p * 2.01 + float2(5.3, 17.9);
                v += ValueNoise(p) * 0.15;
                return v;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float depth = saturate(_Depth01);
                float2 p = i.uv * 2.0 - 1.0;

                float n = Fbm(i.uv * float2(2.4, 3.2) + float2(_TimeX * 0.027, -_TimeX * 0.019));
                float n2 = Fbm(i.uv * float2(5.0, 2.7) + float2(-_TimeX * 0.04, _TimeX * 0.031));

                float3 sky = _SkyTint.rgb;
                float3 fog = _FogTint.rgb;
                float3 deep = _DeepTint.rgb;

                // Чем глубже, тем сильнее цвет уходит от цвета неба к тёмной глубокой воде.
                float3 col = lerp(sky * 0.92, deep, pow(depth, 0.75));
                col = lerp(col, fog * 0.32, 0.15 + 0.30 * depth);
                col *= 0.80 + 0.35 * n;

                // Лёгкие блики/каустика у поверхности, пропадающие с глубиной.
                float caustic = pow(saturate(1.0 - abs(sin(i.uv.x * 11.0 + _TimeX * 0.35 + n2 * 3.0))), 8.0);
                col += sky * caustic * 0.10 * (1.0 - depth) * (1.0 - depth);

                // Виньетка и затемнение к краям — мутная толща воды.
                float vignette = saturate(1.0 - dot(p, p) * 0.42);
                col *= lerp(0.52, 1.0, vignette);
                col *= lerp(1.0, 0.62, depth);

                float alpha = lerp(0.34, 0.94, pow(depth, 0.65));
                alpha += (n - 0.5) * 0.18;
                alpha += (n2 - 0.5) * 0.10 * _Murk;
                alpha += (1.0 - vignette) * 0.22;
                alpha = saturate(alpha);

                return fixed4(saturate(col), alpha);
            }
            ENDCG
        }
    }
    Fallback Off
}
