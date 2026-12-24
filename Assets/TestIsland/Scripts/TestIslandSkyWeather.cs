using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.TestIsland
{
    public enum TestIslandWeatherPreset
    {
        [InspectorName("Ясно — лёгкая вуаль облаков")]
        ClearWispy = 0,
        [InspectorName("Солнечно — тяжёлые белые облака")]
        SunnyCumulus = 1,
        [InspectorName("Пасмурно — серая пелена")]
        Overcast = 2,
        [InspectorName("Дождевые тучи")]
        RainClouds = 3,
        [InspectorName("Гроза — сценарий: вал с горизонта → гроза → вымеобразные")]
        Thunderstorm = 4,
        [InspectorName("Грибной дождь — солнце и пара коротких тучек")]
        MushroomCloud = 5
    }

    /// <summary>
    /// Снимок текущего освещения и атмосферы (день/ночь, закат, пасмурность, дождь, гроза, молния).
    /// Используется туманом, водой и экранными эффектами, чтобы они жили в одной палитре с небом.
    /// </summary>
    public struct TestIslandAtmosphereState
    {
        public Color ambient;
        public Color lightColor;
        public Vector3 lightDirection;
        public float lightIntensity;
        public Color zenith;
        public Color horizon;
        public Color ground;
        public Color sunColor;
        public Color moonColor;
        public Color sunsetGlow;
        public Color sunsetHorizon;
        public Color sunsetZenith;
        public Color fogBase;
        public Color fogColor;
        public Color fogRim;
        public float fogDensity;
        public float dayAmount;
        public float nightAmount;
        public float sunsetAmount;
        public float overcastAmount;
        public float rainAmount;
        public float cloudCoverage;
        public float lightning;
        public float sunElevation;
        public Vector3 windDirection;
        public float windStrength;
    }

    /// <summary>
    /// Управляет процедурным небом (облака, рассветы/закаты, день и ночь, Млечный Путь) и погодой
    /// в сцене TestIsland_Terrain. Смена типов облаков идёт двумя погодными «банками» через шейдер:
    /// старые облака остаются связными и уходят по ветру, новые набегают из-за наветренного горизонта.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class TestIslandSkyWeather : MonoBehaviour
    {
        private static readonly int TiAmbientColorId = Shader.PropertyToID("_TI_AmbientColor");
        private static readonly int TiLightColorId = Shader.PropertyToID("_TI_LightColor");
        private static readonly int TiLightDirectionId = Shader.PropertyToID("_TI_LightDirection");
        private static readonly int TiLightIntensityId = Shader.PropertyToID("_TI_LightIntensity");
        private static readonly int TiSunDirectionId = Shader.PropertyToID("_TI_SunDirection");
        private static readonly int TiZenithColorId = Shader.PropertyToID("_TI_ZenithColor");
        private static readonly int TiHorizonColorId = Shader.PropertyToID("_TI_HorizonColor");
        private static readonly int TiGroundColorId = Shader.PropertyToID("_TI_GroundColor");
        private static readonly int TiSunColorId = Shader.PropertyToID("_TI_SunColor");
        private static readonly int TiMoonColorId = Shader.PropertyToID("_TI_MoonColor");
        private static readonly int TiSunsetGlowColorId = Shader.PropertyToID("_TI_SunsetGlowColor");
        private static readonly int TiSunsetHorizonColorId = Shader.PropertyToID("_TI_SunsetHorizonColor");
        private static readonly int TiSunsetZenithColorId = Shader.PropertyToID("_TI_SunsetZenithColor");
        private static readonly int TiFogBaseColorId = Shader.PropertyToID("_TI_FogBaseColor");
        private static readonly int TiFogColorId = Shader.PropertyToID("_TI_FogColor");
        private static readonly int TiFogRimColorId = Shader.PropertyToID("_TI_FogRimColor");
        private static readonly int TiFogDensityId = Shader.PropertyToID("_TI_FogDensity");
        private static readonly int TiDayAmountId = Shader.PropertyToID("_TI_DayAmount");
        private static readonly int TiNightAmountId = Shader.PropertyToID("_TI_NightAmount");
        private static readonly int TiSunsetAmountId = Shader.PropertyToID("_TI_SunsetAmount");
        private static readonly int TiOvercastAmountId = Shader.PropertyToID("_TI_OvercastAmount");
        private static readonly int TiRainAmountId = Shader.PropertyToID("_TI_RainAmount");
        private static readonly int TiCloudCoverageId = Shader.PropertyToID("_TI_CloudCoverage");
        private static readonly int TiLightningId = Shader.PropertyToID("_TI_Lightning");
        private static readonly int TiWindDirectionId = Shader.PropertyToID("_TI_WindDirection");
        private static readonly int TiWindStrengthId = Shader.PropertyToID("_TI_WindStrength");

        private struct WeatherValues
        {
            public float coverage;
            public float density;
            public float softness;
            public float opacity;
            public float scale;
            public float detail;
            public float cirrus;
            public float silver;
            public float mammatusAmount;
            public float puffAmount;
            public float layerAmount;
            public float cumulusAmount;
            public float altocumulusAmount;
            public float warmthVisibility;
            public float sunVisibility;
            public float sunRayAmount;
            public float sunDim;
            public float ambientMul;
            public float haze;
            public float shadowAmount;
            public float rainAmount;
            public float groundWind;
            public Color cloudDark;
            public Color cloudLight;
            public Color sunsetZenith;
            public Color sunsetHorizon;
            public Color sunsetGlow;
            public Color sunsetAccent;
            public Color sunsetHighCloud;
            public Color sunsetLowCloud;
            public Color sunsetCloudShadow;
            public Color sunsetSun;
            public Color sunsetHaze;

            public static WeatherValues Lerp(WeatherValues a, WeatherValues b, float t)
            {
                WeatherValues r;
                r.coverage = Mathf.Lerp(a.coverage, b.coverage, t);
                r.density = Mathf.Lerp(a.density, b.density, t);
                r.softness = Mathf.Lerp(a.softness, b.softness, t);
                r.opacity = Mathf.Lerp(a.opacity, b.opacity, t);
                r.scale = Mathf.Lerp(a.scale, b.scale, t);
                r.detail = Mathf.Lerp(a.detail, b.detail, t);
                r.cirrus = Mathf.Lerp(a.cirrus, b.cirrus, t);
                r.silver = Mathf.Lerp(a.silver, b.silver, t);
                r.mammatusAmount = Mathf.Lerp(a.mammatusAmount, b.mammatusAmount, t);
                r.puffAmount = Mathf.Lerp(a.puffAmount, b.puffAmount, t);
                r.layerAmount = Mathf.Lerp(a.layerAmount, b.layerAmount, t);
                r.cumulusAmount = Mathf.Lerp(a.cumulusAmount, b.cumulusAmount, t);
                r.altocumulusAmount = Mathf.Lerp(a.altocumulusAmount, b.altocumulusAmount, t);
                r.warmthVisibility = Mathf.Lerp(a.warmthVisibility, b.warmthVisibility, t);
                r.sunVisibility = Mathf.Lerp(a.sunVisibility, b.sunVisibility, t);
                r.sunRayAmount = Mathf.Lerp(a.sunRayAmount, b.sunRayAmount, t);
                r.sunDim = Mathf.Lerp(a.sunDim, b.sunDim, t);
                r.ambientMul = Mathf.Lerp(a.ambientMul, b.ambientMul, t);
                r.haze = Mathf.Lerp(a.haze, b.haze, t);
                r.shadowAmount = Mathf.Lerp(a.shadowAmount, b.shadowAmount, t);
                r.rainAmount = Mathf.Lerp(a.rainAmount, b.rainAmount, t);
                r.groundWind = Mathf.Lerp(a.groundWind, b.groundWind, t);
                r.cloudDark = Color.Lerp(a.cloudDark, b.cloudDark, t);
                r.cloudLight = Color.Lerp(a.cloudLight, b.cloudLight, t);
                r.sunsetZenith = Color.Lerp(a.sunsetZenith, b.sunsetZenith, t);
                r.sunsetHorizon = Color.Lerp(a.sunsetHorizon, b.sunsetHorizon, t);
                r.sunsetGlow = Color.Lerp(a.sunsetGlow, b.sunsetGlow, t);
                r.sunsetAccent = Color.Lerp(a.sunsetAccent, b.sunsetAccent, t);
                r.sunsetHighCloud = Color.Lerp(a.sunsetHighCloud, b.sunsetHighCloud, t);
                r.sunsetLowCloud = Color.Lerp(a.sunsetLowCloud, b.sunsetLowCloud, t);
                r.sunsetCloudShadow = Color.Lerp(a.sunsetCloudShadow, b.sunsetCloudShadow, t);
                r.sunsetSun = Color.Lerp(a.sunsetSun, b.sunsetSun, t);
                r.sunsetHaze = Color.Lerp(a.sunsetHaze, b.sunsetHaze, t);
                return r;
            }
        }

        [Header("Время суток")]
        [InspectorName("Время суток (часы 0–24)")]
        [Range(0f, 24f)]
        public float timeOfDay = 12f;

        [InspectorName("Автоматическое течение времени")]
        public bool autoAdvanceTime = true;

        [InspectorName("Длительность полных суток (сек)")]
        [Min(10f)]
        public float fullDayLengthSeconds = 1800f;

        [InspectorName("Скорость времени")]
        [Range(0f, 20f)]
        public float timeScale = 1f;

        [InspectorName("Максимальная высота солнца (градусы)")]
        [Range(20f, 85f)]
        public float maxSunElevation = 62f;

        [InspectorName("Поворот орбиты солнца (градусы)")]
        [Range(-180f, 180f)]
        public float sunAzimuthOffset = 0f;

        [Header("Погода и облака")]
        [InspectorName("Пресет погоды / облаков")]
        public TestIslandWeatherPreset weather = TestIslandWeatherPreset.SunnyCumulus;

        [InspectorName("Длительность смены погоды (сек)")]
        [Min(0f)]
        public float weatherBlendSeconds = 24f;

        [InspectorName("Фиксировать вариант облаков/заката (0 — авто)")]
        [Tooltip("0 — варианты чередуются автоматически при смене погоды и на новый день; 1–8 — принудительный вариант для отладки.")]
        [Range(0, 8)]
        public int fixedCloudVariant = 0;

        [InspectorName("Смещение покрытия облаков")]
        [Range(-0.5f, 0.5f)]
        public float cloudCoverageOffset = 0f;

        [InspectorName("Непрозрачность облаков (множитель)")]
        [Range(0f, 1.5f)]
        public float cloudOpacityScale = 1f;

        [InspectorName("Плотность облаков (разрежение, 1 = норма)")]
        [Range(0f, 1.5f)]
        public float cloudDensityScale = 1f;

        [InspectorName("Скорость движения облаков")]
        [Range(0f, 4f)]
        public float cloudSpeed = 1f;

        [InspectorName("Локальная изменчивость формы облаков (0–2)")]
        [Range(0f, 2f)]
        public float cloudEvolution = 1f;

        [InspectorName("Направление ветра (откуда дует, градусы)")]
        [Range(0f, 360f)]
        public float windDirection = 25f;

        [InspectorName("Множитель силы ветра (растительность, дождь)")]
        [Tooltip("Кратно усиливает ветер от текущей погоды: качание травы/деревьев и наклон дождя. 1 — базовый ветер, 5 — сильная гроза.")]
        [Range(0.25f, 10f)]
        public float windStrengthMultiplier = 5f;

        [InspectorName("Масштаб облаков")]
        [Range(0.5f, 2f)]
        public float cloudScaleMultiplier = 1f;

        [InspectorName("Экспозиция неба")]
        [Range(0.5f, 2f)]
        public float skyExposure = 1f;

        [InspectorName("Млечный Путь (яркость, ночь; 0 — выкл.)")]
        [Range(0f, 1f)]
        public float milkyWayIntensity = 0.24f;

        [InspectorName("Молнии в грозу")]
        public bool lightningEnabled = true;

        [InspectorName("Ручная вспышка молнии (0–1)")]
        [Range(0f, 1f)]
        public float lightningPreview = 0f;

        [Header("Гроза — отдельное явление (этапы)")]
        [InspectorName("Проигрывать сценарий автоматически в Play Mode")]
        public bool thunderstormAutoPlay = true;

        [InspectorName("Этап сценария (0 — ясно, 0.2 — гроза пришла, 0.45–0.8 — мешочки, 1 — ясно)")]
        [Range(0f, 1f)]
        public float thunderstormProgress = 0f;

        [InspectorName("Длительность сценария (сек)")]
        [Min(10f)]
        public float thunderstormDuration = 160f;

        [InspectorName("Повторять сценарий по кругу")]
        public bool thunderstormLoop = true;

        [Header("Отражения неба в воде / окружении")]
        [InspectorName("Обновлять отражения окружения")]
        public bool updateEnvironmentReflections = true;

        [InspectorName("Интервал обновления отражений (сек)")]
        [Min(0.5f)]
        public float reflectionRefreshInterval = 4f;

        [Header("Ссылки сцены")]
        public Material skyboxMaterial;
        public Light sunLight;

        // --- Внутреннее состояние ---
        private WeatherValues _fromWeather;
        private WeatherValues _targetWeather;
        private WeatherValues _currentWeather;
        private WeatherValues _bankA;
        private WeatherValues _bankB;
        private WeatherValues _previousVisibleBank;
        private float _spatialMix;
        private TestIslandWeatherPreset _lastPreset;
        private float _blendT = 1f;
        private bool _initialized;
        private int _variantCounter;
        private int ActiveVariant => fixedCloudVariant > 0 ? (fixedCloudVariant - 1) : _variantCounter;

        private bool _flashActive;
        private float _flashAge;
        private float _flashTimer = 3f;
        private float _flashValue;

        private float _lastEnvRefreshRealtime;
        private float _lastEnvTimeOfDay = -999f;
        private TestIslandWeatherPreset _lastEnvPreset;
        private bool _envDirty = true;

        private float _appliedRain;
        private float _appliedGroundWind;
        private float _runtimeThunderstormDurationOverride = -1f;
        private TestIslandAtmosphereState _atmosphere;
        private bool _atmosphereReady;
        private TerrainData _wavingTerrainData;
        private float _baseWavingStrength;
        private float _baseWavingAmount;
        private float _baseWavingSpeed;
        private float _lastTerrainWind = -1f;

        // --- Публичные свойства для проверок/отладки ---
        public Material SkyboxMaterial => skyboxMaterial;
        public Light SunLight => sunLight;
        public float CurrentSunElevation => ComputeSunDirection(timeOfDay, maxSunElevation, sunAzimuthOffset).y;
        public float CurrentRainIntensity => Mathf.Clamp01(_appliedRain);
        public float CurrentGroundWind => Mathf.Clamp01(_appliedGroundWind);
        public float CurrentWindStrength => Mathf.Max(0f, _appliedGroundWind * Mathf.Max(0f, windStrengthMultiplier));
        public TestIslandAtmosphereState CurrentAtmosphere => _atmosphere;
        public bool HasAtmosphere => _atmosphereReady;

        /// <summary>
        /// Временная (несериализуемая) длительность сценария грозы для менеджера погоды.
        /// Позволяет вписать грозу в 3–5 минут, не меняя значение в инспекторе. Передайте -1, чтобы вернуть значение инспектора.
        /// </summary>
        public void SetThunderstormRuntimeDuration(float seconds)
        {
            _runtimeThunderstormDurationOverride = seconds;
        }

        /// <summary>Вектор приземного ветра (куда дует) с учётом силы ветра текущей погоды.</summary>
        public Vector3 GetGroundWindVector()
        {
            float rad = windDirection * Mathf.Deg2Rad;
            // Облака в шейдере сносятся в сторону -windDir, туда же дует и приземный ветер.
            return new Vector3(-Mathf.Cos(rad), 0f, -Mathf.Sin(rad)) * (_appliedGroundWind * Mathf.Max(0f, windStrengthMultiplier));
        }

        private void OnEnable()
        {
            EnsureRefs();
            if (!_initialized || !Application.isPlaying)
            {
                _targetWeather = GetPreset(weather, ActiveVariant);
                _fromWeather = _targetWeather;
                _previousVisibleBank = EvaluateWeatherScalar(weather);
                _lastPreset = weather;
                _blendT = 1f;
                _initialized = true;
            }
            _envDirty = true;
            ApplyAll(forceEnvironment: false);
        }

        private void Start()
        {
            EnsureRefs();
            ApplyAll(forceEnvironment: true);
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            if (gameObject == null || !gameObject.scene.IsValid()) return;
            EnsureRefs();
            if (!Application.isPlaying)
            {
                _fromWeather = GetPreset(weather, ActiveVariant);
                _targetWeather = _fromWeather;
                _lastPreset = weather;
                _blendT = 1f;
                _initialized = true;
                ApplyAll(forceEnvironment: false);
            }
        }

        private void Update()
        {
            EnsureRefs();
            float dt = Application.isPlaying ? Time.deltaTime : 0f;

            if (Application.isPlaying)
            {
                bool timeWrapped = false;
                if (autoAdvanceTime)
                {
                    float hoursPerSecond = 24f / Mathf.Max(10f, fullDayLengthSeconds) * timeScale;
                    float previousTime = timeOfDay;
                    timeOfDay = Mathf.Repeat(timeOfDay + dt * hoursPerSecond, 24f);
                    timeWrapped = timeOfDay < previousTime;
                }

                if (weather != _lastPreset)
                {
                    // Старый банк облаков сохраняем как есть — он просто уходит по ветру.
                    _fromWeather = _previousVisibleBank;
                    _variantCounter++;
                    if (weather == TestIslandWeatherPreset.Thunderstorm && thunderstormAutoPlay)
                        thunderstormProgress = 0f;
                    _targetWeather = GetPreset(weather, ActiveVariant);
                    _lastPreset = weather;
                    _blendT = weatherBlendSeconds <= 0.001f ? 1f : 0f;
                    _envDirty = true;
                }
                else if (timeWrapped && !IsMutedWeather(weather))
                {
                    // Новый день — новый вариант облаков/закатной палитры для ясной погоды,
                    // плавно набегающий банком по ветру.
                    _fromWeather = _previousVisibleBank;
                    _variantCounter++;
                    _targetWeather = GetPreset(weather, ActiveVariant);
                    _blendT = weatherBlendSeconds <= 0.001f ? 1f : 0f;
                    _envDirty = true;
                }

                if (_blendT < 1f)
                    _blendT = Mathf.Min(1f, _blendT + dt / Mathf.Max(0.01f, weatherBlendSeconds));

                // Сценарий грозы стартует только после того, как небо сменилось на стартовое «ясно».
                if (weather == TestIslandWeatherPreset.Thunderstorm && thunderstormAutoPlay && _blendT >= 1f)
                {
                    float stormDuration = _runtimeThunderstormDurationOverride > 0f
                        ? _runtimeThunderstormDurationOverride
                        : thunderstormDuration;
                    thunderstormProgress += dt / Mathf.Max(5f, stormDuration);
                    if (thunderstormProgress >= 1f)
                        thunderstormProgress = thunderstormLoop ? Mathf.Repeat(thunderstormProgress, 1f) : 1f;
                }

                UpdateLightning(dt);
            }
            else
            {
                _lastPreset = weather;
                _blendT = 1f;
                _flashValue = 0f;
            }

            ApplyAll(forceEnvironment: false);
        }

        /// <summary>Принудительно применить все параметры (используется при сборке сцены и из инспектора).</summary>
        public void ApplyNow(bool refreshEnvironment = true)
        {
            EnsureRefs();
            _fromWeather = GetPreset(weather, ActiveVariant);
            _targetWeather = _fromWeather;
            _lastPreset = weather;
            _blendT = 1f;
            _initialized = true;
            ApplyAll(forceEnvironment: refreshEnvironment);
        }

        private void EnsureRefs()
        {
            if (skyboxMaterial == null)
                skyboxMaterial = RenderSettings.skybox;
            if (sunLight == null)
            {
                sunLight = RenderSettings.sun;
                if (sunLight == null)
                {
                    var lightGo = GameObject.Find("Directional Light");
                    if (lightGo != null) sunLight = lightGo.GetComponent<Light>();
                }
                if (sunLight == null) sunLight = FindFirstObjectByType<Light>();
            }
        }

        private void UpdateLightning(float dt)
        {
            // Молнии только в грозовой фазе сценария (когда тёмный банк уже накрыл небо).
            bool inStormPhase = weather == TestIslandWeatherPreset.Thunderstorm
                && thunderstormProgress >= 0.19f && thunderstormProgress <= 0.46f;
            if (lightningEnabled && inStormPhase)
            {
                if (!_flashActive)
                {
                    _flashTimer -= dt;
                    if (_flashTimer <= 0f)
                    {
                        _flashTimer = UnityEngine.Random.Range(2.6f, 6.8f);
                        _flashActive = true;
                        _flashAge = 0f;
                    }
                }
                if (_flashActive)
                {
                    _flashAge += dt;
                    float t = _flashAge;
                    float p1 = Mathf.Exp(-t * 13f);
                    float p2 = t > 0.10f ? 0.62f * Mathf.Exp(-(t - 0.10f) * 19f) : 0f;
                    float p3 = t > 0.24f ? 0.35f * Mathf.Exp(-(t - 0.24f) * 16f) : 0f;
                    _flashValue = Mathf.Clamp01(p1 + p2 + p3);
                    if (t > 0.62f)
                    {
                        _flashActive = false;
                        _flashValue = 0f;
                    }
                }
            }
            else
            {
                _flashActive = false;
                _flashValue = 0f;
                _flashTimer = UnityEngine.Random.Range(2.2f, 5.5f);
            }
        }

        private void ComputeBanks(out WeatherValues bankA, out WeatherValues bankB, out float spatialMix, out WeatherValues scalar)
        {
            if (weather == TestIslandWeatherPreset.Thunderstorm)
            {
                EvaluateThunderstorm(thunderstormProgress, out bankA, out bankB, out spatialMix, out scalar);
                // Внешний переход на пресет грозы (из другой погоды) — тоже пространственный, без гонки облаков.
                if (_blendT < 1f)
                {
                    WeatherValues incoming = spatialMix >= 0.5f ? bankB : bankA;
                    bankA = _fromWeather;
                    bankB = incoming;
                    spatialMix = _blendT;
                    scalar = WeatherValues.Lerp(_fromWeather, scalar, Smooth01(_blendT));
                }
            }
            else
            {
                WeatherValues target = GetPreset(weather, ActiveVariant);
                if (_blendT < 1f)
                {
                    bankA = _fromWeather;
                    bankB = target;
                    spatialMix = _blendT;
                    scalar = WeatherValues.Lerp(_fromWeather, target, Smooth01(_blendT));
                }
                else
                {
                    bankA = target;
                    bankB = target;
                    spatialMix = 0f;
                    scalar = target;
                }
            }
        }

        private WeatherValues EvaluateWeatherScalar(TestIslandWeatherPreset preset)
        {
            if (preset == TestIslandWeatherPreset.Thunderstorm)
            {
                EvaluateThunderstorm(thunderstormProgress, out _, out _, out _, out WeatherValues scalar);
                return scalar;
            }
            return GetPreset(preset, ActiveVariant);
        }

        private void ApplyAll(bool forceEnvironment)
        {
            if (skyboxMaterial == null || sunLight == null) return;

            ComputeBanks(out _bankA, out _bankB, out _spatialMix, out _currentWeather);
            WeatherValues w = _currentWeather;
            _appliedRain = Mathf.Clamp01(w.rainAmount);
            _appliedGroundWind = Mathf.Clamp01(w.groundWind);
            _previousVisibleBank = _spatialMix >= 0.5f ? _bankB : _bankA;

            Vector3 sunDir = ComputeSunDirection(timeOfDay, maxSunElevation, sunAzimuthOffset);
            float sunH = sunDir.y;
            Vector3 moonDir = -sunDir;

            bool mutedWeather = IsMutedWeather(weather);
            float coolGate = mutedWeather ? 0f : 1f;
            float dayBase = SmoothStep(-0.15f, 0.12f, sunH);
            float nightAmount = 1f - SmoothStep(-0.16f, 0.05f, sunH);
            float sunsetEnvelope = Mathf.Exp(-(sunH / 0.16f) * (sunH / 0.16f));
            // В пасмурную/дождливую/грозовую погоду тёплая палитра рассвета/заката отключена.
            float warmVisibility = Mathf.Clamp01(w.warmthVisibility * coolGate);
            float sunsetAmount = Mathf.Clamp01(sunsetEnvelope * 1.15f) * warmVisibility;

            // --- Палитра неба ---
            Color dayZenith = new Color(0.15f, 0.39f, 0.78f, 1f);
            Color dayHorizon = new Color(0.62f, 0.80f, 0.95f, 1f);
            Color nightZenith = new Color(0.012f, 0.018f, 0.048f, 1f);
            Color nightHorizon = new Color(0.042f, 0.065f, 0.14f, 1f);

            // Тяжёлая облачная шапка нейтрализует дневную синеву, оставляя серо-синий тон.
            float overcastMix = Mathf.Clamp01(w.layerAmount * Mathf.InverseLerp(0.32f, 0.92f, w.coverage));
            Color overcastZenith = Color.Lerp(w.cloudDark, w.cloudLight, 0.18f) * 0.86f;
            Color overcastHorizon = Color.Lerp(w.cloudDark, w.cloudLight, 0.62f) * 0.94f;
            overcastZenith.a = 1f;
            overcastHorizon.a = 1f;
            dayZenith = Color.Lerp(dayZenith, overcastZenith, overcastMix * 0.92f);
            dayHorizon = Color.Lerp(dayHorizon, overcastHorizon, overcastMix * 0.92f);

            Color zenith = Color.Lerp(nightZenith, dayZenith, dayBase);
            Color horizon = Color.Lerp(nightHorizon, dayHorizon, dayBase);
            zenith = Color.Lerp(zenith, w.sunsetZenith, sunsetAmount * 0.86f);
            horizon = Color.Lerp(horizon, w.sunsetHorizon, sunsetAmount * 0.96f);

            Color ground = Color.Lerp(nightHorizon * 0.85f, new Color(0.50f, 0.60f, 0.68f, 1f), dayBase);
            ground = Color.Lerp(ground, horizon * 0.78f, 0.55f + sunsetAmount * 0.25f);
            ground = Color.Lerp(ground, w.sunsetHaze, sunsetAmount * 0.38f);
            ground.a = 1f;

            Color baseSun = Color.Lerp(
                new Color(1f, 0.96f, 0.88f, 1f),
                new Color(0.76f, 0.81f, 0.89f, 1f),
                mutedWeather ? 0.90f : 0f);
            Color sunColor = Color.Lerp(baseSun, w.sunsetSun, sunsetAmount);
            sunColor.a = 1f;
            Color moonColor = new Color(0.72f, 0.80f, 0.96f, 1f);

            // --- Свет ---
            float sunLightWeight = SmoothStep(-0.02f, 0.22f, sunH);
            float moonLightWeight = SmoothStep(0.02f, 0.22f, -sunH);
            bool useSun = sunLightWeight >= moonLightWeight;
            Vector3 activeLightDir = useSun ? sunDir : moonDir;
            Color lightColor = useSun ? sunColor : moonColor;
            float lightIntensity = useSun
                ? 1.25f * sunLightWeight * w.sunDim
                : 0.26f * moonLightWeight * Mathf.Lerp(0.7f, 1f, w.sunDim);

            float flash = Mathf.Max(_flashValue, lightningPreview);
            if (flash > 0.001f)
            {
                lightIntensity += flash * 0.9f * (useSun ? 1f : 0.6f);
                lightColor = Color.Lerp(lightColor, new Color(0.82f, 0.88f, 1f, 1f), Mathf.Clamp01(flash * 0.8f));
            }

            sunLight.transform.rotation = Quaternion.LookRotation(-activeLightDir.normalized, Vector3.up);
            sunLight.color = lightColor;
            sunLight.intensity = Mathf.Max(0f, lightIntensity);
            // В плотных дождевых/грозовых облаках солнце закрыто — тени отключаем, иначе выглядят неестественно.
            bool castShadows = w.shadowAmount > 0.04f;
            sunLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
            sunLight.shadowStrength = castShadows ? Mathf.Clamp01(w.shadowAmount) : 0f;

            // --- Ambient ---
            Color dayAmbient = new Color(0.55f, 0.60f, 0.68f, 1f);
            Color nightAmbient = new Color(0.11f, 0.15f, 0.25f, 1f);
            Color ambient = Color.Lerp(nightAmbient, dayAmbient, dayBase) * w.ambientMul;
            ambient = Color.Lerp(ambient, Color.Lerp(w.cloudDark, w.cloudLight, 0.35f) * w.ambientMul, overcastMix * 0.30f);
            Color warmAmbient = (w.sunsetHorizon * 0.45f + w.sunsetZenith * 0.10f) * w.ambientMul;
            ambient = Color.Lerp(ambient, warmAmbient, sunsetAmount * 0.28f);
            ambient += new Color(0.45f, 0.55f, 0.80f, 0f) * (flash * 0.55f);
            ambient.a = 1f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            RenderSettings.skybox = skyboxMaterial;
            RenderSettings.sun = sunLight;
            RenderSettings.fog = false;

            // --- Параметры шейдера неба ---
            Material mat = skyboxMaterial;
            SetFloat(mat, "_Exposure", Mathf.Max(0.25f, skyExposure));
            // Скорость движения неба всегда одна — cloudSpeed; погода её не разгоняет и не замедляет.
            SetFloat(mat, "_CloudSpeed", Mathf.Max(0f, cloudSpeed));
            SetFloat(mat, "_CloudEvolution", Mathf.Clamp(cloudEvolution, 0f, 2f));
            SetFloat(mat, "_WindDirection", windDirection);
            SetFloat(mat, "_BankMix", _spatialMix > 0.001f ? Mathf.Clamp01(_spatialMix) : 0f);
            ApplyBank(mat, "A", _bankA, dayBase);
            ApplyBank(mat, "B", _bankB, dayBase);

            SetVector(mat, "_SunDirection", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            SetVector(mat, "_MoonDirection", new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            SetColor(mat, "_SunColor", sunColor);
            SetColor(mat, "_MoonColor", moonColor);
            SetColor(mat, "_ZenithColor", zenith);
            SetColor(mat, "_HorizonColor", horizon);
            SetColor(mat, "_GroundColor", ground);
            SetColor(mat, "_SunsetColor", w.sunsetGlow);
            SetColor(mat, "_SunsetAccentColor", w.sunsetAccent);
            SetColor(mat, "_SunsetHighCloudColor", w.sunsetHighCloud);
            SetColor(mat, "_SunsetLowCloudColor", w.sunsetLowCloud);
            SetColor(mat, "_SunsetCloudShadowColor", w.sunsetCloudShadow);
            SetFloat(mat, "_SunIntensity", Mathf.Lerp(0.75f, 1.1f, dayBase));
            SetFloat(mat, "_SunVisibility", Mathf.Clamp01(w.sunVisibility) * coolGate);
            SetFloat(mat, "_SunRayStrength", Mathf.Clamp(w.sunRayAmount, 0f, 2f) * sunsetAmount * 0.55f);
            SetFloat(mat, "_SunsetAmount", sunsetAmount);
            SetFloat(mat, "_DayAmount", dayBase);
            SetFloat(mat, "_NightAmount", nightAmount);
            // Звёзды/Млечный Путь приглушаем по максимальному покрытию из двух банков.
            float skyCoverage = Mathf.Max(_bankA.coverage, _bankB.coverage) + cloudCoverageOffset;
            SetFloat(mat, "_StarsIntensity", nightAmount * Mathf.Clamp01(1f - skyCoverage * 0.85f) * 1.2f);
            SetFloat(mat, "_MilkyWayIntensity", Mathf.Clamp01(milkyWayIntensity));
            SetFloat(mat, "_HazeStrength", w.haze);
            SetFloat(mat, "_CloudLightning", Mathf.Clamp01(flash));

            // --- Единая атмосфера для тумана, воды и экранных эффектов ---
            PublishAtmosphere(
                ambient, lightColor, activeLightDir, sunDir, lightIntensity,
                zenith, horizon, ground, sunColor, moonColor,
                w.sunsetGlow, w.sunsetHorizon, w.sunsetZenith,
                dayBase, nightAmount, sunsetAmount, overcastMix,
                w.rainAmount, Mathf.Max(_bankA.coverage, _bankB.coverage),
                flash, sunH);

            // --- Отражения окружения для воды ---
            if (Application.isPlaying && updateEnvironmentReflections)
            {
                bool timeChanged = Mathf.Abs(timeOfDay - _lastEnvTimeOfDay) > 0.2f;
                if (timeChanged || weather != _lastEnvPreset)
                    _envDirty = true;

                float now = Time.unscaledTime;
                bool stormEventActive = weather == TestIslandWeatherPreset.Thunderstorm && thunderstormAutoPlay;
                bool periodicRefresh = (autoAdvanceTime || stormEventActive)
                    && now - _lastEnvRefreshRealtime >= Mathf.Max(0.5f, reflectionRefreshInterval);
                if (_envDirty || forceEnvironment || periodicRefresh)
                {
                    RefreshEnvironment();
                    _lastEnvRefreshRealtime = now;
                    _lastEnvTimeOfDay = timeOfDay;
                    _lastEnvPreset = weather;
                    _envDirty = false;
                }
            }
        }

        private void ApplyBank(Material mat, string prefix, WeatherValues bank, float dayBase)
        {
            SetFloat(mat, "_" + prefix + "_CloudCoverage", bank.coverage + cloudCoverageOffset);
            SetFloat(mat, "_" + prefix + "_CloudDensity", Mathf.Max(0f, bank.density * cloudDensityScale));
            SetFloat(mat, "_" + prefix + "_CloudSoftness", bank.softness);
            SetFloat(mat, "_" + prefix + "_CloudOpacity", Mathf.Clamp01(bank.opacity * cloudOpacityScale));
            SetFloat(mat, "_" + prefix + "_CloudScale", Mathf.Max(0.05f, bank.scale * cloudScaleMultiplier));
            SetFloat(mat, "_" + prefix + "_CloudDetail", bank.detail);
            SetFloat(mat, "_" + prefix + "_CirrusAmount", Mathf.Clamp01(bank.cirrus));
            SetFloat(mat, "_" + prefix + "_SilverLining", bank.silver);
            SetFloat(mat, "_" + prefix + "_MammatusAmount", Mathf.Clamp01(bank.mammatusAmount));
            SetFloat(mat, "_" + prefix + "_PuffAmount", Mathf.Clamp01(bank.puffAmount));
            SetFloat(mat, "_" + prefix + "_LayerAmount", Mathf.Clamp01(bank.layerAmount));
            SetFloat(mat, "_" + prefix + "_CumulusAmount", Mathf.Clamp01(bank.cumulusAmount));
            SetFloat(mat, "_" + prefix + "_AltocumulusAmount", Mathf.Clamp01(bank.altocumulusAmount));
            SetColor(mat, "_" + prefix + "_SlotCloudDark", MultiplyRgb(bank.cloudDark, Mathf.Lerp(0.16f, 1f, dayBase)));
            SetColor(mat, "_" + prefix + "_SlotCloudLight", MultiplyRgb(bank.cloudLight, Mathf.Lerp(0.17f, 1f, dayBase)) + new Color(0.025f, 0.032f, 0.055f, 0f) * (1f - dayBase));
        }

        private void PublishAtmosphere(
            Color ambient, Color lightColor, Vector3 lightDirection, Vector3 sunDirection, float lightIntensity,
            Color zenith, Color horizon, Color ground, Color sunColor, Color moonColor,
            Color sunsetGlow, Color sunsetHorizon, Color sunsetZenith,
            float dayAmount, float nightAmount, float sunsetAmount, float overcastAmount,
            float rainAmount, float cloudCoverage, float lightning, float sunElevation)
        {
            overcastAmount = Mathf.Clamp01(overcastAmount);
            rainAmount = Mathf.Clamp01(rainAmount);
            cloudCoverage = Mathf.Clamp01(cloudCoverage);
            lightning = Mathf.Clamp01(lightning);

            // Туман: приглушённое серо-зелёное альбедо (не молочно-белое), освещаемое текущим
            // ambient + основным светом (солнце/луна/молния). Ночью он автоматически тёмный,
            // в пасмурность/дождь — серее и плотнее, на закате получает тёплый контровой свет.
            float gloom = Mathf.Max(overcastAmount, rainAmount);
            Color fogBaseDay = new Color(0.40f, 0.47f, 0.45f, 1f);
            Color fogBaseGloom = new Color(0.32f, 0.35f, 0.37f, 1f);
            Color fogBase = Color.Lerp(fogBaseDay, fogBaseGloom, gloom);
            fogBase.a = 1f;

            Color fogLight = ambient * 0.84f + lightColor * (lightIntensity * 0.20f);
            Color fogColor = new Color(
                fogBase.r * fogLight.r,
                fogBase.g * fogLight.g,
                fogBase.b * fogLight.b,
                1f);

            // Ночью контровой ореол почти не светится (только слабый лунный край),
            // днём/на закате/в грозу — работает в полную силу.
            float rimVisibility = Mathf.Clamp01(Mathf.Max(dayAmount, sunsetAmount));
            Color fogRim = lightColor * (lightIntensity * Mathf.Lerp(0.10f, 0.35f, rimVisibility) + 0.004f)
                + sunsetGlow * (sunsetAmount * 0.22f);
            fogRim.a = 1f;
            float fogDensity = Mathf.Lerp(1f, 1.30f, gloom);

            // Ветер: направление совпадает с дрейфом облаков и наклоном дождя
            // (GetGroundWindVector возвращает вектор «куда дует»).
            float windStrength = Mathf.Max(0f, _appliedGroundWind * Mathf.Max(0f, windStrengthMultiplier));
            float windRad = windDirection * Mathf.Deg2Rad;
            Vector3 windTo = new Vector3(-Mathf.Cos(windRad), 0f, -Mathf.Sin(windRad));

            _atmosphere = new TestIslandAtmosphereState
            {
                ambient = ambient,
                lightColor = lightColor,
                lightDirection = lightDirection,
                lightIntensity = lightIntensity,
                zenith = zenith,
                horizon = horizon,
                ground = ground,
                sunColor = sunColor,
                moonColor = moonColor,
                sunsetGlow = sunsetGlow,
                sunsetHorizon = sunsetHorizon,
                sunsetZenith = sunsetZenith,
                fogBase = fogBase,
                fogColor = fogColor,
                fogRim = fogRim,
                fogDensity = fogDensity,
                dayAmount = Mathf.Clamp01(dayAmount),
                nightAmount = Mathf.Clamp01(nightAmount),
                sunsetAmount = Mathf.Clamp01(sunsetAmount),
                overcastAmount = overcastAmount,
                rainAmount = rainAmount,
                cloudCoverage = cloudCoverage,
                lightning = lightning,
                sunElevation = sunElevation,
                windDirection = windTo,
                windStrength = windStrength
            };
            _atmosphereReady = true;

            Shader.SetGlobalColor(TiAmbientColorId, ambient);
            Shader.SetGlobalColor(TiLightColorId, lightColor);
            Shader.SetGlobalVector(TiLightDirectionId, new Vector4(lightDirection.x, lightDirection.y, lightDirection.z, 0f));
            Shader.SetGlobalFloat(TiLightIntensityId, lightIntensity);
            Shader.SetGlobalVector(TiSunDirectionId, new Vector4(sunDirection.x, sunDirection.y, sunDirection.z, 0f));
            Shader.SetGlobalColor(TiZenithColorId, zenith);
            Shader.SetGlobalColor(TiHorizonColorId, horizon);
            Shader.SetGlobalColor(TiGroundColorId, ground);
            Shader.SetGlobalColor(TiSunColorId, sunColor);
            Shader.SetGlobalColor(TiMoonColorId, moonColor);
            Shader.SetGlobalColor(TiSunsetGlowColorId, sunsetGlow);
            Shader.SetGlobalColor(TiSunsetHorizonColorId, sunsetHorizon);
            Shader.SetGlobalColor(TiSunsetZenithColorId, sunsetZenith);
            Shader.SetGlobalColor(TiFogBaseColorId, fogBase);
            Shader.SetGlobalColor(TiFogColorId, fogColor);
            Shader.SetGlobalColor(TiFogRimColorId, fogRim);
            Shader.SetGlobalFloat(TiFogDensityId, fogDensity);
            Shader.SetGlobalFloat(TiDayAmountId, _atmosphere.dayAmount);
            Shader.SetGlobalFloat(TiNightAmountId, _atmosphere.nightAmount);
            Shader.SetGlobalFloat(TiSunsetAmountId, _atmosphere.sunsetAmount);
            Shader.SetGlobalFloat(TiOvercastAmountId, overcastAmount);
            Shader.SetGlobalFloat(TiRainAmountId, rainAmount);
            Shader.SetGlobalFloat(TiCloudCoverageId, cloudCoverage);
            Shader.SetGlobalFloat(TiLightningId, lightning);
            Shader.SetGlobalVector(TiWindDirectionId, new Vector4(windTo.x, 0f, windTo.z, windStrength));
            Shader.SetGlobalFloat(TiWindStrengthId, windStrength);
            UpdateTerrainGrassWind(windStrength);
        }

        private void UpdateTerrainGrassWind(float windStrength)
        {
            if (!Application.isPlaying) return;
            if (_wavingTerrainData == null)
            {
                Terrain terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
                if (terrain == null || terrain.terrainData == null) return;
                _wavingTerrainData = terrain.terrainData;
                _baseWavingStrength = _wavingTerrainData.wavingGrassStrength;
                _baseWavingAmount = _wavingTerrainData.wavingGrassAmount;
                _baseWavingSpeed = _wavingTerrainData.wavingGrassSpeed;
                if (_baseWavingStrength <= 0.0001f) _baseWavingStrength = 0.5f;
                if (_baseWavingAmount <= 0.0001f) _baseWavingAmount = 0.5f;
                if (_baseWavingSpeed <= 0.0001f) _baseWavingSpeed = 0.5f;
            }
            if (Mathf.Abs(windStrength - _lastTerrainWind) < 0.01f) return;
            _lastTerrainWind = windStrength;
            // Встроенная трава Terrain: сильнее колышется в дождь/грозу, спокойнее в ясную погоду.
            // Множитель ветра может дать >1 — для Terrain ограничиваем шкалу 0..1.
            float t = Mathf.Clamp01(windStrength);
            _wavingTerrainData.wavingGrassStrength = _baseWavingStrength * Mathf.Lerp(0.45f, 1.45f, t);
            _wavingTerrainData.wavingGrassAmount = _baseWavingAmount * Mathf.Lerp(0.50f, 1.35f, t);
            _wavingTerrainData.wavingGrassSpeed = _baseWavingSpeed * Mathf.Lerp(0.70f, 1.55f, t);
        }

        private void RestoreTerrainGrassWind()
        {
            if (_wavingTerrainData != null)
            {
                _wavingTerrainData.wavingGrassStrength = _baseWavingStrength;
                _wavingTerrainData.wavingGrassAmount = _baseWavingAmount;
                _wavingTerrainData.wavingGrassSpeed = _baseWavingSpeed;
            }
            _lastTerrainWind = -1f;
        }

        private void OnDisable()
        {
            RestoreTerrainGrassWind();
        }

        private void RefreshEnvironment()
        {
            try
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
                RenderSettings.reflectionIntensity = 1f;
                RenderSettings.reflectionBounces = 1;
                DynamicGI.UpdateEnvironment();
            }
            catch (Exception)
            {
                // В некоторых режимах редактора обновление окружения может быть недоступно — не ломаем сцену.
            }
        }

        private static Vector3 ComputeSunDirection(float time, float maxElevationDeg, float azimuthOffsetDeg)
        {
            float theta = (time - 6f) / 12f * Mathf.PI;
            float maxElev = Mathf.Clamp(maxElevationDeg, 20f, 85f) * Mathf.Deg2Rad;
            float sinEm = Mathf.Sin(maxElev);
            float cosEm = Mathf.Cos(maxElev);
            Vector3 d = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta) * sinEm, -Mathf.Sin(theta) * cosEm);
            d = Quaternion.Euler(0f, azimuthOffsetDeg, 0f) * d.normalized;
            return d.normalized;
        }

        private static bool IsMutedWeather(TestIslandWeatherPreset preset)
        {
            return preset == TestIslandWeatherPreset.Overcast
                || preset == TestIslandWeatherPreset.RainClouds
                || preset == TestIslandWeatherPreset.Thunderstorm;
        }

        private static WeatherValues GetPreset(TestIslandWeatherPreset preset, int variant)
        {
            WeatherValues w = default;
            switch (preset)
            {
                case TestIslandWeatherPreset.ClearWispy:
                    return MakeClearWispy(variant);

                case TestIslandWeatherPreset.Overcast:
                    w.coverage = 0.88f;
                    w.density = 1.15f;
                    w.softness = 0.42f;
                    w.opacity = 0.98f;
                    w.scale = 0.40f;
                    w.detail = 0.36f;
                    w.cirrus = 0.0f;
                    w.silver = 0.16f;
                    w.layerAmount = 1f;
                    w.cumulusAmount = 0f;
                    w.altocumulusAmount = 0f;
                    w.warmthVisibility = 0f;
                    w.sunVisibility = 0f;
                    w.sunRayAmount = 0f;
                    w.sunDim = 0.55f;
                    w.ambientMul = 0.76f;
                    w.haze = 0.58f;
                    w.shadowAmount = 1f;
                    w.rainAmount = 0f;
                    w.groundWind = 0.22f;
                    w.cloudDark = new Color(0.35f, 0.38f, 0.42f, 1f);
                    w.cloudLight = new Color(0.63f, 0.66f, 0.69f, 1f);
                    SetColdPalette(ref w);
                    break;

                case TestIslandWeatherPreset.RainClouds:
                    w.coverage = 0.99f;
                    w.density = 1.35f;
                    w.softness = 0.34f;
                    w.opacity = 1.0f;
                    w.scale = 0.35f;
                    w.detail = 0.48f;
                    w.cirrus = 0.0f;
                    w.silver = 0.22f;
                    w.layerAmount = 1f;
                    w.cumulusAmount = 0f;
                    w.altocumulusAmount = 0f;
                    w.warmthVisibility = 0f;
                    w.sunVisibility = 0f;
                    w.sunRayAmount = 0f;
                    w.sunDim = 0.40f;
                    w.ambientMul = 0.60f;
                    w.haze = 0.72f;
                    w.shadowAmount = 0f;
                    w.rainAmount = 0.75f;
                    w.groundWind = 0.45f;
                    w.cloudDark = new Color(0.20f, 0.23f, 0.28f, 1f);
                    w.cloudLight = new Color(0.47f, 0.50f, 0.56f, 1f);
                    SetColdPalette(ref w);
                    break;

                case TestIslandWeatherPreset.Thunderstorm:
                    return ThunderStorm();

                case TestIslandWeatherPreset.MushroomCloud:
                    return MakeMushroomCloud(variant);

                default: // SunnyCumulus
                    return MakeSunnyCumulus(variant);
            }
            return w;
        }

        // =====================================================================
        // Ясная и солнечная погода: несколько наборов облачных сценариев,
        // чтобы небо не выглядело одинаковым при каждом «ясно»/«солнечно».
        // =====================================================================

        private static WeatherValues MakeClearWispy(int variant)
        {
            WeatherValues w = default;
            int v = ((variant % 4) + 4) % 4;
            switch (v)
            {
                case 0: // Перистые пряди (cirrus fibratus)
                    w.coverage = 0.48f;
                    w.density = 0.78f;
                    w.softness = 0.32f;
                    w.opacity = 0.78f;
                    w.scale = 0.48f;
                    w.detail = 0.45f;
                    w.cirrus = 0.95f;
                    w.altocumulusAmount = 0.04f;
                    w.layerAmount = 0f;
                    w.cumulusAmount = 0f;
                    w.silver = 0.55f;
                    w.sunRayAmount = 0.35f;
                    w.haze = 0.20f;
                    w.groundWind = 0.05f;
                    w.cloudDark = new Color(0.66f, 0.74f, 0.88f, 1f);
                    w.cloudLight = new Color(1.0f, 0.99f, 0.98f, 1f);
                    ApplyWarmPalette(ref w, 2);
                    break;

                case 1: // Перисто-кучевая / высококучевая рябь
                    w.coverage = 0.44f;
                    w.density = 0.85f;
                    w.softness = 0.20f;
                    w.opacity = 0.86f;
                    w.scale = 0.52f;
                    w.detail = 0.65f;
                    w.cirrus = 0.16f;
                    w.altocumulusAmount = 0.95f;
                    w.layerAmount = 0f;
                    w.cumulusAmount = 0f;
                    w.silver = 0.65f;
                    w.sunRayAmount = 0.25f;
                    w.haze = 0.20f;
                    w.groundWind = 0.06f;
                    w.cloudDark = new Color(0.45f, 0.54f, 0.68f, 1f);
                    w.cloudLight = new Color(1.0f, 0.98f, 0.95f, 1f);
                    ApplyWarmPalette(ref w, 1);
                    break;

                case 2: // Тонкая высокая вуаль и отдельные пряди
                    w.coverage = 0.36f;
                    w.density = 0.55f;
                    w.softness = 0.42f;
                    w.opacity = 0.58f;
                    w.scale = 0.40f;
                    w.detail = 0.42f;
                    w.cirrus = 0.62f;
                    w.altocumulusAmount = 0.08f;
                    w.layerAmount = 0.42f;
                    w.cumulusAmount = 0f;
                    w.silver = 0.35f;
                    w.sunRayAmount = 0.18f;
                    w.haze = 0.34f;
                    w.groundWind = 0.03f;
                    w.cloudDark = new Color(0.72f, 0.76f, 0.88f, 1f);
                    w.cloudLight = new Color(1.0f, 0.98f, 0.99f, 1f);
                    ApplyWarmPalette(ref w, 3);
                    break;

                default: // 3 — разрозненные высококучевые хлопья и редкие кучевые
                    w.coverage = 0.38f;
                    w.density = 0.90f;
                    w.softness = 0.18f;
                    w.opacity = 0.86f;
                    w.scale = 0.50f;
                    w.detail = 0.70f;
                    w.cirrus = 0.22f;
                    w.altocumulusAmount = 0.80f;
                    w.layerAmount = 0.04f;
                    w.cumulusAmount = 0.18f;
                    w.silver = 0.65f;
                    w.sunRayAmount = 0.25f;
                    w.haze = 0.18f;
                    w.groundWind = 0.05f;
                    w.cloudDark = new Color(0.42f, 0.52f, 0.68f, 1f);
                    w.cloudLight = new Color(1.0f, 0.98f, 0.94f, 1f);
                    ApplyWarmPalette(ref w, 4);
                    break;
            }

            w.sunDim = 1.0f;
            w.ambientMul = 1.0f;
            w.shadowAmount = 1f;
            w.rainAmount = 0f;
            w.sunVisibility = 1f;
            return w;
        }

        private static WeatherValues MakeSunnyCumulus(int variant)
        {
            WeatherValues w = default;
            int v = ((variant % 4) + 4) % 4;
            switch (v)
            {
                case 0: // Отдельные кучевые облака хорошей погоды
                    w.coverage = 0.40f;
                    w.density = 1.0f;
                    w.softness = 0.16f;
                    w.opacity = 0.95f;
                    w.scale = 0.46f;
                    w.detail = 0.78f;
                    w.cirrus = 0.08f;
                    w.altocumulusAmount = 0.02f;
                    w.layerAmount = 0.02f;
                    w.cumulusAmount = 1.0f;
                    w.silver = 0.85f;
                    w.sunRayAmount = 0.45f;
                    w.haze = 0.22f;
                    w.groundWind = 0.08f;
                    w.cloudDark = new Color(0.46f, 0.55f, 0.68f, 1f);
                    w.cloudLight = new Color(1.0f, 0.99f, 0.96f, 1f);
                    ApplyWarmPalette(ref w, 5);
                    break;

                case 1: // Кучевые и высокие перистые пряди над ними
                    w.coverage = 0.42f;
                    w.density = 0.95f;
                    w.softness = 0.20f;
                    w.opacity = 0.92f;
                    w.scale = 0.48f;
                    w.detail = 0.80f;
                    w.cirrus = 0.50f;
                    w.altocumulusAmount = 0.12f;
                    w.layerAmount = 0f;
                    w.cumulusAmount = 0.90f;
                    w.silver = 0.80f;
                    w.sunRayAmount = 0.65f;
                    w.haze = 0.22f;
                    w.groundWind = 0.08f;
                    w.cloudDark = new Color(0.43f, 0.50f, 0.63f, 1f);
                    w.cloudLight = new Color(1.0f, 0.98f, 0.95f, 1f);
                    ApplyWarmPalette(ref w, 0);
                    break;

                case 2: // Высококучевые «стада» и кучевые
                    w.coverage = 0.44f;
                    w.density = 0.90f;
                    w.softness = 0.18f;
                    w.opacity = 0.90f;
                    w.scale = 0.50f;
                    w.detail = 0.76f;
                    w.cirrus = 0.18f;
                    w.altocumulusAmount = 0.88f;
                    w.layerAmount = 0f;
                    w.cumulusAmount = 0.62f;
                    w.silver = 0.75f;
                    w.sunRayAmount = 0.30f;
                    w.haze = 0.20f;
                    w.groundWind = 0.07f;
                    w.cloudDark = new Color(0.44f, 0.50f, 0.64f, 1f);
                    w.cloudLight = new Color(1.0f, 0.98f, 0.94f, 1f);
                    ApplyWarmPalette(ref w, 1);
                    break;

                default: // 3 — кучевая гряда, слоистые прослойки и высокие перья
                    w.coverage = 0.48f;
                    w.density = 1.05f;
                    w.softness = 0.22f;
                    w.opacity = 0.93f;
                    w.scale = 0.52f;
                    w.detail = 0.80f;
                    w.cirrus = 0.12f;
                    w.altocumulusAmount = 0.18f;
                    w.layerAmount = 0.28f;
                    w.cumulusAmount = 0.86f;
                    w.silver = 0.75f;
                    w.sunRayAmount = 0.35f;
                    w.haze = 0.24f;
                    w.groundWind = 0.09f;
                    w.cloudDark = new Color(0.42f, 0.49f, 0.61f, 1f);
                    w.cloudLight = new Color(1.0f, 0.98f, 0.94f, 1f);
                    ApplyWarmPalette(ref w, 6);
                    break;
            }

            w.sunDim = 1.0f;
            w.ambientMul = 1.0f;
            w.shadowAmount = 1f;
            w.rainAmount = 0f;
            w.sunVisibility = 1f;
            return w;
        }

        private static WeatherValues MakeMushroomCloud(int variant)
        {
            // Короткий «грибной дождь»: солнечно, ясно и пара небольших тёмных дождевых тучек.
            WeatherValues w = default;
            w.coverage = 0.04f;
            w.density = 0.30f;
            w.softness = 0.22f;
            w.opacity = 0.95f;
            w.scale = 0.64f;
            w.detail = 0.55f;
            w.cirrus = 0.08f;
            w.altocumulusAmount = 0f;
            w.layerAmount = 0f;
            w.cumulusAmount = 0.12f;
            w.puffAmount = 1f;
            w.silver = 0.55f;
            w.warmthVisibility = 1f;
            w.sunVisibility = 1f;
            w.sunRayAmount = 1.0f;
            w.sunDim = 1.0f;
            w.ambientMul = 1.0f;
            w.haze = 0.16f;
            w.shadowAmount = 1f;
            w.rainAmount = 0.22f;
            w.groundWind = 0.10f;
            w.cloudDark = new Color(0.12f, 0.15f, 0.24f, 1f);
            w.cloudLight = new Color(0.82f, 0.87f, 0.95f, 1f);
            ApplyWarmPalette(ref w, 0);
            return w;
        }

        // Тёплые палитры рассветов/закатов, собранные по разнообразным референсам:
        // от золота с тёмной сине-серой грядой и кораллово-оранжевых закатов до
        // розово-малиновых высот, пастельной лаванды и багрового пера на синем.
        private static void ApplyWarmPalette(ref WeatherValues w, int index)
        {
            w.warmthVisibility = 1f;
            switch (index)
            {
                case 0: // Золото + тёмная сине-серая гряда
                    w.sunsetZenith = new Color(0.03f, 0.07f, 0.20f, 1f);
                    w.sunsetHorizon = new Color(1.0f, 0.42f, 0.10f, 1f);
                    w.sunsetGlow = new Color(1.0f, 0.68f, 0.22f, 1f);
                    w.sunsetAccent = new Color(0.86f, 0.20f, 0.10f, 1f);
                    w.sunsetHighCloud = new Color(1.0f, 0.55f, 0.30f, 1f);
                    w.sunsetLowCloud = new Color(1.0f, 0.46f, 0.12f, 1f);
                    w.sunsetCloudShadow = new Color(0.11f, 0.14f, 0.26f, 1f);
                    w.sunsetSun = new Color(1.0f, 0.82f, 0.45f, 1f);
                    w.sunsetHaze = new Color(0.85f, 0.40f, 0.18f, 1f);
                    break;

                case 1: // Кораллово-оранжевый закат с фиолетовыми тенями
                    w.sunsetZenith = new Color(0.14f, 0.13f, 0.48f, 1f);
                    w.sunsetHorizon = new Color(1.0f, 0.35f, 0.12f, 1f);
                    w.sunsetGlow = new Color(1.0f, 0.56f, 0.18f, 1f);
                    w.sunsetAccent = new Color(0.92f, 0.12f, 0.24f, 1f);
                    w.sunsetHighCloud = new Color(1.0f, 0.30f, 0.32f, 1f);
                    w.sunsetLowCloud = new Color(1.0f, 0.38f, 0.10f, 1f);
                    w.sunsetCloudShadow = new Color(0.16f, 0.13f, 0.40f, 1f);
                    w.sunsetSun = new Color(1.0f, 0.68f, 0.32f, 1f);
                    w.sunsetHaze = new Color(0.90f, 0.36f, 0.24f, 1f);
                    break;

                case 2: // Розово-малиновые высокие облака
                    w.sunsetZenith = new Color(0.18f, 0.16f, 0.55f, 1f);
                    w.sunsetHorizon = new Color(1.0f, 0.38f, 0.52f, 1f);
                    w.sunsetGlow = new Color(1.0f, 0.70f, 0.56f, 1f);
                    w.sunsetAccent = new Color(0.86f, 0.10f, 0.42f, 1f);
                    w.sunsetHighCloud = new Color(1.0f, 0.18f, 0.48f, 1f);
                    w.sunsetLowCloud = new Color(1.0f, 0.46f, 0.38f, 1f);
                    w.sunsetCloudShadow = new Color(0.24f, 0.15f, 0.46f, 1f);
                    w.sunsetSun = new Color(1.0f, 0.84f, 0.72f, 1f);
                    w.sunsetHaze = new Color(0.92f, 0.44f, 0.58f, 1f);
                    break;

                case 3: // Пастельные розово-лавандовые небеса
                    w.sunsetZenith = new Color(0.40f, 0.35f, 0.78f, 1f);
                    w.sunsetHorizon = new Color(1.0f, 0.62f, 0.76f, 1f);
                    w.sunsetGlow = new Color(1.0f, 0.78f, 0.84f, 1f);
                    w.sunsetAccent = new Color(0.84f, 0.28f, 0.64f, 1f);
                    w.sunsetHighCloud = new Color(1.0f, 0.46f, 0.72f, 1f);
                    w.sunsetLowCloud = new Color(1.0f, 0.58f, 0.68f, 1f);
                    w.sunsetCloudShadow = new Color(0.42f, 0.32f, 0.62f, 1f);
                    w.sunsetSun = new Color(1.0f, 0.84f, 0.88f, 1f);
                    w.sunsetHaze = new Color(0.94f, 0.60f, 0.80f, 1f);
                    break;

                case 4: // Багровое облачное перо на глубоком синем
                    w.sunsetZenith = new Color(0.02f, 0.07f, 0.34f, 1f);
                    w.sunsetHorizon = new Color(0.98f, 0.38f, 0.14f, 1f);
                    w.sunsetGlow = new Color(1.0f, 0.56f, 0.22f, 1f);
                    w.sunsetAccent = new Color(0.88f, 0.06f, 0.10f, 1f);
                    w.sunsetHighCloud = new Color(1.0f, 0.12f, 0.12f, 1f);
                    w.sunsetLowCloud = new Color(1.0f, 0.38f, 0.12f, 1f);
                    w.sunsetCloudShadow = new Color(0.08f, 0.09f, 0.32f, 1f);
                    w.sunsetSun = new Color(1.0f, 0.78f, 0.44f, 1f);
                    w.sunsetHaze = new Color(0.82f, 0.25f, 0.18f, 1f);
                    break;

                case 5: // Золотая полоса на бирюзово-голубом небе
                    w.sunsetZenith = new Color(0.02f, 0.22f, 0.60f, 1f);
                    w.sunsetHorizon = new Color(1.0f, 0.54f, 0.16f, 1f);
                    w.sunsetGlow = new Color(1.0f, 0.74f, 0.28f, 1f);
                    w.sunsetAccent = new Color(0.94f, 0.30f, 0.10f, 1f);
                    w.sunsetHighCloud = new Color(1.0f, 0.64f, 0.30f, 1f);
                    w.sunsetLowCloud = new Color(1.0f, 0.52f, 0.16f, 1f);
                    w.sunsetCloudShadow = new Color(0.08f, 0.24f, 0.46f, 1f);
                    w.sunsetSun = new Color(1.0f, 0.83f, 0.48f, 1f);
                    w.sunsetHaze = new Color(0.86f, 0.54f, 0.28f, 1f);
                    break;

                default: // 6 — сдержанный сине-серый вечер с коралловой полосой
                    w.sunsetZenith = new Color(0.10f, 0.18f, 0.42f, 1f);
                    w.sunsetHorizon = new Color(0.84f, 0.44f, 0.38f, 1f);
                    w.sunsetGlow = new Color(0.95f, 0.56f, 0.40f, 1f);
                    w.sunsetAccent = new Color(0.58f, 0.22f, 0.38f, 1f);
                    w.sunsetHighCloud = new Color(0.86f, 0.40f, 0.50f, 1f);
                    w.sunsetLowCloud = new Color(0.94f, 0.48f, 0.34f, 1f);
                    w.sunsetCloudShadow = new Color(0.12f, 0.17f, 0.34f, 1f);
                    w.sunsetSun = new Color(0.95f, 0.76f, 0.58f, 1f);
                    w.sunsetHaze = new Color(0.72f, 0.44f, 0.44f, 1f);
                    break;
            }
        }

        // Пасмурно/дождь/гроза: тёплый закат полностью выключен,
        // палитра остаётся нейтральной серо-синей.
        private static void SetColdPalette(ref WeatherValues w)
        {
            w.warmthVisibility = 0f;
            w.sunsetZenith = new Color(0.20f, 0.25f, 0.33f, 1f);
            w.sunsetHorizon = new Color(0.46f, 0.50f, 0.56f, 1f);
            w.sunsetGlow = new Color(0.55f, 0.58f, 0.63f, 1f);
            w.sunsetAccent = new Color(0.32f, 0.36f, 0.43f, 1f);
            w.sunsetHighCloud = new Color(0.55f, 0.59f, 0.66f, 1f);
            w.sunsetLowCloud = new Color(0.50f, 0.54f, 0.60f, 1f);
            w.sunsetCloudShadow = new Color(0.18f, 0.21f, 0.27f, 1f);
            w.sunsetSun = new Color(0.78f, 0.82f, 0.88f, 1f);
            w.sunsetHaze = new Color(0.46f, 0.50f, 0.56f, 1f);
        }

        // Сценарий грозы: спокойное ясное небо → тёмный банк облаков набегает с горизонта
        // → гроза с дождём/ветром/молниями → вымеобразные облака → прояснение.
        // В переходах банки меняются пространственно (без глобального перегона/морфа облаков),
        // скорость движения неба всё время равна cloudSpeed.
        private static void EvaluateThunderstorm(float progress, out WeatherValues bankA, out WeatherValues bankB, out float spatialMix, out WeatherValues scalar)
        {
            float p = Mathf.Clamp01(progress);
            WeatherValues calm = ThunderCalm();
            WeatherValues storm = ThunderStorm();
            WeatherValues mammatus = ThunderMammatus();

            if (p < 0.04f)
            {
                bankA = calm; bankB = calm; spatialMix = 0f; scalar = calm; return;
            }
            if (p < 0.19f)
            {
                float local = (p - 0.04f) / 0.15f;
                bankA = calm; bankB = storm; spatialMix = local; scalar = WeatherValues.Lerp(calm, storm, Smooth01(local)); return;
            }
            if (p < 0.44f)
            {
                bankA = storm; bankB = storm; spatialMix = 0f; scalar = storm; return;
            }
            if (p < 0.59f)
            {
                float local = (p - 0.44f) / 0.15f;
                bankA = storm; bankB = mammatus; spatialMix = local; scalar = WeatherValues.Lerp(storm, mammatus, Smooth01(local)); return;
            }
            if (p < 0.85f)
            {
                bankA = mammatus; bankB = mammatus; spatialMix = 0f; scalar = mammatus; return;
            }
            if (p < 1f)
            {
                float local = (p - 0.85f) / 0.15f;
                bankA = mammatus; bankB = calm; spatialMix = local; scalar = WeatherValues.Lerp(mammatus, calm, Smooth01(local)); return;
            }
            bankA = calm; bankB = calm; spatialMix = 0f; scalar = calm;
        }

        private static WeatherValues ThunderCalm()
        {
            WeatherValues w = default;
            w.coverage = 0.14f;
            w.density = 0.55f;
            w.softness = 0.24f;
            w.opacity = 0.86f;
            w.scale = 0.62f;
            w.detail = 0.55f;
            w.cirrus = 0.30f;
            w.silver = 0.80f;
            w.layerAmount = 1f;
            w.cumulusAmount = 0f;
            w.altocumulusAmount = 0f;
            w.warmthVisibility = 0f;
            w.sunVisibility = 0.65f;
            w.sunRayAmount = 0f;
            w.sunDim = 1.0f;
            w.ambientMul = 1.0f;
            w.haze = 0.16f;
            w.shadowAmount = 1f;
            w.rainAmount = 0f;
            w.groundWind = 0f;
            w.cloudDark = new Color(0.72f, 0.80f, 0.90f, 1f);
            w.cloudLight = new Color(1.0f, 0.99f, 0.97f, 1f);
            SetColdPalette(ref w);
            return w;
        }

        private static WeatherValues ThunderStorm()
        {
            WeatherValues w = default;
            w.coverage = 1.06f;
            w.density = 1.50f;
            w.softness = 0.24f;
            w.opacity = 1.0f;
            w.scale = 0.30f;
            w.detail = 0.70f;
            w.cirrus = 0.0f;
            w.silver = 0.30f;
            w.layerAmount = 1f;
            w.cumulusAmount = 0f;
            w.altocumulusAmount = 0f;
            w.warmthVisibility = 0f;
            w.sunVisibility = 0f;
            w.sunRayAmount = 0f;
            w.sunDim = 0.28f;
            w.ambientMul = 0.47f;
            w.haze = 0.80f;
            w.shadowAmount = 0f;
            w.rainAmount = 1.0f;
            w.groundWind = 1.0f;
            w.cloudDark = new Color(0.09f, 0.10f, 0.16f, 1f);
            w.cloudLight = new Color(0.33f, 0.36f, 0.47f, 1f);
            SetColdPalette(ref w);
            return w;
        }

        private static WeatherValues ThunderMammatus()
        {
            WeatherValues w = default;
            w.coverage = 0.46f;
            w.density = 0.90f;
            w.softness = 0.22f;
            w.opacity = 0.92f;
            w.scale = 0.46f;
            w.detail = 0.60f;
            w.cirrus = 0.03f;
            w.silver = 0.42f;
            w.mammatusAmount = 1f;
            w.layerAmount = 1f;
            w.cumulusAmount = 0f;
            w.altocumulusAmount = 0f;
            w.warmthVisibility = 0f;
            w.sunVisibility = 0f;
            w.sunRayAmount = 0f;
            w.sunDim = 0.78f;
            w.ambientMul = 0.84f;
            w.haze = 0.44f;
            w.shadowAmount = 0.40f;
            w.rainAmount = 0.12f;
            w.groundWind = 0.28f;
            w.cloudDark = new Color(0.20f, 0.23f, 0.31f, 1f);
            w.cloudLight = new Color(0.62f, 0.67f, 0.74f, 1f);
            SetColdPalette(ref w);
            return w;
        }

        private static Color MultiplyRgb(Color c, float m)
        {
            return new Color(c.r * m, c.g * m, c.b * m, c.a);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static void SetFloat(Material m, string name, float v)
        {
            if (m != null && m.HasProperty(name)) m.SetFloat(name, v);
        }

        private static void SetColor(Material m, string name, Color c)
        {
            if (m != null && m.HasProperty(name)) m.SetColor(name, c);
        }

        private static void SetVector(Material m, string name, Vector4 v)
        {
            if (m != null && m.HasProperty(name)) m.SetVector(name, v);
        }
    }
}
