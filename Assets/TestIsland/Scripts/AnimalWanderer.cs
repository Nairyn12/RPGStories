using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    /// <summary>
    /// Простое блуждание животного по ограниченной территории:
    /// NavMeshAgent ходит по случайным точкам внутри радиуса вокруг roamCenter,
    /// а Animator через параметр Speed плавно переключает Idle / Walk / Run.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Animator))]
    [DisallowMultipleComponent]
    public sealed class AnimalWanderer : MonoBehaviour
    {
        private enum Mode
        {
            Idle,
            Moving
        }

        [Header("Territory")]
        [SerializeField] private Vector3 roamCenter;
        [SerializeField, Min(2f)] private float roamRadius = 12f;
        [SerializeField, Min(0.2f)] private float innerRadius = 1.5f;
        [SerializeField, Range(0, 31)] private int navAreaIndex = 5;
        [SerializeField] private float targetSampleRadius = 6f;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 1f;
        [SerializeField, Min(0.1f)] private float runSpeed = 3f;
        [SerializeField, Range(0f, 1f)] private float runChance = 0.25f;

        [Header("Behaviour")]
        [SerializeField] private Vector2 idleDuration = new Vector2(2.5f, 6.5f);
        [SerializeField] private Vector2 retryIdleDuration = new Vector2(0.4f, 1f);
        [SerializeField, Min(0.1f)] private float speedBlendRate = 5f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        private NavMeshAgent _agent;
        private Animator _animator;
        private NavMeshPath _path;
        private Mode _mode = Mode.Idle;
        private float _idleTimer;
        private float _animSpeed;
        private float _stuckTimer;
        private Vector3 _lastPosition;
        private bool _run;
        private bool _ready;
        private int _areaMask;

        public bool IsMoving => _ready && _mode == Mode.Moving;
        public bool IsRunning => IsMoving && _run;
        public Vector3 RoamCenter => roamCenter;
        public float RoamRadius => roamRadius;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _animator = GetComponent<Animator>();
            _agent.enabled = false;
            _areaMask = 1 << Mathf.Clamp(navAreaIndex, 0, 31);
            _agent.areaMask = _areaMask;
            _agent.speed = walkSpeed;
            _animator.applyRootMotion = false;
            _animator.SetFloat(SpeedHash, 0f);
        }

        private void Start()
        {
            _path = new NavMeshPath();
            Vector3 spawn = transform.position;
            float sampleDistance = Mathf.Max(12f, roamRadius);
            if (!NavMesh.SamplePosition(spawn, out NavMeshHit hit, sampleDistance, _areaMask))
            {
                Vector3 center = new Vector3(roamCenter.x, spawn.y, roamCenter.z);
                if (!NavMesh.SamplePosition(center, out hit, Mathf.Max(20f, roamRadius * 2f), _areaMask))
                {
                    Debug.LogWarning($"[AnimalWanderer] {name}: нет NavMesh в зоне {navAreaIndex} вокруг {spawn}.", this);
                    return;
                }
            }

            transform.position = hit.position;
            _agent.enabled = true;
            if (!_agent.Warp(hit.position) || !_agent.isOnNavMesh)
            {
                Debug.LogWarning($"[AnimalWanderer] {name}: не удалось встать на NavMesh (зона {navAreaIndex}).", this);
                _agent.enabled = false;
                return;
            }

            _ready = true;
            _animSpeed = 0f;
            _animator.SetFloat(SpeedHash, 0f);
            BeginIdle(false, 0.15f);
        }

        private void Update()
        {
            if (!_ready || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            float dt = Time.deltaTime;
            if (_mode == Mode.Idle)
            {
                UpdateAnimSpeed(0f, dt);
                _idleTimer -= dt;
                if (_idleTimer <= 0f)
                    TryStartMoving();
                return;
            }

            UpdateAnimSpeed(_run ? 1f : 0.5f, dt);

            if (_agent.pathPending)
                return;

            if (_agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                BeginIdle(true, 0f);
                return;
            }

            if (!_agent.isStopped && _agent.remainingDistance <= _agent.stoppingDistance + 0.12f)
            {
                BeginIdle(false, 0f);
                return;
            }

            Vector3 position = transform.position;
            if ((position - _lastPosition).sqrMagnitude < 0.0004f)
            {
                _stuckTimer += dt;
                if (_stuckTimer >= 2f)
                    BeginIdle(true, 0f);
            }
            else
            {
                _lastPosition = position;
                _stuckTimer = 0f;
            }
        }

        private void BeginIdle(bool retry, float extraDelay)
        {
            _mode = Mode.Idle;
            _run = false;
            _stuckTimer = 0f;
            Vector2 range = retry ? retryIdleDuration : idleDuration;
            float min = Mathf.Max(0f, Mathf.Min(range.x, range.y));
            float max = Mathf.Max(min, Mathf.Max(range.x, range.y));
            _idleTimer = Random.Range(min, max) + Mathf.Max(0f, extraDelay);

            if (_agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }
        }

        private void TryStartMoving()
        {
            if (!TryPickTarget(out Vector3 target))
            {
                BeginIdle(true, 0f);
                return;
            }

            _run = runSpeed > walkSpeed + 0.01f && Random.value < runChance;
            _agent.speed = _run ? runSpeed : walkSpeed;
            _agent.isStopped = false;
            if (!_agent.SetDestination(target))
            {
                BeginIdle(true, 0f);
                return;
            }

            _mode = Mode.Moving;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
        }

        private bool TryPickTarget(out Vector3 result)
        {
            float minRadius = Mathf.Clamp(innerRadius, 0.2f, roamRadius);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float radius = Mathf.Lerp(minRadius, roamRadius, Mathf.Sqrt(Random.value));
                Vector3 candidate = roamCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                candidate.y = roamCenter.y;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, targetSampleRadius, _areaMask))
                    continue;

                Vector3 delta = hit.position - roamCenter;
                delta.y = 0f;
                if (delta.sqrMagnitude > (roamRadius + 0.05f) * (roamRadius + 0.05f))
                    continue;

                if (!NavMesh.CalculatePath(transform.position, hit.position, _areaMask, _path) ||
                    _path.status != NavMeshPathStatus.PathComplete)
                    continue;

                Vector3[] corners = _path.corners;
                float length = 0f;
                for (int i = 1; i < corners.Length; i++)
                    length += Vector3.Distance(corners[i - 1], corners[i]);
                if (length < 0.8f)
                    continue;

                result = hit.position;
                return true;
            }

            result = default;
            return false;
        }

        private void UpdateAnimSpeed(float target, float dt)
        {
            if (Mathf.Approximately(_animSpeed, target))
                return;

            float next = Mathf.MoveTowards(_animSpeed, target, speedBlendRate * dt);
            if (Mathf.Approximately(next, _animSpeed))
                return;

            _animSpeed = next;
            _animator.SetFloat(SpeedHash, _animSpeed);
        }

        private void OnValidate()
        {
            roamRadius = Mathf.Max(2f, roamRadius);
            innerRadius = Mathf.Clamp(innerRadius, 0.2f, roamRadius);
            navAreaIndex = Mathf.Clamp(navAreaIndex, 0, 31);
            targetSampleRadius = Mathf.Max(0.5f, targetSampleRadius);
            walkSpeed = Mathf.Max(0.1f, walkSpeed);
            runSpeed = Mathf.Max(walkSpeed, runSpeed);
            idleDuration = new Vector2(Mathf.Max(0f, idleDuration.x), Mathf.Max(0f, idleDuration.y));
            retryIdleDuration = new Vector2(Mathf.Max(0.1f, retryIdleDuration.x), Mathf.Max(0.1f, retryIdleDuration.y));
            speedBlendRate = Mathf.Max(0.1f, speedBlendRate);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.85f, 0.35f, 0.8f);
            Gizmos.DrawWireSphere(roamCenter, roamRadius);
            Gizmos.color = new Color(0.2f, 0.85f, 0.35f, 0.25f);
            Gizmos.DrawSphere(roamCenter, 0.35f);
        }
    }
}
