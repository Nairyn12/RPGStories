using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Менеджер облачного неба и погоды для TestIsland_Terrain:
    /// - в Play Mode сам меняет типы облаков по циклу (его можно выключить и выбирать пресеты вручную);
    /// - вызывает дождь/ливень по текущему состоянию неба (интенсивность осадков TestIslandSkyWeather);
    /// - включает оптимизированный дождь (один ParticleSystem вокруг камеры) и намокание поверхностей
    ///   (временно подменяет материалы на облегчённые runtime-копии с повышенным smoothness и затемнением).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TestIslandWeatherManager : MonoBehaviour
    {
        [Serializable]
        public struct WeatherWeightEntry
        {
            [InspectorName("Тип погоды / облака")]
            public TestIslandWeatherPreset preset;
            [InspectorName("Вес (относительный шанс)")]
            [Min(0f)] public float weight;
        }

        [Header("Ссылки сцены")]
        public TestIslandSkyWeather skyWeather;
        public ParticleSystem rainSystem;
        public ParticleSystem footstepSplashSystem;

        [Header("Автосмена погоды по времени суток (случайная, Play Mode)")]
        [InspectorName("Автоматически менять погоду по времени суток")]
        public bool autoCycleWeather = true;

        [InspectorName("Макс. смен погоды за день (0–3)")]
        [Range(0, 3)]
        public int maxChangesDay = 3;

        [InspectorName("Макс. смен погоды за ночь (0–3)")]
        [Range(0, 3)]
        public int maxChangesNight = 3;

        [InspectorName("Минимальная длительность одной погоды (сек)")]
        [Min(5f)]
        public float minWeatherSegmentSeconds = 60f;

        [InspectorName("Гроза: мин. длительность (сек)")]
        [Min(10f)]
        public float thunderstormMinSeconds = 180f;

        [InspectorName("Гроза: макс. длительность (сек)")]
        [Min(10f)]
        public float thunderstormMaxSeconds = 300f;

        [InspectorName("Дождь: мин. длительность (сек)")]
        [Min(10f)]
        public float rainMinSeconds = 300f;

        [InspectorName("Дождь: макс. длительность (сек)")]
        [Min(10f)]
        public float rainMaxSeconds = 540f;

        [InspectorName("Seed (0 — случайно каждый запуск)")]
        public int randomSeed = 0;

        [Header("Веса вероятностей типов погоды (солнечно преобладает)")]
        [InspectorName("Вероятности пресетов")]
        public WeatherWeightEntry[] weatherWeights;

        [Header("Дождь (один оптимизированный ParticleSystem)")]
        [InspectorName("Максимальная эмиссия капель (частиц/сек)")]
        [Min(10f)]
        public float maxRainEmission = 1200f;

        [InspectorName("Максимум капель дождя одновременно")]
        [Min(16)]
        public int maxRainParticles = 1100;

        [InspectorName("Скорость падения капель (м/с)")]
        [Min(5f)]
        public float rainFallSpeed = 22f;

        [InspectorName("Снос дождя ветром (м/с при ветре 1)")]
        [Min(0f)]
        public float rainWindSlant = 10f;

        [InspectorName("Высота эмиттера дождя над камерой (м)")]
        public float rainEmitterHeight = 10f;

        [InspectorName("Сглаживание интенсивности дождя")]
        [Range(0.1f, 10f)]
        public float rainResponseSpeed = 2.5f;

        [Header("Намокание поверхностей")]
        [InspectorName("Включить эффект намокания")]
        public bool wetSurfacesEnabled = true;

        [InspectorName("Сила эффекта намокания (0–1)")]
        [Range(0f, 1f)]
        public float wetnessStrength = 0.78f;

        [InspectorName("Время намокания (сек)")]
        [Min(0.1f)]
        public float wetnessBuildTime = 4.5f;

        [InspectorName("Время высыхания (сек)")]
        [Min(0.1f)]
        public float wetnessDryTime = 16f;

        [InspectorName("Целевой smoothness мокрых материалов")]
        [Range(0f, 1f)]
        public float wetMaterialSmoothness = 0.78f;

        [InspectorName("Целевой metallic мокрых материалов")]
        [Range(0f, 1f)]
        public float wetMaterialMetallic = 0.08f;

        [InspectorName("Затемнение мокрых материалов (1 = без)")]
        [Range(0.4f, 1f)]
        public float wetDarkening = 0.72f;

        [InspectorName("Целевой smoothness мокрого террейна")]
        [Range(0f, 1f)]
        public float wetTerrainSmoothness = 0.62f;

        [InspectorName("Затемнение мокрого террейна (1 = без)")]
        [Range(0.4f, 1f)]
        public float wetTerrainDarkening = 0.68f;

        [Header("Брызги из-под ног по мокрой поверхности")]
        [InspectorName("Включить брызги от шагов")]
        public bool footstepSplashEnabled = true;

        [InspectorName("Порог влажности для брызг (0–1)")]
        [Range(0f, 1f)]
        public float footstepSplashWetnessThreshold = 0.18f;

        [InspectorName("Дистанция между шагами (м)")]
        [Min(0.3f)]
        public float footstepStepDistance = 0.85f;

        public float CurrentRainIntensity => _rainIntensity;
        public float CurrentWetness => _wetness;
        public int WetMaterialCount => _wetMaterials != null ? _wetMaterials.Count : 0;

        private sealed class WetMaterialInfo
        {
            public Material clone;
            public Color baseColor;
            public float baseSmoothness;
            public float baseMetallic;
        }

        private sealed class RendererWetBinding
        {
            public Renderer renderer;
            public Material[] originalMaterials;
        }

        private sealed class TerrainWetBinding
        {
            public Terrain terrain;
            public TerrainData data;
            public TerrainLayer[] layers;
            public float[] originalSmoothness;
            public float[] originalMetallic;
            public TerrainLayerSmoothnessSource[] originalSmoothnessSource;
            public Color[] originalSpecular;
            public Material originalMaterial;
            public Material wetMaterial;
            public Color originalMaterialColor;
        }

        private const float WetnessApplyThreshold = 0.015f;

        private float _rainIntensity;
        private float _wetness;
        private float _appliedWetness = -1f;
        private float _appliedRain = -1f;
        private Vector3 _appliedWind;

        private bool _rainPlaying;
        private bool _runtimeActive;
        private ParticleSystemRenderer _rainRenderer;
        private ParticleSystemRenderer _splashRenderer;
        private Transform _followTarget;

        private Transform _playerTransform;
        private Rigidbody _playerRigidbody;
        private Transform _playerRoot;
        private Vector3 _lastPlayerPos;
        private float _splashStepAccum;

        private readonly Dictionary<Material, WetMaterialInfo> _materialMap = new Dictionary<Material, WetMaterialInfo>();
        private readonly List<WetMaterialInfo> _wetMaterials = new List<WetMaterialInfo>();
        private readonly List<RendererWetBinding> _rendererBindings = new List<RendererWetBinding>();
        private readonly List<TerrainWetBinding> _terrainBindings = new List<TerrainWetBinding>();

        private struct ScheduledSegment
        {
            public TestIslandWeatherPreset preset;
            public float endU;
            public float durationSeconds;
        }

        private readonly List<ScheduledSegment> _schedule = new List<ScheduledSegment>();
        private bool _hasSchedule;
        private bool _scheduleIsDay;
        private float _scheduleStartU;
        private float _lastScheduleUp;
        private int _currentSegmentIndex;
        private TestIslandWeatherPreset _lastManagedPreset;
        private System.Random _rng;

        private void Start()
        {
            if (!Application.isPlaying) return;
            EnsureRefs();
            if (skyWeather == null || rainSystem == null) return;

            _runtimeActive = true;
            InitRain();
            InitSplash();
            InitWetness();
            InitScheduler();
        }

        private void OnDisable()
        {
            if (!_runtimeActive) return;
            _runtimeActive = false;
            RestoreWetness();
            if (_rainRenderer != null) _rainRenderer.enabled = false;
            if (rainSystem != null && _rainPlaying)
            {
                rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _rainPlaying = false;
            }
            if (_splashRenderer != null) _splashRenderer.enabled = false;
            if (footstepSplashSystem != null)
            {
                footstepSplashSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                footstepSplashSystem.Clear();
            }
        }

        private void EnsureRefs()
        {
            if (skyWeather == null) skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();
            if (rainSystem == null)
            {
                Transform t = transform.Find("Rain_System");
                if (t != null) rainSystem = t.GetComponent<ParticleSystem>();
            }
            if (_rainRenderer == null && rainSystem != null)
                _rainRenderer = rainSystem.GetComponent<ParticleSystemRenderer>();
            if (footstepSplashSystem == null)
            {
                Transform t = transform.Find("Footstep_Splash_System");
                if (t != null) footstepSplashSystem = t.GetComponent<ParticleSystem>();
            }
            if (_splashRenderer == null && footstepSplashSystem != null)
                _splashRenderer = footstepSplashSystem.GetComponent<ParticleSystemRenderer>();
        }

        private void InitRain()
        {
            rainSystem.gameObject.SetActive(true);
            rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            rainSystem.Clear();
            var main = rainSystem.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, maxRainParticles);
            var emission = rainSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(0f);
            var velocity = rainSystem.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f);
            velocity.y = new ParticleSystem.MinMaxCurve(-rainFallSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);
            if (_rainRenderer != null) _rainRenderer.enabled = false;
            _rainPlaying = false;
            _appliedRain = -1f;

            Camera cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            _followTarget = cam != null ? cam.transform : null;
        }

        private void InitSplash()
        {
            if (footstepSplashSystem == null) return;
            footstepSplashSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            footstepSplashSystem.Clear();
            var main = footstepSplashSystem.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = footstepSplashSystem.emission;
            emission.enabled = false;
            footstepSplashSystem.Play(true);
            if (_splashRenderer != null) _splashRenderer.enabled = false;

            _playerTransform = null;
            _playerRigidbody = null;
            _playerRoot = null;
            Game.RPG.PlayerController controller = FindFirstObjectByType<Game.RPG.PlayerController>();
            if (controller != null)
            {
                _playerTransform = controller.transform;
                _playerRigidbody = controller.GetComponent<Rigidbody>();
            }
            else
            {
                GameObject playerGo = GameObject.Find("Player");
                if (playerGo != null)
                {
                    _playerTransform = playerGo.transform;
                    _playerRigidbody = playerGo.GetComponent<Rigidbody>();
                }
            }
            if (_playerTransform != null)
            {
                _playerRoot = _playerTransform.root;
                _lastPlayerPos = _playerTransform.position;
            }
            _splashStepAccum = 0f;
        }

        private void InitWeatherWeights()
        {
            if (weatherWeights != null && weatherWeights.Length > 0) return;
            // Солнечно/ясно преобладает; пасмурно, дождь и гроза редки (гроза реже всего).
            weatherWeights = new[]
            {
                new WeatherWeightEntry { preset = TestIslandWeatherPreset.ClearWispy, weight = 34f },
                new WeatherWeightEntry { preset = TestIslandWeatherPreset.SunnyCumulus, weight = 40f },
                new WeatherWeightEntry { preset = TestIslandWeatherPreset.Overcast, weight = 9f },
                new WeatherWeightEntry { preset = TestIslandWeatherPreset.MushroomCloud, weight = 5f },
                new WeatherWeightEntry { preset = TestIslandWeatherPreset.RainClouds, weight = 8f },
                new WeatherWeightEntry { preset = TestIslandWeatherPreset.Thunderstorm, weight = 4f }
            };
        }

        private void InitScheduler()
        {
            InitWeatherWeights();
            int seed = randomSeed != 0
                ? randomSeed
                : unchecked((int)(DateTime.Now.Ticks & 0x7fffffff) ^ GetInstanceID());
            _rng = new System.Random(seed);
            _hasSchedule = false;
            _lastManagedPreset = skyWeather.weather;
            if (!autoCycleWeather) return;

            GetPeriodInfo(skyWeather.timeOfDay, out bool isDay, out float up);
            GenerateSchedule(isDay, up, true, skyWeather.weather, (TestIslandWeatherPreset)(-1), false);
            ApplySegment(0);
        }

        private float Rand01()
        {
            return (float)_rng.NextDouble();
        }

        private float RandRange(float min, float max)
        {
            if (max <= min) return min;
            return min + (float)_rng.NextDouble() * (max - min);
        }

        private int RandInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return _rng.Next(minInclusive, maxExclusive);
        }

        private static bool IsBaseLongWeather(TestIslandWeatherPreset preset)
        {
            return preset == TestIslandWeatherPreset.ClearWispy
                || preset == TestIslandWeatherPreset.SunnyCumulus
                || preset == TestIslandWeatherPreset.Overcast;
        }

        private static void GetPeriodInfo(float timeOfDay, out bool isDay, out float up)
        {
            float u = Mathf.Repeat(timeOfDay - 6f, 24f);
            isDay = u < 12f;
            up = Mathf.Clamp01((isDay ? u : u - 12f) / 12f);
        }

        private TestIslandWeatherPreset PickWeightedPreset(TestIslandWeatherPreset avoid, bool baseOnly, bool allowThunder)
        {
            float total = 0f;
            if (weatherWeights != null)
            {
                for (int i = 0; i < weatherWeights.Length; i++)
                {
                    WeatherWeightEntry e = weatherWeights[i];
                    if (e.weight <= 0f) continue;
                    if (e.preset == avoid) continue;
                    if (baseOnly && !IsBaseLongWeather(e.preset)) continue;
                    if (!allowThunder && e.preset == TestIslandWeatherPreset.Thunderstorm) continue;
                    total += e.weight;
                }
            }
            if (total <= 0.0001f)
            {
                if (avoid != TestIslandWeatherPreset.SunnyCumulus) return TestIslandWeatherPreset.SunnyCumulus;
                return TestIslandWeatherPreset.ClearWispy;
            }
            float roll = Rand01() * total;
            if (weatherWeights != null)
            {
                for (int i = 0; i < weatherWeights.Length; i++)
                {
                    WeatherWeightEntry e = weatherWeights[i];
                    if (e.weight <= 0f) continue;
                    if (e.preset == avoid) continue;
                    if (baseOnly && !IsBaseLongWeather(e.preset)) continue;
                    if (!allowThunder && e.preset == TestIslandWeatherPreset.Thunderstorm) continue;
                    roll -= e.weight;
                    if (roll <= 0f) return e.preset;
                }
            }
            return TestIslandWeatherPreset.SunnyCumulus;
        }

        // Строит случайное расписание на текущий период (день 06:00–18:00 или ночь 18:00–06:00):
        // 0–3 смены погоды; длительности привязаны к долям половины суток, поэтому сами
        // подстраиваются под fullDayLengthSeconds/timeScale. Гроза 3–5 минут, дождь 5–9 минут
        // (при достаточной длине суток), пасмурно может занять весь день/ночь при 0 смен.
        private void GenerateSchedule(bool isDay, float startU, bool keepFirstPreset, TestIslandWeatherPreset firstPreset,
            TestIslandWeatherPreset avoidFirstPreset, bool hasAvoidFirst)
        {
            _schedule.Clear();
            _scheduleIsDay = isDay;
            _scheduleStartU = Mathf.Clamp01(startU);
            _lastScheduleUp = _scheduleStartU;
            _currentSegmentIndex = 0;
            _hasSchedule = true;
            if (skyWeather == null || _rng == null) return;

            float fullDayReal = Mathf.Max(2f, skyWeather.fullDayLengthSeconds / Mathf.Max(0.01f, skyWeather.timeScale));
            float periodSeconds = fullDayReal * 0.5f;
            float remainingSeconds = Mathf.Max(0.25f, periodSeconds * (1f - _scheduleStartU));

            int maxChanges = Mathf.Clamp(isDay ? maxChangesDay : maxChangesNight, 0, 3);
            int changes = RandInt(0, maxChanges + 1); // 0..maxChanges
            // Если стартовый пресет — гроза/дождь, даём им ограниченную длительность и один переход в базовую погоду.
            if (changes == 0 && maxChanges >= 1 && keepFirstPreset
                && (firstPreset == TestIslandWeatherPreset.Thunderstorm || firstPreset == TestIslandWeatherPreset.RainClouds))
            {
                changes = 1;
            }
            int segCount = changes + 1;

            float avgSegment = remainingSeconds / segCount;
            float minSeg = Mathf.Min(Mathf.Max(5f, minWeatherSegmentSeconds), avgSegment * 0.7f);
            minSeg = Mathf.Max(0.05f, minSeg);

            TestIslandWeatherPreset[] presets = new TestIslandWeatherPreset[segCount];
            bool baseOnly = changes == 0;
            bool hasBase = false;
            bool hasThunder = false;
            for (int i = 0; i < segCount; i++)
            {
                TestIslandWeatherPreset picked;
                if (i == 0 && keepFirstPreset)
                {
                    picked = firstPreset;
                }
                else
                {
                    TestIslandWeatherPreset avoid = i > 0
                        ? presets[i - 1]
                        : (hasAvoidFirst && !keepFirstPreset ? avoidFirstPreset : (TestIslandWeatherPreset)(-1));
                    bool needBase = baseOnly || (!hasBase && i == segCount - 1);
                    picked = PickWeightedPreset(avoid, needBase, !hasThunder);
                }
                presets[i] = picked;
                if (IsBaseLongWeather(picked)) hasBase = true;
                if (picked == TestIslandWeatherPreset.Thunderstorm) hasThunder = true;
            }

            bool[] isFlex = new bool[segCount];
            float[] durations = new float[segCount];
            float[] flexWeights = new float[segCount];
            int flexCount = 0;
            float flexWeightSum = 0f;
            float fixedSum = 0f;
            float stormMin = Mathf.Max(10f, thunderstormMinSeconds);
            float stormMax = Mathf.Max(stormMin, thunderstormMaxSeconds);
            float rainMin = Mathf.Max(10f, rainMinSeconds);
            float rainMax = Mathf.Max(rainMin, rainMaxSeconds);

            for (int i = 0; i < segCount; i++)
            {
                TestIslandWeatherPreset p = presets[i];
                if (p == TestIslandWeatherPreset.Thunderstorm)
                {
                    durations[i] = RandRange(stormMin, stormMax);
                    fixedSum += durations[i];
                }
                else if (p == TestIslandWeatherPreset.RainClouds)
                {
                    durations[i] = RandRange(rainMin, rainMax);
                    fixedSum += durations[i];
                }
                else
                {
                    isFlex[i] = true;
                    flexCount++;
                    flexWeights[i] = RandRange(0.7f, 1.3f);
                    flexWeightSum += flexWeights[i];
                }
            }

            // Сначала гарантируем минимальные длительности гибким типам, затем вписываем фиксированные
            // события (гроза/дождь) в оставшееся время; если период короткий — пропорционально ужимаем.
            if (fixedSum > 0f)
            {
                float maxEvents = Mathf.Max(0f, remainingSeconds - flexCount * minSeg);
                if (flexCount == 0) maxEvents = remainingSeconds;
                if (fixedSum > maxEvents && fixedSum > 0.0001f)
                {
                    float scale = maxEvents / fixedSum;
                    for (int i = 0; i < segCount; i++)
                    {
                        if (!isFlex[i])
                            durations[i] *= scale;
                    }
                    fixedSum = maxEvents;
                }
            }

            float remainingForFlex = Mathf.Max(0f, remainingSeconds - fixedSum);
            if (flexCount > 0)
            {
                float extraPool = Mathf.Max(0f, remainingForFlex - flexCount * minSeg);
                for (int i = 0; i < segCount; i++)
                {
                    if (!isFlex[i]) continue;
                    durations[i] = minSeg + extraPool * (flexWeights[i] / Mathf.Max(0.0001f, flexWeightSum));
                }
            }
            else if (segCount > 0)
            {
                // Только фиксированные события: масштабируем на весь остаток периода.
                float sum = 0f;
                for (int i = 0; i < segCount; i++) sum += durations[i];
                if (sum > 0.0001f)
                {
                    float mult = remainingSeconds / sum;
                    for (int i = 0; i < segCount; i++) durations[i] *= mult;
                }
            }

            float u = _scheduleStartU;
            float cumulative = 0f;
            for (int i = 0; i < segCount; i++)
            {
                cumulative += durations[i];
                float endU = (i == segCount - 1) ? 1f : Mathf.Clamp01(_scheduleStartU + cumulative / periodSeconds);
                _schedule.Add(new ScheduledSegment { preset = presets[i], endU = endU, durationSeconds = durations[i] });
            }
        }

        private void ApplySegment(int index)
        {
            if (!_hasSchedule || _schedule.Count == 0 || skyWeather == null) return;
            index = Mathf.Clamp(index, 0, _schedule.Count - 1);
            ScheduledSegment segment = _schedule[index];
            if (segment.preset == TestIslandWeatherPreset.Thunderstorm)
            {
                float stormDuration = Mathf.Max(20f, segment.durationSeconds - Mathf.Max(0f, skyWeather.weatherBlendSeconds));
                skyWeather.SetThunderstormRuntimeDuration(stormDuration);
            }
            else
            {
                skyWeather.SetThunderstormRuntimeDuration(-1f);
            }
            if (segment.preset != skyWeather.weather)
            {
                skyWeather.weather = segment.preset;
                _lastManagedPreset = segment.preset;
            }
            else
            {
                _lastManagedPreset = segment.preset;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || !_runtimeActive || skyWeather == null) return;
            float dt = Time.deltaTime;

            UpdateWeatherCycle(dt);
            UpdateRain(dt);
            UpdateWetness(dt);
            UpdateFootstepSplashes(dt);
        }

        private void UpdateWeatherCycle(float dt)
        {
            if (skyWeather == null) return;
            if (_rng == null) InitScheduler();
            if (!autoCycleWeather)
            {
                _hasSchedule = false;
                return;
            }

            if (skyWeather.weather != _lastManagedPreset)
            {
                // Ручной выбор пресета в инспекторе: сохраняем его первым в расписании остатка периода.
                _lastManagedPreset = skyWeather.weather;
                GetPeriodInfo(skyWeather.timeOfDay, out bool manualDay, out float manualUp);
                GenerateSchedule(manualDay, manualUp, true, skyWeather.weather, (TestIslandWeatherPreset)(-1), false);
                ApplySegment(0);
                return;
            }

            if (!skyWeather.autoAdvanceTime)
                return;

            GetPeriodInfo(skyWeather.timeOfDay, out bool isDay, out float up);
            bool rewound = _hasSchedule && isDay == _scheduleIsDay && up + 0.002f < _lastScheduleUp;
            if (!_hasSchedule || rewound)
            {
                GenerateSchedule(isDay, up, true, skyWeather.weather, (TestIslandWeatherPreset)(-1), false);
                ApplySegment(0);
                return;
            }
            if (isDay != _scheduleIsDay)
            {
                // Начался новый день или новая ночь — новый случайный план на 0–3 смены.
                TestIslandWeatherPreset previous = _lastManagedPreset;
                GenerateSchedule(isDay, 0f, false, default, previous, true);
                ApplySegment(0);
                return;
            }

            _lastScheduleUp = up;
            if (_schedule.Count == 0) return;
            while (_currentSegmentIndex < _schedule.Count - 1 && up >= _schedule[_currentSegmentIndex].endU)
                _currentSegmentIndex++;
            if (up >= 1f) return;
            ApplySegment(_currentSegmentIndex);
        }

        private void UpdateRain(float dt)
        {
            if (rainSystem == null) return;

            float target = Mathf.Clamp01(skyWeather.CurrentRainIntensity);
            _rainIntensity = Mathf.MoveTowards(_rainIntensity, target, dt * Mathf.Max(0.1f, rainResponseSpeed));

            bool active = _rainIntensity > 0.01f;
            if (_rainRenderer != null) _rainRenderer.enabled = active;

            if (active && !_rainPlaying)
            {
                rainSystem.Play(true);
                _rainPlaying = true;
            }
            else if (!active && _rainPlaying)
            {
                rainSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _rainPlaying = false;
                _appliedRain = -1f;
            }
            if (!active) return;

            Vector3 wind = skyWeather.GetGroundWindVector();
            if (Mathf.Abs(_rainIntensity - _appliedRain) > 0.015f || (wind - _appliedWind).sqrMagnitude > 0.0004f)
            {
                var emission = rainSystem.emission;
                emission.rateOverTime = new ParticleSystem.MinMaxCurve(MaxRainEmissionForIntensity(_rainIntensity));
                var velocity = rainSystem.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(wind.x * rainWindSlant);
                velocity.y = new ParticleSystem.MinMaxCurve(-Mathf.Lerp(rainFallSpeed * 0.72f, rainFallSpeed, _rainIntensity));
                velocity.z = new ParticleSystem.MinMaxCurve(wind.z * rainWindSlant);
                _appliedRain = _rainIntensity;
                _appliedWind = wind;
            }
        }

        private float MaxRainEmissionForIntensity(float intensity)
        {
            // Лёгкий дождь разрежен, ливень — плотный; общее число частиц ограничено maxParticles.
            return maxRainEmission * Mathf.Pow(Mathf.Clamp01(intensity), 0.90f);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_runtimeActive || rainSystem == null) return;
            if (_followTarget == null)
            {
                Camera cam = Camera.main;
                if (cam == null) cam = FindFirstObjectByType<Camera>();
                if (cam != null) _followTarget = cam.transform;
            }
            if (_followTarget != null)
                rainSystem.transform.position = _followTarget.position + Vector3.up * rainEmitterHeight;
        }

        private void UpdateWetness(float dt)
        {
            float targetWet = 0f;
            if (_rainIntensity > 0.03f)
                targetWet = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.05f, 0.85f, _rainIntensity));

            if (targetWet > _wetness)
                _wetness = Mathf.MoveTowards(_wetness, targetWet, dt / Mathf.Max(0.1f, wetnessBuildTime));
            else
                _wetness = Mathf.MoveTowards(_wetness, targetWet, dt / Mathf.Max(0.1f, wetnessDryTime));

            if (!wetSurfacesEnabled)
            {
                if (_appliedWetness > 0.001f)
                    ApplyWetness(0f);
                return;
            }

            if (Mathf.Abs(_wetness - _appliedWetness) > WetnessApplyThreshold)
                ApplyWetness(_wetness);
        }

        private void UpdateFootstepSplashes(float dt)
        {
            if (footstepSplashSystem == null) return;
            if (_playerTransform == null)
            {
                // Игрок мог появиться/пересоздаться позже — пробуем найти один раз.
                GameObject playerGo = GameObject.Find("Player");
                if (playerGo != null)
                {
                    _playerTransform = playerGo.transform;
                    _playerRigidbody = playerGo.GetComponent<Rigidbody>();
                    _playerRoot = _playerTransform.root;
                    _lastPlayerPos = _playerTransform.position;
                }
            }

            bool wetEnough = footstepSplashEnabled && _wetness > footstepSplashWetnessThreshold;
            if (_splashRenderer != null && _splashRenderer.enabled != wetEnough)
                _splashRenderer.enabled = wetEnough;
            if (_playerTransform == null) return;

            Vector3 current = _playerTransform.position;
            Vector3 delta = current - _lastPlayerPos;
            _lastPlayerPos = current;
            delta.y = 0f;
            float moved = delta.magnitude;

            if (!wetEnough || moved > 2.5f)
            {
                _splashStepAccum = 0f;
                return;
            }
            if (moved < 0.0002f) return;
            _splashStepAccum += moved;

            float stepThreshold = Mathf.Max(0.3f, footstepStepDistance);
            if (_splashStepAccum < stepThreshold) return;

            // Небольшие брызги только от опоры на пологую мокрую поверхность (не в прыжке/на стене).
            if (_playerRigidbody != null)
            {
                Vector3 v = _playerRigidbody.linearVelocity;
                if (Mathf.Abs(v.y) > 3.5f)
                {
                    _splashStepAccum = 0f;
                    return;
                }
            }
            Vector3 origin = current + Vector3.up * 0.55f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 1.65f, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit groundHit = default;
            float bestDistance = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (_playerRoot != null && col.transform.root == _playerRoot) continue;
                if (hits[i].distance < bestDistance)
                {
                    bestDistance = hits[i].distance;
                    groundHit = hits[i];
                    found = true;
                }
            }
            if (!found || groundHit.normal.y < 0.55f)
            {
                _splashStepAccum = 0f;
                return;
            }

            _splashStepAccum = Mathf.Max(0f, _splashStepAccum - stepThreshold);
            EmitFootstepSplash(groundHit.point, groundHit.normal);
        }

        private void EmitFootstepSplash(Vector3 point, Vector3 normal)
        {
            // Совсем лёгкие брызги: 2–4 маленькие полупрозрачные капельки, без звука и света.
            int drops = 2 + Mathf.RoundToInt(Mathf.Clamp01(_wetness) * 2f);
            for (int i = 0; i < drops; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float outward = UnityEngine.Random.Range(0.22f, 0.52f);
                float up = UnityEngine.Random.Range(0.42f, 0.82f);
                var ep = new ParticleSystem.EmitParams();
                Vector3 offset = new Vector3(UnityEngine.Random.Range(-0.07f, 0.07f), 0.01f, UnityEngine.Random.Range(-0.07f, 0.07f));
                ep.position = point + normal * 0.025f + offset;
                ep.velocity = new Vector3(Mathf.Cos(ang) * outward, up, Mathf.Sin(ang) * outward);
                ep.startLifetime = UnityEngine.Random.Range(0.16f, 0.27f);
                ep.startSize = UnityEngine.Random.Range(0.032f, 0.062f);
                float alpha = Mathf.Lerp(0.26f, 0.44f, Mathf.Clamp01(_wetness));
                ep.startColor = new Color(0.78f, 0.80f, 0.83f, alpha);
                footstepSplashSystem.Emit(ep, 1);
            }
        }

        private static bool IsWetMaterial(Material m)
        {
            if (m == null || m.shader == null) return false;
            if (m.renderQueue >= 3000) return false;
            string shaderName = m.shader.name;
            if (shaderName != "Universal Render Pipeline/Lit" && shaderName != "TestIsland/VegetationWind") return false;
            return m.HasProperty("_BaseColor") && (m.HasProperty("_Smoothness") || m.HasProperty("_Metallic"));
        }

        private void InitWetness()
        {
            _materialMap.Clear();
            _wetMaterials.Clear();
            _rendererBindings.Clear();
            _terrainBindings.Clear();

            // --- Opaque URP Lit материалы: runtime-копии, чтобы не портить ассеты и не ломать SRP Batcher ---
            Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                Material[] wetMats = null;
                for (int j = 0; j < mats.Length; j++)
                {
                    Material m = mats[j];
                    if (!IsWetMaterial(m)) continue;
                    if (!_materialMap.TryGetValue(m, out WetMaterialInfo info))
                    {
                        Material clone = new Material(m) { name = m.name + " (WetRuntime)", hideFlags = HideFlags.HideAndDontSave };
                        info = new WetMaterialInfo
                        {
                            clone = clone,
                            baseColor = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white,
                            baseSmoothness = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.5f,
                            baseMetallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f
                        };
                        _materialMap[m] = info;
                        _wetMaterials.Add(info);
                    }
                    if (wetMats == null) wetMats = (Material[])mats.Clone();
                    wetMats[j] = info.clone;
                }

                if (wetMats != null)
                {
                    _rendererBindings.Add(new RendererWetBinding { renderer = r, originalMaterials = mats });
                    r.sharedMaterials = wetMats;
                }
            }

            // --- Террейн: копии TerrainLayer и материала, чтобы менять smoothness/цвет без правки ассетов ---
            Terrain[] terrains = FindObjectsByType<Terrain>(FindObjectsSortMode.None);
            for (int i = 0; i < terrains.Length; i++)
            {
                Terrain terrain = terrains[i];
                if (terrain == null || terrain.terrainData == null) continue;
                TerrainData td = terrain.terrainData;
                TerrainLayer[] layers = td.terrainLayers;
                if (layers == null || layers.Length == 0) continue;

                // Не подменяем массив слоёв TerrainData (это ломало восстановление при выходе из Play Mode):
                // временно меняем свойства исходных TerrainLayer и возвращаем их в RestoreWetness.
                var binding = new TerrainWetBinding
                {
                    terrain = terrain,
                    data = td,
                    layers = layers,
                    originalSmoothness = new float[layers.Length],
                    originalMetallic = new float[layers.Length],
                    originalSmoothnessSource = new TerrainLayerSmoothnessSource[layers.Length],
                    originalSpecular = new Color[layers.Length]
                };
                for (int j = 0; j < layers.Length; j++)
                {
                    TerrainLayer layer = layers[j];
                    if (layer == null) continue;
                    binding.originalSmoothness[j] = layer.smoothness;
                    binding.originalMetallic[j] = layer.metallic;
                    binding.originalSmoothnessSource[j] = layer.smoothnessSource;
                    binding.originalSpecular[j] = layer.specular;
                }

                Material origMat = terrain.materialTemplate;
                if (origMat != null)
                {
                    Material wetMat = new Material(origMat) { name = origMat.name + " (WetRuntime)", hideFlags = HideFlags.HideAndDontSave };
                    binding.originalMaterial = origMat;
                    binding.wetMaterial = wetMat;
                    binding.originalMaterialColor = origMat.HasProperty("_BaseColor") ? origMat.GetColor("_BaseColor") : Color.white;
                    terrain.materialTemplate = wetMat;
                }

                _terrainBindings.Add(binding);
            }

            _appliedWetness = -1f;
        }

        private void ApplyWetness(float wetness)
        {
            float w = Mathf.Clamp01(wetness) * Mathf.Clamp01(wetnessStrength);

            for (int i = 0; i < _wetMaterials.Count; i++)
            {
                WetMaterialInfo info = _wetMaterials[i];
                Material m = info.clone;
                if (m == null) continue;
                if (m.HasProperty("_BaseColor"))
                {
                    float dark = Mathf.Lerp(1f, wetDarkening, w);
                    m.SetColor("_BaseColor", new Color(info.baseColor.r * dark, info.baseColor.g * dark, info.baseColor.b * dark, info.baseColor.a));
                }
                if (m.HasProperty("_Smoothness"))
                    m.SetFloat("_Smoothness", Mathf.Lerp(info.baseSmoothness, Mathf.Max(info.baseSmoothness, wetMaterialSmoothness), w));
                if (m.HasProperty("_Metallic"))
                    m.SetFloat("_Metallic", Mathf.Lerp(info.baseMetallic, Mathf.Max(info.baseMetallic, wetMaterialMetallic), w));
            }

            for (int i = 0; i < _terrainBindings.Count; i++)
            {
                TerrainWetBinding b = _terrainBindings[i];
                if (b.wetMaterial != null && b.wetMaterial.HasProperty("_BaseColor"))
                {
                    float dark = Mathf.Lerp(1f, wetTerrainDarkening, w);
                    Color c = b.originalMaterialColor;
                    b.wetMaterial.SetColor("_BaseColor", new Color(c.r * dark, c.g * dark, c.b * dark, c.a));
                }
                if (b.layers == null) continue;
                for (int j = 0; j < b.layers.Length; j++)
                {
                    TerrainLayer layer = b.layers[j];
                    if (layer == null) continue;
                    float origSmooth = b.originalSmoothness[j];
                    float origMetal = b.originalMetallic[j];
                    layer.smoothness = Mathf.Lerp(origSmooth, Mathf.Max(origSmooth, wetTerrainSmoothness), w);
                    layer.metallic = Mathf.Lerp(origMetal, Mathf.Max(origMetal, 0.06f), w);
                    if (w > 0.001f) layer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
                    layer.specular = Color.Lerp(b.originalSpecular[j], Color.white, w * 0.6f);
                }
            }

            _appliedWetness = Mathf.Clamp01(wetness);
        }

        private void RestoreWetness()
        {
            for (int i = 0; i < _rendererBindings.Count; i++)
            {
                RendererWetBinding b = _rendererBindings[i];
                if (b.renderer != null && b.originalMaterials != null)
                    b.renderer.sharedMaterials = b.originalMaterials;
            }
            _rendererBindings.Clear();

            for (int i = 0; i < _wetMaterials.Count; i++)
            {
                if (_wetMaterials[i].clone != null)
                    Destroy(_wetMaterials[i].clone);
            }
            _wetMaterials.Clear();
            _materialMap.Clear();

            for (int i = 0; i < _terrainBindings.Count; i++)
            {
                TerrainWetBinding b = _terrainBindings[i];
                if (b.terrain != null)
                {
                    if (b.wetMaterial != null && b.originalMaterial != null)
                        b.terrain.materialTemplate = b.originalMaterial;
                }
                if (b.layers != null)
                {
                    for (int j = 0; j < b.layers.Length; j++)
                    {
                        TerrainLayer layer = b.layers[j];
                        if (layer == null) continue;
                        layer.smoothness = b.originalSmoothness[j];
                        layer.metallic = b.originalMetallic[j];
                        layer.smoothnessSource = b.originalSmoothnessSource[j];
                        layer.specular = b.originalSpecular[j];
                    }
                }
                if (b.wetMaterial != null) Destroy(b.wetMaterial);
            }
            _terrainBindings.Clear();
            _appliedWetness = -1f;
        }
    }
}
