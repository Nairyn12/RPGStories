using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Game.RPG
{
    /// <summary>
    /// Система следов и деформируемой грязи на болоте TestIsland:
    /// - оставляет отпечатки от игрока и всех гуманоидных NPC/врагов;
    /// - копит глубину/валик следа в RenderTexture и локально деформирует сетку грязи;
    /// - рисует чёткие отпечатки пулом в одном меше;
    /// - замедляет персонажей в грязи, брызгает частицами и пачкает обувь.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class MudFootprintSystem : MonoBehaviour
    {
        [Header("Зона болота")]
        [SerializeField] private Vector3 swampCenter = new Vector3(291.5f, 0f, 379.5f);
        [SerializeField] private Vector2 swampRadii = new Vector2(105.3f, 99f);
        [SerializeField] private float minMudHeight = 7.0f;
        [SerializeField] private float maxMudHeight = 10.4f;

        [Header("Следы")]
        [SerializeField] private float footprintLifetime = 30f;
        [SerializeField] private int maxFootprints = 96;
        [SerializeField] private float walkStepDistance = 0.62f;
        [SerializeField] private float runStepDistance = 0.86f;
        [SerializeField] private float footprintWidth = 0.22f;
        [SerializeField] private float footprintLength = 0.38f;

        [Header("Тянущийся след")]
        [SerializeField] private float trailWidth = 0.34f;
        [SerializeField] private float trailSegmentSpacing = 0.30f;
        [SerializeField] private int maxTrailSegments = 420;

        [Header("Глубина к центру болота")]
        [Tooltip("Множитель глубины следов у края болота.")]
        [SerializeField] private float depthScaleAtEdge = 0.42f;
        [Tooltip("Множитель глубины следов в центре болота.")]
        [SerializeField] private float depthScaleAtCenter = 1.32f;
        [Tooltip("Скорость у края болота.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float speedMultiplierAtEdge = 0.86f;
        [Tooltip("Скорость в центре болота.")]
        [Range(0.1f, 1f)]
        [SerializeField] private float speedMultiplierAtCenter = 0.44f;

        [Header("Грязь и эффекты")]
        [SerializeField] private float bootsMudDuration = 35f;
        [SerializeField] private bool enableSplashParticles = true;
        [SerializeField] private bool enableBootMud = true;

        [Header("Локальная деформация")]
        [SerializeField] private float patchSize = 18f;
        [SerializeField] private int patchResolution = 112;
        [SerializeField] private int maskResolution = 512;
        [SerializeField] private float patchRecenterDistance = 3.2f;
        [SerializeField] private float deformDepth = 0.14f;
        [SerializeField] private float rimHeight = 0.04f;
        [SerializeField] private float maskDecayTau = 16f;

        public static MudFootprintSystem Instance { get; private set; }
        public bool IsPatchActive => _patchActive;
        public int ActiveFootprintCount => _footprints.Count;
        public int ActiveTrailCount => _trails.Count;

        private sealed class CharacterState
        {
            public Animator animator;
            public Transform transform;
            public Transform leftFoot;
            public Transform rightFoot;
            public GameObject leftBlob;
            public GameObject rightBlob;
            public Vector3 leftBlobScale;
            public Vector3 rightBlobScale;
            public Vector3 lastPos;
            public Vector3 lastDirection = Vector3.forward;
            public Vector3 groundPoint;
            public float stepAccumulator;
            public int nextSide = 1;
            public float nextProbeTime;
            public bool inMud;
            public float mudAmount;
            public Vector3 trailPoint;
            public bool hasTrail;
        }

        private struct TrailData
        {
            public Vector3 start;
            public Vector3 end;
            public float width;
            public float birthTime;
            public float strength;
            public float depth;
        }

        private struct FootprintData
        {
            public Vector3 position;
            public Vector3 normal;
            public float yaw;
            public float width;
            public float length;
            public float birthTime;
            public float strength;
            public float depth;
            public int side;
        }

        private Terrain _terrain;
        private TerrainData _terrainData;
        private int _terrainLayerMask = 1;
        private Texture _mudAlbedo;
        private float _mudTileSize = 7f;

        private Transform _playerTransform;
        private readonly List<CharacterState> _characters = new List<CharacterState>();
        private float _nextCharacterScanTime;

        private Texture2D _footprintTexture;
        private Texture2D _trailTexture;
        private Texture2D _particleTexture;
        private Material _footprintMaterial;
        private Material _trailDecalMaterial;
        private Material _stampMaterial;
        private Material _trailStampMaterial;
        private Material _decayMaterial;
        private Material _patchMaterial;
        private Material _bootMaterial;
        private Material _particleMaterial;

        private float _footprintStampDepth;
        private float _footprintStampRim;
        private float _trailStampDepth;
        private float _trailStampRim;

        private RenderTexture _maskA;
        private RenderTexture _maskB;
        private RenderTexture _maskRT;
        private bool _maskHasContent;
        private readonly List<FootprintData> _pendingStamps = new List<FootprintData>();
        private readonly List<TrailData> _pendingTrailStamps = new List<TrailData>();

        private readonly List<FootprintData> _footprints = new List<FootprintData>();
        private bool _footprintsMeshDirty;
        private Mesh _decalMesh;
        private GameObject _decalGo;
        private MeshRenderer _decalRenderer;

        private readonly List<TrailData> _trails = new List<TrailData>();
        private bool _trailsMeshDirty;
        private Mesh _trailMesh;
        private GameObject _trailGo;
        private MeshRenderer _trailRenderer;

        private GameObject _patchGo;
        private Mesh _patchMesh;
        private MeshRenderer _patchRenderer;
        private Vector3[] _patchVertices;
        private int[] _patchTriangles;
        private bool _patchActive;
        private Vector2 _patchCenterXZ;
        private Vector2 _patchMinXZ;

        private Mesh _stampQuad;
        private ParticleSystem _splashParticles;
        private GameObject _splashGo;

        private CommandBuffer _stampBuffer;

        private static readonly int MaskTexId = Shader.PropertyToID("_MudMask");
        private static readonly int DepthStrengthId = Shader.PropertyToID("_DepthStrength");
        private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");

        private void Awake()
        {
            Instance = this;
            ResolveTerrain();
            ResolvePlayer();
            BuildRuntimeResources();
            RefreshCharacters();
            _nextCharacterScanTime = Time.time + 2f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            if (_stampBuffer != null)
            {
                _stampBuffer.Release();
                _stampBuffer = null;
            }

            DestroyRuntimeObject(_patchGo);
            DestroyRuntimeObject(_decalGo);
            DestroyRuntimeObject(_trailGo);
            DestroyRuntimeObject(_splashGo);

            DestroyRuntimeObject(_patchMesh);
            DestroyRuntimeObject(_decalMesh);
            DestroyRuntimeObject(_trailMesh);
            DestroyRuntimeObject(_stampQuad);

            DestroyRuntimeObject(_maskA);
            DestroyRuntimeObject(_maskB);

            DestroyRuntimeObject(_footprintMaterial);
            DestroyRuntimeObject(_trailDecalMaterial);
            DestroyRuntimeObject(_stampMaterial);
            DestroyRuntimeObject(_trailStampMaterial);
            DestroyRuntimeObject(_decayMaterial);
            DestroyRuntimeObject(_patchMaterial);
            DestroyRuntimeObject(_bootMaterial);
            DestroyRuntimeObject(_particleMaterial);

            DestroyRuntimeObject(_footprintTexture);
            DestroyRuntimeObject(_trailTexture);
            DestroyRuntimeObject(_particleTexture);
        }

        private static void DestroyRuntimeObject(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        // ============================================================
        // Публичный API
        // ============================================================

        public static float GetSpeedMultiplier(Vector3 worldPosition)
        {
            MudFootprintSystem system = Instance;
            if (system == null) return 1f;
            return system.GetSpeedMultiplierInternal(worldPosition);
        }

        public bool IsMudAt(Vector3 worldPosition)
        {
            return TryProbeMud(worldPosition, out _);
        }

        private float GetSpeedMultiplierInternal(Vector3 worldPosition)
        {
            if (!TryProbeMud(worldPosition, out _)) return 1f;
            float t = GetCenterDepthT(worldPosition.x, worldPosition.z);
            return Mathf.Clamp(Mathf.Lerp(speedMultiplierAtEdge, speedMultiplierAtCenter, t), 0.1f, 1f);
        }

        /// <summary>
        /// 0 у края болота, 1 в центре. Используется для углубления грязи к центру.
        /// </summary>
        private float GetCenterDepthT(float x, float z)
        {
            float rx = Mathf.Max(0.01f, swampRadii.x);
            float rz = Mathf.Max(0.01f, swampRadii.y);
            float dx = (x - swampCenter.x) / rx;
            float dz = (z - swampCenter.z) / rz;
            float radius = Mathf.Sqrt(Mathf.Clamp01(dx * dx + dz * dz));
            return SmoothStep(0.02f, 0.92f, 1f - radius);
        }

        private float GetMudDepthScale(float x, float z)
        {
            float t = GetCenterDepthT(x, z);
            return Mathf.Lerp(depthScaleAtEdge, depthScaleAtCenter, t);
        }

        // ============================================================
        // Инициализация
        // ============================================================

        private void ResolveTerrain()
        {
            if (_terrain == null)
                _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();
            if (_terrain == null) return;

            _terrainData = _terrain.terrainData;
            _terrainLayerMask = 1 << _terrain.gameObject.layer;

            if (_mudAlbedo == null && _terrainData != null && _terrainData.terrainLayers != null)
            {
                var layers = _terrainData.terrainLayers;
                for (int i = 0; i < layers.Length; i++)
                {
                    var layer = layers[i];
                    if (layer == null) continue;
                    string n = layer.name ?? string.Empty;
                    if (n.IndexOf("swamp", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("mud", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _mudAlbedo = layer.diffuseTexture;
                        if (layer.tileSize.x > 0.01f) _mudTileSize = layer.tileSize.x;
                        break;
                    }
                }
            }
        }

        private void ResolvePlayer()
        {
            if (_playerTransform != null) return;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller != null)
            {
                _playerTransform = controller.transform;
                return;
            }
            GameObject playerGo = GameObject.Find("Player");
            if (playerGo != null) _playerTransform = playerGo.transform;
        }

        private static Shader LoadShader(string resourceName, string shaderName)
        {
            Shader shader = Resources.Load<Shader>(resourceName);
            if (shader == null) shader = Shader.Find(shaderName);
            return shader;
        }

        private void BuildRuntimeResources()
        {
            _footprintTexture = BuildFootprintTexture(128);
            _trailTexture = BuildTrailTexture(128);
            _particleTexture = BuildParticleTexture(32);

            Shader fpShader = LoadShader("Shaders/TestIslandMudFootprint", "TestIsland/MudFootprint");
            Shader stampShader = LoadShader("Shaders/TestIslandMudStamp", "Hidden/TestIsland/MudStamp");
            Shader decayShader = LoadShader("Shaders/TestIslandMudDecay", "Hidden/TestIsland/MudDecay");
            Shader patchShader = LoadShader("Shaders/TestIslandMudPatch", "TestIsland/MudPatch");
            Shader particleShader = LoadShader("Shaders/TestIslandMudParticle", "TestIsland/MudParticle");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");

            if (fpShader != null)
            {
                _footprintMaterial = new Material(fpShader);
                _footprintMaterial.SetTexture("_MainTex", _footprintTexture);
                _footprintMaterial.SetColor("_MudDark", new Color(0.105f, 0.075f, 0.048f, 1f));
                _footprintMaterial.SetColor("_MudRim", new Color(0.32f, 0.235f, 0.15f, 1f));
                _footprintMaterial.SetColor("_WetTint", new Color(0.13f, 0.155f, 0.145f, 1f));
                _footprintMaterial.SetFloat("_Opacity", 0.95f);
                _footprintMaterial.SetFloat("_Lifetime", Mathf.Max(1f, footprintLifetime));
                _footprintMaterial.SetFloat("_CurrentTime", Time.time);

                _trailDecalMaterial = new Material(fpShader);
                _trailDecalMaterial.SetTexture("_MainTex", _trailTexture);
                _trailDecalMaterial.SetColor("_MudDark", new Color(0.095f, 0.068f, 0.043f, 1f));
                _trailDecalMaterial.SetColor("_MudRim", new Color(0.33f, 0.245f, 0.16f, 1f));
                _trailDecalMaterial.SetColor("_WetTint", new Color(0.115f, 0.14f, 0.13f, 1f));
                _trailDecalMaterial.SetFloat("_Opacity", 0.86f);
                _trailDecalMaterial.SetFloat("_Lifetime", Mathf.Max(1f, footprintLifetime));
                _trailDecalMaterial.SetFloat("_CurrentTime", Time.time);
            }

            if (stampShader != null)
            {
                _footprintStampDepth = 1.85f;
                _footprintStampRim = 1.45f;
                _trailStampDepth = 1.05f;
                _trailStampRim = 0.75f;

                _stampMaterial = new Material(stampShader);
                _stampMaterial.SetTexture("_MainTex", _footprintTexture);
                _stampMaterial.SetFloat("_DepthStrength", _footprintStampDepth);
                _stampMaterial.SetFloat("_RimStrength", _footprintStampRim);

                _trailStampMaterial = new Material(stampShader);
                _trailStampMaterial.SetTexture("_MainTex", _trailTexture);
                _trailStampMaterial.SetFloat("_DepthStrength", _trailStampDepth);
                _trailStampMaterial.SetFloat("_RimStrength", _trailStampRim);
            }

            if (decayShader != null)
            {
                _decayMaterial = new Material(decayShader);
            }

            if (patchShader != null)
            {
                _patchMaterial = new Material(patchShader);
                _patchMaterial.SetTexture("_BaseMap", _mudAlbedo != null ? _mudAlbedo : Texture2D.whiteTexture);
                _patchMaterial.SetColor("_BaseColor", new Color(0.82f, 0.78f, 0.70f, 1f));
                _patchMaterial.SetTexture(MaskTexId, Texture2D.blackTexture);
                _patchMaterial.SetFloat("_PatchSize", patchSize);
                _patchMaterial.SetFloat("_MaskTexel", 1f / Mathf.Max(1, maskResolution));
                _patchMaterial.SetFloat("_TileSize", Mathf.Max(0.5f, _mudTileSize));
                _patchMaterial.SetFloat("_DeformDepth", deformDepth);
                _patchMaterial.SetFloat("_RimHeight", rimHeight);
                _patchMaterial.SetFloat("_DepthLift", deformDepth + 0.12f);
                _patchMaterial.SetFloat("_EdgeFade", 0.13f);
                _patchMaterial.SetFloat("_Opacity", 0.99f);
            }

            if (litShader != null)
            {
                _bootMaterial = new Material(litShader);
                _bootMaterial.SetColor("_BaseColor", new Color(0.20f, 0.135f, 0.08f, 1f));
                _bootMaterial.SetFloat("_Smoothness", 0.28f);
                _bootMaterial.SetFloat("_Metallic", 0f);
            }

            if (particleShader != null)
            {
                _particleMaterial = new Material(particleShader);
                _particleMaterial.SetTexture("_MainTex", _particleTexture);
                _particleMaterial.SetColor("_Color", new Color(0.24f, 0.17f, 0.10f, 1f));
            }

            CreateMaskTextures();
            CreateStampQuad();
            CreateDecalMeshObject();
            CreateTrailDecalMeshObject();
            CreatePatchObject();
            CreateSplashParticles();
        }

        private void CreateMaskTextures()
        {
            _maskA = CreateMaskRT("MudMaskA");
            _maskB = CreateMaskRT("MudMaskB");
            ClearMaskTextures();
            _maskRT = _maskA;
            if (_patchMaterial != null) _patchMaterial.SetTexture(MaskTexId, _maskRT);
        }

        private RenderTexture CreateMaskRT(string rtName)
        {
            int size = Mathf.Max(64, maskResolution);
            var rt = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = rtName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            rt.Create();
            return rt;
        }

        private void ClearMaskTextures()
        {
            if (_maskA == null || _maskB == null) return;
            Graphics.Blit(Texture2D.blackTexture, _maskA);
            Graphics.Blit(Texture2D.blackTexture, _maskB);
            RenderTexture.active = null;
            _maskHasContent = false;
            _pendingStamps.Clear();
            _pendingTrailStamps.Clear();
        }

        private void ClearMaskTexturesAndPoint()
        {
            ClearMaskTextures();
            _maskRT = _maskA;
            if (_patchMaterial != null) _patchMaterial.SetTexture(MaskTexId, _maskRT);
        }

        private void CreateStampQuad()
        {
            _stampQuad = new Mesh { name = "MudStampQuad" };
            _stampQuad.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3(1f, -1f, 0f),
                new Vector3(1f, 1f, 0f),
                new Vector3(-1f, 1f, 0f)
            };
            _stampQuad.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            _stampQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _stampQuad.RecalculateBounds();

            _stampBuffer = new CommandBuffer { name = "MudFootprintStamps" };
        }

        private void CreateDecalMeshObject()
        {
            _decalGo = new GameObject("MudFootpathDecals");
            _decalGo.transform.position = Vector3.zero;
            _decalGo.transform.rotation = Quaternion.identity;
            _decalGo.transform.localScale = Vector3.one;
            _decalMesh = new Mesh { name = "MudFootprintDecals" };
            _decalMesh.indexFormat = IndexFormat.UInt32;
            _decalMesh.MarkDynamic();
            _decalGo.AddComponent<MeshFilter>().sharedMesh = _decalMesh;
            _decalRenderer = _decalGo.AddComponent<MeshRenderer>();
            if (_footprintMaterial != null) _decalRenderer.sharedMaterial = _footprintMaterial;
            _decalRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _decalRenderer.receiveShadows = false;
            _decalRenderer.enabled = false;
        }

        private void CreateTrailDecalMeshObject()
        {
            _trailGo = new GameObject("MudTrailDecals");
            _trailGo.transform.position = Vector3.zero;
            _trailGo.transform.rotation = Quaternion.identity;
            _trailGo.transform.localScale = Vector3.one;
            _trailMesh = new Mesh { name = "MudTrailSegments" };
            _trailMesh.indexFormat = IndexFormat.UInt32;
            _trailMesh.MarkDynamic();
            _trailGo.AddComponent<MeshFilter>().sharedMesh = _trailMesh;
            _trailRenderer = _trailGo.AddComponent<MeshRenderer>();
            if (_trailDecalMaterial != null) _trailRenderer.sharedMaterial = _trailDecalMaterial;
            _trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _trailRenderer.receiveShadows = false;
            _trailRenderer.enabled = false;
        }

        private void CreatePatchObject()
        {
            int resolution = Mathf.Clamp(patchResolution, 8, 160);
            patchResolution = resolution;
            int side = resolution + 1;
            int vertexCount = side * side;

            _patchVertices = new Vector3[vertexCount];
            _patchTriangles = new int[resolution * resolution * 6];
            int ti = 0;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    int a = z * side + x;
                    int b = a + 1;
                    int c = a + side;
                    int d = c + 1;
                    _patchTriangles[ti++] = a;
                    _patchTriangles[ti++] = c;
                    _patchTriangles[ti++] = b;
                    _patchTriangles[ti++] = b;
                    _patchTriangles[ti++] = c;
                    _patchTriangles[ti++] = d;
                }
            }

            _patchMesh = new Mesh { name = "MudDeformPatch" };
            _patchMesh.indexFormat = IndexFormat.UInt32;
            _patchMesh.MarkDynamic();
            _patchMesh.vertices = _patchVertices;
            _patchMesh.triangles = _patchTriangles;

            _patchGo = new GameObject("MudDeformPatch");
            _patchGo.transform.position = Vector3.zero;
            _patchGo.transform.rotation = Quaternion.identity;
            _patchGo.transform.localScale = Vector3.one;
            _patchGo.AddComponent<MeshFilter>().sharedMesh = _patchMesh;
            _patchRenderer = _patchGo.AddComponent<MeshRenderer>();
            if (_patchMaterial != null) _patchRenderer.sharedMaterial = _patchMaterial;
            _patchRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _patchRenderer.receiveShadows = false;
            _patchGo.SetActive(false);
        }

        private void CreateSplashParticles()
        {
            _splashGo = new GameObject("MudSplashParticles");
            _splashGo.transform.position = Vector3.zero;
            var ps = _splashGo.AddComponent<ParticleSystem>();
            _splashParticles = ps;

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            main.startSpeed = 0f;
            main.startLifetime = 0.5f;
            main.startSize = 0.04f;
            main.startColor = new Color(0.24f, 0.17f, 0.10f, 1f);
            main.gravityModifier = 1.15f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var renderer = _splashGo.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                if (_particleMaterial != null) renderer.sharedMaterial = _particleMaterial;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            ps.Play();
        }

        // ============================================================
        // Обновление
        // ============================================================

        private void Update()
        {
            if (_terrain == null) ResolveTerrain();
            ResolvePlayer();

            if (Time.time >= _nextCharacterScanTime)
            {
                RefreshCharacters();
                _nextCharacterScanTime = Time.time + 2f;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateCharacters(dt);
            UpdateFootprintLifetimes();
            UpdateTrailLifetimes();
            UpdatePatchState();
            UpdateMask(dt);

            if (_footprintsMeshDirty) RebuildFootprintMesh();
            if (_trailsMeshDirty) RebuildTrailMesh();
            if (_footprints.Count == 0 && _trails.Count == 0 && _maskHasContent && _pendingStamps.Count == 0 && _pendingTrailStamps.Count == 0)
                ClearMaskTexturesAndPoint();
            if (_footprintMaterial != null) _footprintMaterial.SetFloat("_CurrentTime", Time.time);
            if (_trailDecalMaterial != null) _trailDecalMaterial.SetFloat("_CurrentTime", Time.time);
        }

        // ============================================================
        // Персонажи: шаги, грязь на обуви
        // ============================================================

        private void RefreshCharacters()
        {
            var animators = FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < animators.Length; i++)
            {
                Animator anim = animators[i];
                if (anim == null || anim.avatar == null || !anim.avatar.isHuman) continue;
                if (FindCharacter(anim) != null) continue;

                var state = new CharacterState
                {
                    animator = anim,
                    transform = anim.transform,
                    lastPos = anim.transform.position,
                    nextProbeTime = Time.time + Random.Range(0f, 0.1f),
                    nextSide = 1
                };

                if (enableBootMud)
                    CreateBootVisuals(state);

                _characters.Add(state);
            }

            for (int i = _characters.Count - 1; i >= 0; i--)
            {
                if (_characters[i].animator == null)
                    _characters.RemoveAt(i);
            }
        }

        private CharacterState FindCharacter(Animator anim)
        {
            for (int i = 0; i < _characters.Count; i++)
                if (_characters[i].animator == anim) return _characters[i];
            return null;
        }

        private void CreateBootVisuals(CharacterState state)
        {
            if (state.animator == null) return;
            state.leftFoot = state.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            state.rightFoot = state.animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (state.leftFoot != null)
                state.leftBlob = CreateBootBlob(state.leftFoot, "MudBoot_L", out state.leftBlobScale);
            if (state.rightFoot != null)
                state.rightBlob = CreateBootBlob(state.rightFoot, "MudBoot_R", out state.rightBlobScale);
        }

        private GameObject CreateBootBlob(Transform foot, string blobName, out Vector3 baseScale)
        {
            baseScale = new Vector3(0.125f, 0.225f, 0.115f);
            if (foot == null || _bootMaterial == null) return null;

            GameObject blob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            blob.name = blobName;
            blob.layer = 2; // Ignore Raycast
            var collider = blob.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            blob.transform.SetParent(foot, false);
            blob.transform.localPosition = new Vector3(0f, 0.065f, -0.015f);
            blob.transform.localRotation = Quaternion.identity;

            Vector3 parentScale = foot.lossyScale;
            Vector3 localScale = new Vector3(
                baseScale.x / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                baseScale.y / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
                baseScale.z / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));
            blob.transform.localScale = localScale * 0.7f;

            var renderer = blob.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = _bootMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.enabled = false;
            }
            return blob;
        }

        private void UpdateCharacters(float dt)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                CharacterState c = _characters[i];
                if (c.transform == null || c.animator == null || !c.animator.gameObject.activeInHierarchy)
                    continue;

                Vector3 pos = c.transform.position;
                Vector3 delta = pos - c.lastPos;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist > 3.5f)
                {
                    // Телепорт (например, аномалия болота) — не тянем след через всю карту.
                    c.lastPos = pos;
                    c.stepAccumulator = 0f;
                    c.inMud = false;
                    c.hasTrail = false;
                    continue;
                }

                float speed = dist / dt;
                Vector3 dir = dist > 0.001f ? delta / dist : c.lastDirection;
                if (dir.sqrMagnitude > 0.001f) c.lastDirection = dir;

                if (Time.time >= c.nextProbeTime)
                {
                    c.nextProbeTime = Time.time + 0.1f;
                    bool mud = TryProbeMud(pos, out Vector3 ground);
                    float dy = pos.y - ground.y;
                    c.inMud = mud && dy > -0.5f && dy < 0.7f;
                    c.groundPoint = ground;
                }

                if (c.inMud && speed > 0.35f && speed < 14f)
                {
                    c.stepAccumulator += dist;
                    float radialMud = GetMudDepthScale(pos.x, pos.z);
                    c.mudAmount = Mathf.Min(1f, c.mudAmount + dist * 0.045f * Mathf.Max(0.6f, radialMud));
                    float interval = speed > 4.0f ? Mathf.Max(0.2f, runStepDistance) : Mathf.Max(0.2f, walkStepDistance);

                    if (c.stepAccumulator >= interval)
                    {
                        c.stepAccumulator %= interval;
                        int side = c.nextSide;
                        c.nextSide = -c.nextSide;

                        Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                        Vector3 candidate = pos + right * (side * 0.105f) + dir * 0.02f;
                        if (TryProbeMud(new Vector3(candidate.x, pos.y, candidate.z), out Vector3 ground) &&
                            Mathf.Abs(pos.y - ground.y) < 0.8f)
                        {
                            EmitFootprint(ground, dir, side, speed);
                        }
                    }
                }
                else if (!c.inMud)
                {
                    c.stepAccumulator = 0f;
                }

                // Непрерывная глубокая борозда, которая тянется за персонажем по грязи.
                if (c.inMud && speed > 0.25f && speed < 14f)
                {
                    Vector3 trailPos = new Vector3(pos.x, SampleTerrainHeight(pos.x, pos.z), pos.z);
                    if (!c.hasTrail)
                    {
                        c.trailPoint = trailPos;
                        c.hasTrail = true;
                    }
                    else
                    {
                        float trailDist = Vector2.Distance(
                            new Vector2(c.trailPoint.x, c.trailPoint.z),
                            new Vector2(trailPos.x, trailPos.z));
                        if (trailDist >= Mathf.Max(0.08f, trailSegmentSpacing))
                        {
                            EmitTrailSegment(c.trailPoint, trailPos, speed);
                            c.trailPoint = trailPos;
                        }
                    }
                }
                else if (!c.inMud)
                {
                    c.hasTrail = false;
                }

                if (!c.inMud)
                    c.mudAmount = Mathf.MoveTowards(c.mudAmount, 0f, dt / Mathf.Max(1f, bootsMudDuration));
                else if (speed > 0.2f)
                    c.mudAmount = Mathf.MoveTowards(c.mudAmount, 1f, dt * 0.25f);

                UpdateBootVisuals(c);
                c.lastPos = pos;
            }
        }

        private void UpdateBootVisuals(CharacterState c)
        {
            bool show = c.mudAmount > 0.035f;
            float k = show ? Mathf.Lerp(0.72f, 1.02f, Mathf.Clamp01(c.mudAmount)) : 0f;
            ApplyBootBlob(c.leftBlob, c.leftBlobScale, show, k);
            ApplyBootBlob(c.rightBlob, c.rightBlobScale, show, k);
        }

        private static void ApplyBootBlob(GameObject blob, Vector3 baseScale, bool show, float k)
        {
            if (blob == null) return;
            if (blob.activeSelf != show) blob.SetActive(show);
            if (!show) return;

            Transform parent = blob.transform.parent;
            Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
            blob.transform.localScale = new Vector3(
                baseScale.x * k / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                baseScale.y * k / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)),
                baseScale.z * k / Mathf.Max(0.001f, Mathf.Abs(parentScale.z)));
            var renderer = blob.GetComponent<MeshRenderer>();
            if (renderer != null && !renderer.enabled) renderer.enabled = true;
        }

        // ============================================================
        // Следы: создание, меш-декали, частицы
        // ============================================================

        private void EmitFootprint(Vector3 groundPos, Vector3 direction, int side, float speed)
        {
            if (footprintLifetime <= 0f || maxFootprints <= 0) return;
            Vector3 dir = direction;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
            dir.Normalize();

            float depthT = Mathf.InverseLerp(1.2f, 5.8f, speed);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + Random.Range(-4f, 4f);

            // Чем ближе к центру болота — тем глубже и чуть шире след.
            float radial = GetMudDepthScale(groundPos.x, groundPos.z);
            float radial01 = Mathf.Clamp01(Mathf.InverseLerp(depthScaleAtEdge, depthScaleAtCenter, radial));
            float spread = Mathf.Lerp(0.92f, 1.16f, radial01);

            var fp = new FootprintData
            {
                position = groundPos,
                normal = ComputeTerrainNormal(groundPos),
                yaw = yaw,
                width = footprintWidth * spread * Random.Range(0.93f, 1.05f),
                length = footprintLength * Mathf.Lerp(0.93f, 1.18f, radial01) * Random.Range(0.93f, 1.06f),
                birthTime = Time.time,
                strength = Mathf.Lerp(0.80f, 1f, depthT) * Random.Range(0.93f, 1.04f) * Mathf.Lerp(0.86f, 1f, radial01),
                depth = Mathf.Lerp(0.55f, 1f, depthT) * Random.Range(0.88f, 1.06f) * radial,
                side = side >= 0 ? 1 : -1
            };

            while (_footprints.Count >= maxFootprints)
                _footprints.RemoveAt(0);

            _footprints.Add(fp);
            _footprintsMeshDirty = true;

            if (_patchActive && IsInsidePatchBounds(fp.position))
                _pendingStamps.Add(fp);

            if (enableSplashParticles)
                EmitSplashParticles(groundPos, dir, speed, radial);
        }

        private void EmitTrailSegment(Vector3 start, Vector3 end, float speed)
        {
            if (footprintLifetime <= 0f || maxTrailSegments <= 0) return;

            Vector3 dir = end - start;
            dir.y = 0f;
            float len = dir.magnitude;
            if (len < 0.05f || len > 2.5f) return;
            dir /= len;

            float depthT = Mathf.InverseLerp(1.2f, 5.8f, speed);
            Vector3 center = (start + end) * 0.5f;
            float radial = GetMudDepthScale(center.x, center.z);
            float radial01 = Mathf.Clamp01(Mathf.InverseLerp(depthScaleAtEdge, depthScaleAtCenter, radial));

            var seg = new TrailData
            {
                start = new Vector3(start.x, SampleTerrainHeight(start.x, start.z), start.z),
                end = new Vector3(end.x, SampleTerrainHeight(end.x, end.z), end.z),
                width = trailWidth * Mathf.Lerp(0.90f, 1.18f, radial01) * Random.Range(0.92f, 1.08f),
                birthTime = Time.time,
                strength = Mathf.Lerp(0.82f, 1f, depthT) * Mathf.Lerp(0.86f, 1f, radial01),
                depth = Mathf.Lerp(0.62f, 1f, depthT) * Random.Range(0.9f, 1.05f) * radial
            };

            while (_trails.Count >= maxTrailSegments)
                _trails.RemoveAt(0);

            _trails.Add(seg);
            _trailsMeshDirty = true;

            if (_patchActive)
            {
                Vector3 mid = (seg.start + seg.end) * 0.5f;
                if (IsInsidePatchBounds(mid))
                    _pendingTrailStamps.Add(seg);
            }
        }

        private void UpdateFootprintLifetimes()
        {
            if (_footprints.Count == 0) return;

            float now = Time.time;
            bool removed = false;
            for (int i = _footprints.Count - 1; i >= 0; i--)
            {
                if (now - _footprints[i].birthTime >= footprintLifetime)
                {
                    _footprints.RemoveAt(i);
                    removed = true;
                }
            }

            if (removed)
                _footprintsMeshDirty = true;
        }

        private void UpdateTrailLifetimes()
        {
            if (_trails.Count == 0) return;

            float now = Time.time;
            bool removed = false;
            for (int i = _trails.Count - 1; i >= 0; i--)
            {
                if (now - _trails[i].birthTime >= footprintLifetime)
                {
                    _trails.RemoveAt(i);
                    removed = true;
                }
            }

            if (removed)
                _trailsMeshDirty = true;
        }

        private void RebuildFootprintMesh()
        {
            _footprintsMeshDirty = false;
            if (_decalMesh == null || _decalRenderer == null) return;

            _decalMesh.Clear();
            int count = _footprints.Count;
            if (count == 0)
            {
                _decalRenderer.enabled = false;
                return;
            }

            var vertices = new Vector3[count * 4];
            var uvs = new Vector2[count * 4];
            var uvs2 = new Vector2[count * 4];
            var colors = new Color[count * 4];
            var triangles = new int[count * 6];

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int i = 0; i < count; i++)
            {
                FootprintData fp = _footprints[i];
                float yawRad = fp.yaw * Mathf.Deg2Rad;
                Vector3 forward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);
                Vector3 normal = fp.normal.sqrMagnitude > 0.01f ? fp.normal.normalized : Vector3.up;
                Vector3 center = fp.position + normal * 0.022f;

                float hw = fp.width * 0.5f;
                float hl = fp.length * 0.5f;

                int vi = i * 4;
                vertices[vi + 0] = center - right * hw - forward * hl;
                vertices[vi + 1] = center + right * hw - forward * hl;
                vertices[vi + 2] = center + right * hw + forward * hl;
                vertices[vi + 3] = center - right * hw + forward * hl;

                float u0 = fp.side >= 0 ? 0f : 1f;
                float u1 = fp.side >= 0 ? 1f : 0f;
                uvs[vi + 0] = new Vector2(u0, 0f);
                uvs[vi + 1] = new Vector2(u1, 0f);
                uvs[vi + 2] = new Vector2(u1, 1f);
                uvs[vi + 3] = new Vector2(u0, 1f);

                Vector2 birth = new Vector2(fp.birthTime, fp.depth);
                uvs2[vi + 0] = birth;
                uvs2[vi + 1] = birth;
                uvs2[vi + 2] = birth;
                uvs2[vi + 3] = birth;

                Color col = new Color(fp.strength, 0f, 0f, 1f);
                colors[vi + 0] = col;
                colors[vi + 1] = col;
                colors[vi + 2] = col;
                colors[vi + 3] = col;

                for (int k = 0; k < 4; k++)
                {
                    min = Vector3.Min(min, vertices[vi + k]);
                    max = Vector3.Max(max, vertices[vi + k]);
                }

                int ti = i * 6;
                triangles[ti + 0] = vi + 0;
                triangles[ti + 1] = vi + 1;
                triangles[ti + 2] = vi + 2;
                triangles[ti + 3] = vi + 0;
                triangles[ti + 4] = vi + 2;
                triangles[ti + 5] = vi + 3;
            }

            _decalMesh.SetVertices(vertices);
            _decalMesh.SetUVs(0, uvs);
            _decalMesh.SetUVs(1, uvs2);
            _decalMesh.SetColors(colors);
            _decalMesh.SetTriangles(triangles, 0);
            _decalMesh.bounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one);
            _decalRenderer.enabled = true;
        }

        private void RebuildTrailMesh()
        {
            _trailsMeshDirty = false;
            if (_trailMesh == null || _trailRenderer == null) return;

            _trailMesh.Clear();
            int count = _trails.Count;
            if (count == 0)
            {
                _trailRenderer.enabled = false;
                return;
            }

            var vertices = new Vector3[count * 4];
            var uvs = new Vector2[count * 4];
            var uvs2 = new Vector2[count * 4];
            var colors = new Color[count * 4];
            var triangles = new int[count * 6];

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int i = 0; i < count; i++)
            {
                TrailData t = _trails[i];
                Vector3 forward = t.end - t.start;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.0001f) continue;
                forward.Normalize();
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);
                float hw = t.width * 0.5f;
                const float overlap = 0.05f;

                Vector3 a = t.start - forward * overlap;
                Vector3 b = t.end + forward * overlap;

                int vi = i * 4;
                Vector3 p0 = a - right * hw;
                Vector3 p1 = a + right * hw;
                Vector3 p2 = b + right * hw;
                Vector3 p3 = b - right * hw;
                p0.y = SampleTerrainHeight(p0.x, p0.z) + 0.024f;
                p1.y = SampleTerrainHeight(p1.x, p1.z) + 0.024f;
                p2.y = SampleTerrainHeight(p2.x, p2.z) + 0.024f;
                p3.y = SampleTerrainHeight(p3.x, p3.z) + 0.024f;
                vertices[vi + 0] = p0;
                vertices[vi + 1] = p1;
                vertices[vi + 2] = p2;
                vertices[vi + 3] = p3;

                uvs[vi + 0] = new Vector2(0f, 0f);
                uvs[vi + 1] = new Vector2(1f, 0f);
                uvs[vi + 2] = new Vector2(1f, 1f);
                uvs[vi + 3] = new Vector2(0f, 1f);

                Vector2 birth = new Vector2(t.birthTime, t.depth);
                uvs2[vi + 0] = birth;
                uvs2[vi + 1] = birth;
                uvs2[vi + 2] = birth;
                uvs2[vi + 3] = birth;

                Color col = new Color(t.strength, 0f, 0f, 1f);
                colors[vi + 0] = col;
                colors[vi + 1] = col;
                colors[vi + 2] = col;
                colors[vi + 3] = col;

                for (int k = 0; k < 4; k++)
                {
                    min = Vector3.Min(min, vertices[vi + k]);
                    max = Vector3.Max(max, vertices[vi + k]);
                }

                int ti = i * 6;
                triangles[ti + 0] = vi + 0;
                triangles[ti + 1] = vi + 1;
                triangles[ti + 2] = vi + 2;
                triangles[ti + 3] = vi + 0;
                triangles[ti + 4] = vi + 2;
                triangles[ti + 5] = vi + 3;
            }

            if (min.x > max.x)
            {
                _trailRenderer.enabled = false;
                return;
            }

            _trailMesh.SetVertices(vertices);
            _trailMesh.SetUVs(0, uvs);
            _trailMesh.SetUVs(1, uvs2);
            _trailMesh.SetColors(colors);
            _trailMesh.SetTriangles(triangles, 0);
            _trailMesh.bounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one);
            _trailRenderer.enabled = true;
        }

        private void EmitSplashParticles(Vector3 pos, Vector3 dir, float speed, float radialDepth)
        {
            if (_splashParticles == null) return;
            int count = speed > 4.0f ? Random.Range(5, 8) : Random.Range(2, 4);
            count += radialDepth > 0.95f ? 2 : 0;
            float power = Mathf.Lerp(0.82f, 1.22f, Mathf.Clamp01(Mathf.InverseLerp(0.4f, 1.32f, radialDepth)));
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            for (int i = 0; i < count; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + Vector3.up * Random.Range(0.03f, 0.07f),
                    velocity = (Vector3.up * Random.Range(0.9f, 1.9f) +
                               dir * Random.Range(0.1f, 0.75f) +
                               right * Random.Range(-0.65f, 0.65f)) * power,
                    startLifetime = Random.Range(0.28f, 0.55f),
                    startSize = Random.Range(0.025f, 0.06f) * Mathf.Lerp(0.9f, 1.25f, power - 0.82f),
                    startColor = new Color(0.22f, 0.155f, 0.09f, Random.Range(0.82f, 1f))
                };
                _splashParticles.Emit(ep, 1);
            }
        }

        // ============================================================
        // Локальная деформируемая сетка и RT-маска
        // ============================================================

        private void UpdatePatchState()
        {
            if (_terrain == null || _terrainData == null || _patchGo == null)
                return;

            if (_playerTransform == null)
                ResolvePlayer();
            if (_playerTransform == null)
            {
                SetPatchActive(false);
                return;
            }

            Vector3 pp = _playerTransform.position;
            bool insideZone = IsInsideSwamp(pp.x, pp.z, 1.0f);
            float playerGround = SampleTerrainHeight(pp.x, pp.z);
            bool valid = insideZone && playerGround <= maxMudHeight + 0.8f;

            if (!valid)
            {
                SetPatchActive(false);
                return;
            }

            Vector2 pxz = new Vector2(pp.x, pp.z);
            if (!_patchActive)
            {
                SetPatchActive(true);
                RecenterPatch(pxz);
            }
            else if (Vector2.Distance(pxz, _patchCenterXZ) > Mathf.Max(0.5f, patchRecenterDistance))
            {
                RecenterPatch(pxz);
            }
        }

        private void SetPatchActive(bool active)
        {
            if (_patchActive == active) return;
            _patchActive = active;
            if (_patchGo != null) _patchGo.SetActive(active);
            if (!active && _patchMaterial != null)
                _patchMaterial.SetTexture(MaskTexId, _maskRT != null ? _maskRT : Texture2D.blackTexture);
        }

        private void RecenterPatch(Vector2 centerXZ)
        {
            _patchCenterXZ = centerXZ;
            _patchMinXZ = centerXZ - Vector2.one * (patchSize * 0.5f);

            if (_patchMaterial != null)
            {
                _patchMaterial.SetVector("_PatchMin", new Vector4(_patchMinXZ.x, _patchMinXZ.y, 0f, 0f));
                _patchMaterial.SetFloat("_PatchSize", patchSize);
                _patchMaterial.SetFloat("_MaskTexel", 1f / Mathf.Max(1, maskResolution));
                _patchMaterial.SetFloat("_DeformDepth", deformDepth);
                _patchMaterial.SetFloat("_RimHeight", rimHeight);
                _patchMaterial.SetFloat("_DepthLift", deformDepth + 0.12f);
            }

            RebuildPatchGeometry(centerXZ);
            ClearMaskTextures();
            RestampActiveFootprintsIntoMask();
        }

        private void RebuildPatchGeometry(Vector2 centerXZ)
        {
            if (_patchMesh == null || _patchVertices == null) return;

            int resolution = patchResolution;
            int side = resolution + 1;
            float half = patchSize * 0.5f;
            float yBase = SampleTerrainHeight(centerXZ.x, centerXZ.y);

            for (int z = 0; z < side; z++)
            {
                float fz = z / (float)resolution;
                float wz = centerXZ.y - half + fz * patchSize;
                for (int x = 0; x < side; x++)
                {
                    float fx = x / (float)resolution;
                    float wx = centerXZ.x - half + fx * patchSize;
                    float y = SampleTerrainHeight(wx, wz) + 0.02f;
                    _patchVertices[z * side + x] = new Vector3(wx, y, wz);
                }
            }

            _patchMesh.SetVertices(_patchVertices);
            _patchMesh.triangles = _patchTriangles;
            _patchMesh.bounds = new Bounds(
                new Vector3(centerXZ.x, yBase + 1f, centerXZ.y),
                new Vector3(patchSize, 12f, patchSize));
            _patchMesh.RecalculateBounds();
        }

        private void RestampActiveFootprintsIntoMask()
        {
            if (_maskA == null || _stampMaterial == null || _stampQuad == null) return;

            bool any = false;
            _stampBuffer.Clear();
            _stampBuffer.SetRenderTarget(_maskA);
            _stampBuffer.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);

            for (int i = 0; i < _footprints.Count; i++)
            {
                FootprintData fp = _footprints[i];
                if (!IsInsidePatchBounds(fp.position)) continue;
                DrawFootprintStamp(_stampBuffer, fp);
                any = true;
            }

            if (_trailStampMaterial != null)
            {
                for (int i = 0; i < _trails.Count; i++)
                {
                    TrailData tr = _trails[i];
                    Vector3 mid = (tr.start + tr.end) * 0.5f;
                    if (!IsInsidePatchBounds(mid)) continue;
                    if (DrawTrailStamp(_stampBuffer, tr))
                        any = true;
                }
            }

            if (any)
            {
                Graphics.ExecuteCommandBuffer(_stampBuffer);
                _maskHasContent = true;
            }

            _maskRT = _maskA;
            if (_patchMaterial != null) _patchMaterial.SetTexture(MaskTexId, _maskRT);
            _pendingStamps.Clear();
            _pendingTrailStamps.Clear();
            RenderTexture.active = null;
        }

        private void UpdateMask(float dt)
        {
            if (!_patchActive || _maskRT == null) return;
            if (!_maskHasContent && _pendingStamps.Count == 0 && _pendingTrailStamps.Count == 0) return;
            if (_decayMaterial == null || _maskA == null || _maskB == null) return;

            RenderTexture write = _maskRT == _maskA ? _maskB : _maskA;
            float decay = Mathf.Exp(-dt / Mathf.Max(0.5f, maskDecayTau));
            _decayMaterial.SetFloat("_Decay", decay);
            Graphics.Blit(_maskRT, write, _decayMaterial);

            if ((_pendingStamps.Count > 0 || _pendingTrailStamps.Count > 0) && _stampQuad != null)
            {
                _stampBuffer.Clear();
                _stampBuffer.SetRenderTarget(write);
                _stampBuffer.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
                if (_stampMaterial != null)
                {
                    for (int i = 0; i < _pendingStamps.Count; i++)
                        DrawFootprintStamp(_stampBuffer, _pendingStamps[i]);
                }
                if (_trailStampMaterial != null)
                {
                    for (int i = 0; i < _pendingTrailStamps.Count; i++)
                        DrawTrailStamp(_stampBuffer, _pendingTrailStamps[i]);
                }
                Graphics.ExecuteCommandBuffer(_stampBuffer);
                _pendingStamps.Clear();
                _pendingTrailStamps.Clear();
                _maskHasContent = true;
            }

            _maskRT = write;
            if (_patchMaterial != null) _patchMaterial.SetTexture(MaskTexId, _maskRT);
            RenderTexture.active = null;
        }

        private void DrawFootprintStamp(CommandBuffer cb, FootprintData fp)
        {
            if (cb == null || _stampQuad == null || _stampMaterial == null) return;
            float depth = Mathf.Max(0.05f, fp.depth);
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat(DepthStrengthId, _footprintStampDepth * depth);
            mpb.SetFloat(RimStrengthId, _footprintStampRim * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(depth)));
            cb.DrawMesh(_stampQuad, BuildStampMatrix(fp), _stampMaterial, 0, 0, mpb);
        }

        private bool DrawTrailStamp(CommandBuffer cb, TrailData tr)
        {
            if (cb == null || _stampQuad == null || _trailStampMaterial == null) return false;
            Matrix4x4 m = BuildTrailStampMatrix(tr);
            if (m == Matrix4x4.zero) return false;
            float depth = Mathf.Max(0.05f, tr.depth);
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat(DepthStrengthId, _trailStampDepth * depth);
            mpb.SetFloat(RimStrengthId, _trailStampRim * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(depth)));
            cb.DrawMesh(_stampQuad, m, _trailStampMaterial, 0, 0, mpb);
            return true;
        }

        private Matrix4x4 BuildStampMatrix(FootprintData fp)
        {
            float yawRad = fp.yaw * Mathf.Deg2Rad;
            Vector3 forward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);

            float halfW = fp.width * 0.5f;
            float halfL = fp.length * 0.5f;
            float scale = 2f / Mathf.Max(0.01f, patchSize);

            Vector4 col0 = new Vector4(right.x * halfW * scale, right.z * halfW * scale, 0f, 0f);
            Vector4 col1 = new Vector4(forward.x * halfL * scale, forward.z * halfL * scale, 0f, 0f);
            Vector4 col2 = new Vector4(0f, 0f, 1f, 0f);
            float nx = (fp.position.x - _patchMinXZ.x) * scale - 1f;
            float ny = (fp.position.z - _patchMinXZ.y) * scale - 1f;
            Vector4 col3 = new Vector4(nx, ny, 0f, 1f);

            var m = new Matrix4x4();
            m.SetColumn(0, col0);
            m.SetColumn(1, col1);
            m.SetColumn(2, col2);
            m.SetColumn(3, col3);
            return m;
        }

        private Matrix4x4 BuildTrailStampMatrix(TrailData tr)
        {
            Vector3 forward = tr.end - tr.start;
            forward.y = 0f;
            float len = forward.magnitude;
            if (len < 0.02f) return Matrix4x4.zero;
            forward /= len;
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 center = (tr.start + tr.end) * 0.5f;

            float halfW = tr.width * 0.5f + 0.03f;
            float halfL = (len + 0.14f) * 0.5f;
            float scale = 2f / Mathf.Max(0.01f, patchSize);

            Vector4 col0 = new Vector4(right.x * halfW * scale, right.z * halfW * scale, 0f, 0f);
            Vector4 col1 = new Vector4(forward.x * halfL * scale, forward.z * halfL * scale, 0f, 0f);
            Vector4 col2 = new Vector4(0f, 0f, 1f, 0f);
            float nx = (center.x - _patchMinXZ.x) * scale - 1f;
            float ny = (center.z - _patchMinXZ.y) * scale - 1f;
            Vector4 col3 = new Vector4(nx, ny, 0f, 1f);

            var m = new Matrix4x4();
            m.SetColumn(0, col0);
            m.SetColumn(1, col1);
            m.SetColumn(2, col2);
            m.SetColumn(3, col3);
            return m;
        }

        private bool IsInsidePatchBounds(Vector3 worldPos)
        {
            float half = patchSize * 0.5f + 0.5f;
            return worldPos.x >= _patchMinXZ.x - 0.5f && worldPos.x <= _patchMinXZ.x + patchSize + 0.5f &&
                   worldPos.z >= _patchMinXZ.y - 0.5f && worldPos.z <= _patchMinXZ.y + patchSize + 0.5f;
        }

        // ============================================================
        // Определение грязи
        // ============================================================

        private bool IsInsideSwamp(float x, float z, float radiusScale)
        {
            float rx = Mathf.Max(0.01f, swampRadii.x * radiusScale);
            float rz = Mathf.Max(0.01f, swampRadii.y * radiusScale);
            float dx = (x - swampCenter.x) / rx;
            float dz = (z - swampCenter.z) / rz;
            return dx * dx + dz * dz <= 1f;
        }

        private bool TryProbeMud(Vector3 worldPos, out Vector3 groundPoint)
        {
            groundPoint = default;
            if (_terrain == null) ResolveTerrain();
            if (_terrain == null) return false;
            if (!IsInsideSwamp(worldPos.x, worldPos.z, 1f)) return false;

            float terrainHeight = SampleTerrainHeight(worldPos.x, worldPos.z);
            if (terrainHeight < minMudHeight || terrainHeight > maxMudHeight) return false;

            Vector3 origin = new Vector3(worldPos.x, terrainHeight + 3.0f, worldPos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5.5f, _terrainLayerMask, QueryTriggerInteraction.Ignore))
            {
                if (!(hit.collider is TerrainCollider)) return false;
                groundPoint = hit.point;
                return true;
            }

            groundPoint = new Vector3(worldPos.x, terrainHeight, worldPos.z);
            return true;
        }

        private float SampleTerrainHeight(float x, float z)
        {
            if (_terrain == null || _terrainData == null) return 0f;
            return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
        }

        private Vector3 ComputeTerrainNormal(Vector3 pos)
        {
            const float d = 0.25f;
            float hL = SampleTerrainHeight(pos.x - d, pos.z);
            float hR = SampleTerrainHeight(pos.x + d, pos.z);
            float hD = SampleTerrainHeight(pos.x, pos.z - d);
            float hU = SampleTerrainHeight(pos.x, pos.z + d);
            float sx = (hR - hL) / (2f * d);
            float sz = (hU - hD) / (2f * d);
            return new Vector3(-sx, 1f, -sz).normalized;
        }

        // ============================================================
        // Процедурные текстуры
        // ============================================================

        private static float EllipseSignedDistance(float x, float y, float cx, float cy, float rx, float ry)
        {
            float qx = (x - cx) / rx;
            float qy = (y - cy) / ry;
            float k = Mathf.Sqrt(qx * qx + qy * qy);
            return (k - 1f) * Mathf.Min(rx, ry);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D BuildFootprintTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "MudFootprintStamp",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2
            };

            var pixels = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                float y = ((py + 0.5f) / size) * 2f - 1f; // -1 пятка .. +1 носок
                for (int px = 0; px < size; px++)
                {
                    float x = ((px + 0.5f) / size) * 2f - 1f;

                    // Носок + подушечка стопы.
                    float dToe = EllipseSignedDistance(x, y, 0.04f, 0.42f, 0.72f, 0.43f);
                    float dMid = EllipseSignedDistance(x, y, 0.02f, -0.05f, 0.50f, 0.42f);
                    float dHeel = EllipseSignedDistance(x, y, -0.02f, -0.54f, 0.55f, 0.32f);
                    float d = Mathf.Min(dToe, Mathf.Min(dMid, dHeel));

                    // Выемка внутреннего свода стопы (для правой ноги; левая зеркалится UV).
                    float dArch = EllipseSignedDistance(x, y, -0.60f, -0.05f, 0.38f, 0.40f);
                    if (dArch < 0f) d = Mathf.Max(d, dArch * 0.75f);

                    // Мягкая маска отпечатка.
                    float mask = SmoothStep(0.06f, -0.05f, d);
                    if (mask <= 0.001f)
                    {
                        pixels[py * size + px] = new Color(0f, 0f, 0f, 1f);
                        continue;
                    }

                    // Глубина: сильнее вдавлен носок и пятка, по краям плавно.
                    float depth = SmoothStep(0.0f, -0.20f, d);
                    float toeWeight = Mathf.Clamp01((y - 0.10f) / 0.45f);
                    float heelWeight = Mathf.Clamp01((-y - 0.28f) / 0.35f);
                    depth *= Mathf.Lerp(0.78f, 1.0f, Mathf.Max(toeWeight, heelWeight));

                    // Протектор: поперечные полосы на носке и пятке.
                    float treadToe = Mathf.Abs(Mathf.Sin((y - 0.20f) * 38f));
                    float treadHeel = Mathf.Abs(Mathf.Sin((y + 0.55f) * 42f));
                    float tread = Mathf.Lerp(treadHeel, treadToe, SmoothStep(-0.25f, 0.20f, y));
                    float treadMask = Mathf.Lerp(0.68f, 1.0f, SmoothStep(0.18f, 0.42f, tread));
                    depth *= treadMask;

                    // Грязь по краям и мелкие неровности.
                    float noise = Mathf.PerlinNoise(x * 7.3f + 3.17f, y * 7.1f + 9.41f);
                    depth = Mathf.Clamp01(depth * (0.88f + 0.12f * noise));

                    // Валик выдавленной грязи снаружи контура.
                    float rim = Mathf.Exp(-Mathf.Pow((d - 0.065f) / 0.055f, 2f)) * (0.72f + 0.28f * noise);

                    pixels[py * size + px] = new Color(depth, mask, Mathf.Clamp01(rim), 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildTrailTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "MudTrailStamp",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2
            };

            var pixels = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                float y = ((py + 0.5f) / size) * 2f - 1f; // вдоль борозды
                for (int px = 0; px < size; px++)
                {
                    float x = ((px + 0.5f) / size) * 2f - 1f; // поперёк
                    float ax = Mathf.Abs(x);

                    float endFade = SmoothStep(1.0f, 0.80f, Mathf.Abs(y));
                    float mask = SmoothStep(0.98f, 0.58f, ax) * endFade;
                    if (mask <= 0.001f)
                    {
                        pixels[py * size + px] = new Color(0f, 0f, 0f, 1f);
                        continue;
                    }

                    float streak = Mathf.PerlinNoise(x * 3.4f + 11.3f, y * 0.9f + 5.1f);
                    float clump = Mathf.PerlinNoise(x * 6.1f + 3.7f, y * 2.3f + 8.9f);
                    float trough = SmoothStep(0.80f, 0.08f, ax);
                    float grooves = 0.82f + 0.18f * Mathf.Sin(x * 15f + streak * 5f);

                    float depth = trough * grooves * (0.62f + 0.38f * streak) * (0.86f + 0.14f * clump);
                    depth *= SmoothStep(1.0f, 0.86f, Mathf.Abs(y));
                    depth = Mathf.Clamp01(depth);

                    float rim = Mathf.Exp(-Mathf.Pow((ax - 0.64f) / 0.16f, 2f)) * (0.62f + 0.38f * clump) * endFade;

                    pixels[py * size + px] = new Color(depth, mask, Mathf.Clamp01(rim), 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildParticleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "MudDroplet",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / (size * 0.5f);
                    float dy = (y - c) / (size * 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = SmoothStep(1.0f, 0.35f, r);
                    float shade = 0.8f + 0.2f * (1f - r);
                    pixels[y * size + x] = new Color(shade, shade, shade, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
