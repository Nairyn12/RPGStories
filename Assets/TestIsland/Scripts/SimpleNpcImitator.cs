using System;
using Game.RPG;
using UnityEngine;
using UnityEngine.AI;

namespace Game.TestIsland
{
    public enum NpcStartMode
    {
        Stationary,
        LoopStops,
        TriggeredRoute
    }

    [Serializable]
    public class NpcStop
    {
        public Transform point;
        public SimpleNpcSeat seat;
        public float stayDuration = 8f;
    }

    /// <summary>
    /// Простая имитация NPC для тестовой сцены TestIsland:
    /// стоит, ходит по точкам через локальный NavMesh, садится/встаёт со стула,
    /// либо один раз идёт по маршруту после приближения игрока.
    /// </summary>
    public sealed class SimpleNpcImitator : MonoBehaviour, IDialogueParticipant
    {
        private enum State
        {
            Booting,
            WaitingTrigger,
            MovingLoopStop,
            LoopStand,
            LoopSitDown,
            LoopSitting,
            LoopStandUp,
            MovingRoute,
            Finished
        }

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int SitHash = Animator.StringToHash("Sit");
        private static readonly int StandHash = Animator.StringToHash("Stand");

        [Header("Identity")]
        [SerializeField] private string npcId = "npc";
        [SerializeField] private string displayName = "NPC";

        [Header("Mode")]
        [SerializeField] private NpcStartMode startMode = NpcStartMode.Stationary;
        [SerializeField] private bool startSitting;
        [SerializeField] private SimpleNpcSeat stationarySeat;

        [Header("Loop Stops")]
        [SerializeField] private NpcStop[] loopStops;

        [Header("Triggered One-Way Route")]
        [SerializeField] private Transform[] routeWaypoints;
        [SerializeField] private float triggerDistance = 2f;
        [SerializeField] private bool autoTriggerOnProximity = true;

        [Header("Movement and Animation")]
        [SerializeField] private float walkSpeed = 1.35f;
        [SerializeField] private float arrivalDistance = 0.3f;
        [SerializeField] private float rotationSpeed = 300f;
        [SerializeField] private float sitTransitionDuration = 2.25f;
        [SerializeField] private float standTransitionDuration = 2.25f;
        [SerializeField] private int navAreaIndex = -1;
        [SerializeField] private Animator animator;
        [SerializeField] private NavMeshAgent agent;

        private State _state = State.Booting;
        private int _stopIndex;
        private int _routeIndex;
        private float _stateTimer;
        private float _retryTimer;
        private Transform _player;
        private bool _hasDestination;
        private bool _inDialogue;
        private Transform _dialogueTarget;

        public string NpcId => npcId;
        public string DisplayName => displayName;
        public bool IsSittingNow => _state == State.LoopSitting || _state == State.LoopSitDown;
        public bool IsWalkingNow => _state == State.MovingLoopStop || _state == State.MovingRoute;
        public bool IsFinished => _state == State.Finished;
        public bool IsWaitingTrigger => _state == State.WaitingTrigger;
        public bool AutoTriggerOnProximity { get => autoTriggerOnProximity; set => autoTriggerOnProximity = value; }

