using System.Collections.Generic;
using Game.RPG;
using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    public enum AnimalSpecies
    {
        Dog,
        Chicken,
        Deer,
        Cat,
        Wolf,
        Bear,
        Boar,
        Goat,
        Rabbit
    }

    /// <summary>
    /// AI животного: ограниченное блуждание по NavMesh-зоне, побег, ответная атака,
    /// охота (волчья стая), медвежья агрессия с успокоением, игра собаки с кошкой.
    /// Все действия проигрываются через состояния AnimatorController.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [DisallowMultipleComponent]
    public sealed class AnimalWanderer : MonoBehaviour
    {
        private const float HitFlashDuration = 0.14f;
        private const float HitRecoilDuration = 0.28f;
        private const float HitStunDuration = 0.35f;
        private const float AttackInterruptCooldown = 0.9f;

        private enum Mode
        {
            Idle,
            Wandering,
            Fleeing,
            Chasing,
            Attacking,
            PlayChasing,
            Dead,
            Dormant
        }

        [Header("Species")]
        [SerializeField] private AnimalSpecies species = AnimalSpecies.Deer;
        [SerializeField] private string displayName = "Animal";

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

        [Header("Combat")]
        [SerializeField, Min(0f)] private float attackDamage = 0f;
        [SerializeField, Min(0.5f)] private float attackRange = 1.5f;
        [SerializeField, Min(0.2f)] private float attackCooldown = 1.2f;
        [SerializeField, Min(0.05f)] private float attackWindup = 0.4f;
        [SerializeField, Min(0.1f)] private float attackRecover = 0.8f;
        [SerializeField, Min(1f)] private float senseRange = 10f;
        [SerializeField, Min(0f)] private float corpseLift = 0.15f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

        private NavMeshAgent _agent;
        private Animator _animator;
        private AnimalHealth _health;
        private Transform _visual;
        private Vector3 _baseVisualLocalPos;
        private Quaternion _baseVisualLocalRot;
        private NavMeshPath _path;
        private int _areaMask;
        private bool _ready;
        private bool _simActive;
        private bool _dead;
        private bool _registered;

        private Mode _mode = Mode.Dormant;
        private float _idleTimer;
        private float _animSpeed;
        private float _senseTimer;
        private float _stuckTimer;
        private float _attackTimer;
        private float _chaseRepathTimer;
        private float _nextAttackTime;
        private float _aggroUntil;
        private float _aggroCooldownUntil;
        private float _playChaseCooldown;
        private float _playChaseTimer;
        private float _fleeTimer;
        private Vector3 _lastPosition;
        private Vector3 _moveTarget;
        private Vector3 _fleeFrom;
        private bool _run;
        private bool _targetIsPlayer;
        private bool _targetIsNpc;
        private Transform _npcTarget;
        private bool _isPlayChasing;
        private bool _playFlee;
        private bool _avoidingBear;
        private bool _returnHome;
        private float _currentMoveSpeed;
        private bool _overlayActive;
        private int _overlayHash;
        private float _overlayUntil;
        private int _attackCycleIndex;
        private int _hitCycleIndex;
        private int _pathFailCount;
        private bool _hitApplied;
        private AnimalWanderer _animalTarget;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _hitFlashBlock;
        private bool _hitFlashApplied;
        private float _hitFlashUntil;
        private bool _hitRecoilActive;
        private float _hitRecoilStart;
        private Vector3 _hitRecoilDirLocal = Vector3.back;
        private float _hitStunUntil;

        // Волчья стая: персональный приказ (цель, роль, сектор загона/кружения).
        private bool _followsWolfOrder;
        private WolfRole _wolfRole = WolfRole.None;
        private int _wolfSlotIndex;
        private int _wolfSlotCount = 1;
        private float _wolfSlotAngle;
        private float _wolfRingRadius;
        private float _boarCalmUntil;

        public AnimalSpecies Species => species;
        public string DisplayName => displayName;
        public int AreaMask => _areaMask;
        public int NavAreaIndex => navAreaIndex;
        public float WalkSpeed => walkSpeed;
        public float RunSpeed => runSpeed;
        public Vector3 Velocity => _agent != null ? _agent.velocity : Vector3.zero;
        public bool IsSimulationActive => _ready && _simActive && !_dead && enabled;
        public bool IsDead => _dead;
        public bool IsPlayChasing => _mode == Mode.PlayChasing && _isPlayChasing;
        public bool IsHostile => _mode == Mode.Chasing || _mode == Mode.Attacking;
        public bool IsMoving => _mode == Mode.Wandering || _mode == Mode.Fleeing || _mode == Mode.Chasing || _mode == Mode.PlayChasing;
        public bool IsFleeing => _mode == Mode.Fleeing;
        public Vector3 RoamCenter => roamCenter;
        public float RoamRadius => roamRadius;
        public AnimalHealth Health => _health;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _health = GetComponent<AnimalHealth>();
            _animator = GetComponentInChildren<Animator>(true);
            if (_animator != null)
            {
                _visual = _animator.transform;
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            if (_visual != null)
            {
                _baseVisualLocalPos = _visual.localPosition;
                _baseVisualLocalRot = _visual.localRotation;
            }
            _renderers = GetComponentsInChildren<Renderer>(true);

            _areaMask = 1 << Mathf.Clamp(navAreaIndex, 0, 31);
            if (_agent != null)
            {
                _agent.enabled = false;
                _agent.areaMask = _areaMask;
                _agent.speed = walkSpeed;
                _agent.autoBraking = true;
                _agent.autoRepath = true;
                _agent.updateRotation = true;
                _agent.updateUpAxis = false;
            }
        }

        private void Start()
        {
            _path = new NavMeshPath();
            _areaMask = 1 << Mathf.Clamp(navAreaIndex, 0, 31);
            if (_agent != null) _agent.areaMask = _areaMask;
            if (_animator != null)
            {
                _animator.speed = 1f;
                _animator.SetFloat(SpeedHash, 0f);
            }

            _ready = true;
            var world = AnimalWorld.EnsureInstance();
            AnimalWorld.Register(this);
            _registered = true;

            if (world != null && world.PlayerTransform != null && !world.IsWithinSimulationRadius(transform.position))
            {
                _simActive = false;
                _mode = Mode.Dormant;
                return;
            }

            if (!EnsureAgentOnNavMesh())
            {
                _simActive = false;
                _mode = Mode.Dormant;
                return;
            }

            _simActive = true;
            _mode = Mode.Idle;
            _playChaseCooldown = Time.time + Random.Range(3f, 9f);
            if (_animator != null)
            {
                _animator.speed = 1f;
                _animator.Play(LocomotionHash, 0, 0f);
                _animator.SetFloat(SpeedHash, 0f);
            }
            BeginIdle(false, Random.Range(0f, 1.2f));
        }

        private void OnDestroy()
        {
            if (_registered)
            {
                AnimalWorld.Unregister(this);
                _registered = false;
            }
        }

        private bool EnsureAgentOnNavMesh()
        {
            if (_agent == null) return false;
            if (_agent.enabled)
            {
                if (_agent.isOnNavMesh) return true;
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 6f, _areaMask))
                    return _agent.Warp(hit.position);
                return false;
            }

            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit sample, Mathf.Max(12f, roamRadius), _areaMask))
                return false;

            transform.position = sample.position;
            _agent.enabled = true;
            if (!_agent.Warp(sample.position) || !_agent.isOnNavMesh)
            {
                _agent.enabled = false;
                return false;
            }
            _agent.isStopped = true;
            _agent.ResetPath();
            return true;
        }

        public void SetSimulationActive(bool active)
        {
            if (!_ready) return;
            if (_dead)
            {
                _simActive = false;
                return;
            }
            if (active == _simActive) return;

            if (active)
            {
                if (!EnsureAgentOnNavMesh()) return;
                _simActive = true;
                _mode = Mode.Idle;
                _animSpeed = 0f;
                _overlayActive = false;
                _isPlayChasing = false;
                _avoidingBear = false;
                _returnHome = false;
                ResetWolfOrderState();
                ClearTarget();
                if (_animator != null)
                {
                    _animator.speed = 1f;
                    _animator.SetFloat(SpeedHash, 0f);
                    _animator.CrossFadeInFixedTime(LocomotionHash, 0.08f, 0, 0f);
                }
                BeginIdle(false, Random.Range(0.1f, 0.5f));
            }
            else
            {
                _simActive = false;
                _mode = Mode.Dormant;
                _isPlayChasing = false;
                ResetWolfOrderState();
                ClearTarget();
                if (_agent != null && _agent.enabled)
                {
                    if (_agent.isOnNavMesh)
                    {
                        _agent.isStopped = true;
                        _agent.ResetPath();
                    }
                    _agent.enabled = false;
                }
                if (_animator != null) _animator.speed = 0f;
            }
        }

        public void HandleDamage(float amount, GameObject source)
        {
            if (_dead || !_ready || !_simActive) return;
            Vector3 sourcePos = source != null ? source.transform.position : transform.position;
            bool wasAttacking = _mode == Mode.Attacking;
            bool interrupted = TryInterruptAttackBeforeStrike();
            TriggerHitFeedback(sourcePos);

            switch (species)
            {
                case AnimalSpecies.Dog:
                    if (TryResolveTarget(source, out AnimalWanderer dogTarget, out bool dogIsPlayer))
                    {
                        _isPlayChasing = false;
                        StartChase(dogTarget, dogIsPlayer, 7f);
                    }
                    break;

                case AnimalSpecies.Chicken:
                case AnimalSpecies.Cat:
                case AnimalSpecies.Deer:
                case AnimalSpecies.Rabbit:
                case AnimalSpecies.Goat:
                    BeginFleeFrom(sourcePos, 4.5f, false);
                    break;

                case AnimalSpecies.Boar:
                    if (TryResolveTarget(source, out AnimalWanderer boarTarget, out bool boarPlayer))
                        StartChase(boarTarget, boarPlayer, 8f);
                    break;

                case AnimalSpecies.Bear:
                    if (TryResolveTarget(source, out AnimalWanderer bearTarget, out bool bearPlayer))
                        StartChase(bearTarget, bearPlayer, 9f);
                    break;

                case AnimalSpecies.Wolf:
                    if (source != null)
                    {
                        var sourceAnimal = source.GetComponentInParent<AnimalWanderer>();
                        if (sourceAnimal != null && sourceAnimal.Species == AnimalSpecies.Bear)
                        {
                            AnimalWorld.NotifyBearAttackedWolf(sourceAnimal);
                            if (TryResolveTarget(source, out AnimalWanderer wolfBear, out bool wolfBearIsPlayer))
                                StartChase(wolfBear, wolfBearIsPlayer, 10f);
                        }
                        else
                        {
                            AnimalWorld.ProvokeWolfPack(source);
                            if (TryResolveTarget(source, out AnimalWanderer wolfTarget, out bool wolfIsPlayer))
                                StartChase(wolfTarget, wolfIsPlayer, 11f);
                        }
                    }
                    break;
            }

            if (!wasAttacking || interrupted)
                _hitStunUntil = Mathf.Max(_hitStunUntil, Time.time + HitStunDuration);

            PlayHitReaction(sourcePos);
        }

        private bool TryInterruptAttackBeforeStrike()
        {
            if (_mode != Mode.Attacking || _hitApplied) return false;

            // Наш удар пришёл раньше чужого: сбиваем замах и не даём ему нанести урон.
            _mode = Mode.Chasing;
            _attackTimer = 0f;
            _hitApplied = true;
            _nextAttackTime = Mathf.Max(_nextAttackTime, Time.time + AttackInterruptCooldown);
            return true;
        }

        private void TriggerHitFeedback(Vector3 sourcePos)
        {
            _hitFlashUntil = Time.time + HitFlashDuration;

            Vector3 dirLocal = transform.InverseTransformDirection(transform.position - sourcePos);
            dirLocal.y = 0f;
            if (dirLocal.sqrMagnitude < 0.0001f) dirLocal = Vector3.back;
            _hitRecoilDirLocal = dirLocal.normalized;
            _hitRecoilStart = Time.time;
            _hitRecoilActive = true;
        }

        private void UpdateHitFeedback()
        {
            bool shouldFlash = Time.time < _hitFlashUntil;
            if (shouldFlash && !_hitFlashApplied)
            {
                if (_renderers == null) _renderers = GetComponentsInChildren<Renderer>(true);
                if (_hitFlashBlock == null) _hitFlashBlock = new MaterialPropertyBlock();
                _hitFlashBlock.Clear();
                _hitFlashBlock.SetColor("_BaseColor", new Color(1f, 0.68f, 0.55f, 1f));
                _hitFlashBlock.SetColor("_Color", new Color(1f, 0.68f, 0.55f, 1f));
                for (int i = 0; i < _renderers.Length; i++)
                    if (_renderers[i] != null) _renderers[i].SetPropertyBlock(_hitFlashBlock);
                _hitFlashApplied = true;
            }
            else if (!shouldFlash && _hitFlashApplied)
            {
                ClearHitFlash();
            }
        }

        private void ClearHitFlash()
        {
            if (!_hitFlashApplied) return;
            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                    if (_renderers[i] != null) _renderers[i].SetPropertyBlock(null);
            }
            _hitFlashApplied = false;
        }

        private void LateUpdate()
        {
            if (_visual == null || _visual == transform || _dead) return;
            if (!_hitRecoilActive) return;

            float t = (Time.time - _hitRecoilStart) / HitRecoilDuration;
            if (t >= 1f)
            {
                _hitRecoilActive = false;
                _visual.localPosition = _baseVisualLocalPos;
                _visual.localRotation = _baseVisualLocalRot;
                return;
            }

            float clamped = Mathf.Clamp01(t);
            float envelope = Mathf.Sin(clamped * Mathf.PI) * (1f - 0.25f * clamped);
            _visual.localPosition = _baseVisualLocalPos
                + _hitRecoilDirLocal * (0.18f * envelope)
                + Vector3.up * (0.06f * envelope);

            Vector3 axis = Vector3.Cross(Vector3.up, _hitRecoilDirLocal);
            _visual.localRotation = axis.sqrMagnitude > 0.0001f
                ? _baseVisualLocalRot * Quaternion.AngleAxis(14f * envelope, axis.normalized)
                : _baseVisualLocalRot;
        }

        public void HandleDeath(GameObject source)
        {
            if (_dead) return;
            _dead = true;
            _simActive = false;
            _hitRecoilActive = false;
            _hitStunUntil = 0f;
            if (_visual != null && _visual != transform)
            {
                _visual.localPosition = _baseVisualLocalPos;
                _visual.localRotation = _baseVisualLocalRot;
            }
            ClearHitFlash();
            _isPlayChasing = false;
            _avoidingBear = false;
            _overlayActive = false;
            ResetWolfOrderState();
            ClearTarget();
            _mode = Mode.Dead;

            if (_agent != null && _agent.enabled)
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                    _agent.ResetPath();
                }
                _agent.enabled = false;
            }

            if (_animator != null)
            {
                string deathState = GetDeathStateName();
                if (!string.IsNullOrEmpty(deathState))
                {
                    _animator.speed = 1f;
                    _animator.CrossFadeInFixedTime(Animator.StringToHash(deathState), 0.12f, 0, 0f);
                    return;
                }
                _animator.speed = 0f;
            }
            TipOverVisual();
        }

        private void TipOverVisual()
        {
            if (_visual == null) return;
            if (_visual == transform)
            {
                transform.position += Vector3.up * corpseLift;
                transform.rotation = transform.rotation * Quaternion.Euler(0f, 0f, 88f);
                return;
            }
            _visual.localPosition = _baseVisualLocalPos + Vector3.up * corpseLift;
            _visual.localRotation = _baseVisualLocalRot * Quaternion.Euler(0f, 0f, 88f);
        }

        private string GetDeathStateName()
        {
            switch (species)
            {
                case AnimalSpecies.Wolf: return "Dead";
                case AnimalSpecies.Bear: return "Death";
                case AnimalSpecies.Boar: return "Dying";
                case AnimalSpecies.Goat: return "Dying";
                case AnimalSpecies.Rabbit: return "Dead";
                default: return null;
            }
        }

        private void PlayHitReaction(Vector3 sourcePos)
        {
            string state = ResolveHitState(sourcePos);
            if (!string.IsNullOrEmpty(state))
                PlayOverlay(state, 0.45f, 0.05f);
        }

        private string ResolveHitState(Vector3 sourcePos)
        {
            switch (species)
            {
                case AnimalSpecies.Wolf:
                    _hitCycleIndex++;
                    return (_hitCycleIndex & 1) == 0 ? "Hit2" : "Hit1";
                case AnimalSpecies.Bear: return "GetHit";
                case AnimalSpecies.Boar: return "Hit";
                case AnimalSpecies.Goat:
                    Vector3 local = transform.InverseTransformDirection(sourcePos - transform.position);
                    if (Mathf.Abs(local.z) >= Mathf.Abs(local.x))
                        return local.z >= 0f ? "Get_hit_Front" : "Get_hit_Back";
                    return local.x >= 0f ? "Get_hit_Right" : "Get_hit_Left";
                default: return null;
            }
        }

        private void Update()
        {
            if (!_ready || _dead || !_simActive || _agent == null || !_agent.enabled || !_agent.isOnNavMesh)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateHitFeedback();

            if (_currentMoveSpeed > 0f)
                _agent.speed = Mathf.Max(0.1f, _currentMoveSpeed * TestIslandWaterInteraction.GetSpeedMultiplier(transform.position));

            if (_overlayActive && Time.time >= _overlayUntil && _mode != Mode.Attacking)
            {
                _overlayActive = false;
                if (_animator != null)
                    _animator.CrossFadeInFixedTime(LocomotionHash, 0.15f, 0, 0f);
            }

            _senseTimer -= dt;
            if (_senseTimer <= 0f)
            {
                _senseTimer = 0.24f + Random.value * 0.08f;
                Sense();
            }

            if (Time.time < _hitStunUntil)
            {
                if (_agent.isOnNavMesh) _agent.isStopped = true;
            }
            else
            {
                switch (_mode)
                {
                    case Mode.Idle: UpdateIdle(dt); break;
                    case Mode.Wandering: UpdateWandering(dt); break;
                    case Mode.Fleeing: UpdateFleeing(dt); break;
                    case Mode.Chasing: UpdateChasing(dt); break;
                    case Mode.Attacking: UpdateAttacking(dt); break;
                    case Mode.PlayChasing: UpdatePlayChasing(dt); break;
                }
            }

            float animTarget = 0f;
            if (_mode == Mode.Wandering)
            {
                animTarget = _run ? 1f : 0.5f;
            }
            else if (_mode == Mode.Fleeing || _mode == Mode.PlayChasing)
            {
                animTarget = 1f;
            }
            else if (_mode == Mode.Chasing)
            {
                animTarget = _agent.velocity.sqrMagnitude > 0.05f ? 1f : 0f;
            }
            else if (_mode == Mode.Attacking)
            {
                animTarget = species == AnimalSpecies.Dog ? 1f : 0f;
            }
            UpdateAnimSpeed(animTarget, dt);
        }

        private void Sense()
        {
            if (_dead || !_simActive || _mode == Mode.Attacking || _mode == Mode.Dead || _mode == Mode.Dormant)
                return;

            switch (species)
            {
                case AnimalSpecies.Wolf: SenseWolf(); break;
                case AnimalSpecies.Bear: SenseBear(); break;
                case AnimalSpecies.Boar: SenseBoar(); break;
                case AnimalSpecies.Dog: SenseDog(); break;
                case AnimalSpecies.Cat: SenseCat(); break;
                case AnimalSpecies.Chicken: SenseChicken(); break;
                case AnimalSpecies.Deer: SensePrey(senseRange, 8f); break;
                case AnimalSpecies.Rabbit: SensePrey(senseRange, 6.5f); break;
                case AnimalSpecies.Goat: SensePrey(senseRange, 7.5f); break;
            }
        }

        private void SensePrey(float predatorRange, float playerRange)
        {
            if (_mode == Mode.Chasing || _mode == Mode.PlayChasing) return;
            var world = AnimalWorld.Instance;
            if (world == null) return;

            Vector3 position = transform.position;
            bool hasThreat = false;
            Vector3 threatPos = position;
            float bestDist = float.MaxValue;

            System.Action<Vector3, float> consider = (candidate, range) =>
            {
                float d = FlatDistance(position, candidate);
                if (d <= range && d < bestDist)
                {
                    bestDist = d;
                    threatPos = candidate;
                    hasThreat = true;
                }
            };

            AnimalWanderer wolf = world.FindNearest(AnimalSpecies.Wolf, position, predatorRange, _areaMask, this);
            if (wolf != null) consider(wolf.transform.position, predatorRange);
            AnimalWanderer bear = world.FindNearest(AnimalSpecies.Bear, position, predatorRange, _areaMask, this);
            if (bear != null) consider(bear.transform.position, predatorRange);
            float boarRange = predatorRange * 0.75f;
            AnimalWanderer boar = world.FindNearest(AnimalSpecies.Boar, position, boarRange, _areaMask, this);
            if (boar != null) consider(boar.transform.position, boarRange);

            if (world.TryFindNearestNpc(position, 5.5f, out NpcState npc) && npc != null)
                consider(npc.Transform.position, 5.5f);

            if (world.PlayerAlive && world.PlayerTransform != null)
                consider(world.PlayerTransform.position, playerRange);

            if (!hasThreat) return;

            if (_mode == Mode.Fleeing)
            {
                _fleeFrom = threatPos;
                _fleeTimer = Mathf.Max(_fleeTimer, 1.25f);
            }
            else
            {
                float duration = species == AnimalSpecies.Deer ? 3.6f : (species == AnimalSpecies.Rabbit ? 3.2f : 2.8f);
                BeginFleeFrom(threatPos, duration, false);
            }
        }

        private void SenseWolf()
        {
            var world = AnimalWorld.Instance;
            if (world == null) return;

            bool hasOrder = world.TryGetWolfOrder(this, out WolfOrder order);
            bool orderIsBear = hasOrder && !order.isPlayer && order.animalTarget != null &&
                               order.animalTarget.Species == AnimalSpecies.Bear;

            if (!orderIsBear)
            {
                AnimalWanderer nearBear = world.FindNearest(AnimalSpecies.Bear, transform.position, 16f, _areaMask, this);
                if (nearBear != null)
                {
                    if (_mode != Mode.Fleeing || !_avoidingBear || _fleeTimer <= 0.7f)
                    {
                        BeginFleeFrom(nearBear.transform.position, 2.2f, false);
                        _avoidingBear = true;
                    }
                    else
                    {
                        _fleeFrom = nearBear.transform.position;
                    }
                    return;
                }

                if (_avoidingBear && _mode == Mode.Fleeing)
                {
                    _avoidingBear = false;
                    if (_fleeTimer > 0.45f) _fleeTimer = 0.45f;
                }
            }
            else
            {
                _avoidingBear = false;
            }

            if (hasOrder)
            {
                ApplyWolfOrder(order);
                return;
            }

            if (_followsWolfOrder)
            {
                ResetWolfOrderState();
                if (_mode == Mode.Chasing || _mode == Mode.Attacking)
                    EndChase();
            }
        }

        private void ApplyWolfOrder(WolfOrder order)
        {
            _avoidingBear = false;
            _npcTarget = null;
            _targetIsNpc = false;
            if (order.isPlayer)
                EnsureChase(null, true, 12f);
            else if (order.animalTarget != null)
                EnsureChase(order.animalTarget, false, 12f);

            _followsWolfOrder = true;
            _wolfRole = order.role;
            _wolfSlotIndex = order.slotIndex;
            _wolfSlotCount = Mathf.Max(1, order.slotCount);
            _wolfSlotAngle = order.slotAngle;
            _wolfRingRadius = order.ringRadius;
        }

        /// <summary>
        /// Кабан атакует волков, медведей, людей-NPC и игрока, если они быстро приближаются к нему.
        /// </summary>
        private void SenseBoar()
        {
            if (_mode == Mode.Chasing || _mode == Mode.Attacking || Time.time < _boarCalmUntil) return;
            var world = AnimalWorld.Instance;
            if (world == null) return;

            const float detectRange = 7.5f;
            const float playerApproachSpeed = 3.4f;
            const float predatorApproachSpeed = 2.2f;
            const float npcApproachSpeed = 0.65f;

            Vector3 position = transform.position;
            bool hasTarget = false;
            bool bestIsPlayer = false;
            Transform bestNpc = null;
            AnimalWanderer bestAnimal = null;
            float bestScore = float.MaxValue;

            if (world.PlayerAlive && world.PlayerTransform != null)
            {
                Vector3 tp = world.PlayerTransform.position;
                float d = FlatDistance(position, tp);
                if (d <= detectRange && IsApproaching(position, tp, world.PlayerVelocity, playerApproachSpeed))
                {
                    bestScore = d;
                    bestIsPlayer = true;
                    hasTarget = true;
                }
            }

            IReadOnlyList<NpcState> npcs = world.Npcs;
            for (int i = 0; i < npcs.Count; i++)
            {
                NpcState npc = npcs[i];
                if (npc == null || !npc.IsValid) continue;
                Vector3 tp = npc.Transform.position;
                float d = FlatDistance(position, tp);
                if (d > detectRange) continue;
                if (!IsApproaching(position, tp, npc.Velocity, npcApproachSpeed)) continue;
                float score = d + 0.4f;
                if (!hasTarget || score < bestScore)
                {
                    bestScore = score;
                    hasTarget = true;
                    bestIsPlayer = false;
                    bestNpc = npc.Transform;
                    bestAnimal = null;
                }
            }

            AnimalWanderer wolf = world.FindNearest(AnimalSpecies.Wolf, position, detectRange, _areaMask, this);
            if (wolf != null)
            {
                float d = FlatDistance(position, wolf.transform.position);
                if (IsApproaching(position, wolf.transform.position, wolf.Velocity, predatorApproachSpeed))
                {
                    float score = d + 0.2f;
                    if (!hasTarget || score < bestScore)
                    {
                        bestScore = score;
                        hasTarget = true;
                        bestIsPlayer = false;
                        bestNpc = null;
                        bestAnimal = wolf;
                    }
                }
            }

            AnimalWanderer bear = world.FindNearest(AnimalSpecies.Bear, position, detectRange, _areaMask, this);
            if (bear != null)
            {
                float d = FlatDistance(position, bear.transform.position);
                if (IsApproaching(position, bear.transform.position, bear.Velocity, predatorApproachSpeed))
                {
                    float score = d + 0.2f;
                    if (!hasTarget || score < bestScore)
                    {
                        bestScore = score;
                        hasTarget = true;
                        bestIsPlayer = false;
                        bestNpc = null;
                        bestAnimal = bear;
                    }
                }
            }

            if (!hasTarget) return;

            if (bestIsPlayer)
            {
                StartChase(null, true, 8f);
            }
            else if (bestNpc != null)
            {
                StartChaseNpc(bestNpc, 8f);
            }
            else if (bestAnimal != null)
            {
                StartChase(bestAnimal, false, 9f);
            }
        }

        private static bool IsApproaching(Vector3 boarPos, Vector3 threatPos, Vector3 threatVelocity, float minClosingSpeed)
        {
            float dx = boarPos.x - threatPos.x;
            float dz = boarPos.z - threatPos.z;
            float distSq = dx * dx + dz * dz;
            if (distSq < 0.0004f) return false;
            float inv = 1f / Mathf.Sqrt(distSq);
            Vector2 toBoar = new Vector2(dx * inv, dz * inv);
            Vector2 velocity = new Vector2(threatVelocity.x, threatVelocity.z);
            return Vector2.Dot(velocity, toBoar) >= minClosingSpeed;
        }

        private void SenseBear()
        {
            if (_mode == Mode.Chasing || _mode == Mode.Attacking || Time.time < _aggroCooldownUntil) return;
            var world = AnimalWorld.Instance;
            if (world == null) return;
            if (world.TryFindNearestTarget(transform.position, 5.6f, _areaMask, this, out AnimalWanderer target, out bool isPlayer))
            {
                EnsureChase(target, isPlayer, 8f);
            }
        }

        private void SenseDog()
        {
            if (_mode != Mode.Idle && _mode != Mode.Wandering) return;
            if (Time.time < _playChaseCooldown) return;
            var world = AnimalWorld.Instance;
            if (world == null) return;
            AnimalWanderer cat = world.FindNearest(AnimalSpecies.Cat, transform.position, 15f, _areaMask, this);
            if (cat != null && cat.IsSimulationActive)
                BeginPlayChase(cat);
        }

        private void SenseCat()
        {
            if (_mode == Mode.Fleeing && _fleeTimer > 0.6f) return;
            var world = AnimalWorld.Instance;
            if (world == null) return;
            AnimalWanderer dog = world.FindNearest(AnimalSpecies.Dog, transform.position, 13f, _areaMask, this);
            if (dog != null && (dog.IsPlayChasing || dog.IsHostile))
                BeginFleeFrom(dog.transform.position, 2.2f, dog.IsPlayChasing);
        }

        private void SenseChicken()
        {
            if (_mode == Mode.Fleeing) return;
            var world = AnimalWorld.Instance;
            if (world == null) return;
            AnimalWanderer dog = world.FindNearest(AnimalSpecies.Dog, transform.position, 5.5f, _areaMask, this);
            if (dog != null && (dog.IsPlayChasing || dog.IsHostile))
                BeginFleeFrom(dog.transform.position, 1.8f, false);
        }

        private void UpdateIdle(float dt)
        {
            _idleTimer -= dt;
            if (_idleTimer > 0f) return;
            if (!TryStartWander())
                BeginIdle(true, 0f);
        }

        private void UpdateWandering(float dt)
        {
            if (_agent.pathPending) return;
            if (_agent.pathStatus != NavMeshPathStatus.PathComplete ||
                _agent.remainingDistance <= _agent.stoppingDistance + 0.12f)
            {
                BeginIdle(false, 0f);
                return;
            }
            if (UpdateStuck(dt, 2.4f))
            {
                if (!TryStartWander())
                    BeginIdle(true, 0f);
            }
        }

        private void UpdateFleeing(float dt)
        {
            _fleeTimer -= dt;
            if (_fleeTimer <= 0f)
            {
                BeginIdle(false, 0f);
                return;
            }
            if (_agent.pathPending) return;

            if (_agent.pathStatus != NavMeshPathStatus.PathComplete ||
                _agent.remainingDistance <= _agent.stoppingDistance + 0.15f)
            {
                if (_fleeTimer > 0.5f && TryPickFleeTarget(_fleeFrom, out Vector3 target) && MoveTo(target, runSpeed))
                {
                    _stuckTimer = 0f;
                    _lastPosition = transform.position;
                    return;
                }
                BeginIdle(false, 0f);
                return;
            }

            if (UpdateStuck(dt, 1.8f))
            {
                if (_fleeTimer > 0.5f && TryPickFleeTarget(_fleeFrom, out Vector3 target) && MoveTo(target, runSpeed))
                {
                    _stuckTimer = 0f;
                    _lastPosition = transform.position;
                }
                else
                {
                    BeginIdle(false, 0f);
                }
            }
        }

        private void UpdateChasing(float dt)
        {
            if (!TryResolveChaseTargetPosition(out Vector3 rawTarget, out Vector3 navTarget, out float dist))
            {
                EndChase();
                return;
            }

            float now = Time.time;
            if (species == AnimalSpecies.Bear)
            {
                Vector3 homeDelta = transform.position - roamCenter;
                homeDelta.y = 0f;
                if (now > _aggroUntil || homeDelta.sqrMagnitude > 24f * 24f || dist > 18f)
                {
                    EndChase();
                    return;
                }
            }
            else if ((species == AnimalSpecies.Boar || species == AnimalSpecies.Dog) && now > _aggroUntil)
            {
                EndChase();
                return;
            }
            else if (species == AnimalSpecies.Wolf)
            {
                var world = AnimalWorld.Instance;
                if (_targetIsPlayer && (world == null || !world.PlayerAlive)) { EndChase(); return; }
                if (_targetIsNpc && _npcTarget == null) { EndChase(); return; }
                if (!_targetIsPlayer && !_targetIsNpc && _animalTarget != null && _animalTarget.Species == AnimalSpecies.Bear &&
                    (world == null || world.WolfBearDefenseTarget != _animalTarget))
                {
                    EndChase();
                    return;
                }
                if (!_followsWolfOrder && now > _aggroUntil)
                {
                    EndChase();
                    return;
                }
            }

            // Волк-напарник кружит вокруг игрока, ожидая своей очереди на атаку.
            if (species == AnimalSpecies.Wolf && _followsWolfOrder && _targetIsPlayer && _wolfRole == WolfRole.Circle)
            {
                UpdateWolfCircle(dt, rawTarget, navTarget);
                return;
            }

            Vector3 moveTarget = navTarget;
            bool flanking = false;
            // Коллективная охота: волки сначала выходят на свои сектора вокруг добычи,
            // загоняя её с разных сторон, и только потом смыкаются для атаки.
            if (species == AnimalSpecies.Wolf && _followsWolfOrder && _wolfRole == WolfRole.Herd &&
                !_targetIsPlayer && !_targetIsNpc && _animalTarget != null && _wolfSlotCount > 1)
            {
                float radius = Mathf.Max(3f, _wolfRingRadius);
                Vector3 offset = Quaternion.Euler(0f, _wolfSlotAngle, 0f) * Vector3.forward * radius;
                Vector3 slot = rawTarget + offset;
                if (FlatDistance(transform.position, slot) > 2.0f &&
                    NavMesh.SamplePosition(slot, out NavMeshHit slotHit, 3f, _areaMask))
                {
                    moveTarget = slotHit.position;
                    flanking = true;
                }
            }

            if (!flanking && dist <= attackRange)
            {
                StopAgent();
                FacePosition(rawTarget, dt);
                if (now >= _nextAttackTime)
                    BeginAttack(rawTarget);
                return;
            }

            _chaseRepathTimer -= dt;
            if (_chaseRepathTimer <= 0f)
            {
                _chaseRepathTimer = flanking ? 0.24f : 0.18f;
                if (!MoveTo(moveTarget, runSpeed))
                {
                    EndChase();
                    return;
                }
            }

            if (!_agent.pathPending && _agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                _pathFailCount++;
                if (_pathFailCount >= 3)
                {
                    EndChase();
                    return;
                }
                _chaseRepathTimer = 0f;
            }
            else if (!_agent.pathPending)
            {
                _pathFailCount = 0;
            }

            if (UpdateStuck(dt, flanking ? 3.4f : 2.8f))
                EndChase();
        }

        private void UpdateWolfCircle(float dt, Vector3 playerPos, Vector3 playerNav)
        {
            float angle = _wolfSlotAngle + Time.time * 26f;
            float radius = Mathf.Max(4.5f, _wolfRingRadius);
            Vector3 desired = playerPos + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 4f, _areaMask))
                desired = hit.position;
            else
                desired = playerNav;

            _chaseRepathTimer -= dt;
            if (_chaseRepathTimer <= 0f)
            {
                _chaseRepathTimer = 0.28f;
                MoveTo(desired, runSpeed * 0.85f);
            }

            if (UpdateStuck(dt, 2.2f))
            {
                _wolfSlotAngle += 55f;
                _stuckTimer = 0f;
                _lastPosition = transform.position;
                _chaseRepathTimer = 0f;
            }
            _pathFailCount = 0;
        }

        private void BeginAttack(Vector3 targetPos)
        {
            _mode = Mode.Attacking;
            _attackTimer = 0f;
            _hitApplied = false;
            _nextAttackTime = Time.time + attackCooldown;
            StopAgent();
            FacePosition(targetPos, 0.08f);

            string state = NextAttackState();
            if (!string.IsNullOrEmpty(state))
                PlayOverlay(state, attackRecover, 0.08f);
            else
                CancelOverlay(true);
        }

        private void UpdateAttacking(float dt)
        {
            _attackTimer += dt;
            bool hasTarget = TryResolveChaseTargetPosition(out Vector3 rawTarget, out _, out _);
            if (hasTarget)
                FacePosition(rawTarget, dt * 1.6f);

            if (!_hitApplied && _attackTimer >= attackWindup)
            {
                _hitApplied = true;
                ApplyAttackHit(hasTarget, rawTarget);
            }

            if (_attackTimer >= attackRecover)
            {
                if (hasTarget)
                {
                    _mode = Mode.Chasing;
                    _chaseRepathTimer = 0f;
                    _stuckTimer = 0f;
                    _lastPosition = transform.position;
                }
                else
                {
                    EndChase();
                }
            }
        }

        private void ApplyAttackHit(bool hasTarget, Vector3 rawTarget)
        {
            if (attackDamage <= 0f || !hasTarget) return;
            if (FlatDistance(transform.position, rawTarget) > attackRange + 0.8f) return;

            if (_targetIsPlayer)
            {
                var world = AnimalWorld.Instance;
                if (world != null && world.PlayerAlive && world.PlayerHealth != null)
                    world.PlayerHealth.TakeDamage(attackDamage);
                return;
            }

            if (_targetIsNpc)
            {
                if (_npcTarget != null)
                {
                    var damageable = _npcTarget.GetComponentInParent<IDamageable>();
                    if (damageable != null)
                        damageable.TakeDamage(attackDamage, gameObject);
                }
                return;
            }

            if (_animalTarget != null && !_animalTarget.IsDead && _animalTarget.Health != null)
                _animalTarget.Health.TakeDamage(attackDamage, gameObject);
        }

        private string NextAttackState()
        {
            int index = _attackCycleIndex++;
            switch (species)
            {
                case AnimalSpecies.Wolf:
                    return (index & 1) == 0 ? "AttackL" : "AttackR";
                case AnimalSpecies.Bear:
                    string[] bearStates = { "Attack1", "Attack2", "Attack3", "Attack5" };
                    return bearStates[Mathf.Abs(index) % bearStates.Length];
                case AnimalSpecies.Boar:
                    return (index & 1) == 0 ? "AttackCharge" : "AttackBite";
                default:
                    return null;
            }
        }

        private void BeginPlayChase(AnimalWanderer cat)
        {
            if (cat == null || cat.IsDead || !cat.IsSimulationActive || cat.AreaMask != _areaMask) return;
            ResetWolfOrderState();
            ClearTarget();
            _animalTarget = cat;
            _targetIsPlayer = false;
            _isPlayChasing = true;
            _mode = Mode.PlayChasing;
            _playChaseTimer = Random.Range(4.5f, 6.5f);
            _chaseRepathTimer = 0f;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
            _returnHome = false;
            CancelOverlay(true);
        }

        private void UpdatePlayChasing(float dt)
        {
            if (_animalTarget == null || _animalTarget.IsDead || !_animalTarget.IsSimulationActive ||
                _animalTarget.AreaMask != _areaMask)
            {
                EndPlayChase();
                return;
            }

            _playChaseTimer -= dt;
            if (_playChaseTimer <= 0f)
            {
                EndPlayChase();
                return;
            }

            Vector3 catPos = _animalTarget.transform.position;
            if (FlatDistance(transform.position, catPos) > 20f)
            {
                EndPlayChase();
                return;
            }

            _chaseRepathTimer -= dt;
            if (_chaseRepathTimer <= 0f)
            {
                _chaseRepathTimer = 0.22f;
                float chaseSpeed = Mathf.Min(runSpeed * 0.82f, _animalTarget.RunSpeed * 0.9f);
                if (!MoveTo(catPos, chaseSpeed))
                {
                    EndPlayChase();
                    return;
                }
            }

            if (UpdateStuck(dt, 2.2f))
                EndPlayChase();
        }

        private void EndPlayChase()
        {
            _isPlayChasing = false;
            ClearTarget();
            _playChaseCooldown = Time.time + Random.Range(16f, 28f);
            if (FlatDistance(transform.position, roamCenter) > roamRadius + 1f)
                StartReturnHome();
            else
                BeginIdle(false, 0.1f);
        }

        private void EnsureChase(AnimalWanderer target, bool isPlayer, float duration)
        {
            if (_mode == Mode.Chasing || _mode == Mode.Attacking)
            {
                if (_animalTarget == target && _targetIsPlayer == isPlayer)
                {
                    _aggroUntil = Mathf.Max(_aggroUntil, Time.time + duration);
                    return;
                }
            }
            StartChase(target, isPlayer, duration);
        }

        private void StartChase(AnimalWanderer target, bool isPlayer, float duration)
        {
            if (isPlayer)
            {
                var world = AnimalWorld.Instance;
                if (world == null || !world.PlayerAlive) return;
            }
            else if (target == null || target.IsDead)
            {
                return;
            }

            ResetWolfOrderState();
            ClearTarget();
            _animalTarget = isPlayer ? null : target;
            _targetIsPlayer = isPlayer;
            _mode = Mode.Chasing;
            _aggroUntil = Time.time + duration;
            _isPlayChasing = false;
            _avoidingBear = false;
            _returnHome = false;
            _chaseRepathTimer = 0f;
            _stuckTimer = 0f;
            _pathFailCount = 0;
            _lastPosition = transform.position;
            CancelOverlay(true);
        }

        private void StartChaseNpc(Transform npc, float duration)
        {
            if (npc == null || !npc.gameObject.activeInHierarchy) return;
            var killable = npc.GetComponentInParent<KillableNpc>();
            if (killable != null && killable.IsDead) return;

            ResetWolfOrderState();
            ClearTarget();
            _npcTarget = npc;
            _targetIsNpc = true;
            _targetIsPlayer = false;
            _animalTarget = null;
            _mode = Mode.Chasing;
            _aggroUntil = Time.time + duration;
            _isPlayChasing = false;
            _avoidingBear = false;
            _returnHome = false;
            _chaseRepathTimer = 0f;
            _stuckTimer = 0f;
            _pathFailCount = 0;
            _lastPosition = transform.position;
            CancelOverlay(true);
        }

        private void EndChase()
        {
            ResetWolfOrderState();
            ClearTarget();
            _isPlayChasing = false;
            if (species == AnimalSpecies.Bear)
                _aggroCooldownUntil = Time.time + 1.2f;
            if (species == AnimalSpecies.Boar)
                _boarCalmUntil = Time.time + 2.5f;

            bool returnHome = (species == AnimalSpecies.Bear || species == AnimalSpecies.Boar || species == AnimalSpecies.Dog) &&
                              FlatDistance(transform.position, roamCenter) > roamRadius + 1f;
            if (returnHome)
                StartReturnHome();
            else
                BeginIdle(false, 0.15f);
        }

        private void StartReturnHome()
        {
            if (!NavMesh.SamplePosition(roamCenter, out NavMeshHit hit, Mathf.Min(roamRadius, 12f), _areaMask))
            {
                BeginIdle(false, 0f);
                return;
            }
            if (!MoveTo(hit.position, walkSpeed))
            {
                BeginIdle(false, 0f);
                return;
            }
            _mode = Mode.Wandering;
            _run = false;
            _returnHome = true;
            _moveTarget = hit.position;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
            CancelOverlay(true);
        }

        private void BeginFleeFrom(Vector3 threatPos, float duration, bool isPlayFlee)
        {
            if (!_simActive || _dead) return;
            ClearTarget();
            _isPlayChasing = false;
            CancelOverlay(true);
            if (!TryPickFleeTarget(threatPos, out Vector3 target) || !MoveTo(target, runSpeed))
            {
                BeginIdle(true, 0f);
                return;
            }
            _mode = Mode.Fleeing;
            _fleeTimer = duration;
            _fleeFrom = threatPos;
            _playFlee = isPlayFlee;
            _run = true;
            _returnHome = false;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
        }

        private void BeginIdle(bool retry, float extraDelay)
        {
            _mode = Mode.Idle;
            _run = false;
            _isPlayChasing = false;
            _avoidingBear = false;
            _returnHome = false;
            _stuckTimer = 0f;
            ResetWolfOrderState();
            ClearTarget();

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }

            Vector2 range = retry ? retryIdleDuration : idleDuration;
            float min = Mathf.Max(0f, Mathf.Min(range.x, range.y));
            float max = Mathf.Max(min, Mathf.Max(range.x, range.y));
            _idleTimer = Random.Range(min, max) + Mathf.Max(0f, extraDelay);

            if (!retry) TryStartAmbientIdle();
        }

        private void TryStartAmbientIdle()
        {
            if (_animator == null) return;
            float chance;
            switch (species)
            {
                case AnimalSpecies.Wolf: chance = 0.22f; break;
                case AnimalSpecies.Bear: chance = 0.28f; break;
                case AnimalSpecies.Goat: chance = 0.30f; break;
                default: return;
            }
            if (Random.value > chance) return;

            string state = null;
            float duration = 3f;
            switch (species)
            {
                case AnimalSpecies.Wolf:
                    if (Random.value < 0.5f)
                    {
                        state = "SitIdle";
                        duration = Random.Range(3f, 5.5f);
                    }
                    else
                    {
                        state = "Howl";
                        duration = Random.Range(3.2f, 3.9f);
                    }
                    break;
                case AnimalSpecies.Bear:
                    switch (Random.Range(0, 4))
                    {
                        case 0: state = "Eat"; duration = Random.Range(3f, 6f); break;
                        case 1: state = "Sit"; duration = Random.Range(3f, 5.5f); break;
                        case 2: state = "Sleep"; duration = Random.Range(4f, 7f); break;
                        default: state = "IdleCombat"; duration = Random.Range(2.5f, 4f); break;
                    }
                    break;
                case AnimalSpecies.Goat:
                    state = "Idle_2";
                    duration = Random.Range(3f, 6f);
                    break;
            }
            if (string.IsNullOrEmpty(state)) return;
            PlayOverlay(state, duration, 0.25f);
            _idleTimer = Mathf.Max(_idleTimer, duration + 0.4f);
        }

        private bool TryStartWander()
        {
            if (!TryPickTarget(out Vector3 target)) return false;
            _run = runSpeed > walkSpeed + 0.01f && Random.value < runChance;
            if (!MoveTo(target, _run ? runSpeed : walkSpeed)) return false;
            _mode = Mode.Wandering;
            _returnHome = false;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
            CancelOverlay(true);
            return true;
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
                if (FlatDistance(hit.position, roamCenter) > roamRadius + 0.05f)
                    continue;
                if (!NavMesh.CalculatePath(transform.position, hit.position, _areaMask, _path) ||
                    _path.status != NavMeshPathStatus.PathComplete)
                    continue;
                if (PathLength(_path) < 0.8f) continue;
                result = hit.position;
                return true;
            }
            result = default;
            return false;
        }

        private bool TryPickFleeTarget(Vector3 threatPos, out Vector3 result)
        {
            bool found = false;
            result = default;
            float bestScore = float.MinValue;
            float minRadius = Mathf.Clamp(roamRadius * 0.45f, 1.5f, roamRadius);

            for (int attempt = 0; attempt < 18; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                float radius = Random.Range(minRadius, roamRadius);
                Vector3 candidate = roamCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                candidate.y = roamCenter.y;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, targetSampleRadius, _areaMask))
                    continue;
                if (FlatDistance(hit.position, roamCenter) > roamRadius + 0.05f)
                    continue;
                if (!NavMesh.CalculatePath(transform.position, hit.position, _areaMask, _path) ||
                    _path.status != NavMeshPathStatus.PathComplete)
                    continue;
                float pathLen = PathLength(_path);
                if (pathLen < 0.7f) continue;

                float distThreat = FlatDistance(hit.position, threatPos);
                float score = distThreat - 0.15f * pathLen;
                if (score > bestScore)
                {
                    bestScore = score;
                    result = hit.position;
                    found = true;
                }
            }
            return found;
        }

        private static float PathLength(NavMeshPath path)
        {
            if (path == null) return 0f;
            Vector3[] corners = path.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        private bool MoveTo(Vector3 target, float speed)
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return false;
            _agent.isStopped = false;
            _currentMoveSpeed = speed;
            _agent.speed = Mathf.Max(0.1f, speed * TestIslandWaterInteraction.GetSpeedMultiplier(transform.position));
            return _agent.SetDestination(target);
        }

        private void StopAgent()
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        private void FacePosition(Vector3 target, float dt)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) return;
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 540f * Mathf.Max(0f, dt));
        }

        private bool UpdateStuck(float dt, float limit)
        {
            Vector3 pos = transform.position;
            if ((pos - _lastPosition).sqrMagnitude < 0.0009f)
            {
                _stuckTimer += dt;
            }
            else
            {
                _lastPosition = pos;
                _stuckTimer = 0f;
                return false;
            }
            return _stuckTimer >= limit;
        }

        private bool TryResolveChaseTargetPosition(out Vector3 rawPos, out Vector3 navPos, out float dist)
        {
            rawPos = Vector3.zero;
            navPos = Vector3.zero;
            dist = float.MaxValue;

            if (_targetIsPlayer)
            {
                var world = AnimalWorld.Instance;
                if (world == null || !world.PlayerAlive || world.PlayerTransform == null) return false;
                rawPos = world.PlayerTransform.position;
                dist = FlatDistance(transform.position, rawPos);
                if (!NavMesh.SamplePosition(rawPos, out NavMeshHit hit, 2.6f, _areaMask))
                    return false;
                navPos = hit.position;
                return true;
            }

            if (_targetIsNpc)
            {
                if (_npcTarget == null || !_npcTarget.gameObject.activeInHierarchy) return false;
                var killable = _npcTarget.GetComponentInParent<KillableNpc>();
                if (killable != null && killable.IsDead) return false;
                rawPos = _npcTarget.position;
                dist = FlatDistance(transform.position, rawPos);
                if (!NavMesh.SamplePosition(rawPos, out NavMeshHit npcHit, 3f, _areaMask))
                    return false;
                Vector3 npcReach = npcHit.position - rawPos;
                npcReach.y = 0f;
                if (npcReach.sqrMagnitude > 9f) return false;
                navPos = npcHit.position;
                return true;
            }

            if (_animalTarget == null || _animalTarget.IsDead || !_animalTarget.IsSimulationActive ||
                _animalTarget.AreaMask != _areaMask)
                return false;

            rawPos = _animalTarget.transform.position;
            navPos = rawPos;
            dist = FlatDistance(transform.position, rawPos);
            return true;
        }

        private bool TryResolveTarget(GameObject source, out AnimalWanderer animalTarget, out bool isPlayer)
        {
            animalTarget = null;
            isPlayer = false;
            if (source == null) return false;

            var world = AnimalWorld.Instance;
            if (world != null && world.PlayerTransform != null &&
                (source == world.PlayerTransform.gameObject || source.transform.IsChildOf(world.PlayerTransform)))
            {
                isPlayer = true;
                return world.PlayerAlive;
            }

            animalTarget = source.GetComponentInParent<AnimalWanderer>();
            if (animalTarget == null || animalTarget == this || animalTarget.IsDead)
            {
                animalTarget = null;
                return false;
            }
            // Волки не атакуют друг друга (работает только стая).
            if (species == AnimalSpecies.Wolf && animalTarget.Species == AnimalSpecies.Wolf)
            {
                animalTarget = null;
                return false;
            }
            return true;
        }

        private void ClearTarget()
        {
            _animalTarget = null;
            _targetIsPlayer = false;
            _npcTarget = null;
            _targetIsNpc = false;
        }

        private void ResetWolfOrderState()
        {
            _followsWolfOrder = false;
            _wolfRole = WolfRole.None;
            _wolfSlotIndex = 0;
            _wolfSlotCount = 1;
            _wolfSlotAngle = 0f;
            _wolfRingRadius = 0f;
        }

        private void PlayOverlay(string stateName, float duration, float fade)
        {
            if (_animator == null) return;
            int hash = Animator.StringToHash(stateName);
            _overlayActive = true;
            _overlayHash = hash;
            _overlayUntil = Time.time + Mathf.Max(0.05f, duration);
            _animator.speed = 1f;
            _animator.CrossFadeInFixedTime(hash, Mathf.Max(0f, fade), 0, 0f);
        }

        private void CancelOverlay(bool returnToLocomotion)
        {
            if (!_overlayActive) return;
            _overlayActive = false;
            _overlayHash = 0;
            if (returnToLocomotion && _animator != null && !_dead)
                _animator.CrossFadeInFixedTime(LocomotionHash, 0.12f, 0, 0f);
        }

        private void UpdateAnimSpeed(float target, float dt)
        {
            if (Mathf.Approximately(_animSpeed, target)) return;
            float next = Mathf.MoveTowards(_animSpeed, target, speedBlendRate * dt);
            if (Mathf.Approximately(next, _animSpeed)) return;
            _animSpeed = next;
            if (_animator != null) _animator.SetFloat(SpeedHash, _animSpeed);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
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
            attackRange = Mathf.Max(0.5f, attackRange);
            attackCooldown = Mathf.Max(0.2f, attackCooldown);
            attackWindup = Mathf.Clamp(attackWindup, 0.05f, attackRecover);
            attackRecover = Mathf.Max(0.1f, attackRecover);
            senseRange = Mathf.Max(1f, senseRange);
            corpseLift = Mathf.Max(0f, corpseLift);
        }

        private void OnDrawGizmosSelected()
        {
            Color color = species == AnimalSpecies.Wolf || species == AnimalSpecies.Bear
                ? new Color(1f, 0.35f, 0.25f, 0.85f)
                : new Color(0.25f, 0.85f, 0.4f, 0.85f);
            Gizmos.color = color;
            Gizmos.DrawWireSphere(roamCenter, roamRadius);
            Gizmos.color = new Color(color.r, color.g, color.b, 0.25f);
            Gizmos.DrawSphere(roamCenter, 0.35f);
        }
    }
}
