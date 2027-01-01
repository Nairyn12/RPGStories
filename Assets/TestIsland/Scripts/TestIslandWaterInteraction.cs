using System.Collections.Generic;
using Game.RPG;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Interactive water layer for TestIsland rivers and swamp:
    /// wading player / NPC / animals create expanding wave rings, foam contours and wake trails,
    /// and rain produces procedural expanding droplets on both water bodies.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public sealed class TestIslandWaterInteraction : MonoBehaviour
    {
        [Header("Water References")]
        [SerializeField] private Renderer riverRenderer;
        [SerializeField] private Renderer swampRenderer;
        [SerializeField] private Material riverOverlayMaterial;
        [SerializeField] private Material swampOverlayMaterial;
        [SerializeField] private TestIslandSkyWeather skyWeather;

        [Header("Tuning")]
        [SerializeField] private float entityRefreshInterval = 0.4f;
        [SerializeField] private float rainRippleResponse = 4f;
        [SerializeField] private float riverWaterYOverride = float.NaN;
        [SerializeField] private float swampWaterYOverride = float.NaN;

        private const int MaxRipples = 40;
        private const int MaxFoam = 16;

        private enum EntityKind
        {
            Player,
            Npc,
            Animal
        }

        public static TestIslandWaterInteraction Instance { get; private set; }

        private sealed class Ripple
        {
            public Vector2 position;
            public float age;
            public float life;
            public float startRadius;
            public float speed;
            public float width;
            public float amplitude;
            public float foam;
            public float seed;
            public Vector2 direction;
            public float directionBias;
        }

        private sealed class WaterBody
        {
            public string name;
            public bool isSwamp;
            public TestIslandWaterKind kind;
            public TestIslandWaterBodyTag tag;
            public Renderer source;
            public Renderer overlay;
            public MaterialPropertyBlock propertyBlock;
            public Bounds bounds;
            public float waterY;
            public readonly List<Ripple> ripples = new List<Ripple>(MaxRipples);
            public readonly Vector4[] ripplePos = new Vector4[MaxRipples];
            public readonly Vector4[] rippleParams = new Vector4[MaxRipples];
            public readonly Vector4[] rippleDir = new Vector4[MaxRipples];
            public readonly Vector4[] foamData = new Vector4[MaxFoam];
            public int foamCount;
            public int rippleCount;
        }

        private sealed class TrackedEntity
        {
            public Transform transform;
            public EntityKind kind;
            public float radius;
            public float trailStep;
            public float idleInterval;
            public float idleTimer;
            public float trailAccum;
            public float emitCooldown;
            public float speed;
            public float submersion;
            public float seed;
            public Vector3 lastPosition;
            public bool hasLastPosition;
            public bool inWater;
            public int bodyIndex = -1;
        }

        private readonly List<WaterBody> _bodies = new List<WaterBody>();
        private readonly List<TrackedEntity> _entities = new List<TrackedEntity>();
        private readonly Dictionary<int, TrackedEntity> _entityLookup = new Dictionary<int, TrackedEntity>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<GameObject> _runtimeOverlays = new List<GameObject>();

        private ParticleSystem _splashParticles;
        private Material _splashMaterial;
        private Texture2D _splashTexture;

        private Terrain _terrain;
        private TestIslandWeatherManager _weatherManager;
        private TestIslandUnderwaterEffect _underwaterEffect;
        private float _rainVisual;
        private float _nextEntityRefresh;

        public int OverlayCount => _bodies.Count;
        public int ActiveWadingEntities { get; private set; }
        public int ActiveRiverRipples => _bodies.Count > 0 ? _bodies[0].rippleCount : 0;
        public int ActiveSwampRipples => _bodies.Count > 1 ? _bodies[1].rippleCount : 0;
        public int ActiveRiverFoam => _bodies.Count > 0 ? _bodies[0].foamCount : 0;
        public int ActiveSwampFoam => _bodies.Count > 1 ? _bodies[1].foamCount : 0;
        public int BodyCount => _bodies.Count;
        public int ActivePondRipples => GetRipplesOfKind(TestIslandWaterKind.Pond);
        public int ActiveStreamRipples => GetRipplesOfKind(TestIslandWaterKind.Stream);
        public float RainVisualValue => _rainVisual;
        public int SplashEmissions { get; private set; }

        private void Awake()
        {
            Instance = this;
            WorldMovementModifier.WaterSpeedMultiplierProvider = GetSpeedMultiplier;
            WorldMovementModifier.WaterSampleProvider = TryGetWaterSampleInternal;
            ResolveReferences();
            BuildBodies();
            CreateSplashSystem();
            EnsureUnderwaterEffect();
            RefreshEntities();
        }

        private void OnEnable()
        {
            ResolveReferences();
            if (_bodies.Count == 0)
                BuildBodies();
            EnsureUnderwaterEffect();
            _nextEntityRefresh = 0f;
        }

        private void EnsureUnderwaterEffect()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            if (_underwaterEffect == null)
                _underwaterEffect = cam.GetComponent<TestIslandUnderwaterEffect>();
            if (_underwaterEffect == null)
                _underwaterEffect = cam.gameObject.AddComponent<TestIslandUnderwaterEffect>();
            _underwaterEffect.SetSkyWeather(skyWeather);
        }

        private int GetRipplesOfKind(TestIslandWaterKind kind)
        {
            for (int i = 0; i < _bodies.Count; i++)
                if (_bodies[i].kind == kind) return _bodies[i].rippleCount;
            return 0;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                WorldMovementModifier.ClearProvider();
            }
            if (_splashParticles != null) Destroy(_splashParticles.gameObject);
            if (_splashMaterial != null) Destroy(_splashMaterial);
            if (_splashTexture != null) Destroy(_splashTexture);
            for (int i = 0; i < _runtimeOverlays.Count; i++)
            {
                if (_runtimeOverlays[i] != null) Destroy(_runtimeOverlays[i]);
            }
            _runtimeOverlays.Clear();
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null) Destroy(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();
            Shader.SetGlobalFloat("_TI_WaterRain", 0f);
        }

        private void ResolveReferences()
        {
            if (riverRenderer == null)
            {
                GameObject go = GameObject.Find("Water_River");
                if (go != null) riverRenderer = go.GetComponent<Renderer>();
            }
            if (swampRenderer == null)
            {
                GameObject go = GameObject.Find("Water_Swamp");
                if (go != null) swampRenderer = go.GetComponent<Renderer>();
            }
            if (skyWeather == null) skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();
            if (_weatherManager == null) _weatherManager = FindFirstObjectByType<TestIslandWeatherManager>();
            if (_terrain == null)
                _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
        }

        private void BuildBodies()
        {
            if (_bodies.Count > 0) return;
            AddBody("River", riverRenderer, riverOverlayMaterial, false, riverWaterYOverride,
                TestIslandWaterKind.River, null,
                new Color(0.68f, 0.80f, 0.88f, 1f),
                new Color(0.86f, 0.92f, 0.96f, 1f),
                new Color(0.04f, 0.08f, 0.10f, 1f),
                0.50f, 0.70f, 0.85f, 0.32f);
            AddBody("Swamp", swampRenderer, swampOverlayMaterial, true, swampWaterYOverride,
                TestIslandWaterKind.Swamp, null,
                new Color(0.46f, 0.53f, 0.50f, 1f),
                new Color(0.60f, 0.65f, 0.60f, 1f),
                new Color(0.03f, 0.045f, 0.035f, 1f),
                0.38f, 0.50f, 0.70f, 0.26f);
            AddTaggedBodies();
        }

        private void AddTaggedBodies()
        {
            TestIslandWaterBodyTag[] tags =
                FindObjectsByType<TestIslandWaterBodyTag>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < tags.Length; i++)
            {
                TestIslandWaterBodyTag tag = tags[i];
                if (tag == null) continue;
                Renderer source = tag.GetComponent<Renderer>();
                if (source == null) continue;
                bool alreadyAdded = false;
                for (int b = 0; b < _bodies.Count; b++)
                {
                    if (_bodies[b].source == source) { alreadyAdded = true; break; }
                }
                if (alreadyAdded) continue;

                if (tag.kind == TestIslandWaterKind.Pond)
                {
                    AddBody("Pond", source, tag.overlayMaterial, false, tag.waterY,
                        TestIslandWaterKind.Pond, tag,
                        new Color(0.58f, 0.78f, 0.80f, 1f),
                        new Color(0.86f, 0.94f, 0.96f, 1f),
                        new Color(0.035f, 0.085f, 0.075f, 1f),
                        0.44f, 0.62f, 0.80f, 0.40f);
                }
                else
                {
                    AddBody("Stream", source, tag.overlayMaterial, false, tag.waterY,
                        TestIslandWaterKind.Stream, tag,
                        new Color(0.72f, 0.86f, 0.92f, 1f),
                        new Color(0.90f, 0.96f, 0.99f, 1f),
                        new Color(0.04f, 0.09f, 0.11f, 1f),
                        0.42f, 0.55f, 0.60f, 0.36f);
                }
            }
        }

        private void AddBody(string bodyName, Renderer source, Material overlayMaterial, bool isSwamp, float yOverride,
            TestIslandWaterKind kind, TestIslandWaterBodyTag tag,
            Color waveColor, Color foamColor, Color darkColor,
            float waveIntensity, float foamIntensity, float rainMul, float troughIntensity)
        {
            if (source == null) return;
            MeshFilter sourceMesh = source.GetComponent<MeshFilter>();
            if (sourceMesh == null || sourceMesh.sharedMesh == null) return;

            Material material = overlayMaterial;
            if (material == null)
            {
                Shader shader = Shader.Find("TestIsland/WaterInteractionOverlay");
                if (shader == null)
                {
                    Debug.LogWarning("[TestIslandWaterInteraction] Shader 'TestIsland/WaterInteractionOverlay' not found.");
                    return;
                }
                material = new Material(shader) { name = "RuntimeWaterInteraction_" + bodyName };
                material.SetColor("_WaveColor", waveColor);
                material.SetColor("_FoamColor", foamColor);
                material.SetColor("_DarkColor", darkColor);
                material.SetFloat("_WaveIntensity", waveIntensity);
                material.SetFloat("_FoamIntensity", foamIntensity);
                material.SetFloat("_RainIntensityMul", rainMul);
                material.SetFloat("_TroughIntensity", troughIntensity);
                _runtimeMaterials.Add(material);
            }
            material.renderQueue = 3005;

            GameObject overlayGo = new GameObject("WaterInteractionOverlay");
            overlayGo.transform.SetParent(source.transform, false);
            overlayGo.transform.localPosition = Vector3.zero;
            overlayGo.transform.localRotation = Quaternion.identity;
            overlayGo.transform.localScale = Vector3.one;
            overlayGo.layer = source.gameObject.layer;

            MeshFilter meshFilter = overlayGo.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = sourceMesh.sharedMesh;
            MeshRenderer meshRenderer = overlayGo.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            meshRenderer.enabled = true;
            _runtimeOverlays.Add(overlayGo);

            Bounds bounds = source.bounds;
            WaterBody body = new WaterBody
            {
                name = bodyName,
                isSwamp = isSwamp,
                kind = kind,
                tag = tag,
                source = source,
                overlay = meshRenderer,
                propertyBlock = new MaterialPropertyBlock(),
                bounds = bounds,
                waterY = float.IsNaN(yOverride) ? bounds.center.y : yOverride
            };
            _bodies.Add(body);
        }

        private void Update()
        {
            if (_bodies.Count == 0) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            UpdateAtmosphereGlobals(dt);
            if (Time.unscaledTime >= _nextEntityRefresh)
            {
                _nextEntityRefresh = Time.unscaledTime + Mathf.Max(0.1f, entityRefreshInterval);
                RefreshEntities();
            }

            for (int i = 0; i < _bodies.Count; i++)
            {
                WaterBody body = _bodies[i];
                body.foamCount = 0;
                for (int r = body.ripples.Count - 1; r >= 0; r--)
                {
                    Ripple ripple = body.ripples[r];
                    ripple.age += dt;
                    if (ripple.age >= ripple.life)
                        body.ripples.RemoveAt(r);
                }
            }

            ProcessEntities(dt);

            for (int i = 0; i < _bodies.Count; i++)
                PushBodyToRenderer(_bodies[i]);
        }

        private void UpdateAtmosphereGlobals(float dt)
        {
            if (skyWeather == null) skyWeather = FindFirstObjectByType<TestIslandSkyWeather>();
            if (_weatherManager == null) _weatherManager = FindFirstObjectByType<TestIslandWeatherManager>();

            Color light = new Color(0.78f, 0.84f, 0.92f, 1f);
            float targetRain = 0f;
            if (skyWeather != null && skyWeather.HasAtmosphere)
            {
                TestIslandAtmosphereState a = skyWeather.CurrentAtmosphere;
                light.r = a.ambient.r * 1.12f + a.lightColor.r * (a.lightIntensity * 0.82f);
                light.g = a.ambient.g * 1.12f + a.lightColor.g * (a.lightIntensity * 0.82f);
                light.b = a.ambient.b * 1.12f + a.lightColor.b * (a.lightIntensity * 0.82f);
                light.a = 1f;
            }
            if (skyWeather != null)
                targetRain = Mathf.Clamp01(skyWeather.CurrentRainIntensity);
            if (_weatherManager != null)
                targetRain = Mathf.Max(targetRain, Mathf.Clamp01(_weatherManager.CurrentRainIntensity));

            _rainVisual = Mathf.MoveTowards(_rainVisual, targetRain, dt * Mathf.Max(0.1f, rainRippleResponse));

            Vector2 lightDir = new Vector2(0.35f, 0.94f);
            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                Vector3 forward = sun.transform.forward;
                Vector2 horizontal = new Vector2(-forward.x, -forward.z);
                if (horizontal.sqrMagnitude > 0.0001f)
                    lightDir = horizontal.normalized;
            }

            Shader.SetGlobalColor("_TI_WaterLight", light);
            Shader.SetGlobalVector("_TI_WaterLightDir", new Vector4(lightDir.x, lightDir.y, 0f, 0f));
            Shader.SetGlobalFloat("_TI_WaterRain", _rainVisual);

            if (_splashMaterial != null)
            {
                float brightness = Mathf.Clamp(light.r * 0.35f + light.g * 0.4f + light.b * 0.25f, 0.38f, 1f);
                _splashMaterial.SetColor("_Color", new Color(brightness, brightness, brightness, 1f));
            }
        }

        // ============================================================
        // Splash particles
        // ============================================================

        private void CreateSplashSystem()
        {
            if (_splashParticles != null) return;

            _splashTexture = BuildDropletTexture(32);
            Shader shader = Resources.Load<Shader>("Shaders/TestIslandMudParticle");
            if (shader == null) shader = Shader.Find("TestIsland/MudParticle");
            if (shader != null)
            {
                _splashMaterial = new Material(shader);
                _splashMaterial.SetTexture("_MainTex", _splashTexture);
                _splashMaterial.SetColor("_Color", Color.white);
            }

            GameObject go = new GameObject("WaterSplashParticles");
            go.transform.SetParent(transform, false);
            _splashParticles = go.AddComponent<ParticleSystem>();

            var main = _splashParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 280;
            main.startSpeed = 0f;
            main.startLifetime = 0.5f;
            main.startSize = 0.05f;
            main.startColor = new Color(0.84f, 0.92f, 0.98f, 0.9f);
            main.gravityModifier = 1.5f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = _splashParticles.emission;
            emission.enabled = false;
            var shape = _splashParticles.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                if (_splashMaterial != null) renderer.sharedMaterial = _splashMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            _splashParticles.Play();
        }

        private static Texture2D BuildDropletTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "WaterDropletParticle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - d);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    // Brighter core for a wet highlight feel.
                    float core = Mathf.Clamp01(1f - d * 1.7f);
                    float c = Mathf.Lerp(0.82f, 1f, core);
                    pixels[y * size + x] = new Color(c, c, c, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private void EmitSplashParticles(WaterBody body, float surfaceY, Vector3 footPosition, Vector2 moveDirection,
            float speed, float radius, float strength, bool entry)
        {
            if (_splashParticles == null) return;

            strength = Mathf.Clamp01(strength);
            float sizeScale = Mathf.Clamp(radius / 0.42f, 0.6f, 1.5f);
            int count = entry
                ? Mathf.RoundToInt(Mathf.Lerp(8f, 20f, strength) * sizeScale)
                : Mathf.RoundToInt(Mathf.Lerp(4f, 9f, strength) * Mathf.Clamp(sizeScale, 0.7f, 1.2f));
            if (count <= 0) return;

            Vector3 dir = new Vector3(moveDirection.x, 0f, moveDirection.y);
            if (dir.sqrMagnitude > 0.0001f) dir.Normalize();
            else dir = Vector3.forward;

            float power = Mathf.Lerp(0.75f, 1.4f, strength) * (entry ? 1.1f : 1f);
            Color baseColor = body.isSwamp
                ? new Color(0.58f, 0.64f, 0.57f, 1f)
                : new Color(0.86f, 0.93f, 0.99f, 1f);
            Vector3 center = new Vector3(footPosition.x, surfaceY + 0.02f, footPosition.z);

            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 velocity = (Vector3.up * Random.Range(0.95f, 2.25f) +
                                    radial * Random.Range(0.2f, 0.95f) +
                                    dir * Random.Range(0.1f, 0.6f)) * power;

                Color c = baseColor * Random.Range(0.86f, 1f);
                c.a = Random.Range(0.65f, 0.95f);

                var ep = new ParticleSystem.EmitParams
                {
                    position = center + radial * Random.Range(0f, radius * 0.45f) + Vector3.up * Random.Range(0f, 0.05f),
                    velocity = velocity,
                    startLifetime = Random.Range(0.34f, 0.68f) * (entry ? 1.1f : 0.92f),
                    startSize = Random.Range(0.032f, 0.078f) * sizeScale,
                    startColor = c
                };
                _splashParticles.Emit(ep, 1);
            }
            SplashEmissions++;
        }

        private void RefreshEntities()
        {
            HashSet<int> alive = new HashSet<int>();

            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player != null && player.gameObject.activeInHierarchy)
                RegisterEntity(player.transform, EntityKind.Player, 0.42f, 0.72f, 0.85f, alive);

            NPCInteractable[] npcs = FindObjectsByType<NPCInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < npcs.Length; i++)
            {
                NPCInteractable npc = npcs[i];
                if (npc != null && npc.gameObject.activeInHierarchy)
                    RegisterEntity(npc.transform, EntityKind.Npc, 0.36f, 0.72f, 1.15f, alive);
            }
            SimpleNpcImitator[] imitators = FindObjectsByType<SimpleNpcImitator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < imitators.Length; i++)
            {
                SimpleNpcImitator npc = imitators[i];
                if (npc != null && npc.gameObject.activeInHierarchy)
                    RegisterEntity(npc.transform, EntityKind.Npc, 0.36f, 0.72f, 1.15f, alive);
            }

            AnimalWanderer[] animals = FindObjectsByType<AnimalWanderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < animals.Length; i++)
            {
                AnimalWanderer animal = animals[i];
                if (animal == null || !animal.gameObject.activeInHierarchy || animal.IsDead) continue;
                float radius = GetAnimalRadius(animal.Species);
                RegisterEntity(animal.transform, EntityKind.Animal, radius, Mathf.Max(0.34f, radius * 1.25f), 1.6f, alive);
            }

            for (int i = _entities.Count - 1; i >= 0; i--)
            {
                TrackedEntity entity = _entities[i];
                int id = entity.transform != null ? entity.transform.GetInstanceID() : 0;
                if (entity.transform == null || !alive.Contains(id))
                {
                    if (entity.transform != null) _entityLookup.Remove(id);
                    _entities.RemoveAt(i);
                }
            }
        }

        private void RegisterEntity(Transform target, EntityKind kind, float radius, float trailStep, float idleInterval, HashSet<int> alive)
        {
            if (target == null) return;
            int id = target.GetInstanceID();
            if (!alive.Add(id)) return;

            if (!_entityLookup.TryGetValue(id, out TrackedEntity entity) || entity.transform != target)
            {
                entity = new TrackedEntity
                {
                    transform = target,
                    kind = kind,
                    radius = radius,
                    trailStep = trailStep,
                    idleInterval = idleInterval,
                    seed = (id * 0.0017f) % 37f,
                    idleTimer = idleInterval * Random.value,
                    lastPosition = target.position,
                    hasLastPosition = true
                };
                _entityLookup[id] = entity;
                _entities.Add(entity);
            }
            else
            {
                entity.kind = kind;
                entity.radius = radius;
                entity.trailStep = trailStep;
                entity.idleInterval = idleInterval;
            }
        }

        private static float GetAnimalRadius(AnimalSpecies species)
        {
            switch (species)
            {
                case AnimalSpecies.Bear: return 0.68f;
                case AnimalSpecies.Boar: return 0.44f;
                case AnimalSpecies.Deer: return 0.46f;
                case AnimalSpecies.Wolf: return 0.42f;
                case AnimalSpecies.Goat: return 0.36f;
                case AnimalSpecies.Dog: return 0.32f;
                case AnimalSpecies.Cat: return 0.25f;
                case AnimalSpecies.Chicken: return 0.21f;
                case AnimalSpecies.Rabbit: return 0.19f;
                default: return 0.32f;
            }
        }

        private void ProcessEntities(float dt)
        {
            int wading = 0;
            for (int i = 0; i < _entities.Count; i++)
            {
                TrackedEntity entity = _entities[i];
                if (entity.transform == null || !entity.transform.gameObject.activeInHierarchy)
                {
                    entity.inWater = false;
                    continue;
                }

                Vector3 position = entity.transform.position;
                float stepDistance = 0f;
                Vector2 stepDelta = Vector2.zero;
                if (entity.hasLastPosition)
                {
                    Vector3 delta = position - entity.lastPosition;
                    stepDelta = new Vector2(delta.x, delta.z);
                    stepDistance = stepDelta.magnitude;

                    if (stepDistance > 6f)
                    {
                        entity.lastPosition = position;
                        entity.trailAccum = 0f;
                        entity.inWater = false;
                        entity.bodyIndex = -1;
                        continue;
                    }
                }
                entity.lastPosition = position;
                entity.hasLastPosition = true;

                float instantSpeed = dt > 0.0001f ? Mathf.Clamp(stepDistance / dt, 0f, 12f) : 0f;
                entity.speed = Mathf.Lerp(entity.speed, instantSpeed, 1f - Mathf.Exp(-12f * dt));

                int bodyIndex = FindWaterBody(position, out float submersion, out float surfaceY);
                bool inWater = bodyIndex >= 0 && submersion > 0.02f;
                if (!inWater)
                {
                    entity.inWater = false;
                    entity.bodyIndex = -1;
                    entity.trailAccum = 0f;
                    entity.emitCooldown = 0f;
                    continue;
                }

                wading++;
                WaterBody body = _bodies[bodyIndex];
                float clampedSubmersion = Mathf.Clamp01(submersion / 0.55f);

                if (!entity.inWater || entity.bodyIndex != bodyIndex)
                {
                    // Entry / transition splash ring.
                    AddRipple(body, new Vector2(position.x, position.z), entity.radius * 0.52f, 0.92f,
                        0.05f, 0.95f, 0.45f, 1.60f, entity.seed);
                    AddRipple(body, new Vector2(position.x, position.z), entity.radius * 0.24f, 0.64f,
                        0.04f, 0.58f, 0.22f, 1.80f, entity.seed + 5.1f);

                    float entryStrength = Mathf.Clamp01(0.34f + entity.radius * 0.5f + Mathf.Clamp01(entity.speed / 5f) * 0.3f);
                    Vector3 entrySurface = new Vector3(position.x, surfaceY, position.z);
                    TestIslandAudioManager.PlayWaterEntry(entrySurface, body.kind, entryStrength);
                    EmitSplashParticles(body, surfaceY, position, stepDelta, entity.speed, entity.radius, entryStrength, true);

                    entity.inWater = true;
                    entity.bodyIndex = bodyIndex;
                    entity.idleTimer = 0f;
                    entity.trailAccum = 0f;
                }
                entity.submersion = submersion;

                // Broken, patchy foam contour hugging the wading body.
                float radius = entity.radius * (0.95f + 0.20f * clampedSubmersion)
                    + 0.022f * Mathf.Sin(Time.time * 1.6f + entity.seed);
                float contourStrength = Mathf.Clamp01(0.15f + 0.29f * clampedSubmersion);
                if (entity.speed > 0.35f)
                    contourStrength = Mathf.Clamp01(contourStrength + 0.07f);
                AddFoam(body, new Vector4(position.x, position.z, radius, contourStrength));

                entity.emitCooldown = Mathf.Max(0f, entity.emitCooldown - dt);
                bool moving = entity.speed > 0.22f;

                if (moving)
                {
                    entity.trailAccum += stepDistance;
                    float trailStep = entity.trailStep * (entity.kind == EntityKind.Animal ? 1.1f : 1f);
                    if (entity.trailAccum >= trailStep && entity.emitCooldown <= 0f)
                    {
                        entity.trailAccum = Mathf.Repeat(entity.trailAccum, Mathf.Max(0.05f, trailStep));
                        float speedNorm = Mathf.Clamp01(entity.speed / 4.2f);
                        float amp = Mathf.Lerp(0.38f, 0.66f, speedNorm) * (entity.kind == EntityKind.Animal ? 0.82f : 1f);
                        float waveSpeed = Mathf.Lerp(0.58f, 0.94f, speedNorm);
                        float width = Mathf.Lerp(0.038f, 0.060f, Mathf.Clamp01(entity.radius / 0.65f));
                        float life = Mathf.Lerp(0.80f, 1.12f, Mathf.Clamp01(entity.radius / 0.65f));
                        float foamStrength = Mathf.Lerp(0.14f, 0.34f, speedNorm)
                            * (entity.kind == EntityKind.Animal ? 0.8f : 1f);
                        AddRipple(body, new Vector2(position.x, position.z), entity.radius * 0.55f, waveSpeed,
                            width, amp, foamStrength, life, entity.seed, stepDelta, 0.78f);

                        Vector3 stepSurface = new Vector3(position.x, surfaceY, position.z);
                        TestIslandAudioManager.PlayWaterStep(stepSurface, body.kind, speedNorm, entity.radius);
                        if (entity.speed > 2.1f)
                        {
                            float splashStrength = Mathf.Clamp01(speedNorm * 0.85f * (0.65f + clampedSubmersion * 0.5f));
                            EmitSplashParticles(body, surfaceY, position, stepDelta, entity.speed, entity.radius, splashStrength, false);
                        }

                        entity.emitCooldown = 0.16f;
                    }
                    entity.idleTimer = Mathf.Min(entity.idleTimer, entity.idleInterval * 0.5f);
                }
                else
                {
                    entity.trailAccum = 0f;
                    entity.idleTimer += dt;
                    if (entity.idleTimer >= entity.idleInterval && entity.emitCooldown <= 0f)
                    {
                        entity.idleTimer = 0f;
                        float amp = Mathf.Lerp(0.18f, 0.34f, clampedSubmersion);
                        AddRipple(body, new Vector2(position.x, position.z), entity.radius * 0.78f, 0.35f,
                            0.04f, amp, 0.06f, 1.6f, entity.seed + i * 0.37f);
                        entity.emitCooldown = 0.15f;
                    }
                }
            }
            ActiveWadingEntities = wading;
        }

        // ============================================================
        // Static water queries (used for wading slowdown, audio zones, swamp reaction)
        // ============================================================

        public static bool TrySampleWater(Vector3 worldPosition, out float depth, out bool isSwamp)
        {
            bool found = TrySampleWaterKind(worldPosition, out depth, out TestIslandWaterKind kind);
            isSwamp = found && kind == TestIslandWaterKind.Swamp;
            return found;
        }

        public static bool TrySampleWaterKind(Vector3 worldPosition, out float depth, out TestIslandWaterKind kind)
        {
            depth = 0f;
            kind = TestIslandWaterKind.River;
            TestIslandWaterInteraction instance = Instance;
            if (instance == null) return false;
            return instance.TrySampleWaterInternal(worldPosition, out depth, out kind);
        }

        /// <summary>
        /// 1 outside the water; drops with depth so chest-deep water is noticeably slower than ankle-deep.
        /// </summary>
        public static float GetSpeedMultiplier(Vector3 worldPosition)
        {
            TestIslandWaterInteraction instance = Instance;
            if (instance == null) return 1f;
            if (!instance.TrySampleWaterInternal(worldPosition, out float depth, out _)) return 1f;
            if (depth <= 0.05f) return 1f;
            return Mathf.Lerp(0.93f, 0.45f, Mathf.InverseLerp(0.08f, 1.05f, depth));
        }

        /// <summary>
        /// Возвращает параметры водного столба в заданной точке XZ: высоту поверхности и глубину
        /// от поверхности до террейна. Используется плаванием и подводным эффектом камеры.
        /// </summary>
        private bool TryGetWaterSampleInternal(Vector3 worldPosition, out WorldMovementModifier.WaterSample sample)
        {
            sample = default;
            if (_bodies.Count == 0)
            {
                ResolveReferences();
                BuildBodies();
            }
            if (_bodies.Count == 0) return false;
            if (_terrain == null)
                _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();

            float bestDepth = -1f;
            float bestSurface = 0f;
            for (int i = 0; i < _bodies.Count; i++)
            {
                WaterBody body = _bodies[i];
                if (!TryResolveBodySurface(body, worldPosition, out float surfaceY, out bool checkTerrain))
                    continue;

                float groundY = worldPosition.y;
                if (_terrain != null)
                    groundY = _terrain.SampleHeight(worldPosition) + _terrain.transform.position.y;

                if (checkTerrain && _terrain != null && groundY > surfaceY - 0.03f)
                    continue;

                float depth = surfaceY - groundY;
                if (depth < 0.02f || depth > 20f)
                    continue;

                if (depth > bestDepth)
                {
                    bestDepth = depth;
                    bestSurface = surfaceY;
                }
            }

            if (bestDepth < 0f) return false;
            sample = new WorldMovementModifier.WaterSample
            {
                InWater = true,
                SurfaceY = bestSurface,
                Depth = bestDepth
            };
            return true;
        }

        private bool TrySampleWaterInternal(Vector3 worldPosition, out float depth, out TestIslandWaterKind kind)
        {
            depth = 0f;
            kind = TestIslandWaterKind.River;
            if (_bodies.Count == 0)
            {
                ResolveReferences();
                BuildBodies();
            }
            if (_bodies.Count == 0) return false;
            if (_terrain == null)
                _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();

            for (int i = 0; i < _bodies.Count; i++)
            {
                WaterBody body = _bodies[i];
                if (!TryResolveBodySurface(body, worldPosition, out float surfaceY, out bool checkTerrain))
                    continue;

                if (checkTerrain && _terrain != null)
                {
                    float groundY = _terrain.SampleHeight(worldPosition) + _terrain.transform.position.y;
                    if (groundY > surfaceY - 0.03f)
                        continue;
                }

                float d = surfaceY - worldPosition.y;
                if (d < 0.02f || d > 4.5f)
                    continue;

                depth = d;
                kind = body.kind;
                return true;
            }
            return false;
        }

        private bool TryResolveBodySurface(WaterBody body, Vector3 worldPosition, out float surfaceY, out bool checkTerrain)
        {
            surfaceY = body.waterY;
            checkTerrain = true;
            if (body.tag != null &&
                (body.kind == TestIslandWaterKind.Pond || body.kind == TestIslandWaterKind.Stream))
            {
                if (!body.tag.TryGetSurface(worldPosition.x, worldPosition.z, out surfaceY, out _))
                    return false;
                checkTerrain = false;
                return true;
            }

            Bounds b = body.bounds;
            if (worldPosition.x < b.min.x || worldPosition.x > b.max.x ||
                worldPosition.z < b.min.z || worldPosition.z > b.max.z)
                return false;
            return true;
        }

        private int FindWaterBody(Vector3 footPosition, out float submersion, out float surfaceY)
        {
            submersion = 0f;
            surfaceY = 0f;
            if (_terrain == null)
                _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();

            for (int i = 0; i < _bodies.Count; i++)
            {
                WaterBody body = _bodies[i];
                if (!TryResolveBodySurface(body, footPosition, out float bodySurfaceY, out bool checkTerrain))
                    continue;

                if (checkTerrain && _terrain != null)
                {
                    float groundY = _terrain.SampleHeight(footPosition) + _terrain.transform.position.y;
                    if (groundY > bodySurfaceY - 0.03f)
                        continue;
                }

                float depth = bodySurfaceY - footPosition.y;
                if (depth < 0.02f || depth > 4.5f)
                    continue;

                submersion = depth;
                surfaceY = bodySurfaceY;
                return i;
            }
            return -1;
        }

        private static void AddRipple(WaterBody body, Vector2 position, float startRadius, float speed,
            float width, float amplitude, float foam, float life, float seed,
            Vector2 direction = default, float directionBias = 0f)
        {
            Ripple target;
            if (body.ripples.Count >= MaxRipples)
            {
                int replaceIndex = 0;
                float maxProgress = -1f;
                for (int i = 0; i < body.ripples.Count; i++)
                {
                    float progress = body.ripples[i].age / Mathf.Max(0.01f, body.ripples[i].life);
                    if (progress > maxProgress)
                    {
                        maxProgress = progress;
                        replaceIndex = i;
                    }
                }
                target = body.ripples[replaceIndex];
            }
            else
            {
                target = new Ripple();
                body.ripples.Add(target);
            }

            target.position = position;
            target.age = 0f;
            target.life = Mathf.Max(0.15f, life);
            target.startRadius = Mathf.Max(0f, startRadius);
            target.speed = Mathf.Max(0.01f, speed);
            target.width = Mathf.Max(0.015f, width);
            target.amplitude = Mathf.Max(0f, amplitude);
            target.foam = Mathf.Clamp01(foam);
            target.seed = seed;
            target.direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.zero;
            target.directionBias = Mathf.Clamp01(directionBias);
        }

        private static void AddFoam(WaterBody body, Vector4 data)
        {
            if (body.foamCount < MaxFoam)
            {
                body.foamData[body.foamCount++] = data;
            }
        }

        private void PushBodyToRenderer(WaterBody body)
        {
            if (body.overlay == null) return;

            int count = Mathf.Min(body.ripples.Count, MaxRipples);
            body.rippleCount = count;
            for (int i = 0; i < count; i++)
            {
                Ripple ripple = body.ripples[i];
                float progress = Mathf.Clamp01(ripple.age / Mathf.Max(0.01f, ripple.life));
                float fade = Mathf.Pow(1f - progress, 1.15f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ripple.age / 0.08f));
                float radius = ripple.startRadius + ripple.speed * ripple.age;
                body.ripplePos[i] = new Vector4(ripple.position.x, ripple.position.y, radius, fade);
                body.rippleParams[i] = new Vector4(ripple.width, ripple.amplitude, ripple.foam, ripple.seed);
                body.rippleDir[i] = new Vector4(ripple.direction.x, ripple.direction.y, ripple.directionBias, 0f);
            }
            for (int i = count; i < MaxRipples; i++)
            {
                body.ripplePos[i] = Vector4.zero;
                body.rippleParams[i] = Vector4.zero;
                body.rippleDir[i] = Vector4.zero;
            }

            for (int i = body.foamCount; i < MaxFoam; i++)
                body.foamData[i] = Vector4.zero;

            MaterialPropertyBlock block = body.propertyBlock;
            block.Clear();
            block.SetVectorArray("_RipplePos", body.ripplePos);
            block.SetVectorArray("_RippleParams", body.rippleParams);
            block.SetVectorArray("_RippleDir", body.rippleDir);
            block.SetFloat("_RippleCount", body.rippleCount);
            block.SetVectorArray("_FoamData", body.foamData);
            block.SetFloat("_FoamCount", body.foamCount);
            body.overlay.SetPropertyBlock(block);
        }
    }
}