        public void SetDialogueTarget(Transform target)
        {
            if (target != null)
            {
                if (!_inDialogue)
                {
                    if (agent != null && agent.enabled && agent.isOnNavMesh)
                    {
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
                    _hasDestination = false;
                    SetAnimSpeed(0f);
                }
                _inDialogue = true;
                _dialogueTarget = target;
            }
            else
            {
                if (!_inDialogue) return;
                _inDialogue = false;
                _dialogueTarget = null;
                _hasDestination = false;
            }
        }

        public void ForceStartTriggeredRoute()
        {
            if (_state == State.WaitingTrigger && !_inDialogue)
                StartTriggeredRoute();
        }

        /// <summary>
        /// Мгновенно ставит NPC в конец триггерного маршрута (используется при загрузке сейва,
        /// если по флагу маршрут уже завершён).
        /// </summary>
        public bool SnapToTriggeredRouteEnd()
        {
            if (startMode != NpcStartMode.TriggeredRoute || routeWaypoints == null || routeWaypoints.Length == 0)
                return false;

            Transform last = routeWaypoints[routeWaypoints.Length - 1];
            DisableAgent();
            _inDialogue = false;
            _dialogueTarget = null;
            _hasDestination = false;
            SetAnimSpeed(0f);
            _state = State.Finished;
            if (last != null)
                transform.SetPositionAndRotation(last.position, last.rotation);
            return true;
        }

        public void SetDialoguePaused(bool paused)
        {
            if (paused)
            {
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.ResetPath();
                }
                _hasDestination = false;
                SetAnimSpeed(0f);
            }
            else
            {
                _hasDestination = false;
            }
        }

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            if (agent != null)
            {
                if (navAreaIndex >= 0)
                    agent.areaMask = 1 << Mathf.Clamp(navAreaIndex, 0, 31);
                agent.enabled = false;
                agent.speed = Mathf.Max(0.1f, walkSpeed);
                agent.stoppingDistance = Mathf.Max(0.05f, arrivalDistance);
                agent.angularSpeed = Mathf.Max(60f, rotationSpeed);
                agent.acceleration = 10f;
                agent.autoBraking = true;
                agent.updateRotation = true;
            }
        }

        private void Start()
        {
            switch (startMode)
            {
                case NpcStartMode.Stationary:
                    SetAnimSpeed(0f);
                    if (startSitting && stationarySeat != null)
                    {
                        DisableAgent();
                        transform.SetPositionAndRotation(stationarySeat.SitPosition, stationarySeat.SitRotation);
                        if (animator != null) animator.SetTrigger(SitHash);
                    }
                    _state = State.Finished;
                    break;

                case NpcStartMode.LoopStops:
                    if (loopStops == null || loopStops.Length == 0)
                    {
                        _state = State.Finished;
                        SetAnimSpeed(0f);
                    }
                    else
                    {
                        _stopIndex = 0;
                        BeginMoveToLoopStop();
                    }
                    break;

                case NpcStartMode.TriggeredRoute:
                    SetAnimSpeed(0f);
                    _state = State.WaitingTrigger;
                    break;
            }
        }

