using System.Collections.Generic;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    public enum FootstepSurface
    {
        Grass,
        Mud,
        Water
    }

    /// <summary>
    /// Audio director for TestIsland: layered zone ambience (river, swamp, forest, night, rain, storm),
    /// surface footsteps, water splashes driven by TestIslandWaterInteraction and gameplay action sounds.
    /// All clips are loaded from Resources/Audio, so the manager works in any scene without manual wiring.
    /// </summary>
    [DefaultExecutionOrder(700)]
    [DisallowMultipleComponent]
    public sealed class TestIslandAudioManager : MonoBehaviour
    {
        public static TestIslandAudioManager Instance { get; private set; }

        [Header("Mix")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.92f;
        [SerializeField, Range(0f, 1f)] private float riverBaseVolume = 0.56f;
        [SerializeField, Range(0f, 1f)] private float swampBaseVolume = 0.58f;
        [SerializeField, Range(0f, 1f)] private float brookBaseVolume = 0.62f;
        [SerializeField, Range(0f, 1f)] private float pondBaseVolume = 0.52f;
        [SerializeField, Range(0f, 1f)] private float forestBaseVolume = 0.44f;
        [SerializeField, Range(0f, 1f)] private float nightBaseVolume = 0.50f;
        [SerializeField, Range(0f, 1f)] private float rainBaseVolume = 0.62f;
        [SerializeField, Range(0f, 1f)] private float stormBaseVolume = 0.66f;

        [Header("Footsteps")]
        [SerializeField, Range(0.1f, 1f)] private float grassStepVolume = 0.34f;
        [SerializeField, Range(0.1f, 1f)] private float mudStepVolume = 0.42f;
        [SerializeField] private float walkStepDistance = 0.78f;
        [SerializeField] private float runStepDistance = 1.05f;

        [Header("Water Ambience")]
        [SerializeField] private float riverFullDistance = 9f;
        [SerializeField] private float riverFadeDistance = 40f;
        [SerializeField] private float swampFullDistance = 12f;
        [SerializeField] private float swampFadeDistance = 46f;
        [SerializeField] private float brookFullDistance = 5f;
        [SerializeField] private float brookFadeDistance = 26f;
        [SerializeField] private float pondFullDistance = 5f;
        [SerializeField] private float pondFadeDistance = 24f;

        private const string ResourceRoot = "Audio/";
        private const int WorldVoices = 12;
        private const int UiVoices = 6;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(48);

        private AudioSource _riverSource;
        private AudioSource _swampSource;
        private AudioSource _brookSource;
        private AudioSource _pondSource;
        private AudioSource _forestSource;
        private AudioSource _nightSource;
        private AudioSource _rainSource;
        private AudioSource _stormSource;
        private AudioSource[] _worldPool;
        private AudioSource[] _uiPool;
        private int _worldCursor;
        private int _uiCursor;

        private AudioClip[] _grassSteps;
        private AudioClip[] _mudSteps;
        private AudioClip[] _riverWades;
        private AudioClip[] _swampWades;
        private AudioClip _attackWindupClip;

        private PlayerController _playerController;
        private Transform _player;
        private TestIslandSkyWeather _sky;
        private TestIslandWeatherManager _weatherManager;

        private Vector2[] _riverSamples;
        private Vector2[] _swampSamples;
        private Vector2[] _brookSamples;
        private Vector2[] _pondSamples;
        private bool _samplesAttempted;

        private bool _hasPlayerLastPosition;
        private Vector3 _playerLastPosition;
        private float _stepAccumulator;
        private float _smoothedNight;
        private float _smoothedRain;
        private float _smoothedStorm;

        private float _lightningCooldown;
        private float _pendingThunderTime;
        private string _pendingThunderClip;
        private float _pendingThunderVolume;
        private float _nextAmbientThunder;
        private float _nextOwlTime;

        // Diagnostics / tests.
        public float RiverLayerVolume => _riverSource != null ? _riverSource.volume : 0f;
        public float SwampLayerVolume => _swampSource != null ? _swampSource.volume : 0f;
        public float BrookLayerVolume => _brookSource != null ? _brookSource.volume : 0f;
        public float PondLayerVolume => _pondSource != null ? _pondSource.volume : 0f;
        public float ForestLayerVolume => _forestSource != null ? _forestSource.volume : 0f;
        public float NightLayerVolume => _nightSource != null ? _nightSource.volume : 0f;
        public float RainLayerVolume => _rainSource != null ? _rainSource.volume : 0f;
        public float StormLayerVolume => _stormSource != null ? _stormSource.volume : 0f;
        public string ActiveZone { get; private set; } = "None";
        public float PlayerWaterDepth { get; private set; }
        public FootstepSurface LastFootstepSurface { get; private set; }
        public int PlayedFootsteps { get; private set; }
        public int PlayedWaterSteps { get; private set; }
        public int PlayedSplashEntries { get; private set; }
        public int PlayedThunder { get; private set; }
        public int PlayedOwl { get; private set; }
        public int PlayedAttackWindups { get; private set; }
        public int LoadedClipCount => _clips.Count;
        public int MissingClipCount { get; private set; }
        public bool IsNightActive => _smoothedNight > 0.55f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                return;
            }
            Instance = this;
            RpgAudio.Pickup = PlayPickup;
            RpgAudio.Hit = PlayHit;
            RpgAudio.Swing = PlaySwing;
            RpgAudio.Death = PlayDeath;
            RpgAudio.DialogueOpen = PlayDialogueOpen;
            RpgAudio.DialogueBlip = PlayDialogueBlip;
            RpgAudio.ChestOpen = PlayChestOpen;
            RpgAudio.Barrier = PlayBarrier;
            RpgAudio.WorldInteract = PlayWorldInteract;
            ResolveSceneRefs();
            BuildSources();
            CacheVariants();
            CacheWaterSamples();
            _nextOwlTime = Time.time + Random.Range(8f, 16f);
            _nextAmbientThunder = Time.time + Random.Range(10f, 22f);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                RpgAudio.ResetHandlers();
            }
        }

        private void ResolveSceneRefs()
        {
            if (_player == null)
            {
                _playerController = FindFirstObjectByType<PlayerController>();
                if (_playerController != null)
                {
                    _player = _playerController.transform;
                }
                else
                {
                    GameObject playerGo = GameObject.Find("Player");
                    if (playerGo != null) _player = playerGo.transform;
                }
            }
            if (_sky == null) _sky = FindFirstObjectByType<TestIslandSkyWeather>();
            if (_weatherManager == null) _weatherManager = FindFirstObjectByType<TestIslandWeatherManager>();
        }

        // ============================================================
        // Clip loading & voice pools
        // ============================================================

        private AudioClip LoadClip(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (_clips.TryGetValue(clipName, out AudioClip cached)) return cached;

            AudioClip clip = Resources.Load<AudioClip>(ResourceRoot + clipName);
            if (clip == null)
            {
                MissingClipCount++;
                Debug.LogWarning($"[TestIslandAudio] Clip missing: {ResourceRoot}{clipName}");
            }
            _clips[clipName] = clip;
            return clip;
        }

        private AudioSource CreateLoop(string objectName, string clipName)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = 32;
            source.clip = LoadClip(clipName);
            if (source.clip != null)
            {
                source.Play();
                if (source.clip.length > 0.2f)
                    source.time = Random.Range(0f, source.clip.length - 0.1f);
            }
            return source;
        }

        private AudioSource CreateVoice(string objectName, bool spatial)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.volume = 1f;
            source.priority = spatial ? 100 : 48;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 2.5f;
                source.maxDistance = 38f;
                source.dopplerLevel = 0f;
                source.spread = 35f;
            }
            return source;
        }

        private void BuildSources()
        {
            _riverSource = CreateLoop("Ambience_River", "amb_river_loop");
            _swampSource = CreateLoop("Ambience_Swamp", "amb_swamp_loop");
            _brookSource = CreateLoop("Ambience_Brook", "amb_brook_loop");
            _pondSource = CreateLoop("Ambience_Pond", "amb_pond_loop");
            _forestSource = CreateLoop("Ambience_Forest", "amb_forest_loop");
            _nightSource = CreateLoop("Ambience_Night", "amb_night_loop");
            _rainSource = CreateLoop("Ambience_Rain", "amb_rain_loop");
            _stormSource = CreateLoop("Ambience_Storm", "amb_storm_loop");

            _worldPool = new AudioSource[WorldVoices];
            for (int i = 0; i < _worldPool.Length; i++)
                _worldPool[i] = CreateVoice("WorldVoice_" + i, true);

            _uiPool = new AudioSource[UiVoices];
            for (int i = 0; i < _uiPool.Length; i++)
                _uiPool[i] = CreateVoice("UiVoice_" + i, false);
        }

        private void CacheVariants()
        {
            _grassSteps = new[]
            {
                LoadClip("step_grass_1"), LoadClip("step_grass_2"),
                LoadClip("step_grass_3"), LoadClip("step_grass_4")
            };
            _mudSteps = new[]
            {
                LoadClip("step_mud_1"), LoadClip("step_mud_2"), LoadClip("step_mud_3")
            };
            _riverWades = new[]
            {
                LoadClip("water_wade_1"), LoadClip("water_wade_2"), LoadClip("water_wade_3")
            };
            _swampWades = new[]
            {
                LoadClip("swamp_wade_1"), LoadClip("swamp_wade_2"), LoadClip("swamp_wade_3")
            };
            _attackWindupClip = CreateAttackWindupClip();
        }

        // Короткий нарастающий рык-предупреждение для замаха животного.
        // Генерируется процедурно, чтобы не зависеть от внешних аудиофайлов.
        private static AudioClip CreateAttackWindupClip()
        {
            const int sampleRate = 44100;
            int total = Mathf.RoundToInt(sampleRate * 0.42f);
            float[] data = new float[total];
            float phase = 0f;
            float noiseLp = 0f;
            uint seed = 2463534242u;
            for (int i = 0; i < total; i++)
            {
                float t = i / (float)total;
                float freq = Mathf.Lerp(85f, 190f, t * t);
                phase += freq / sampleRate;
                if (phase > 1f) phase -= 1f;
                float saw = phase * 2f - 1f;
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                float white = ((seed & 0xFFFF) / 32767.5f) - 1f;
                noiseLp += (white - noiseLp) * 0.35f;
                float tremolo = 0.72f + 0.28f * Mathf.Sin(t * 150f);
                float attack = Mathf.Clamp01(t / 0.1f);
                float release = Mathf.Clamp01((1f - t) / 0.16f);
                float env = attack * release * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                float sample = (saw * 0.6f + noiseLp * 0.85f) * tremolo * env;
                data[i] = Mathf.Clamp(sample * 1.15f, -1f, 1f);
            }
            var clip = AudioClip.Create("sfx_attack_windup", total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip PickVariant(AudioClip[] variants)
        {
            if (variants == null || variants.Length == 0) return null;
            return variants[Random.Range(0, variants.Length)];
        }

        private static AudioSource PickVoice(AudioSource[] pool, ref int cursor)
        {
            if (pool == null || pool.Length == 0) return null;
            for (int i = 0; i < pool.Length; i++)
            {
                int idx = (cursor + i) % pool.Length;
                if (pool[idx] != null && !pool[idx].isPlaying)
                {
                    cursor = (idx + 1) % pool.Length;
                    return pool[idx];
                }
            }
            AudioSource fallback = pool[cursor];
            cursor = (cursor + 1) % pool.Length;
            return fallback;
        }

        private void Play2DClip(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource source = PickVoice(_uiPool, ref _uiCursor);
            if (source == null) return;
            source.transform.localPosition = Vector3.zero;
            source.spatialBlend = 0f;
            source.Stop();
            source.clip = clip;
            source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            source.volume = Mathf.Clamp01(volume * masterVolume);
            source.Play();
        }

        private void PlayAtClip(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource source = PickVoice(_worldPool, ref _worldCursor);
            if (source == null) return;
            source.Stop();
            source.transform.position = position;
            source.clip = clip;
            source.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            source.volume = Mathf.Clamp01(volume * masterVolume);
            source.Play();
        }

        private void Play2D(string clipName, float volume, float pitch = 1f)
        {
            Play2DClip(LoadClip(clipName), volume, pitch);
        }

        private void PlayAt(string clipName, Vector3 position, float volume, float pitch = 1f)
        {
            PlayAtClip(LoadClip(clipName), position, volume, pitch);
        }

        // ============================================================
        // Water sample caches for zone ambience
        // ============================================================

        private void CacheWaterSamples()
        {
            _samplesAttempted = true;
            _riverSamples = SampleMeshVertices("Water_River", 220);
            _swampSamples = SampleMeshVertices("Water_Swamp", 220);
            _brookSamples = SampleMeshVertices("Water_Stream", 220);
            _pondSamples = SampleMeshVertices("Water_Pond", 220);
        }

        private static Vector2[] SampleMeshVertices(string objectName, int maxSamples)
        {
            GameObject go = GameObject.Find(objectName);
            if (go == null) return new Vector2[0];
            MeshFilter filter = go.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return new Vector2[0];

            Vector3[] vertices = filter.sharedMesh.vertices;
            if (vertices == null || vertices.Length == 0) return new Vector2[0];

            int step = Mathf.Max(1, vertices.Length / Mathf.Max(1, maxSamples));
            Transform t = filter.transform;
            var result = new List<Vector2>(vertices.Length / step + 1);
            for (int i = 0; i < vertices.Length; i += step)
            {
                Vector3 world = t.TransformPoint(vertices[i]);
                result.Add(new Vector2(world.x, world.z));
            }
            return result.ToArray();
        }

        private float DistanceToSamples(Vector3 position, Vector2[] samples)
        {
            if (samples == null || samples.Length == 0) return float.MaxValue;
            float best = float.MaxValue;
            float px = position.x;
            float pz = position.z;
            for (int i = 0; i < samples.Length; i++)
            {
                float dx = px - samples[i].x;
                float dz = pz - samples[i].y;
                float sqr = dx * dx + dz * dz;
                if (sqr < best) best = sqr;
            }
            return Mathf.Sqrt(best);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            if (Mathf.Approximately(edge0, edge1)) return x < edge0 ? 0f : 1f;
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private float EvaluateRiverProximity(Vector3 position)
        {
            float distance = DistanceToSamples(position, _riverSamples);
            if (distance >= float.MaxValue * 0.5f) return 0f;
            return 1f - SmoothStep01(riverFullDistance, riverFadeDistance, distance);
        }

        private float EvaluateBrookProximity(Vector3 position)
        {
            float distance = DistanceToSamples(position, _brookSamples);
            if (distance >= float.MaxValue * 0.5f) return 0f;
            return 1f - SmoothStep01(brookFullDistance, brookFadeDistance, distance);
        }

        private float EvaluatePondProximity(Vector3 position)
        {
            float proximity = 0f;
            float distance = DistanceToSamples(position, _pondSamples);
            if (distance < float.MaxValue * 0.5f)
                proximity = 1f - SmoothStep01(pondFullDistance, pondFadeDistance, distance);

            // The pond also carries a little damp, still-water presence on its banks.
            const float cx = 126f;
            const float cz = 301f;
            const float rx = 12.5f;
            const float rz = 8.5f;
            float dx = (position.x - cx) / rx;
            float dz = (position.z - cz) / rz;
            float radial = Mathf.Sqrt(dx * dx + dz * dz);
            float ellipse = 1f - SmoothStep01(1.05f, 1.9f, radial);
            return Mathf.Max(proximity, ellipse * 0.85f);
        }

        private float EvaluateSwampProximity(Vector3 position)
        {
            // The swamp also covers muddy ground between the pools.
            const float cx = 291.5f;
            const float cz = 379.5f;
            const float rx = 105.3f;
            const float rz = 99f;
            float dx = (position.x - cx) / rx;
            float dz = (position.z - cz) / rz;
            float radial = Mathf.Sqrt(dx * dx + dz * dz);

            float proximity = 0f;
            // The swamp water fan mesh has a few stretched rim vertices reaching toward the river
            // valley, so only trust the mesh proximity well inside the swamp footprint.
            if (radial <= 1.05f)
            {
                float distance = DistanceToSamples(position, _swampSamples);
                if (distance < float.MaxValue * 0.5f)
                    proximity = 1f - SmoothStep01(swampFullDistance, swampFadeDistance, distance);
            }

            float ellipse = 1f - SmoothStep01(0.86f, 1.08f, radial);
            return Mathf.Max(proximity, ellipse * 0.9f);
        }

        // ============================================================
        // Update: ambience, weather, footsteps
        // ============================================================

        private void Update()
        {
            if (Instance != this) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;

            ResolveSceneRefs();
            if (!_samplesAttempted) CacheWaterSamples();

            UpdateAmbience(dt);
            UpdateWeatherAudio(dt);
            UpdatePlayerFootsteps(dt);
        }

        private void UpdateAmbience(float dt)
        {
            float river = 0f;
            float swamp = 0f;
            float brook = 0f;
            float pond = 0f;
            float night = 0f;
            float lightning = 0f;
            float rain = 0f;

            if (_sky != null)
            {
                rain = Mathf.Clamp01(_sky.CurrentRainIntensity);
                if (_sky.HasAtmosphere)
                {
                    TestIslandAtmosphereState a = _sky.CurrentAtmosphere;
                    night = Mathf.Clamp01(a.nightAmount);
                    lightning = Mathf.Clamp01(a.lightning);
                }
            }
            if (_weatherManager != null)
                rain = Mathf.Max(rain, Mathf.Clamp01(_weatherManager.CurrentRainIntensity));

            PlayerWaterDepth = 0f;
            bool playerInWater = false;
            TestIslandWaterKind playerWaterKind = TestIslandWaterKind.River;
            if (_player != null)
            {
                Vector3 pos = _player.position;
                if (TestIslandWaterInteraction.TrySampleWaterKind(pos, out float depth, out TestIslandWaterKind kind))
                {
                    PlayerWaterDepth = depth;
                    playerWaterKind = kind;
                    if (depth > 0.05f)
                    {
                        playerInWater = true;
                        switch (kind)
                        {
                            case TestIslandWaterKind.Swamp: swamp = 1f; break;
                            case TestIslandWaterKind.Stream: brook = 1f; break;
                            case TestIslandWaterKind.Pond: pond = 1f; break;
                            default: river = 1f; break;
                        }
                    }
                }

                river = Mathf.Max(river, EvaluateRiverProximity(pos));
                swamp = Mathf.Max(swamp, EvaluateSwampProximity(pos));
                brook = Mathf.Max(brook, EvaluateBrookProximity(pos));
                pond = Mathf.Max(pond, EvaluatePondProximity(pos));

                // When the listener is deep in the swamp, let the swamp take priority over the river.
                if (swamp > 0.6f)
                {
                    float swampMix = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(0.6f, 1f, swamp));
                    river *= swampMix;
                    brook *= swampMix;
                    pond *= swampMix;
                }
                // Stream inflow and pond overlap: the pond keeps more presence at its own shore.
                if (pond > 0.5f)
                    brook *= Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.5f, 1f, pond));
            }

            float waterDominant = Mathf.Max(Mathf.Max(river, swamp * 0.92f), Mathf.Max(brook * 0.95f, pond * 0.95f));
            float forest = Mathf.Clamp01(1f - waterDominant);

            if (playerInWater && PlayerWaterDepth > 0.15f)
            {
                switch (playerWaterKind)
                {
                    case TestIslandWaterKind.Swamp: ActiveZone = "SwampWater"; break;
                    case TestIslandWaterKind.Stream: ActiveZone = "StreamWater"; break;
                    case TestIslandWaterKind.Pond: ActiveZone = "PondWater"; break;
                    default: ActiveZone = "RiverWater"; break;
                }
            }
            else
            {
                float best = 0f;
                string bestZone = "Forest";
                if (river > best) { best = river; bestZone = "River"; }
                if (pond > best) { best = pond; bestZone = "Pond"; }
                if (brook > best) { best = brook; bestZone = "Stream"; }
                if (swamp > best) { best = swamp; bestZone = "Swamp"; }
                ActiveZone = best >= 0.45f ? bestZone : "Forest";
            }

            _smoothedNight = Mathf.MoveTowards(_smoothedNight, night, dt * 0.8f);
            _smoothedRain = Mathf.MoveTowards(_smoothedRain, rain, dt * 1.6f);
            float stormTarget = ComputeStormFactor(rain);
            _smoothedStorm = Mathf.MoveTowards(_smoothedStorm, stormTarget, dt * 1.2f);

            float n = _smoothedNight;
            float r = _smoothedRain;
            float storm = _smoothedStorm;

            float riverTarget = river * riverBaseVolume * (1f - r * 0.12f);
            float swampTarget = swamp * swampBaseVolume * (1f + r * 0.08f);
            float brookTarget = brook * brookBaseVolume * (1f - r * 0.10f);
            float pondTarget = pond * pondBaseVolume * (1f + r * 0.06f);
            float forestTarget = forest * forestBaseVolume * (1f - n * 0.72f) * (1f - r * 0.45f);
            float nightTarget = n * nightBaseVolume * (1f - r * 0.55f) * (0.72f + 0.28f * forest);
            float rainTarget = r * rainBaseVolume;
            float stormTargetVolume = storm * stormBaseVolume;

            FadeSource(_riverSource, riverTarget * masterVolume, dt, 0.9f);
            FadeSource(_swampSource, swampTarget * masterVolume, dt, 0.9f);
            FadeSource(_brookSource, brookTarget * masterVolume, dt, 1.0f);
            FadeSource(_pondSource, pondTarget * masterVolume, dt, 0.8f);
            FadeSource(_forestSource, forestTarget * masterVolume, dt, 0.8f);
            FadeSource(_nightSource, nightTarget * masterVolume, dt, 0.8f);
            FadeSource(_rainSource, rainTarget * masterVolume, dt, 1.4f);
            FadeSource(_stormSource, stormTargetVolume * masterVolume, dt, 1.1f);

            _currentLightning = lightning;
            _currentStormFactor = storm;
            _currentRain = r;
        }

        private float _currentLightning;
        private float _currentStormFactor;
        private float _currentRain;

        private float ComputeStormFactor(float rain)
        {
            float factor = Mathf.InverseLerp(0.55f, 0.95f, rain);
            if (_sky != null)
            {
                if (_sky.weather == TestIslandWeatherPreset.Thunderstorm ||
                    _sky.weather == TestIslandWeatherPreset.MushroomCloud)
                    factor = Mathf.Max(factor, 0.85f);
            }
            return Mathf.Clamp01(factor);
        }

        private static void FadeSource(AudioSource source, float target, float dt, float speed)
        {
            if (source == null) return;
            float k = 1f - Mathf.Exp(-dt * speed);
            source.volume = Mathf.Lerp(source.volume, target, k);
            if (target <= 0.0005f && source.volume < 0.003f)
                source.volume = 0f;
            if (source.clip == null) source.volume = 0f;
        }

        private void UpdateWeatherAudio(float dt)
        {
            if (_sky != null)
            {
                if (_currentLightning > 0.12f && Time.time >= _lightningCooldown &&
                    _pendingThunderTime <= 0f && _currentStormFactor > 0.2f)
                {
                    _pendingThunderClip = Random.value < 0.45f ? "amb_thunder_1" : "amb_thunder_2";
                    _pendingThunderVolume = Mathf.Lerp(0.4f, 0.75f, _currentStormFactor);
                    _pendingThunderTime = Time.time + Random.Range(0.5f, 2.2f);
                    _lightningCooldown = Time.time + Random.Range(4f, 8f);
                }
            }

            if (_currentStormFactor > 0.45f && Time.time >= _nextAmbientThunder &&
                _pendingThunderTime <= 0f)
            {
                _pendingThunderClip = Random.value < 0.35f ? "amb_thunder_1" : "amb_thunder_2";
                _pendingThunderVolume = Mathf.Lerp(0.28f, 0.55f, _currentStormFactor);
                _pendingThunderTime = Time.time + Random.Range(0.4f, 1.2f);
                _nextAmbientThunder = Time.time + Random.Range(9f, 20f);
            }

            if (_pendingThunderTime > 0f && Time.time >= _pendingThunderTime)
            {
                _pendingThunderTime = 0f;
                Play2D(_pendingThunderClip, _pendingThunderVolume, Random.Range(0.94f, 1.05f));
                PlayedThunder++;
            }

            if (_smoothedNight > 0.55f && _currentRain < 0.25f && Time.time >= _nextOwlTime)
            {
                Play2D("amb_owl_1", 0.34f * _smoothedNight, Random.Range(0.92f, 1.08f));
                PlayedOwl++;
                _nextOwlTime = Time.time + Random.Range(16f, 34f);
            }
        }

        private void UpdatePlayerFootsteps(float dt)
        {
            if (_player == null) return;

            Vector3 position = _player.position;
            if (!_hasPlayerLastPosition)
            {
                _playerLastPosition = position;
                _hasPlayerLastPosition = true;
                _stepAccumulator = 0f;
                return;
            }

            Vector3 delta = position - _playerLastPosition;
            delta.y = 0f;
            float distance = delta.magnitude;
            _playerLastPosition = position;

            if (distance > 4f)
            {
                _stepAccumulator = 0f;
                return;
            }

            float speed = distance / Mathf.Max(dt, 0.0001f);
            bool dead = _playerController != null && _playerController.IsDead;
            bool grounded = _playerController == null || _playerController.IsGrounded;
            bool inWater = PlayerWaterDepth > 0.07f;

            if (dead || !grounded || inWater || speed < 0.5f || speed > 11.5f)
            {
                _stepAccumulator = 0f;
                return;
            }

            _stepAccumulator += distance;
            float stride = speed > 4.3f ? Mathf.Max(0.4f, runStepDistance) : Mathf.Max(0.3f, walkStepDistance);
            if (_stepAccumulator < stride) return;
            _stepAccumulator = Mathf.Repeat(_stepAccumulator, stride);

            bool muddy = MudFootprintSystem.Instance != null && MudFootprintSystem.Instance.IsMudAt(position);
            if (muddy)
            {
                AudioClip clip = PickVariant(_mudSteps);
                if (clip != null)
                {
                    float volume = mudStepVolume * (speed > 4.3f ? 1.18f : 1f);
                    Play2DClip(clip, volume, Random.Range(0.92f, 1.06f));
                }
                LastFootstepSurface = FootstepSurface.Mud;
            }
            else
            {
                AudioClip clip = PickVariant(_grassSteps);
                if (clip != null)
                {
                    float volume = grassStepVolume * (speed > 4.3f ? 1.2f : 1f);
                    Play2DClip(clip, volume, Random.Range(0.93f, 1.07f));
                }
                LastFootstepSurface = FootstepSurface.Grass;
            }
            PlayedFootsteps++;
        }

        // ============================================================
        // Static API used by water interaction and gameplay scripts
        // ============================================================

        public static void PlayWaterEntry(Vector3 position, bool swamp, float strength)
        {
            PlayWaterEntry(position, swamp ? TestIslandWaterKind.Swamp : TestIslandWaterKind.River, strength);
        }

        public static void PlayWaterEntry(Vector3 position, TestIslandWaterKind kind, float strength)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            strength = Mathf.Clamp01(strength);
            bool big = strength >= 0.55f;
            bool swamp = kind == TestIslandWaterKind.Swamp;
            string clip = swamp
                ? (big ? "swamp_splash_big" : "swamp_splash_small")
                : (big ? "water_splash_big" : "water_splash_small");
            float volume = Mathf.Lerp(0.34f, 0.82f, strength);
            float pitch = Random.Range(0.94f, 1.06f);
            if (kind == TestIslandWaterKind.Stream) pitch *= 1.06f;
            else if (kind == TestIslandWaterKind.Pond) pitch *= 0.95f;
            m.PlayAt(clip, position, volume, pitch);
            m.PlayedSplashEntries++;
        }

        public static void PlayWaterStep(Vector3 position, bool swamp, float speedNorm, float radius)
        {
            PlayWaterStep(position, swamp ? TestIslandWaterKind.Swamp : TestIslandWaterKind.River, speedNorm, radius);
        }

        public static void PlayWaterStep(Vector3 position, TestIslandWaterKind kind, float speedNorm, float radius)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            bool swamp = kind == TestIslandWaterKind.Swamp;
            AudioClip clip = PickVariant(swamp ? m._swampWades : m._riverWades);
            if (clip == null) return;
            float volume = Mathf.Lerp(0.16f, 0.48f, Mathf.Clamp01(speedNorm)) *
                           Mathf.Clamp(radius / 0.42f, 0.7f, 1.35f);
            float pitch = Random.Range(0.9f, 1.08f) * (swamp ? 0.92f : 1f);
            if (kind == TestIslandWaterKind.Stream) pitch *= 1.07f;
            else if (kind == TestIslandWaterKind.Pond) pitch *= 0.95f;
            m.PlayAtClip(clip, position, volume, pitch);
            m.PlayedWaterSteps++;
        }

        public static void PlayFootstepSurface(FootstepSurface surface, Vector3 position, float intensity = 1f)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            AudioClip clip = surface == FootstepSurface.Mud ? PickVariant(m._mudSteps) : PickVariant(m._grassSteps);
            if (clip == null) return;
            float volume = (surface == FootstepSurface.Mud ? m.mudStepVolume : m.grassStepVolume) *
                           Mathf.Max(0.1f, intensity);
            m.Play2DClip(clip, volume, Random.Range(0.93f, 1.07f));
            m.LastFootstepSurface = surface;
            m.PlayedFootsteps++;
        }

        public static void PlayPickup(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.PlayAt("sfx_pickup", position, 0.72f, Random.Range(0.97f, 1.04f));
        }

        public static void PlayHit(Vector3 position, float strength = 1f)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            string clip = strength >= 0.85f ? "sfx_hit" : "sfx_hit_light";
            m.PlayAt(clip, position, Mathf.Lerp(0.55f, 0.86f, Mathf.Clamp01(strength)), Random.Range(0.95f, 1.05f));
        }

        public static void PlaySwing(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.Play2D("sfx_swing", 0.48f, Random.Range(0.94f, 1.06f));
        }

        public static void PlayAttackWindup(Vector3 position, float pitch = 1f, float volume = 0.65f)
        {
            TestIslandAudioManager m = Instance;
            if (m == null || m._attackWindupClip == null) return;
            m.PlayAtClip(m._attackWindupClip, position, volume, pitch);
            m.PlayedAttackWindups++;
        }

        public static void PlayDeath(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.PlayAt("sfx_death", position, 0.82f, Random.Range(0.94f, 1.04f));
        }

        public static void PlayDialogueOpen()
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.Play2D("sfx_dialogue_open", 0.52f, 1f);
        }

        public static void PlayDialogueBlip()
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.Play2D("sfx_dialogue_blip", 0.34f, Random.Range(0.94f, 1.06f));
        }

        public static void PlayChestOpen(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.PlayAt("sfx_chest_open", position, 0.8f, Random.Range(0.96f, 1.04f));
        }

        public static void PlayBarrier(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.PlayAt("sfx_barrier", position, 0.86f, 1f);
        }

        public static void PlayWorldInteract(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.PlayAt("sfx_dialogue_open", position, 0.42f, Random.Range(0.9f, 1.02f));
        }

        public static void PlayAnomalyWhisper(Vector3 position)
        {
            TestIslandAudioManager m = Instance;
            if (m == null) return;
            m.PlayAt("sfx_anomaly_whisper", position, 0.52f, Random.Range(0.94f, 1.04f));
        }
    }
}
