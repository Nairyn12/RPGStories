using System.Collections.Generic;
using UnityEngine;

namespace Game.TestIsland
{
    /// <summary>
    /// Амбиентная птица (скворец): перелетает между ветками/землёй/крышами/перилами
    /// внутри ограниченного региона, свободно летает по небу, садится и отдыхает
    /// (анимация сидения со сложенными крыльями). Не использует NavMeshAgent;
    /// на дальних дистанциях усыпляется AnimalWorld.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BirdFlight : MonoBehaviour
    {
        private enum BirdState
        {
            Perched,
            PathFlight,
            Soaring
        }

        private enum PerchKind
        {
            Ground,
            Tree,
            Roof,
            Rail
        }

        private struct Perch
        {
            public Vector3 position;
            public float yaw;
            public PerchKind kind;
        }

        private static readonly Dictionary<string, List<Perch>> PerchCache = new Dictionary<string, List<Perch>>();

        // Нижняя точка модели в позе сидения (в локальных координатах корня при масштабе Visual = 1).
        private const float FoldedFootOffset = 0.263f;

        [Header("Territory")]
        [SerializeField] private Vector3 homeCenter;
        [SerializeField, Min(10f)] private float homeRadius = 40f;

        [Header("Flight")]
        [SerializeField, Min(1f)] private float flySpeed = 5.2f;
        [SerializeField] private Vector2 perchWait = new Vector2(3f, 9f);
        [SerializeField] private float minFlightDistance = 5f;

        [Header("Sky Soaring")]
        [Tooltip("Вероятность, что после сидения птица взлетит в небо, а не перелетит сразу на другую насест.")]
        [SerializeField, Range(0f, 1f)] private float soarChance = 0.65f;
        [SerializeField, Min(2f)] private float soarSpeed = 7.5f;
        [SerializeField] private Vector2 soarDuration = new Vector2(7f, 18f);
        [SerializeField] private Vector2 soarAltitude = new Vector2(14f, 30f);
        [SerializeField, Min(10f)] private float turnRate = 85f;

        private Animator _animator;
        private int _flyHash;
        private int _glideHash;
        private int _sitHash;
        private BirdState _state = BirdState.Perched;
        private bool _ready;
        private bool _simActive;
        private bool _registered;

        private Terrain _terrain;
        private float _footOffset = FoldedFootOffset;

        private List<Perch> _perches;
        private Perch _currentPerch;
        private Perch _nextPerch;
        private float _waitTimer;
        private readonly System.Random _rng = new System.Random();

        // Полёт по кривой Безье (перелёт между насестами, взлёт в небо, заход на посадку).
        private Vector3 _flightStart;
        private Vector3 _flightC1;
        private Vector3 _flightC2;
        private Vector3 _flightEnd;
        private float _flightT;
        private float _flightDuration;
        private bool _pathToSoar;
        private bool _pathIsLanding;
        private bool _glideActive;

        // Свободный полёт по небу.
        private float _soarYaw;
        private float _soarBank;
        private float _soarPitch;
        private float _soarVertical;
        private float _soarCurrentSpeed;
        private float _soarTimer;
        private float _soarWaypointTimer;
        private float _soarFlapTimer;
        private bool _soarFlapping;
        private float _soarPhase;
        private Vector3 _soarTarget;

        public bool IsSimulationActive => _simActive;
        public bool IsFlying => _state != BirdState.Perched;
        public bool IsPerched => _state == BirdState.Perched;
        public Vector3 HomeCenter => homeCenter;
        public float HomeRadius => homeRadius;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPerchCache()
        {
            PerchCache.Clear();
        }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>(true);
            _flyHash = Animator.StringToHash("Fly");
            _glideHash = Animator.StringToHash("Glide");
            _sitHash = Animator.StringToHash("Sit");
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        private void Start()
        {
            Transform visual = transform.Find("Visual");
            if (visual != null)
                _footOffset = FoldedFootOffset * Mathf.Max(0.05f, visual.localScale.y);

            _terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindFirstObjectByType<Terrain>();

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
            EnterPerched(_currentPerch, _rng.Next(0, 360), true);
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
            if (_animator != null)
                _animator.speed = active ? 1f : 0f;
        }

        private void EnterPerched(Perch perch, float yaw, bool instant = false)
        {
            _state = BirdState.Perched;
            _currentPerch = perch;
            transform.position = perch.position - Vector3.up * _footOffset;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (_animator != null)
            {
                _animator.speed = 1f;
                if (instant)
                    _animator.Play(_sitHash, 0, (float)_rng.NextDouble());
                else
                    _animator.CrossFadeInFixedTime(_sitHash, 0.22f, 0, 0f);
            }
        }

        private void Update()
        {
            if (!_ready || !_simActive) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_state == BirdState.Perched)
                UpdatePerched(dt);
            else if (_state == BirdState.PathFlight)
                UpdatePathFlight(dt);
            else
                UpdateSoaring(dt);
        }