        private void Update()
        {
            if (_inDialogue)
            {
                SetAnimSpeed(0f);
                FaceDialogueTarget();
                return;
            }

            if (animator != null)
            {
                float speed = 0f;
                if (agent != null && agent.enabled && agent.isOnNavMesh && IsWalkingNow)
                {
                    agent.speed = Mathf.Max(0.1f, walkSpeed * MudFootprintSystem.GetSpeedMultiplier(transform.position) * TestIslandWaterInteraction.GetSpeedMultiplier(transform.position));
                    speed = agent.velocity.magnitude / Mathf.Max(0.1f, walkSpeed);
                }
                animator.SetFloat(SpeedHash, Mathf.Clamp01(speed), 0.08f, Time.deltaTime);
            }

            float dt = Time.deltaTime;
            switch (_state)
            {
                case State.WaitingTrigger:
                    UpdateWaitingTrigger();
                    break;

                case State.MovingLoopStop:
                    UpdateMovingLoop();
                    break;

                case State.LoopStand:
                    UpdateLoopStand(dt);
                    break;

                case State.LoopSitDown:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _state = State.LoopSitting;
                        _stateTimer = GetCurrentStop() != null ? Mathf.Max(0.5f, GetCurrentStop().stayDuration) : 8f;
                    }
                    break;

                case State.LoopSitting:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                        BeginStandFromLoopSeat();
                    break;

                case State.LoopStandUp:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                        FinishStandFromLoopSeat();
                    break;

                case State.MovingRoute:
                    UpdateMovingRoute();
                    break;
            }
        }

        private void UpdateWaitingTrigger()
        {
            if (!autoTriggerOnProximity) return;
            if (_player == null)
                _player = FindPlayerTransform();
            if (_player == null) return;
            Vector3 a = transform.position;
            Vector3 b = _player.position;
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            float dy = Mathf.Abs(a.y - b.y);
            if (dx * dx + dz * dz <= triggerDistance * triggerDistance && dy <= 3f)
                StartTriggeredRoute();
        }

        private void StartTriggeredRoute()
        {
            if (routeWaypoints == null || routeWaypoints.Length == 0)
            {
                _state = State.Finished;
                DisableAgent();
                return;
            }
            _state = State.MovingRoute;
            _routeIndex = 0;
            _retryTimer = 0f;
            _hasDestination = false;
        }

        private void UpdateMovingRoute()
        {
            if (routeWaypoints == null || _routeIndex >= routeWaypoints.Length)
            {
                FinishRoute();
                return;
            }
            Transform wp = routeWaypoints[_routeIndex];
            if (wp == null)
            {
                _routeIndex++;
                _hasDestination = false;
                return;
            }

            if (!EnsureMovingTo(wp.position, ref _hasDestination, ref _retryTimer))
                return;

            if (HasReachedDestination())
            {
                StopAgent();
                _routeIndex++;
                _hasDestination = false;
                if (_routeIndex >= routeWaypoints.Length)
                    FinishRoute();
            }
        }

        private void FinishRoute()
        {
            _state = State.Finished;
            SetAnimSpeed(0f);
            Transform last = routeWaypoints != null && routeWaypoints.Length > 0 ? routeWaypoints[routeWaypoints.Length - 1] : null;
            if (last != null)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, last.rotation, 720f);
            DisableAgent();
        }

        private void BeginMoveToLoopStop()
        {
            NpcStop stop = GetCurrentStop();
            if (stop == null || stop.point == null)
            {
                _state = State.Finished;
                return;
            }
            _state = State.MovingLoopStop;
            _retryTimer = 0f;
            _hasDestination = false;
        }

        private void UpdateMovingLoop()
        {
            NpcStop stop = GetCurrentStop();
            if (stop == null || stop.point == null)
            {
                _state = State.Finished;
                return;
            }
            if (!EnsureMovingTo(stop.point.position, ref _hasDestination, ref _retryTimer))
                return;
            if (!HasReachedDestination())
                return;

            StopAgent();
            _hasDestination = false;

            if (stop.seat != null)
            {
                DisableAgent();
                transform.SetPositionAndRotation(stop.seat.SitPosition, stop.seat.SitRotation);
                SetAnimSpeed(0f);
                if (animator != null)
                {
                    animator.ResetTrigger(StandHash);
                    animator.SetTrigger(SitHash);
                }
                _state = State.LoopSitDown;
                _stateTimer = Mathf.Max(0.1f, sitTransitionDuration);
            }
            else
            {
                _state = State.LoopStand;
                _stateTimer = Mathf.Max(0.1f, stop.stayDuration);
            }
        }

        private void UpdateLoopStand(float dt)
        {
            NpcStop stop = GetCurrentStop();
            if (stop != null && stop.point != null)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, stop.point.rotation, rotationSpeed * dt);
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                _stopIndex = (_stopIndex + 1) % loopStops.Length;
                BeginMoveToLoopStop();
            }
        }

        private void BeginStandFromLoopSeat()
        {
            NpcStop stop = GetCurrentStop();
            if (stop == null || stop.point == null)
            {
                _state = State.Finished;
                return;
            }
            if (animator != null)
            {
                animator.ResetTrigger(SitHash);
                animator.SetTrigger(StandHash);
            }
            _state = State.LoopStandUp;
            _stateTimer = Mathf.Max(0.1f, standTransitionDuration);
        }

        private void FinishStandFromLoopSeat()
        {
            NpcStop stop = GetCurrentStop();
            if (stop != null && stop.point != null)
                transform.SetPositionAndRotation(stop.point.position, stop.point.rotation);
            _stopIndex = loopStops.Length > 0 ? (_stopIndex + 1) % loopStops.Length : 0;
            BeginMoveToLoopStop();
        }

        private NpcStop GetCurrentStop()
        {
            if (loopStops == null || loopStops.Length == 0) return null;
            return loopStops[Mathf.Clamp(_stopIndex, 0, loopStops.Length - 1)];
        }

        private bool EnsureMovingTo(Vector3 destination, ref bool hasDestination, ref float retryTimer)
        {
            retryTimer -= Time.deltaTime;
            if (agent == null)
            {
                _state = State.Finished;
                return false;
            }
            if (hasDestination && agent.enabled && agent.isOnNavMesh)
            {
                if (agent.pathPending) return true;
                if (agent.pathStatus == NavMeshPathStatus.PathComplete && !agent.isStopped)
                    return true;
                hasDestination = false;
            }
            if (retryTimer > 0f) return false;
            retryTimer = 0.35f;

            if (!TryEnsureAgentOnNavMesh())
                return false;

            if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, 2.5f, agent.areaMask))
                return false;
            agent.isStopped = false;
            agent.speed = Mathf.Max(0.1f, walkSpeed * MudFootprintSystem.GetSpeedMultiplier(transform.position) * TestIslandWaterInteraction.GetSpeedMultiplier(transform.position));
            agent.stoppingDistance = Mathf.Max(0.05f, arrivalDistance);
            bool ok = agent.SetDestination(hit.position);
            if (!ok) return false;
            hasDestination = true;
            return true;
        }

        private bool HasReachedDestination()
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            if (agent.pathPending) return false;
            if (agent.pathStatus != NavMeshPathStatus.PathComplete) return false;
            return agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, arrivalDistance) + 0.15f;
        }

        private bool TryEnsureAgentOnNavMesh()
        {
            if (agent == null) return false;
            Vector3 pos = transform.position;
            if (!agent.enabled)
            {
                if (!NavMesh.SamplePosition(pos, out NavMeshHit hit, 3.5f, agent.areaMask))
                    return false;
                agent.enabled = true;
                return agent.Warp(hit.position);
            }
            if (agent.isOnNavMesh) return true;
            if (NavMesh.SamplePosition(pos, out NavMeshHit hit2, 3.5f, agent.areaMask))
            {
                transform.position = hit2.position;
                return agent.Warp(hit2.position);
            }
            return false;
        }

        private void StopAgent()
        {
            if (agent == null || !agent.enabled) return;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
        }

        private void DisableAgent()
        {
            if (agent == null) return;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            agent.enabled = false;
        }

        private void SetAnimSpeed(float speed)
        {
            if (animator != null)
                animator.SetFloat(SpeedHash, speed);
        }

        private void FaceDialogueTarget()
        {
            if (_dialogueTarget == null || IsSittingNow || _state == State.LoopSitDown || _state == State.LoopStandUp)
                return;

            Vector3 direction = _dialogueTarget.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.001f) return;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                Quaternion.LookRotation(direction.normalized, Vector3.up),
                Mathf.Max(30f, rotationSpeed) * Time.deltaTime);
        }

        private void OnDisable()
        {
            _inDialogue = false;
            _dialogueTarget = null;
        }

        private Transform FindPlayerTransform()
        {
            try
            {
                GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null) return tagged.transform;
            }
            catch { }
            GameObject byName = GameObject.Find("Player");
            return byName != null ? byName.transform : null;
        }

        private void OnValidate()
        {
            walkSpeed = Mathf.Max(0.1f, walkSpeed);
            triggerDistance = Mathf.Max(0.1f, triggerDistance);
            arrivalDistance = Mathf.Max(0.05f, arrivalDistance);
            rotationSpeed = Mathf.Max(30f, rotationSpeed);
        }
    }
}
