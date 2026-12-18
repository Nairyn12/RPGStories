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
    /// Управляет процедурным небом (облака, рассветы/закаты, день и ночь, Млечный Путь) и погодой
    /// в сцене TestIsland_Terrain. Смена типов облаков идёт двумя погодными «банками» через шейдер:
    /// старые облака остаются связными и уходят по ветру, новые набегают из-за наветренного горизонта.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class TestIslandSkyWeather : MonoBehaviour
    {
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
            public float sunDim;
            public float ambientMul;
            public float haze;
            public float shadowAmount;
            public float rainAmount;
            public float groundWind;
            public Color cloudDark;
            public Color cloudLight;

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
                r.sunDim = Mathf.Lerp(a.sunDim, b.sunDim, t);
                r.ambientMul = Mathf.Lerp(a.ambientMul, b.ambientMul, t);
                r.haze = Mathf.Lerp(a.haze, b.haze, t);
                r.shadowAmount = Mathf.Lerp(a.shadowAmount, b.shadowAmount, t);
                r.rainAmount = Mathf.Lerp(a.rainAmount, b.rainAmount, t);
                r.groundWind = Mathf.Lerp(a.groundWind, b.groundWind, t);
                r.cloudDark = Color.Lerp(a.cloudDark, b.cloudDark, t);
                r.cloudLight = Color.Lerp(a.cloudLight, b.cloudLight, t);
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

        // --- Публичные свойства для проверок/отладки ---
        public Material SkyboxMaterial => skyboxMaterial;
        public Light SunLight => sunLight;
        public float CurrentSunElevation => ComputeSunDirection(timeOfDay, maxSunElevation, sunAzimuthOffset).y;
        public float CurrentRainIntensity => Mathf.Clamp01(_appliedRain);
        public float CurrentGroundWind => Mathf.Clamp01(_appliedGroundWind);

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
            return new Vector3(-Mathf.Cos(rad), 0f, -Mathf.Sin(rad)) * _appliedGroundWind;
        }

        private void OnEnable()
        {
            EnsureRefs();
            if (!_initialized || !Application.isPlaying)
            {
                _targetWeather = GetPreset(weather);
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
                _fromWeather = GetPreset(weather);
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
                if (autoAdvanceTime)
                {
                    float hoursPerSecond = 24f / Mathf.Max(10f, fullDayLengthSeconds) * timeScale;
                    timeOfDay = Mathf.Repeat(timeOfDay + dt * hoursPerSecond, 24f);
                }

                if (weather != _lastPreset)
                {
                    // Старый банк облаков сохраняем как есть — он просто уходит по ветру.
                    _fromWeather = _previousVisibleBank;
                    if (weather == TestIslandWeatherPreset.Thunderstorm && thunderstormAutoPlay)
                        thunderstormProgress = 0f;
                    _targetWeather = GetPreset(weather);
                    _lastPreset = weather;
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
            _fromWeather = GetPreset(weather);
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
                WeatherValues target = GetPreset(weather);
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
            return GetPreset(preset);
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

            float dayBase = SmoothStep(-0.15f, 0.12f, sunH);
            float nightAmount = 1f - SmoothStep(-0.16f, 0.05f, sunH);
            float sunsetAmount = Mathf.Exp(-(sunH / 0.16f) * (sunH / 0.16f));

            // --- Палитра неба ---
            Color dayZenith = new Color(0.15f, 0.39f, 0.78f, 1f);
            Color dayHorizon = new Color(0.62f, 0.80f, 0.95f, 1f);
            Color nightZenith = new Color(0.012f, 0.018f, 0.048f, 1f);
            Color nightHorizon = new Color(0.042f, 0.065f, 0.14f, 1f);
            Color sunsetZenith = new Color(0.20f, 0.25f, 0.48f, 1f);
            Color sunsetHorizon = new Color(1.0f, 0.50f, 0.24f, 1f);

            Color zenith = Color.Lerp(nightZenith, dayZenith, dayBase);
            Color horizon = Color.Lerp(nightHorizon, dayHorizon, dayBase);
            zenith = Color.Lerp(zenith, sunsetZenith, sunsetAmount * 0.55f);
            horizon = Color.Lerp(horizon, sunsetHorizon, sunsetAmount * 0.70f);

            Color ground = Color.Lerp(nightHorizon * 0.85f, new Color(0.50f, 0.60f, 0.68f, 1f), dayBase);
            ground = Color.Lerp(ground, horizon * 0.78f, 0.55f + sunsetAmount * 0.25f);

            float warm = Mathf.Clamp01(1f - Mathf.Clamp01(sunH / 0.5f));
            Color sunColor = Color.Lerp(new Color(1f, 0.96f, 0.88f, 1f), new Color(1f, 0.55f, 0.30f, 1f), warm);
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
            SetColor(mat, "_SunsetColor", new Color(1.0f, 0.42f, 0.18f, 1f));
            SetFloat(mat, "_SunIntensity", Mathf.Lerp(0.75f, 1.1f, dayBase));
            SetFloat(mat, "_SunsetAmount", sunsetAmount);
            SetFloat(mat, "_DayAmount", dayBase);
            SetFloat(mat, "_NightAmount", nightAmount);
            // Звёзды/Млечный Путь приглушаем по максимальному покрытию из двух банков.
            float skyCoverage = Mathf.Max(_bankA.coverage, _bankB.coverage) + cloudCoverageOffset;
            SetFloat(mat, "_StarsIntensity", nightAmount * Mathf.Clamp01(1f - skyCoverage * 0.85f) * 1.2f);
            SetFloat(mat, "_MilkyWayIntensity", Mathf.Clamp01(milkyWayIntensity));
            SetFloat(mat, "_HazeStrength", w.haze);
            SetFloat(mat, "_CloudLightning", Mathf.Clamp01(flash));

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
            SetColor(mat, "_" + prefix + "_SlotCloudDark", MultiplyRgb(bank.cloudDark, Mathf.Lerp(0.16f, 1f, dayBase)));
            SetColor(mat, "_" + prefix + "_SlotCloudLight", MultiplyRgb(bank.cloudLight, Mathf.Lerp(0.17f, 1f, dayBase)) + new Color(0.025f, 0.032f, 0.055f, 0f) * (1f - dayBase));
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

        private static WeatherValues GetPreset(TestIslandWeatherPreset preset)
        {
            WeatherValues w = default;
            switch (preset)
            {
                case TestIslandWeatherPreset.ClearWispy:
                    w.coverage = 0.10f;
                    w.density = 0.35f;
                    w.softness = 0.30f;
                    w.opacity = 0.72f;
                    w.scale = 0.62f;
                    w.detail = 0.42f;
                    w.cirrus = 0.92f;
                    w.silver = 0.55f;
                    w.sunDim = 1.0f;
                    w.ambientMul = 1.0f;
                    w.haze = 0.24f;
                    w.shadowAmount = 1f;
                    w.rainAmount = 0f;
                    w.groundWind = 0.04f;
                    w.cloudDark = new Color(0.72f, 0.80f, 0.90f, 1f);
                    w.cloudLight = new Color(1.0f, 0.99f, 0.97f, 1f);
                    break;

                case TestIslandWeatherPreset.Overcast:
                    w.coverage = 0.88f;
                    w.density = 1.15f;
                    w.softness = 0.42f;
                    w.opacity = 0.98f;
                    w.scale = 0.40f;
                    w.detail = 0.36f;
                    w.cirrus = 0.0f;
                    w.silver = 0.16f;
                    w.sunDim = 0.55f;
                    w.ambientMul = 0.76f;
                    w.haze = 0.58f;
                    w.shadowAmount = 1f;
                    w.rainAmount = 0f;
                    w.groundWind = 0.22f;
                    w.cloudDark = new Color(0.35f, 0.38f, 0.42f, 1f);
                    w.cloudLight = new Color(0.63f, 0.66f, 0.69f, 1f);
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
                    w.sunDim = 0.40f;
                    w.ambientMul = 0.60f;
                    w.haze = 0.72f;
                    w.shadowAmount = 0f;
                    w.rainAmount = 0.75f;
                    w.groundWind = 0.45f;
                    w.cloudDark = new Color(0.20f, 0.23f, 0.28f, 1f);
                    w.cloudLight = new Color(0.47f, 0.50f, 0.56f, 1f);
                    break;

                case TestIslandWeatherPreset.Thunderstorm:
                    return ThunderStorm();

                case TestIslandWeatherPreset.MushroomCloud:
                    // Короткий «грибной дождь»: солнечно, ясно и пара небольших тёмных дождевых тучек.
                    w.coverage = 0.02f;
                    w.density = 0.30f;
                    w.softness = 0.22f;
                    w.opacity = 0.95f;
                    w.scale = 0.64f;
                    w.detail = 0.55f;
                    w.cirrus = 0.10f;
                    w.silver = 0.55f;
                    w.puffAmount = 1f;
                    w.sunDim = 1.0f;
                    w.ambientMul = 1.0f;
                    w.haze = 0.16f;
                    w.shadowAmount = 1f;
                    w.rainAmount = 0.22f;
                    w.groundWind = 0.10f;
                    w.cloudDark = new Color(0.12f, 0.15f, 0.24f, 1f);
                    w.cloudLight = new Color(0.82f, 0.87f, 0.95f, 1f);
                    break;

                default: // SunnyCumulus
                    w.coverage = 0.43f;
                    w.density = 1.0f;
                    w.softness = 0.16f;
                    w.opacity = 0.95f;
                    w.scale = 0.55f;
                    w.detail = 0.78f;
                    w.cirrus = 0.16f;
                    w.silver = 0.85f;
                    w.sunDim = 1.0f;
                    w.ambientMul = 1.0f;
                    w.haze = 0.28f;
                    w.shadowAmount = 1f;
                    w.rainAmount = 0f;
                    w.groundWind = 0.08f;
                    w.cloudDark = new Color(0.48f, 0.57f, 0.68f, 1f);
                    w.cloudLight = new Color(1.0f, 0.99f, 0.96f, 1f);
                    break;
            }
            return w;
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
            w.sunDim = 1.0f;
            w.ambientMul = 1.0f;
            w.haze = 0.16f;
            w.shadowAmount = 1f;
            w.rainAmount = 0f;
            w.groundWind = 0f;
            w.cloudDark = new Color(0.72f, 0.80f, 0.90f, 1f);
            w.cloudLight = new Color(1.0f, 0.99f, 0.97f, 1f);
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
            w.sunDim = 0.28f;
            w.ambientMul = 0.47f;
            w.haze = 0.80f;
            w.shadowAmount = 0f;
            w.rainAmount = 1.0f;
            w.groundWind = 1.0f;
            w.cloudDark = new Color(0.09f, 0.10f, 0.16f, 1f);
            w.cloudLight = new Color(0.33f, 0.36f, 0.47f, 1f);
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
            w.sunDim = 0.78f;
            w.ambientMul = 0.84f;
            w.haze = 0.44f;
            w.shadowAmount = 0.40f;
            w.rainAmount = 0.12f;
            w.groundWind = 0.28f;
            w.cloudDark = new Color(0.24f, 0.25f, 0.35f, 1f);
            w.cloudLight = new Color(0.76f, 0.68f, 0.70f, 1f);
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