        private void UpdatePerched(float dt)
        {
            _waitTimer -= dt;
            if (_waitTimer <= 0f)
                BeginDeparture();
        }

        private void BeginDeparture()
        {
            if (soarChance > 0f && homeRadius >= 15f && (float)_rng.NextDouble() < soarChance)
                BeginTakeoff();
            else
                BeginHop();
        }

        // =====================================================================
        // Перелёт между насестами
        // =====================================================================

        private void BeginHop()
        {
            if (_perches == null || _perches.Count == 0) return;
            Perch next = ChoosePerch(transform.position, minFlightDistance, true);
            if (next.kind == _currentPerch.kind && (next.position - _currentPerch.position).sqrMagnitude < 0.04f)
            {
                _waitTimer = 1f;
                return;
            }

            _nextPerch = next;
            _flightStart = transform.position;
            _flightEnd = next.position - Vector3.up * _footOffset;

            Vector2 flat = new Vector2(_flightEnd.x - _flightStart.x, _flightEnd.z - _flightStart.z);
            float dist = flat.magnitude;
            float arc = Mathf.Clamp(dist * 0.22f, 2.2f, 8f) + Mathf.Abs(_flightEnd.y - _flightStart.y) * 0.15f;
            Vector3 control = (_flightStart + _flightEnd) * 0.5f + Vector3.up * (arc * 2f);
            _flightC1 = _flightStart + (control - _flightStart) * (2f / 3f);
            _flightC2 = _flightEnd + (control - _flightEnd) * (2f / 3f);
            _flightDuration = Mathf.Clamp(dist / Mathf.Max(1f, flySpeed), 1.5f, 6.5f);
            _flightT = 0f;
            _pathToSoar = false;
            _pathIsLanding = false;
            _glideActive = false;
            _state = BirdState.PathFlight;

            Vector3 dir = flat.sqrMagnitude > 0.0004f
                ? new Vector3(flat.x, 0f, flat.y).normalized
                : transform.forward;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (_animator != null)
            {
                _animator.speed = 1f;
                _animator.CrossFadeInFixedTime(_flyHash, 0.12f, 0, 0f);
            }
        }

        // =====================================================================
        // Взлёт в небо
        // =====================================================================

        private void BeginTakeoff()
        {
            Vector3 start = transform.position;
            float yaw = transform.eulerAngles.y + Mathf.Lerp(-50f, 50f, (float)_rng.NextDouble());
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float distance = Mathf.Lerp(12f, 22f, (float)_rng.NextDouble());
            Vector3 target = start + dir * distance;

            // Держим точку взлёта в пределах домашнего радиуса.
            Vector2 fromCenter = new Vector2(target.x - homeCenter.x, target.z - homeCenter.z);
            float maxRadius = Mathf.Max(8f, homeRadius * 0.88f);
            if (fromCenter.magnitude > maxRadius)
            {
                fromCenter = fromCenter.normalized * maxRadius;
                target.x = homeCenter.x + fromCenter.x;
                target.z = homeCenter.z + fromCenter.y;
            }

            float ground = GroundHeight(target.x, target.z);
            float altitude = Mathf.Lerp(soarAltitude.x, soarAltitude.y, (float)_rng.NextDouble());
            target.y = Mathf.Max(ground + altitude, start.y + 6f);

            Vector3 flat = target - start;
            flat.y = 0f;
            float flatDist = flat.magnitude;
            Vector3 lead = flatDist > 0.1f ? flat / flatDist : transform.forward;

            _flightStart = start;
            _flightC1 = start + lead * (flatDist * 0.35f) + Vector3.up * Mathf.Min(6f, (target.y - start.y) * 0.45f);
            _flightC2 = target - lead * (flatDist * 0.25f);
            _flightEnd = target;
            _flightDuration = Mathf.Clamp(Vector3.Distance(start, target) / Mathf.Max(2f, soarSpeed * 0.72f), 1.8f, 4.2f);
            _flightT = 0f;
            _pathToSoar = true;
            _pathIsLanding = false;
            _glideActive = false;
            _state = BirdState.PathFlight;

            if (_animator != null)
            {
                _animator.speed = 1.15f;
                _animator.CrossFadeInFixedTime(_flyHash, 0.12f, 0, 0f);
            }
        }

