using UnityEngine;
using UnityEngine.Rendering;

namespace Game.TestIsland
{
    /// <summary>
    /// Связывает воду с текущей атмосферой:
    /// 1) обновляет sky-only realtime ReflectionProbe, чтобы вода отражала актуальное небо
    ///    (день/ночь, закат, пасмурность, дождь, грозу) вместо устаревшего голубого куба;
    /// 2) тонирует базовые цвета материалов воды через MaterialPropertyBlock, не меняя ассеты.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed class TestIslandWaterAtmosphere : MonoBehaviour
    {
        [Header("Ссылки сцены")]
        public TestIslandSkyWeather skyWeather;
        public ReflectionProbe skyProbe;
        public Renderer[] waterRenderers;

        [Header("Отражение неба (realtime probe)")]
        [Min(16)] public int probeResolution = 128;
        [Min(0.25f)] public float probeRefreshInterval = 3f;
        [Tooltip("Порог изменения времени суток (часы), после которого отражение неба переснимается сразу.")]
        [Min(0.001f)] public float probeTimeChangeHours = 0.04f;
        [Tooltip("Порог изменения прогресса грозы, после которого отражение неба переснимается сразу.")]
        [Range(0.001f, 1f)] public float probeStormChangeThreshold = 0.015f;

        [Header("Тонировка воды под атмосферу")]
        [Range(0f, 1f)] public float tintStrength = 1f;
        [Tooltip("Насколько падает smoothness воды в пасмурность/дождь/ночь (0 — не менять).")]
        [Range(0f, 1f)] public float reflectionSmoothnessLossInGloom = 0.14f;
        public Color nightTint = new Color(0.58f, 0.66f, 0.82f, 1f);
        public Color gloomTint = new Color(0.72f, 0.78f, 0.80f, 1f);
        public Color sunsetTint = new Color(1.10f, 0.93f, 0.80f, 1f);

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int FadeColorId = Shader.PropertyToID("_FadeColor");
        private static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private MaterialPropertyBlock _mpb;
        private Color[] _baseColor;
        private Color[] _baseFadeColor;
        private Color[] _baseFoamColor;
        private float[] _baseSmoothness;
        private Color _appliedTint = new Color(-1f, -1f, -1f, -1f);
        private float _appliedGloomSmoothness = -1f;
        private bool _basesCaptured;

        private float _lastProbeIntervalTime = -999f;
        private float _lastProbeTimeOfDay = -999f;
        private TestIslandWeatherPreset _lastProbeWeather = (TestIslandWeatherPreset)(-1);
        private float _lastProbeStormProgress = -999f;
        private bool _probeRefreshPending = true;

        private void OnEnable()
        {
            ResolveRefs();
            ConfigureProbe();
            CaptureBases();
            _probeRefreshPending = true;
            UpdateProbe();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            ConfigureProbe();
            CaptureBases();
            RefreshProbeNow();
            ApplyWater(true);
        }

        private void OnDisable()
        {
            if (waterRenderers == null) return;
            for (int i = 0; i < waterRenderers.Length; i++)
            {
                if (waterRenderers[i] != null)
                    waterRenderers[i].SetPropertyBlock(null);
            }
            _appliedTint = new Color(-1f, -1f, -1f, -1f);
            _appliedGloomSmoothness = -1f;
        }

        private void OnValidate()
        {
            probeResolution = Mathf.Clamp(probeResolution, 16, 512);
            probeRefreshInterval = Mathf.Max(0.25f, probeRefreshInterval);
            probeTimeChangeHours = Mathf.Max(0.001f, probeTimeChangeHours);
            probeStormChangeThreshold = Mathf.Clamp(probeStormChangeThreshold, 0.001f, 1f);
        }

        private void Update()
        {
            ResolveRefs();
            if (skyWeather == null || !skyWeather.HasAtmosphere) return;
            ApplyWater(false);
            UpdateProbe();
        }

        private void ResolveRefs()
        {
            if (skyWeather == null)
                skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();

            if (skyProbe == null)
            {
                GameObject probeGo = GameObject.Find("Water_SkyReflectionProbe");
                if (probeGo != null)
                    skyProbe = probeGo.GetComponent<ReflectionProbe>();
                if (skyProbe == null)
                {
                    ReflectionProbe existing = FindFirstObjectByType<ReflectionProbe>();
                    if (existing != null && existing.name == "Water_SkyReflectionProbe")
                        skyProbe = existing;
                }
            }

            bool needWater = waterRenderers == null || waterRenderers.Length == 0;
            if (!needWater)
            {
                for (int i = 0; i < waterRenderers.Length; i++)
                {
                    if (waterRenderers[i] == null)
                    {
                        needWater = true;
                        break;
                    }
                }
            }
            if (!needWater) return;

            Renderer river = FindWaterRenderer("Water_River");
            Renderer swamp = FindWaterRenderer("Water_Swamp");
            if (river != null && swamp != null) waterRenderers = new[] { river, swamp };
            else if (river != null) waterRenderers = new[] { river };
            else if (swamp != null) waterRenderers = new[] { swamp };

            _basesCaptured = false;
            _appliedTint = new Color(-1f, -1f, -1f, -1f);
            _appliedGloomSmoothness = -1f;
            CaptureBases();
        }

        private static Renderer FindWaterRenderer(string objectName)
        {
            GameObject go = GameObject.Find(objectName);
            return go != null ? go.GetComponent<Renderer>() : null;
        }

        private void ConfigureProbe()
        {
            if (!QualitySettings.realtimeReflectionProbes)
                QualitySettings.realtimeReflectionProbes = true;
            if (skyProbe == null) return;
            skyProbe.mode = ReflectionProbeMode.Realtime;
            skyProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            skyProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            skyProbe.clearFlags = ReflectionProbeClearFlags.Skybox;
            skyProbe.cullingMask = 0; // только процедурное небо, без геометрии сцены
            skyProbe.hdr = false;
            skyProbe.boxProjection = false;
            skyProbe.importance = 1;
            skyProbe.intensity = 1f;
            skyProbe.blendDistance = 0f;
            skyProbe.resolution = Mathf.Clamp(probeResolution, 16, 512);
            skyProbe.size = new Vector3(4000f, 4000f, 4000f);
            skyProbe.nearClipPlane = 0.3f;
            skyProbe.farClipPlane = 1000f;
        }

        private void CaptureBases()
        {
            if (waterRenderers == null || waterRenderers.Length == 0) return;
            int count = waterRenderers.Length;
            _baseColor = new Color[count];
            _baseFadeColor = new Color[count];
            _baseFoamColor = new Color[count];
            _baseSmoothness = new float[count];

            for (int i = 0; i < count; i++)
            {
                Renderer r = waterRenderers[i];
                Material m = r != null ? r.sharedMaterial : null;
                _baseColor[i] = m != null && m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
                _baseFadeColor[i] = m != null && m.HasProperty(FadeColorId) ? m.GetColor(FadeColorId) : Color.white;
                _baseFoamColor[i] = m != null && m.HasProperty(FoamColorId) ? m.GetColor(FoamColorId) : Color.white;
                _baseSmoothness[i] = m != null && m.HasProperty(SmoothnessId) ? m.GetFloat(SmoothnessId) : 0.9f;
            }
            _basesCaptured = true;
        }

        private void ApplyWater(bool force)
        {
            if (!_basesCaptured) CaptureBases();
            if (skyWeather == null || !skyWeather.HasAtmosphere || waterRenderers == null || _baseColor == null) return;

            TestIslandAtmosphereState a = skyWeather.CurrentAtmosphere;
            float gloom = Mathf.Clamp01(Mathf.Max(a.overcastAmount, a.rainAmount));
            float night = Mathf.Clamp01(a.nightAmount);
            float sunset = Mathf.Clamp01(a.sunsetAmount) * (1f - gloom * 0.75f);

            Color tint = Color.white;
            tint = Color.Lerp(tint, gloomTint, gloom * 0.85f * tintStrength);
            tint = Color.Lerp(tint, nightTint, night * 0.85f * tintStrength);
            tint = Color.Lerp(tint, sunsetTint, sunset * 0.60f * tintStrength);
            tint.a = 1f;

            float gloomSmoothness = Mathf.Clamp01(gloom * 0.7f + night * 0.25f);
            if (!force
                && _appliedTint.r >= 0f
                && Mathf.Abs(tint.r - _appliedTint.r) < 0.004f
                && Mathf.Abs(tint.g - _appliedTint.g) < 0.004f
                && Mathf.Abs(tint.b - _appliedTint.b) < 0.004f
                && Mathf.Abs(gloomSmoothness - _appliedGloomSmoothness) < 0.004f)
            {
                return;
            }

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float smoothnessScale = Mathf.Lerp(1f, 1f - reflectionSmoothnessLossInGloom, gloomSmoothness);

            for (int i = 0; i < waterRenderers.Length; i++)
            {
                Renderer r = waterRenderers[i];
                if (r == null) continue;
                _mpb.Clear();
                _mpb.SetColor(ColorId, MultiplyRgb(_baseColor[i], tint));
                _mpb.SetColor(FadeColorId, MultiplyRgb(_baseFadeColor[i], tint));
                _mpb.SetColor(FoamColorId, MultiplyRgb(_baseFoamColor[i], tint));
                Material m = r.sharedMaterial;
                if (m != null && m.HasProperty(SmoothnessId))
                    _mpb.SetFloat(SmoothnessId, Mathf.Clamp01(_baseSmoothness[i] * smoothnessScale));
                r.SetPropertyBlock(_mpb);
            }

            _appliedTint = tint;
            _appliedGloomSmoothness = gloomSmoothness;
        }

        private void UpdateProbe()
        {
            if (skyProbe == null || skyWeather == null || !skyWeather.HasAtmosphere) return;

            float timeOfDay = skyWeather.timeOfDay;
            TestIslandWeatherPreset weather = skyWeather.weather;
            float stormProgress = skyWeather.thunderstormProgress;

            bool timeMoved = _lastProbeTimeOfDay < 0f
                || Mathf.Abs(Mathf.DeltaAngle(timeOfDay * 15f, _lastProbeTimeOfDay * 15f)) / 15f > probeTimeChangeHours;
            bool weatherChanged = weather != _lastProbeWeather;
            bool stormMoved = weather == TestIslandWeatherPreset.Thunderstorm
                && Mathf.Abs(stormProgress - _lastProbeStormProgress) > probeStormChangeThreshold;

            bool periodic = false;
            if (Application.isPlaying)
            {
                bool stormActive = weather == TestIslandWeatherPreset.Thunderstorm;
                periodic = (skyWeather.autoAdvanceTime || stormActive)
                    && Time.realtimeSinceStartup - _lastProbeIntervalTime >= Mathf.Max(0.25f, probeRefreshInterval);
            }

            if (_probeRefreshPending || weatherChanged || stormMoved || timeMoved || periodic)
                RefreshProbeNow();
        }

        /// <summary>Принудительно переснять отражение неба (например, из редакторского скрипта).</summary>
        public void RefreshProbeNow()
        {
            if (skyProbe == null && skyWeather == null) return;
            if (skyProbe == null)
            {
                ResolveRefs();
                ConfigureProbe();
                if (skyProbe == null) return;
            }
            skyProbe.RenderProbe();
            _lastProbeIntervalTime = Time.realtimeSinceStartup;
            _lastProbeTimeOfDay = skyWeather != null ? skyWeather.timeOfDay : 0f;
            _lastProbeWeather = skyWeather != null ? skyWeather.weather : TestIslandWeatherPreset.SunnyCumulus;
            _lastProbeStormProgress = skyWeather != null ? skyWeather.thunderstormProgress : 0f;
            _probeRefreshPending = false;
        }

        private static Color MultiplyRgb(Color c, Color tint)
        {
            return new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);
        }
    }
}
