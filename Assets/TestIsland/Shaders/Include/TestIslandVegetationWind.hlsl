#ifndef TI_VEGETATION_WIND_INCLUDED
#define TI_VEGETATION_WIND_INCLUDED

// Глобальные параметры ветра (задаёт TestIslandSkyWeather каждый кадр).
float4 _TI_WindDirection;   // xyz — направление, куда дует ветер (как у облаков и дождя), w — сила
float _TI_WindStrength;     // 0..1, из текущей погоды (groundWind)

// Смещение вершины ветром в object space.
// positionOS — исходная позиция вершины в object space.
// windData — для травы/пшеницы (UV3): x = вес по высоте (0 низ .. 1 верх), y = случайная фаза.
float3 TestIslandApplyVegetationWind(float3 positionOS, float4 windData)
{
    float strength = max(_TI_WindStrength, 0.0);
    if (strength <= 0.0001)
        return positionOS;

    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 windDir = float3(_TI_WindDirection.x, 0.0, _TI_WindDirection.z);
    float dirLen = length(windDir);
    windDir = (dirLen > 0.0001) ? windDir / dirLen : float3(0.0, 0.0, 1.0);

    float weight;
    float phaseSeed;

    if (_WindVertexWeight > 0.5)
    {
        // Меши травы/пшеницы: вес и фаза запечены в UV3 при генерации.
        weight = saturate(windData.x);
        weight *= weight;
        phaseSeed = windData.y;
    }
    else
    {
        // Деревья/кусты/цветы: изгиб растёт с локальной высотой, основание закреплено.
        float h = max(positionOS.y, 0.0);
        float hn = saturate(h / max(_WindHeight, 0.01));
        weight = pow(hn, 1.7);
        phaseSeed = frac((positionWS.x * 0.1371 + positionWS.z * 0.1933) * 0.7);
    }

    if (weight <= 0.0001)
        return positionOS;

    float freq = max(_WindFrequency, 0.01);
    float t = _Time.y * freq;
    float2 dir2 = windDir.xz;
    float2 side2 = float2(-dir2.y, dir2.x);
    float along = dot(positionWS.xz, dir2);
    float across = dot(positionWS.xz, side2);
    float phase = phaseSeed * 6.2831853;

    // Порывы, бегущие по ветру через локацию.
    float gustWave = sin(t * 0.55 - along * 0.055 + phaseSeed * 3.1);
    float gust = 0.42 + 0.58 * (0.5 + 0.5 * gustWave);

    // Основное раскачивание: две несинхронные гармоники.
    float sway = sin(t * 1.15 + phase + along * 0.06) * 0.68
               + sin(t * 1.95 + phase * 1.7 - along * 0.035) * 0.32;

    // Мелкое трепетание листвы/колосьев.
    float flutter = sin(t * 5.1 + phase * 3.3 + along * 0.55 + across * 0.31) * 0.62
                  + sin(t * 7.7 + phase * 5.1 - along * 0.8 + across * 0.47) * 0.38;

    float windPower = pow(strength, 0.90f);
    float bend = _WindAmplitude * weight * windPower;

    float3 offsetWS = windDir * (bend * (0.42 * sway + 0.86 * gust));
    offsetWS += float3(side2.x, 0.0, side2.y) * (bend * _WindFlutter * flutter);
    offsetWS.y -= bend * 0.12 * (0.6 + 0.4 * abs(sway));

    float3 offsetOS = TransformWorldToObjectDir(offsetWS, false);
    return positionOS + offsetOS;
}

#endif // TI_VEGETATION_WIND_INCLUDED