        // =====================================================================
        // Свободный полёт по небу
        // =====================================================================

        private void BeginSoaring()
        {
            _state = BirdState.Soaring;
            Vector3 fwd = transform.forward;
            _soarYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            _soarBank = 0f;
            _soarPitch = 0f;
            _soarVertical = 0f;
            _soarCurrentSpeed = Mathf.Max(soarSpeed * 0.7f, flySpeed);
            _soarTimer = Mathf.Lerp(soarDuration.x, soarDuration.y, (float)_rng.NextDouble());
            _soarPhase = (float)_rng.NextDouble() * Mathf.PI * 2f;
            _soarTarget = PickSkyWaypoint();
            _soarWaypointTimer = Mathf.Lerp(6f, 11f, (float)_rng.NextDouble());
            _soarFlapping = true;
            _soarFlapTimer = Mathf.Lerp(0.7f, 1.3f, (float)_rng.NextDouble());
            if (_animator != null)
            {
                _animator.speed = 1.05f;
                _animator.CrossFadeInFixedTime(_flyHash, 0.18f, 0, 0f);
            }
        }

        private Vector3 PickSkyWaypoint()
        {
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f;
            float dist = Mathf.Sqrt((float)_rng.NextDouble()) * homeRadius * 0.82f;
            float x = homeCenter.x + Mathf.Cos(angle) * dist;
            float z = homeCenter.z + Mathf.Sin(angle) * dist;
            float ground = GroundHeight(x, z);
            float altitude = Mathf.Lerp(soarAltitude.x, soarAltitude.y, (float)_rng.NextDouble());
            return new Vector3(x, ground + altitude, z);
        }

        private float GroundHeight(float x, float z)
        {
            if (_terrain != null)
                return _terrain.SampleHeight(new Vector3(x, 0f, z)) + _terrain.transform.position.y;
            return homeCenter.y;
        }

