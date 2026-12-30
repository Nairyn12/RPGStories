using UnityEngine;
using UnityEngine.AI;

namespace Game.RPG
{
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(EnemyHealth))]
    public class EnemyAI : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private EnemyDataSO data;

        private enum State { Idle, Chasing, Attacking, Dead }
        private State _currentState = State.Idle;

        private NavMeshAgent _agent;
        private EnemyHealth _health;
        private Transform _playerTransform;
        private PlayerHealth _playerHealth;
        private CombatState _playerCombatState;

        private float _lastAttackTime;
        private Vector3 _startPosition;
        private float _wanderRadius = 5f; // Радиус патрулирования
        private bool _initialized;
        private bool _groundOffsetCached;
        private float _groundYOffset;

        [SerializeField] private GameObject healthBarPrefab;

        public bool IsInCombat => _health != null && !_health.IsDead &&
                                  (_currentState == State.Chasing || _currentState == State.Attacking);

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<EnemyHealth>();
        }

        private void Start()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (_agent == null) _agent = GetComponent<NavMeshAgent>();
            if (_health == null) _health = GetComponent<EnemyHealth>();
            _startPosition = transform.position;

            if (data != null && _agent != null)
            {
                _agent.speed = data.MovementSpeed;
                _agent.stoppingDistance = Mathf.Max(0.1f, data.AttackRange - 0.5f);
            }

            // 1. Поиск игрока (PlayerStats живёт на Manager, позиция — на PlayerController)
            var playerController = FindFirstObjectByType<PlayerController>();
            if (playerController != null) _playerTransform = playerController.transform;
            _playerHealth = FindFirstObjectByType<PlayerHealth>();
            _playerCombatState = FindFirstObjectByType<CombatState>();

            // 2. Спавн полоски здоровья в отдельном слое под остальным UI,
            // чтобы она не рисовалась поверх окон и HUD.
            if (healthBarPrefab != null && _health != null)
            {
                Canvas canvas = FindFirstObjectByType<Canvas>();
                Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
                if (rootCanvas != null)
                {
                    Transform barsRoot = rootCanvas.transform.Find("EnemyHealthBars");
                    if (barsRoot == null)
                    {
                        var rootGo = new GameObject("EnemyHealthBars", typeof(RectTransform));
                        rootGo.layer = 5;
                        barsRoot = rootGo.transform;
                        barsRoot.SetParent(rootCanvas.transform, false);
                        barsRoot.SetAsFirstSibling();
                    }

                    GameObject barObj = Instantiate(healthBarPrefab, barsRoot);
                    if (barObj.TryGetComponent(out EnemyHealthBar bar))
                    {
                        bar.Initialize(_health, transform, this);
                    }
                }
            }
        }

        /// <summary>
        /// Принудительно переводит врага в агрессивное состояние без проверки радиуса/угла обзора.
        /// </summary>
        public void ActivateAggro()
        {
            EnsureInitialized();
            if (_health != null && _health.IsDead) return;

            if (_playerTransform == null)
            {
                var playerController = FindFirstObjectByType<PlayerController>();
                if (playerController != null) _playerTransform = playerController.transform;
            }
            if (_playerCombatState == null) _playerCombatState = FindFirstObjectByType<CombatState>();

            _currentState = State.Chasing;
            if (_playerCombatState != null) _playerCombatState.EnterCombat();
        }

        private bool EnsureAgentReady()
        {
            if (_agent == null) return false;
            if (_agent.enabled && _agent.isOnNavMesh) return true;
            if (_agent.enabled) return false;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.5f, _agent.areaMask))
            {
                _agent.enabled = true;
                if (!_agent.Warp(hit.position))
                    transform.position = hit.position;
                return _agent.isOnNavMesh;
            }
            return false;
        }

        private Vector3 ResolveDirectMovePosition(Vector3 next)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null) return next;

            if (!_groundOffsetCached)
            {
                float sample = terrain.SampleHeight(transform.position) + terrain.transform.position.y;
                _groundYOffset = transform.position.y - sample;
                _groundOffsetCached = true;
            }

            next.y = terrain.SampleHeight(next) + terrain.transform.position.y + _groundYOffset;
            return next;
        }

        private void MoveTowardsPlayerDirectly(float distanceToPlayer)
        {
            if (_playerTransform == null || data == null) return;

            Vector3 toPlayer = _playerTransform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude <= 0.0001f) return;

            Vector3 dir = toPlayer.normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 8f);

            float stopDistance = Mathf.Max(0.5f, data.AttackRange - 0.35f);
            if (distanceToPlayer <= stopDistance) return;

            float mudFactor = MudFootprintSystem.GetSpeedMultiplier(transform.position)
                              * WorldMovementModifier.GetWaterSpeedMultiplier(transform.position);
            float step = Mathf.Min(data.MovementSpeed * mudFactor * Time.deltaTime, distanceToPlayer - stopDistance);
            transform.position = ResolveDirectMovePosition(transform.position + dir * step);
        }

        private void Update()
        {
            if (!_initialized) EnsureInitialized();
            if (_currentState == State.Dead || _health == null || _health.IsDead) return;
            if (_playerTransform == null) return;
            if (data == null) return;
            bool agentReady = EnsureAgentReady();
            float mudFactor = MudFootprintSystem.GetSpeedMultiplier(transform.position)
                              * WorldMovementModifier.GetWaterSpeedMultiplier(transform.position);
            if (agentReady)
                _agent.speed = Mathf.Max(0.1f, data.MovementSpeed * mudFactor);

            float distanceToPlayer = Vector3.Distance(transform.position, _playerTransform.position);

            switch (_currentState)
            {
                case State.Idle:
                    // Если игрок в радиусе обнаружения, начинаем погоню
                    if (distanceToPlayer <= data.DetectionRadius && CanSeePlayer())
                    {
                        _currentState = State.Chasing;
                        if (_playerCombatState != null) _playerCombatState.EnterCombat();
                        Debug.Log($"[ИИ] {gameObject.name} заметил игрока!");
                    }
                    break;

                case State.Chasing:
                    // Если игрок убежал слишком далеко, возвращаемся в Idle
                    if (distanceToPlayer > data.DetectionRadius * 1.5f)
                    {
                        _currentState = State.Idle;
                        if (agentReady) _agent.SetDestination(_startPosition);
                        break;
                    }

                    // Бежим к игроку
                    if (agentReady) _agent.SetDestination(_playerTransform.position);
                    else MoveTowardsPlayerDirectly(distanceToPlayer);

                    // Если подошли на дистанцию удара — атакуем
                    if (distanceToPlayer <= data.AttackRange)
                    {
                        _currentState = State.Attacking;
                    }

                    if (_playerCombatState != null) _playerCombatState.RefreshCombat();
                    break;

                case State.Attacking:
                    // Стоим на месте и смотрим на игрока
                    if (agentReady) _agent.SetDestination(transform.position);
                    Vector3 lookPos = _playerTransform.position - transform.position;
                    lookPos.y = 0;
                    if (lookPos.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookPos.normalized), Time.deltaTime * 5f);

                    // Если игрок отошел, снова бежим за ним
                    if (distanceToPlayer > data.AttackRange)
                    {
                        _currentState = State.Chasing;
                        break;
                    }

                    // Бьем с кулдауном
                    if (Time.time >= _lastAttackTime + data.AttackCooldown)
                    {
                        PerformAttack();
                        _lastAttackTime = Time.time;
                    }

                    if (_playerCombatState != null) _playerCombatState.RefreshCombat();
                    break;
            }
        }

        private bool CanSeePlayer()
        {
            Vector3 dirToPlayer = (_playerTransform.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, dirToPlayer);

            // Если игрок в пределах угла обзора (например, 120 градусов, значит +/- 60 от центра)
            if (angle < data.FieldOfView / 2f)
            {
                // В будущем можно добавить Raycast, чтобы враг не видел сквозь стены
                return true;
            }
            return false;
        }

        private void PerformAttack()
        {
            Debug.Log($"[ИИ] {gameObject.name} наносит удар!");

            // Убрали проверку дистанции, так как State.Attacking уже проверяет её
            if (_playerHealth != null)
            {
                _playerHealth.TakeDamage(data.Damage);
            }
        }
    }
}
