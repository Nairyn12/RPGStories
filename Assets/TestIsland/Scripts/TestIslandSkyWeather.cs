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
        [InspectorName("Грозовые тучи")]
        Thunderstorm = 4
    }

    /// <summary>
    /// Управляет процедурным небом (облака, рассветы/закаты, день и ночь) и погодой в сцене TestIsland_Terrain.
    /// Все основные параметры доступны из инспектора; в Play Mode пресеты погоды меняются плавно.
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
            public float speed;
            public float silver;
            public float sunDim;
            public float ambientMul;
            public float haze;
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
                r.speed = Mathf.Lerp(a.speed, b.speed, t);
                r.silver = Mathf.Lerp(a.silver, b.silver, t);
                r.sunDim = Mathf.Lerp(a.sunDim, b.sunDim, t);
                r.ambientMul = Mathf.Lerp(a.ambientMul, b.ambientMul, t);
                r.haze = Mathf.Lerp(a.haze, b.haze, t);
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
        public bool autoAdvanceTime = false;

        [InspectorName("Длительность полных суток (сек)")]
        [Min(10f)]
        public float fullDayLengthSeconds = 600f;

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

        [InspectorName("Плавность смены погоды (сек)")]
        [Min(0f)]
        public float weatherBlendSeconds = 4f;

        [InspectorName("Смещение покрытия облаков")]
        [Range(-0.5f, 0.5f)]
        public float cloudCoverageOffset = 0f;

        [InspectorName("Множитель плотности облаков")]
        [Range(0f, 1.5f)]
        public float cloudOpacityScale = 1f;

        [InspectorName("Скорость ветра / облаков")]
        [Range(0f, 4f)]
        public float cloudSpeed = 1f;

        [InspectorName("Направление ветра (градусы)")]
        [Range(0f, 360f)]
        public float windDirection = 25f;

        [InspectorName("Масштаб облаков")]
        [Range(0.5f, 2f)]
        public float cloudScaleMultiplier = 1f;

        [InspectorName("Экспозиция неба")]
        [Range(0.5f, 2f)]
        public float skyExposure = 1f;

        [InspectorName("Молнии в грозу")]
        public bool lightningEnabled = true;

        [InspectorName("Ручная вспышка молнии (0–1)")]
        [Range(0f, 1f)]
        public float lightningPreview = 0f;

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
        private WeatherValues _currentWeather;
        private WeatherValues _fromWeather;
        private WeatherValues _targetWeather;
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

        // --- Публичные свойства для проверок/отладки ---
        public Material SkyboxMaterial => skyboxMaterial;
        public Light SunLight => sunLight;
        public float CurrentSunElevation => ComputeSunDirection(timeOfDay, maxSunElevation, sunAzimuthOffset).y;

        private void OnEnable()
        {
            EnsureRefs();
            if (!_initialized || !Application.isPlaying)
            {
                _currentWeather = GetPreset(weather);
                _fromWeather = _currentWeather;
                _targetWeather = _currentWeather;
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
                _currentWeather = GetPreset(weather);
                _fromWeather = _currentWeather;
                _targetWeather = _currentWeather;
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
                    _fromWeather = _currentWeather;
                    _targetWeather = GetPreset(weather);
                    _lastPreset = weather;
                    _blendT = weatherBlendSeconds <= 0.001f ? 1f : 0f;
                    _envDirty = true;
                }
                if (_blendT < 1f)
                {
                    _blendT = Mathf.Min(1f, _blendT + dt / Mathf.Max(0.01f, weatherBlendSeconds));
                    _currentWeather = WeatherValues.Lerp(_fromWeather, _targetWeather, Smooth01(_blendT));
                }
                else
                {
                    _currentWeather = GetPreset(weather);
                }

                UpdateLightning(dt);
            }
            else
            {
                _currentWeather = GetPreset(weather);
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
            _currentWeather = GetPreset(weather);
            _fromWeather = _currentWeather;
            _targetWeather = _currentWeather;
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
            if (lightningEnabled && weather == TestIslandWeatherPreset.Thunderstorm)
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

        private void ApplyAll(bool forceEnvironment)
        {
            if (skyboxMaterial == null || sunLight == null) return;
            WeatherValues w = _currentWeather;

            float sunH = 0f;
            Vector3 sunDir = ComputeSunDirection(timeOfDay, maxSunElevation, sunAzimuthOffset);
            sunH = sunDir.y;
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
            sunLight.shadows = LightShadows.Soft;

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
            SetFloat(mat, "_CloudCoverage", w.coverage + cloudCoverageOffset);
            SetFloat(mat, "_CloudDensity", w.density);
            SetFloat(mat, "_CloudSoftness", w.softness);
            SetFloat(mat, "_CloudOpacity", Mathf.Clamp01(w.opacity * cloudOpacityScale));
            SetFloat(mat, "_CloudScale", Mathf.Max(0.05f, w.scale * cloudScaleMultiplier));
            SetFloat(mat, "_CloudDetail", w.detail);
            SetFloat(mat, "_CirrusAmount", Mathf.Clamp01(w.cirrus));
            SetFloat(mat, "_CloudSpeed", Mathf.Max(0f, cloudSpeed));
            SetFloat(mat, "_WindDirection", windDirection);
            SetFloat(mat, "_SilverLining", w.silver);
            SetColor(mat, "_SlotCloudDark", MultiplyRgb(w.cloudDark, Mathf.Lerp(0.16f, 1f, dayBase)));
            SetColor(mat, "_SlotCloudLight", MultiplyRgb(w.cloudLight, Mathf.Lerp(0.17f, 1f, dayBase)) + new Color(0.025f, 0.032f, 0.055f, 0f) * (1f - dayBase));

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
            SetFloat(mat, "_StarsIntensity", nightAmount * Mathf.Clamp01(1f - (w.coverage + cloudCoverageOffset) * 0.85f) * 1.2f);
            SetFloat(mat, "_HazeStrength", w.haze);
            SetFloat(mat, "_CloudLightning", Mathf.Clamp01(flash));

            // --- Отражения окружения для воды ---
            if (Application.isPlaying && updateEnvironmentReflections)
            {
                bool timeChanged = Mathf.Abs(timeOfDay - _lastEnvTimeOfDay) > 0.2f;
                if (timeChanged || weather != _lastEnvPreset)
                {
                    _envDirty = true;
                }
                float now = Time.unscaledTime;
                if (_envDirty || forceEnvironment || (autoAdvanceTime && now - _lastEnvRefreshRealtime >= Mathf.Max(0.5f, reflectionRefreshInterval)))
                {
                    RefreshEnvironment();
                    _lastEnvRefreshRealtime = now;
                    _lastEnvTimeOfDay = timeOfDay;
                    _lastEnvPreset = weather;
                    _envDirty = false;
                }
            }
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
            WeatherValues w;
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
                    w.speed = 0.75f;
                    w.silver = 0.55f;
                    w.sunDim = 1.0f;
                    w.ambientMul = 1.0f;
                    w.haze = 0.24f;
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
                    w.speed = 0.85f;
                    w.silver = 0.16f;
                    w.sunDim = 0.55f;
                    w.ambientMul = 0.76f;
                    w.haze = 0.58f;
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
                    w.speed = 1.15f;
                    w.silver = 0.22f;
                    w.sunDim = 0.40f;
                    w.ambientMul = 0.60f;
                    w.haze = 0.72f;
                    w.cloudDark = new Color(0.20f, 0.23f, 0.28f, 1f);
                    w.cloudLight = new Color(0.47f, 0.50f, 0.56f, 1f);
                    break;

                case TestIslandWeatherPreset.Thunderstorm:
                    w.coverage = 1.10f;
                    w.density = 1.5f;
                    w.softness = 0.26f;
                    w.opacity = 1.0f;
                    w.scale = 0.30f;
                    w.detail = 0.62f;
                    w.cirrus = 0.0f;
                    w.speed = 1.45f;
                    w.silver = 0.26f;
                    w.sunDim = 0.30f;
                    w.ambientMul = 0.48f;
                    w.haze = 0.82f;
                    w.cloudDark = new Color(0.11f, 0.12f, 0.18f, 1f);
                    w.cloudLight = new Color(0.34f, 0.37f, 0.47f, 1f);
                    break;

                default: // SunnyCumulus
                    w.coverage = 0.43f;
                    w.density = 1.0f;
                    w.softness = 0.16f;
                    w.opacity = 0.95f;
                    w.scale = 0.55f;
                    w.detail = 0.78f;
                    w.cirrus = 0.16f;
                    w.speed = 1.0f;
                    w.silver = 0.85f;
                    w.sunDim = 1.0f;
                    w.ambientMul = 1.0f;
                    w.haze = 0.28f;
                    w.cloudDark = new Color(0.48f, 0.57f, 0.68f, 1f);
                    w.cloudLight = new Color(1.0f, 0.99f, 0.96f, 1f);
                    break;
            }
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