        private void UpdateSoaring(float dt)
        {
            _soarTimer -= dt;
            _soarWaypointTimer -= dt;

            Vector3 pos = transform.position;
            Vector3 toTarget = _soarTarget - pos;
            float flatDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            if (flatDist < 5f || _soarWaypointTimer <= 0f)
            {
                _soarTarget = PickSkyWaypoint();
                _soarWaypointTimer = Mathf.Lerp(6f, 11f, (float)_rng.NextDouble());
                toTarget = _soarTarget - pos;
            }

            // Поворот к путевой точке с ограничением угловой скорости.
            float targetYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float previousYaw = _soarYaw;
            _soarYaw = Mathf.MoveTowardsAngle(_soarYaw, targetYaw, turnRate * dt);
            float yawDelta = Mathf.DeltaAngle(previousYaw, _soarYaw);

            // Вертикальная составляющая: плавно набираем/теряем высоту.
            float desiredVertical = Mathf.Clamp(toTarget.y * 0.7f, -3.2f, 4.2f);
            _soarVertical = Mathf.MoveTowards(_soarVertical, desiredVertical, 4f * dt);

            // Скорость: на снижении чуть быстрее, на подъёме медленнее.
            _soarPhase += dt * 0.55f;
            float desiredSpeed = soarSpeed * (1f + 0.12f * Mathf.Sin(_soarPhase)) - _soarVertical * 0.55f;
            desiredSpeed = Mathf.Clamp(desiredSpeed, soarSpeed * 0.72f, soarSpeed * 1.3f);
            _soarCurrentSpeed = Mathf.MoveTowards(_soarCurrentSpeed, desiredSpeed, 2.5f * dt);

            Vector3 forward = Quaternion.Euler(0f, _soarYaw, 0f) * Vector3.forward;
            Vector3 newPos = pos + (forward * _soarCurrentSpeed + Vector3.up * _soarVertical) * dt;

            // Не даём птице уйти в землю/склон и слишком далеко от территории.
            float ground = GroundHeight(newPos.x, newPos.z);
            if (newPos.y < ground + 6f)
            {
                newPos.y = ground + 6f;
                _soarVertical = Mathf.Max(0f, _soarVertical);
            }
            Vector2 fromHome = new Vector2(newPos.x - homeCenter.x, newPos.z - homeCenter.z);
            if (fromHome.magnitude > homeRadius)
            {
                fromHome = fromHome.normalized * homeRadius;
                newPos.x = homeCenter.x + fromHome.x;
                newPos.z = homeCenter.z + fromHome.y;
                _soarTarget = PickSkyWaypoint();
                _soarWaypointTimer = Mathf.Lerp(5f, 8f, (float)_rng.NextDouble());
            }
            transform.position = newPos;

            // Крен в повороте и тангаж по вертикальной скорости.
            float turnPerSecond = dt > 0.0001f ? yawDelta / dt : 0f;
            float targetBank = Mathf.Clamp(-turnPerSecond * 0.32f, -34f, 34f);
            _soarBank = Mathf.MoveTowards(_soarBank, targetBank, 95f * dt);
            float targetPitch = Mathf.Clamp(-_soarVertical * 3.5f, -12f, 13f);
            _soarPitch = Mathf.MoveTowards(_soarPitch, targetPitch, 40f * dt);
            Quaternion targetRot = Quaternion.Euler(_soarPitch, _soarYaw, _soarBank);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-dt * 5f));

            UpdateSoarAnimation(dt);

            if (_soarTimer <= 0f)
                BeginLanding();
        }

        private void UpdateSoarAnimation(float dt)
        {
            if (_animator == null) return;
            _soarFlapTimer -= dt;
            if (_soarFlapping)
            {
                if (_soarFlapTimer <= 0f)
                {
                    _soarFlapping = false;
                    _soarFlapTimer = Mathf.Lerp(2.2f, 4.8f, (float)_rng.NextDouble());
                    _animator.speed = 1f;
                    _animator.CrossFadeInFixedTime(_glideHash, 0.3f, 0, 0f);
                }
            }
            else if (_soarFlapTimer <= 0f)
            {
                _soarFlapping = true;
                _soarFlapTimer = Mathf.Lerp(0.8f, 1.5f, (float)_rng.NextDouble());
                _animator.speed = 1.05f;
                _animator.CrossFadeInFixedTime(_flyHash, 0.25f, 0, 0f);
            }
        }

        // =====================================================================
        // Заход на посадку
        // =====================================================================

        private void BeginLanding()
        {
            Perch target = ChoosePerch(transform.position, 2f, true);
            _nextPerch = target;

            Vector3 start = transform.position;
            Vector3 end = target.position - Vector3.up * _footOffset;
            Vector3 flat = end - start;
            flat.y = 0f;
            float flatDist = flat.magnitude;
            Vector3 dir = flatDist > 0.05f ? flat / flatDist : transform.forward;

            Vector3 currentForward = transform.forward;
            currentForward.y = 0f;
            if (currentForward.sqrMagnitude < 0.01f) currentForward = dir;
            currentForward.Normalize();
            Vector3 lead = Vector3.Dot(currentForward, dir) > 0.3f ? currentForward : dir;

            float leadDist = Mathf.Clamp(flatDist * 0.32f, 2f, 7f);
            float approachHeight = Mathf.Clamp((start.y - end.y) * 0.42f, 1.5f, 4.5f);
            float approachDist = Mathf.Clamp(Mathf.Max(flatDist * 0.35f, approachHeight * 1.8f), 2.5f, 9f);

            _flightStart = start;
            _flightC1 = start + lead * leadDist;
            _flightC2 = end - dir * approachDist + Vector3.up * approachHeight;
            _flightEnd = end;
            _flightDuration = Mathf.Clamp(Vector3.Distance(start, end) / Mathf.Max(2f, soarSpeed * 0.72f), 2.2f, 8f);
            _flightT = 0f;
            _pathToSoar = false;
            _pathIsLanding = true;
            _state = BirdState.PathFlight;

            if (_animator != null)
            {
                _glideActive = _flightDuration > 3.2f;
                _animator.speed = _glideActive ? 1f : 1.1f;
                _animator.CrossFadeInFixedTime(_glideActive ? _glideHash : _flyHash, 0.25f, 0, 0f);
            }
        }

        private void UpdatePathFlight(float dt)
        {
            _flightT += dt / Mathf.Max(0.2f, _flightDuration);
            float t = Mathf.Clamp01(_flightT);
            float u = 1f - t;

            Vector3 pos = u * u * u * _flightStart + 3f * u * u * t * _flightC1 + 3f * u * t * t * _flightC2 + t * t * t * _flightEnd;
            Vector3 tangent = 3f * u * u * (_flightC1 - _flightStart) + 6f * u * t * (_flightC2 - _flightC1) + 3f * t * t * (_flightEnd - _flightC2);
            transform.position = pos;

            if (tangent.sqrMagnitude > 0.000001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(tangent.normalized, Vector3.up);
                if (!_pathToSoar && t > 0.85f)
                {
                    float k = Mathf.InverseLerp(0.85f, 1f, t);
                    targetRot = Quaternion.Slerp(targetRot, Quaternion.Euler(0f, _nextPerch.yaw, 0f), k);
                }
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-dt * 9f));
            }

            if (_animator != null)
            {
                if (_pathIsLanding)
                {
                    if (_glideActive && t > 0.72f)
                    {
                        _glideActive = false;
                        _animator.speed = 1.15f;
                        _animator.CrossFadeInFixedTime(_flyHash, 0.16f, 0, 0f);
                    }
                }
                else if (!_pathToSoar)
                {
                    float pathLength = Vector3.Distance(_flightStart, _flightEnd);
                    if (!_glideActive && pathLength > 10f && t > 0.32f && t < 0.68f)
                    {
                        _glideActive = true;
                        _animator.speed = 1f;
                        _animator.CrossFadeInFixedTime(_glideHash, 0.18f, 0, 0f);
                    }
                    else if (_glideActive && t > 0.78f)
                    {
                        _glideActive = false;
                        _animator.speed = 1.05f;
                        _animator.CrossFadeInFixedTime(_flyHash, 0.14f, 0, 0f);
                    }
                }
            }

            if (t >= 1f)
            {
                if (_pathToSoar)
                {
                    BeginSoaring();
                }
                else
                {
                    EnterPerched(_nextPerch, _nextPerch.yaw);
                    _waitTimer = Mathf.Lerp(perchWait.x, perchWait.y, (float)_rng.NextDouble());
                }
            }
        }

        // =====================================================================
        // Выбор насестов
        // =====================================================================

        private Perch ChoosePerch(Vector3 fromPosition, float minHorizontalDistance, bool skipCurrent)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float required = attempt == 0 ? minHorizontalDistance
                    : (attempt < 3 ? minHorizontalDistance * 0.5f : 1f);
                if (TryPickWeightedPerch(fromPosition, required, skipCurrent, out Perch picked))
                    return picked;
            }
            return _perches[_rng.Next(_perches.Count)];
        }

        private bool TryPickWeightedPerch(Vector3 fromPosition, float minHorizontalDistance, bool skipCurrent, out Perch picked)
        {
            float total = 0f;
            for (int i = 0; i < _perches.Count; i++)
            {
                if (!IsPerchCandidate(_perches[i], fromPosition, minHorizontalDistance, skipCurrent)) continue;
                total += PerchWeight(_perches[i].kind);
            }

            if (total <= 0f)
            {
                picked = default;
                return false;
            }

            double roll = _rng.NextDouble() * total;
            float cumulative = 0f;
            Perch fallback = default;
            bool hasFallback = false;
            for (int i = 0; i < _perches.Count; i++)
            {
                Perch p = _perches[i];
                if (!IsPerchCandidate(p, fromPosition, minHorizontalDistance, skipCurrent)) continue;
                fallback = p;
                hasFallback = true;
                cumulative += PerchWeight(p.kind);
                if (roll <= cumulative)
                {
                    picked = p;
                    return true;
                }
            }
            picked = fallback;
            return hasFallback;
        }

        private bool IsPerchCandidate(Perch perch, Vector3 fromPosition, float minHorizontalDistance, bool skipCurrent)
        {
            if (skipCurrent)
            {
                float curDx = perch.position.x - _currentPerch.position.x;
                float curDz = perch.position.z - _currentPerch.position.z;
                if (curDx * curDx + curDz * curDz < 1f && Mathf.Abs(perch.position.y - _currentPerch.position.y) < 0.6f)
                    return false;
            }
            float dx = perch.position.x - fromPosition.x;
            float dz = perch.position.z - fromPosition.z;
            return dx * dx + dz * dz >= minHorizontalDistance * minHorizontalDistance;
        }

        private static float PerchWeight(PerchKind kind)
        {
            switch (kind)
            {
                case PerchKind.Tree: return 4.2f;
                case PerchKind.Roof: return 4.5f;
                case PerchKind.Rail: return 4.5f;
                default: return 0.8f;
            }
        }

        private static float HorizontalDistanceSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static List<Perch> GetPerchPool(Vector3 center, float radius)
        {
            string key = Mathf.RoundToInt(center.x / 5f) + "_" + Mathf.RoundToInt(center.z / 5f) + "_" + Mathf.RoundToInt(radius);
            if (PerchCache.TryGetValue(key, out var cached)) return cached;

            float radiusSq = radius * radius;
            var list = new List<Perch>();
            var rng = new System.Random(key.GetHashCode());

            // --- Деревья ---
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
                    if (dx * dx + dz * dz > radiusSq) continue;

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
                        if (HorizontalDistanceSq(perch, center) > radiusSq) continue;
                        list.Add(new Perch { position = perch, yaw = angle * Mathf.Rad2Deg + 90f, kind = PerchKind.Tree });
                    }
                }
            }

            // --- Крыши домов ---
            CollectRoofPerches(list, center, radius, rng);

            // --- Перила моста и ограда стартового спуска ---
            CollectRailAndFencePerches(list, center, radius, rng);

            // --- Земля ---
            var terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindFirstObjectByType<Terrain>();
            int groundTarget = 28;
            int safety = 0;
            int groundCount = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].kind == PerchKind.Ground) groundCount++;
            while (groundCount < groundTarget && safety++ < 400)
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
                list.Add(new Perch { position = candidate, yaw = angle * Mathf.Rad2Deg + 180f, kind = PerchKind.Ground });
                groundCount++;
            }

            // Если деревьев и земли мало — добавляем запасные точки вокруг центра.
            if (list.Count == 0)
            {
                float y = center.y + 1.5f;
                list.Add(new Perch { position = new Vector3(center.x, y, center.z), yaw = 0f, kind = PerchKind.Ground });
            }

            PerchCache[key] = list;
            return list;
        }

        private static void CollectRoofPerches(List<Perch> list, Vector3 center, float radius, System.Random rng)
        {
            GameObject structures = GameObject.Find("Structures");
            if (structures == null) return;

            float radiusSq = radius * radius;
            foreach (Renderer r in structures.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string name = r.gameObject.name;
                string lower = name.ToLowerInvariant();
                if (!lower.Contains("roof")) continue;
                if (lower.Contains("lod1") || lower.Contains("lod2")) continue;

                Bounds b = r.bounds;
                if (HorizontalDistanceSq(b.center, center) > (radius + Mathf.Max(b.extents.x, b.extents.z)) * (radius + Mathf.Max(b.extents.x, b.extents.z)))
                    continue;

                // В локальных координатах меша крыша вытянута вдоль конька;
                // используем это, чтобы конёк находился правильно и у повёрнутых домов.
                Vector3 ridgeDir = r.transform.right;
                float halfLen;
                float ridgeY = b.max.y - Mathf.Min(0.06f, b.size.y * 0.02f);
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds mb = mf.sharedMesh.bounds;
                    Vector3 scale = r.transform.lossyScale;
                    float worldX = Mathf.Abs(mb.size.x * scale.x);
                    float worldZ = Mathf.Abs(mb.size.z * scale.z);
                    if (worldZ > worldX)
                    {
                        ridgeDir = r.transform.forward;
                        halfLen = worldZ * 0.5f;
                    }
                    else
                    {
                        ridgeDir = r.transform.right;
                        halfLen = worldX * 0.5f;
                    }
                }
                else
                {
                    bool alongX = b.size.x >= b.size.z;
                    ridgeDir = alongX ? Vector3.right : Vector3.forward;
                    halfLen = (alongX ? b.size.x : b.size.z) * 0.5f;
                }

                ridgeDir.y = 0f;
                if (ridgeDir.sqrMagnitude < 0.0001f) ridgeDir = Vector3.right;
                ridgeDir.Normalize();

                float usableHalf = halfLen * 0.55f;
                int count = Mathf.Clamp(Mathf.RoundToInt(usableHalf * 2f / 4f), 1, 3);
                for (int i = 0; i < count; i++)
                {
                    float offsetFactor = count == 1 ? 0f : Mathf.Lerp(-0.45f, 0.45f, i / (float)(count - 1));
                    Vector3 point = new Vector3(b.center.x, ridgeY, b.center.z) + ridgeDir * (offsetFactor * halfLen);
                    if (HorizontalDistanceSq(point, center) > radiusSq) continue;
                    float yaw = Mathf.Atan2(ridgeDir.x, ridgeDir.z) * Mathf.Rad2Deg;
                    if (rng.NextDouble() < 0.5) yaw += 180f;
                    yaw += Mathf.Lerp(-25f, 25f, (float)rng.NextDouble());
                    list.Add(new Perch { position = point, yaw = yaw, kind = PerchKind.Roof });
                }
            }
        }

        private static void CollectRailAndFencePerches(List<Perch> list, Vector3 center, float radius, System.Random rng)
        {
            GameObject structures = GameObject.Find("Structures");
            if (structures == null) return;
            float radiusSq = radius * radius;

            // Перила моста через реку.
            Transform bridge = structures.transform.Find("Bridge_River");
            if (bridge != null)
            {
                foreach (Transform t in bridge)
                {
                    if (t == null || !t.name.StartsWith("RailTop", System.StringComparison.OrdinalIgnoreCase)) continue;
                    Renderer r = t.GetComponent<Renderer>();
                    if (r == null) continue;
                    Bounds b = r.bounds;
                    bool alongX = b.size.x >= b.size.z;
                    Vector3 dir = alongX ? Vector3.right : Vector3.forward;
                    float length = alongX ? b.size.x : b.size.z;
                    float topY = b.max.y + 0.02f;
                    float usable = length - 2f;
                    int count = Mathf.Max(2, Mathf.FloorToInt(usable / 4.5f));
                    float baseYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    for (int i = 0; i < count; i++)
                    {
                        float f = count == 1 ? 0.5f : (i + 0.5f) / count;
                        Vector3 p = new Vector3(b.center.x, topY, b.center.z) + dir * ((f - 0.5f) * usable);
                        if (HorizontalDistanceSq(p, center) > radiusSq) continue;
                        float yaw = baseYaw + (rng.NextDouble() < 0.5 ? 0f : 180f);
                        list.Add(new Perch { position = p, yaw = yaw, kind = PerchKind.Rail });
                    }
                }
            }

            // Ограда (перила) вдоль серпантина — стартового спуска.
            Transform fence = structures.transform.Find("Serpentine_Fence");
            if (fence != null)
            {
                foreach (Transform segment in fence)
                {
                    if (segment == null) continue;
                    Renderer lod0 = null;
                    foreach (Renderer r in segment.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        string lower = r.gameObject.name.ToLowerInvariant();
                        if (lower.Contains("lod1") || lower.Contains("lod2")) continue;
                        lod0 = r;
                        break;
                    }
                    if (lod0 == null) lod0 = segment.GetComponentInChildren<Renderer>(true);
                    if (lod0 == null) continue;
                    Bounds b = lod0.bounds;
                    Vector3 p = new Vector3(b.center.x, b.max.y - 0.03f, b.center.z);
                    if (HorizontalDistanceSq(p, center) > radiusSq) continue;
                    float yaw = segment.eulerAngles.y + (rng.NextDouble() < 0.5 ? 0f : 180f);
                    list.Add(new Perch { position = p, yaw = yaw, kind = PerchKind.Rail });
                }
            }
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
