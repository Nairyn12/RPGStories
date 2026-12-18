using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Game.RPG.NPC
{
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class NPCBrain : MonoBehaviour, IDialogueParticipant
    {
        private enum RuntimeState
        {
            Idle,
            Travelling,
            WaitingForStart,
            PerformingAction,
            SittingDown,
            Sitting,
            StandingUp,
            Blocked,
            Dialogue
        }

        [Header("Identity and Schedule")]
        [SerializeField] private string npcId;
        [SerializeField] private NPCScheduleSO schedule;

        [Header("Scene Services")]
        [SerializeField] private GameTimeService timeService;
        [SerializeField] private NPCPointRegistry pointRegistry;
        [SerializeField] private NPCAnimatorDriver animatorDriver;

        [Header("Animation Profile")]
        [SerializeField] private NPCAnimationProfile animationProfile = new();

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 1.6f;
        [SerializeField, Min(0.1f)] private float runSpeed = 3.8f;
        [SerializeField, Min(0.05f)] private float defaultArrivalRadius = 0.25f;
        [SerializeField, Min(0.1f)] private float rotationSpeed = 8f;
        [SerializeField, Min(0.1f)] private float blockedRetryInterval = 5f;

        [Header("Animation Timing")]
        [SerializeField, Min(0f)] private float sitTransitionDuration = 1f;
        [SerializeField, Min(0f)] private float standTransitionDuration = 1f;
        [SerializeField, Min(0f)] private float poseAlignmentDuration = 0.2f;

        [Header("Runtime Diagnostics")]
        [SerializeField] private RuntimeState currentState = RuntimeState.Idle;
        [SerializeField] private NPCActionType currentAction = NPCActionType.Idle;
        [SerializeField] private NPCMovementPace currentPace = NPCMovementPace.Walk;
        [SerializeField] private string currentTargetId;
        [SerializeField, TextArea] private string blockedReason;

        private static readonly HashSet<string> ActiveNpcIds = new();

        private NavMeshAgent _agent;
        private NPCScheduleEntry _activeEntry;
        private NPCSeat _reservedSeat;
        private Quaternion _targetRotation;
        private bool _alignRotationOnArrival;
        private bool _travellingEarly;
        private bool _subscribed;
        private bool _started;
        private float _nextRetryTime;

        private bool _sleepingAtPose;
        private Transform _dialogueTarget;
        private bool _preparingDialogue;

        public string NpcId => npcId;
        public NPCActionType CurrentAction => currentAction;
        public string CurrentTargetId => currentTargetId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveNpcIds.Clear();
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            if (animatorDriver == null)
                animatorDriver = GetComponent<NPCAnimatorDriver>();
            animatorDriver?.Configure(animationProfile);
        }

        private void Start()
        {
            _started = true;
            ResolveServices();
            RegisterNpcId();
            SubscribeToTime();
            EvaluateSchedule(true);
        }

        private void OnEnable()
        {
            if (!_started)
                return;

            ResolveServices();
            RegisterNpcId();
            SubscribeToTime();
            EvaluateSchedule(true);
        }

        private void OnDisable()
        {
            UnsubscribeFromTime();
            ActiveNpcIds.Remove(npcId);
            StopAllCoroutines();
            _dialogueTarget = null;
            _preparingDialogue = false;
            RestoreSleepApproach();
            if (_reservedSeat != null && _agent != null && !_agent.enabled)
                RestoreAgentAtSeatApproach();
            ReleaseSeat();

            if (animatorDriver != null)
            {
                animatorDriver.SetSitting(false);
                animatorDriver.SetMovementSpeed(0f, runSpeed);
            }

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }
        }

        public void SetDialogueTarget(Transform target)
        {
            if (!_started || !isActiveAndEnabled)
                return;

            _dialogueTarget = target;
            if (_preparingDialogue)
                return;
            if (target == null)
            {
                if (currentState == RuntimeState.Dialogue)
                    ResumeScheduleAfterDialogue();
                return;
            }

            if (currentState != RuntimeState.Dialogue)
            {
                StopAllCoroutines();
                StartCoroutine(PrepareDialogue());
            }
        }

        private IEnumerator PrepareDialogue()
        {
            _preparingDialogue = true;
            StopAgentForDialogue();
            if (_reservedSeat != null && (!_agent.enabled || currentState == RuntimeState.StandingUp))
                yield return LeaveSeat();
            else
                ReleaseSeat();
            RestoreSleepApproach();
            _preparingDialogue = false;

            if (_dialogueTarget == null)
            {
                ResumeScheduleAfterDialogue();
                yield break;
            }

            StopAgentForDialogue();
            animatorDriver?.SetActivity(NPCActionType.Idle);
            currentAction = NPCActionType.Idle;
            currentState = RuntimeState.Dialogue;
        }

        private void StopAgentForDialogue()
        {
            if (!_agent.enabled || !_agent.isOnNavMesh)
                return;

            _agent.isStopped = true;
            _agent.ResetPath();
            _agent.velocity = Vector3.zero;
        }

        private void ResumeScheduleAfterDialogue()
        {
            currentState = RuntimeState.Idle;
            if (schedule == null || timeService == null || pointRegistry == null)
            {
                EvaluateSchedule(true);
                return;
            }

            int minute = timeService.MinuteOfDay;
            NPCScheduleEntry current = schedule.GetCurrentEntry(minute);
            bool resumeEarly = _travellingEarly && _activeEntry != null && _activeEntry != current && schedule.GetNextEntry(minute) == _activeEntry;
            RequestEntry(resumeEarly ? _activeEntry : current, resumeEarly);
        }

        private void Update()
        {
            if (_preparingDialogue)
                return;
            if (currentState == RuntimeState.Dialogue)
            {
                if (_dialogueTarget == null)
                    ResumeScheduleAfterDialogue();
                else
                {
                    Vector3 direction = _dialogueTarget.position - transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), rotationSpeed * Time.deltaTime);
                }
                return;
            }

            UpdateAnimationSpeed();

            if (currentState == RuntimeState.Travelling)
                UpdateTravel();
            else if (currentState == RuntimeState.Blocked && Time.time >= _nextRetryTime)
                EvaluateSchedule(true);
        }

        private void ResolveServices()
        {
            if (timeService == null)
                timeService = GameTimeService.Instance != null ? GameTimeService.Instance : FindFirstObjectByType<GameTimeService>();
            if (pointRegistry == null)
                pointRegistry = NPCPointRegistry.Instance != null ? NPCPointRegistry.Instance : FindFirstObjectByType<NPCPointRegistry>();
        }

        private void RegisterNpcId()
        {
            if (string.IsNullOrWhiteSpace(npcId))
            {
                Debug.LogError($"[NPCBrain] {name}: отсутствует NpcId.", this);
                return;
            }

            if (!ActiveNpcIds.Add(npcId))
                Debug.LogError($"[NPCBrain] Дублирующийся NpcId '{npcId}'.", this);
        }

        private void SubscribeToTime()
        {
            if (_subscribed || timeService == null)
                return;

            timeService.OnMinuteChanged += OnMinuteChanged;
            _subscribed = true;
        }

        private void UnsubscribeFromTime()
        {
            if (!_subscribed || timeService == null)
                return;

            timeService.OnMinuteChanged -= OnMinuteChanged;
            _subscribed = false;
        }

        private void OnMinuteChanged(int minuteOfDay)
        {
            EvaluateSchedule(false);
        }

        private void EvaluateSchedule(bool force)
        {
            if (_preparingDialogue || currentState == RuntimeState.Dialogue)
                return;

            // Accelerated game time can tick several times before the chair has finished moving.
            if (!force && currentState == RuntimeState.StandingUp)
                return;

            if (schedule == null || timeService == null || pointRegistry == null)
            {
                SetBlocked("Не назначены schedule, GameTimeService или NPCPointRegistry.");
                return;
            }

            int minute = timeService.MinuteOfDay;
            NPCScheduleEntry scheduledNow = schedule.GetCurrentEntry(minute);

            if (_travellingEarly)
            {
                if (_activeEntry != null && _activeEntry.ContainsMinute(minute))
                {
                    _travellingEarly = false;
                    if (currentState == RuntimeState.WaitingForStart)
                        PerformActiveAction();
                }
                else if (!force)
                {
                    return;
                }
            }

            if (force || _activeEntry != scheduledNow)
            {
                RequestEntry(scheduledNow, false);
                return;
            }

            NPCScheduleEntry next = schedule.GetNextEntry(minute);
            if (next != null && next != _activeEntry && ShouldDepartNow(next, minute))
                RequestEntry(next, true);
        }

        private bool ShouldDepartNow(NPCScheduleEntry next, int minuteOfDay)
        {
            if (!TryCalculatePath(next, false, out NavMeshPath path, out _, out _, out _, out _))
                return false;

            float distance = GetPathLength(path);
            float speed = next.MovementPace == NPCMovementPace.Run ? runSpeed : walkSpeed;
            float travelGameMinutes = GetTravelGameMinutes(distance, speed);
            int minutesUntilStart = NPCScheduleSO.GetMinutesUntilStart(next, minuteOfDay);
            return minutesUntilStart <= Mathf.CeilToInt(travelGameMinutes);
        }

        private void RequestEntry(NPCScheduleEntry entry, bool travellingEarly)
        {
            if (entry == null)
            {
                SetBlocked("Расписание не вернуло действие.");
                return;
            }

            StopAllCoroutines();

            if (_reservedSeat != null && (!_agent.enabled || currentState == RuntimeState.Sitting || currentState == RuntimeState.SittingDown))
            {
                StartCoroutine(StandThenStart(entry, travellingEarly));
                return;
            }

            CleanupCurrentAction();
            StartEntry(entry, travellingEarly);
        }

        private IEnumerator StandThenStart(NPCScheduleEntry entry, bool travellingEarly)
        {
            yield return LeaveSeat();
            StartEntry(entry, travellingEarly);
        }

        private IEnumerator LeaveSeat()
        {
            currentState = RuntimeState.StandingUp;
            NPCSeat seat = _reservedSeat;
            if (seat.Slides)
            {
                // The imported stand clip puts the feet below the floor; blend to standing instead.
                animatorDriver?.SetActivity(NPCActionType.Idle);
                yield return seat.Slide(true, transform);
            }
            else
            {
                animatorDriver?.BeginStand();
                if (standTransitionDuration > 0f)
                    yield return new WaitForSeconds(standTransitionDuration);
            }

            animatorDriver?.SetSitting(false);
            RestoreAgentAtSeatApproach();
            if (seat != null && seat.Slides)
                yield return seat.Slide(false);
            ReleaseSeat();
        }

        private void CleanupCurrentAction()
        {
            RestoreSleepApproach();
            animatorDriver?.SetSitting(false);
            ReleaseSeat();

            if (_agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }
        }

        private void StartEntry(NPCScheduleEntry entry, bool travellingEarly)
        {
            _activeEntry = entry;
            _travellingEarly = travellingEarly;
            currentAction = entry.Action;
            currentPace = entry.MovementPace;
            blockedReason = string.Empty;

            if (!TryCalculatePath(entry, true, out NavMeshPath path, out Quaternion targetRotation, out float arrivalRadius, out bool alignRotation, out string targetId))
            {
                SetBlocked($"Цель действия {entry.Action} недоступна.");
                return;
            }

            _targetRotation = targetRotation;
            _alignRotationOnArrival = alignRotation;
            currentTargetId = targetId;

            float pathLength = GetPathLength(path);
            _agent.speed = SelectTravelSpeed(entry, pathLength);
            _agent.stoppingDistance = Mathf.Max(0.05f, arrivalRadius);
            _agent.isStopped = false;
            _agent.SetPath(path);
            currentState = RuntimeState.Travelling;
            animatorDriver?.BeginTravel();
        }

        private float SelectTravelSpeed(NPCScheduleEntry entry, float pathLength)
        {
            if (entry.MovementPace == NPCMovementPace.Run)
                return runSpeed;
            if (entry.MovementPace == NPCMovementPace.Walk)
                return walkSpeed;

            int minutesUntilStart = timeService != null
                ? NPCScheduleSO.GetMinutesUntilStart(entry, timeService.MinuteOfDay)
                : 0;
            float walkMinutes = GetTravelGameMinutes(pathLength, walkSpeed);
            return minutesUntilStart < walkMinutes ? runSpeed : walkSpeed;
        }

        private bool TryCalculatePath(
            NPCScheduleEntry entry,
            bool reserveSeat,
            out NavMeshPath path,
            out Quaternion targetRotation,
            out float arrivalRadius,
            out bool alignRotation,
            out string targetId)
        {
            path = new NavMeshPath();
            targetRotation = transform.rotation;
            arrivalRadius = defaultArrivalRadius;
            alignRotation = true;
            targetId = string.Empty;

            bool lookAheadFromSeat = !reserveSeat && !_agent.enabled && _reservedSeat != null && _reservedSeat.ApproachPoint != null;
            if (!lookAheadFromSeat && !EnsureAgentOnNavMesh())
                return false;

            Vector3 rawDestination;
            if (entry.UsesSeat)
            {
                NPCSeat seat;
                bool found = reserveSeat
                    ? pointRegistry.TryReserveSeat(entry.SeatGroupId, entry.PreferredSeatId, this, out seat)
                    : pointRegistry.TryGetAvailableSeat(entry.SeatGroupId, entry.PreferredSeatId, out seat);

                if (!found || seat == null || seat.ApproachPoint == null || seat.SitPose == null)
                    return false;

                if (reserveSeat)
                    _reservedSeat = seat;

                rawDestination = seat.ApproachPoint.position;
                targetRotation = seat.ApproachPoint.rotation;
                targetId = seat.SeatId;
            }
            else
            {
                if (!pointRegistry.TryGetPoint(entry.PointId, out NPCSchedulePoint point) || point == null)
                    return false;

                rawDestination = point.transform.position;
                targetRotation = point.transform.rotation;
                arrivalRadius = point.ArrivalRadius;
                alignRotation = point.AlignRotationOnArrival;
                targetId = point.PointId;
            }

            if (!NavMesh.SamplePosition(rawDestination, out NavMeshHit hit, 1.5f, _agent.areaMask))
            {
                if (reserveSeat)
                    ReleaseSeat();
                return false;
            }

            bool hasPath;
            if (lookAheadFromSeat)
            {
                // Re-enabling the agent to forecast a route snaps the seated NPC off its pose.
                var filter = new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = _agent.areaMask };
                hasPath = NavMesh.SamplePosition(_reservedSeat.ApproachPoint.position, out NavMeshHit origin, 1.5f, filter)
                    && NavMesh.CalculatePath(origin.position, hit.position, filter, path);
            }
            else
                hasPath = _agent.CalculatePath(hit.position, path);

            if (!hasPath || path.status != NavMeshPathStatus.PathComplete)
            {
                if (reserveSeat)
                    ReleaseSeat();
                return false;
            }

            return true;
        }

        private bool EnsureAgentOnNavMesh()
        {
            if (!_agent.enabled)
                _agent.enabled = true;

            if (_agent.isOnNavMesh)
                return true;

            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, _agent.areaMask))
                return false;

            transform.position = hit.position;
            return _agent.Warp(hit.position);
        }

        private void UpdateTravel()
        {
            if (!_agent.enabled || !_agent.isOnNavMesh || _agent.pathPending)
                return;

            if (_agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                SetBlocked($"NavMesh вернул {_agent.pathStatus} для цели '{currentTargetId}'.");
                return;
            }

            if (_agent.remainingDistance > _agent.stoppingDistance)
                return;

            _agent.isStopped = true;
            _agent.ResetPath();
            StartCoroutine(CompleteArrival());
        }

        private IEnumerator CompleteArrival()
        {
            currentState = RuntimeState.PerformingAction;

            if (_alignRotationOnArrival)
                yield return RotateTowards(_targetRotation);

            if (_travellingEarly && _activeEntry != null && !_activeEntry.ContainsMinute(timeService.MinuteOfDay))
            {
                currentState = RuntimeState.WaitingForStart;
                animatorDriver?.SetMovementSpeed(0f, runSpeed);
                yield break;
            }

            _travellingEarly = false;
            PerformActiveAction();
        }

        private void PerformActiveAction()
        {
            if (_activeEntry == null)
                return;

            currentAction = _activeEntry.Action;

            if (currentAction == NPCActionType.Sit)
            {
                StartCoroutine(SitDown());
                return;
            }

            if (currentAction == NPCActionType.Sleep)
            {
                if (pointRegistry.TryGetPoint(_activeEntry.PointId, out NPCSchedulePoint point) && point != null && point.SleepPose != null)
                {
                    _agent.updatePosition = false;
                    _sleepingAtPose = true;
                    transform.SetPositionAndRotation(point.SleepPose.position, point.SleepPose.rotation);
                }
                animatorDriver?.SetSleeping(true, _sleepingAtPose);
            }
            else if (currentAction == NPCActionType.Talk)
                animatorDriver?.BeginTalk();
            else
                animatorDriver?.SetActivity(currentAction);

            currentState = RuntimeState.PerformingAction;
        }

        private IEnumerator SitDown()
        {
            if (_reservedSeat == null || _reservedSeat.SitPose == null)
            {
                SetBlocked("Зарезервированный стул исчез до посадки.");
                yield break;
            }

            currentState = RuntimeState.SittingDown;
            if (_agent.enabled)
                _agent.enabled = false;

            NPCSeat seat = _reservedSeat;
            yield return seat.Slide(true);
            if (seat == null || seat.SitPose == null)
            {
                SetBlocked("Зарезервированный стул исчез до посадки.");
                yield break;
            }
            yield return AlignToPose(seat.SitPose);
            animatorDriver?.BeginSit();

            if (sitTransitionDuration > 0f)
                yield return new WaitForSeconds(sitTransitionDuration);

            animatorDriver?.SetSitting(true);
            if (seat != null)
                yield return seat.Slide(false, transform);
            currentState = RuntimeState.Sitting;
        }

        private IEnumerator AlignToPose(Transform pose)
        {
            if (poseAlignmentDuration <= 0f)
            {
                transform.SetPositionAndRotation(pose.position, pose.rotation);
                yield break;
            }

            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            float elapsed = 0f;

            while (elapsed < poseAlignmentDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / poseAlignmentDuration);
                transform.SetPositionAndRotation(
                    Vector3.Lerp(startPosition, pose.position, t),
                    Quaternion.Slerp(startRotation, pose.rotation, t));
                yield return null;
            }
        }

        private IEnumerator RotateTowards(Quaternion targetRotation)
        {
            while (Quaternion.Angle(transform.rotation, targetRotation) > 1f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
                yield return null;
            }

            transform.rotation = targetRotation;
        }

        private void RestoreSleepApproach()
        {
            if (!_sleepingAtPose)
                return;

            _sleepingAtPose = false;
            animatorDriver?.SetSleeping(false);
            if (_agent == null)
                return;
            if (_agent.enabled && _agent.isOnNavMesh)
                transform.position = _agent.nextPosition;
            _agent.updatePosition = true;
        }

        private void RestoreAgentAtSeatApproach()
        {
            if (_reservedSeat == null || _reservedSeat.ApproachPoint == null)
                return;

            Vector3 position = _reservedSeat.ApproachPoint.position;
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                position = hit.position;

            transform.SetPositionAndRotation(position, _reservedSeat.ApproachPoint.rotation);
            if (!_agent.enabled)
                _agent.enabled = true;
            if (_agent.isOnNavMesh)
                _agent.Warp(position);
        }

        private void SetBlocked(string reason)
        {
            StopAllCoroutines();
            RestoreSleepApproach();
            if (_reservedSeat != null && _agent != null && !_agent.enabled)
                RestoreAgentAtSeatApproach();
            ReleaseSeat();
            currentState = RuntimeState.Blocked;
            blockedReason = reason;
            _nextRetryTime = Time.time + blockedRetryInterval;

            animatorDriver?.SetSitting(false);
            animatorDriver?.SetMovementSpeed(0f, runSpeed);

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }

            Debug.LogWarning($"[NPCBrain:{npcId}] {reason}", this);
        }

        private void ReleaseSeat()
        {
            if (_reservedSeat == null)
                return;

            _reservedSeat.Release(this);
            _reservedSeat = null;
        }

        private void UpdateAnimationSpeed()
        {
            if (animatorDriver == null)
                return;

            float speed = _agent != null && _agent.enabled && _agent.isOnNavMesh
                ? _agent.velocity.magnitude
                : 0f;
            animatorDriver.SetMovementSpeed(speed, runSpeed);
        }

        private float GetTravelGameMinutes(float distance, float speed)
        {
            if (speed <= 0f || timeService == null)
                return float.PositiveInfinity;

            float realSeconds = distance / speed;
            return realSeconds / Mathf.Max(0.01f, timeService.RealSecondsPerGameMinute);
        }

        private static float GetPathLength(NavMeshPath path)
        {
            if (path == null || path.corners == null || path.corners.Length < 2)
                return 0f;

            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++)
                length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length;
        }

        private void OnValidate()
        {
            walkSpeed = Mathf.Max(0.1f, walkSpeed);
            runSpeed = Mathf.Max(walkSpeed, runSpeed);
            defaultArrivalRadius = Mathf.Max(0.05f, defaultArrivalRadius);
            rotationSpeed = Mathf.Max(0.1f, rotationSpeed);
            blockedRetryInterval = Mathf.Max(0.1f, blockedRetryInterval);
            sitTransitionDuration = Mathf.Max(0f, sitTransitionDuration);
            standTransitionDuration = Mathf.Max(0f, standTransitionDuration);
            poseAlignmentDuration = Mathf.Max(0f, poseAlignmentDuration);
        }
    }
}
