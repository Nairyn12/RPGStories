using System.Collections.Generic;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Амбиентная птица (скворец): перелетает между ветками/землёй внутри ограниченного
    /// региона, садится и отдыхает. Не использует NavMeshAgent; на дальних дистанциях
    /// усыпляется AnimalWorld.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BirdFlight : MonoBehaviour
    {
        private enum BirdState
        {
            Perched,
            Flying
        }

        private struct Perch
        {
            public Vector3 position;
            public float yaw;
        }

        private static readonly Dictionary<string, List<Perch>> PerchCache = new Dictionary<string, List<Perch>>();

        [Header("Territory")]
        [SerializeField] private Vector3 homeCenter;
        [SerializeField, Min(10f)] private float homeRadius = 40f;

        [Header("Flight")]
        [SerializeField, Min(1f)] private float flySpeed = 5.2f;
        [SerializeField] private Vector2 perchWait = new Vector2(2.5f, 8f);
        [SerializeField] private float minFlightDistance = 6f;

        private Animator _animator;
        private int _flyHash;
        private int _glideHash;
        private BirdState _state = BirdState.Perched;
        private bool _ready;
        private bool _simActive;
        private bool _registered;

        private List<Perch> _perches;
        private Perch _currentPerch;
        private Perch _nextPerch;
        private Vector3 _flightStart;
        private Vector3 _flightControl;
        private Vector3 _flightEnd;
        private float _flightT;
        private float _flightDuration;
        private float _waitTimer;
        private bool _glideActive;
        private bool _landingFlap;
        private readonly System.Random _rng = new System.Random();

        public bool IsSimulationActive => _simActive;
        public bool IsFlying => _state == BirdState.Flying;
        public bool IsPerched => _state == BirdState.Perched;
        public Vector3 HomeCenter => homeCenter;
        public float HomeRadius => homeRadius;

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>(true);
            _flyHash = Animator.StringToHash("Fly");
            _glideHash = Animator.StringToHash("Glide");
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        private void Start()
        {
            _perches = GetPerchPool(homeCenter, homeRadius);
            if (_perches == null || _perches.Count == 0)
            {
                enabled = false;
                return;
            }

            _ready = true;
            _simActive = true;
            AnimalWorld.RegisterBird(this);
            _registered = true;
            _currentPerch = _perches[_rng.Next(_perches.Count)];
            EnterPerched(_currentPerch, _rng.Next(0, 360));
            _waitTimer = Mathf.Lerp(perchWait.x, perchWait.y, (float)_rng.NextDouble()) * 0.45f;

            var world = AnimalWorld.Instance;
            if (world != null && world.PlayerTransform != null)
            {
                Vector3 delta = transform.position - world.PlayerTransform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > world.BirdSimulationRadius * world.BirdSimulationRadius)
                    SetSimulationActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_registered) AnimalWorld.UnregisterBird(this);
        }

        public void SetSimulationActive(bool active)
        {
            if (!_ready) return;
            if (active == _simActive) return;
            _simActive = active;
            enabled = active;
            if (!active)
            {
                if (_animator != null) _animator.speed = 0f;
                return;
            }

            if (_animator != null)
                _animator.speed = _state == BirdState.Flying ? 1f : 0f;
        }

        private void EnterPerched(Perch perch, float yaw)
        {
            _state = BirdState.Perched;
            _currentPerch = perch;
            transform.position = perch.position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (_animator != null)
            {
                _animator.speed = 0f;
                // Кадр 0.999 клипа Maeko_Fly — wings folded (по замерам размаха крыльев).
                _animator.Play(_flyHash, 0, 0.999f);
            }
        }

        private void Update()
        {
            if (!_ready || !_simActive) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_state == BirdState.Perched)
            {
                _waitTimer -= dt;
                if (_waitTimer <= 0f) BeginFlight();
                return;
            }

            _flightT += dt / Mathf.Max(0.2f, _flightDuration);
            float t = Mathf.Clamp01(_flightT);
            float oneMinus = 1f - t;
            Vector3 pos = oneMinus * oneMinus * _flightStart + 2f * oneMinus * t * _flightControl + t * t * _flightEnd;
            Vector3 tangent = 2f * oneMinus * (_flightControl - _flightStart) + 2f * t * (_flightEnd - _flightControl);
            tangent.y = 0f;
            transform.position = pos;
            if (tangent.sqrMagnitude > 0.0004f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(tangent.normalized, Vector3.up), Mathf.Clamp01(dt * 6f));

            float pathLength = Vector3.Distance(_flightStart, _flightEnd);
            if (_animator != null)
            {
                if (!_glideActive && pathLength > 10f && t > 0.32f && t < 0.68f)
                {
                    _glideActive = true;
                    _animator.CrossFadeInFixedTime(_glideHash, 0.18f, 0, 0f);
                }
                else if (_glideActive && t > 0.78f)
                {
                    _glideActive = false;
                    _landingFlap = true;
                    _animator.CrossFadeInFixedTime(_flyHash, 0.14f, 0, 0f);
                }
            }

            if (t >= 1f)
            {
                EnterPerched(_nextPerch, _nextPerch.yaw);
                _waitTimer = Mathf.Lerp(perchWait.x, perchWait.y, (float)_rng.NextDouble());
            }
        }

        private void BeginFlight()
        {
            if (_perches == null || _perches.Count == 0) return;
            Perch next = _currentPerch;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                var candidate = _perches[_rng.Next(_perches.Count)];
                Vector3 delta = candidate.position - transform.position;
                delta.y = 0f;
                if (delta.magnitude >= minFlightDistance)
                {
                    next = candidate;
                    break;
                }
            }

            _nextPerch = next;
            _flightStart = transform.position;
            _flightEnd = next.position;
            Vector3 flat = _flightEnd - _flightStart;
            flat.y = 0f;
            float dist = flat.magnitude;
            float arc = Mathf.Clamp(dist * 0.22f, 2.5f, 8f) + Mathf.Abs(_flightEnd.y - _flightStart.y) * 0.15f;
            Vector3 midpoint = (_flightStart + _flightEnd) * 0.5f + Vector3.up * arc;
            _flightControl = midpoint * 2f - (_flightStart + _flightEnd) * 0.5f;
            _flightDuration = Mathf.Clamp(dist / Mathf.Max(1f, flySpeed), 1.6f, 6.5f);
            _flightT = 0f;
            _glideActive = false;
            _landingFlap = false;
            _state = BirdState.Flying;

            Vector3 dir = flat.sqrMagnitude > 0.0004f ? flat.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (_animator != null)
            {
                _animator.speed = 1f;
                _animator.CrossFadeInFixedTime(_flyHash, 0.12f, 0, 0f);
            }
        }

        private static List<Perch> GetPerchPool(Vector3 center, float radius)
        {
            string key = Mathf.RoundToInt(center.x / 5f) + "_" + Mathf.RoundToInt(center.z / 5f) + "_" + Mathf.RoundToInt(radius);
            if (PerchCache.TryGetValue(key, out var cached)) return cached;

            var list = new List<Perch>();
            var rng = new System.Random(key.GetHashCode());
            Transform trees = null;
            var environment = GameObject.Find("Environment");
            if (environment != null) trees = environment.transform.Find("Trees");

            if (trees != null)
            {
                foreach (Transform tree in trees)
                {
                    if (tree == null) continue;
                    Vector3 p = tree.position;
                    float dx = p.x - center.x;
                    float dz = p.z - center.z;
                    if (dx * dx + dz * dz > radius * radius) continue;

                    float height = 0f;
                    float baseY = p.y;
                    var col = tree.GetComponent<Collider>();
                    if (col != null)
                    {
                        height = col.bounds.size.y;
                        baseY = col.bounds.min.y;
                    }
                    else
                    {
                        var renderer = tree.GetComponentInChildren<Renderer>();
                        if (renderer != null)
                        {
                            height = renderer.bounds.size.y;
                            baseY = renderer.bounds.min.y;
                        }
                    }
                    if (height < 3f) continue;

                    int count = height > 10f ? 2 : 1;
                    for (int i = 0; i < count; i++)
                    {
                        float y = baseY + height * Mathf.Lerp(0.45f, 0.68f, (float)rng.NextDouble());
                        float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float offset = Mathf.Lerp(0.3f, 0.95f, (float)rng.NextDouble());
                        Vector3 perch = new Vector3(p.x + Mathf.Cos(angle) * offset, y, p.z + Mathf.Sin(angle) * offset);
                        float ddx = perch.x - center.x;
                        float ddz = perch.z - center.z;
                        if (ddx * ddx + ddz * ddz > radius * radius) continue;
                        list.Add(new Perch { position = perch, yaw = angle * Mathf.Rad2Deg + 90f });
                    }
                }
            }

            var terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindFirstObjectByType<Terrain>();
            int groundTarget = 36;
            int safety = 0;
            while (list.Count < groundTarget && safety++ < 400)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = Mathf.Sqrt((float)rng.NextDouble()) * radius * 0.82f;
                float x = center.x + Mathf.Cos(angle) * dist;
                float z = center.z + Mathf.Sin(angle) * dist;
                if (IsInSwampOrWaterZone(x, z)) continue;
                float y = terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y + 0.02f : center.y + 0.2f;
                Vector3 candidate = new Vector3(x, y, z);
                // Не садим птиц внутрь домов, скал и стволов.
                if (Physics.CheckSphere(candidate + Vector3.up, 0.5f, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                list.Add(new Perch { position = candidate, yaw = angle * Mathf.Rad2Deg + 180f });
            }

            // Если деревьев и земли мало — добавляем запасные точки вокруг центра.
            if (list.Count == 0)
            {
                float y = center.y + 1.5f;
                list.Add(new Perch { position = new Vector3(center.x, y, center.z), yaw = 0f });
            }

            PerchCache[key] = list;
            return list;
        }

        private static bool IsInSwampOrWaterZone(float x, float z)
        {
            // Болото/озеро: прямоугольник вокруг Water_Swamp.
            if (x > 190f && x < 410f && z > 255f && z < 495f) return true;
            // Широкая пойма реки.
            if (x > 320f && x < 432f && z > 20f && z < 540f) return true;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.35f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireSphere(homeCenter, homeRadius);
        }
    }
}
