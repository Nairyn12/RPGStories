using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class LockpickingManager : MonoBehaviour
    {
        public static LockpickingManager Instance { get; private set; }

        public enum LockState { Idle, Pushing, Searching, Unlocked, Broken }

        public LockState CurrentState { get; private set; } = LockState.Idle;
        public bool IsActive => CurrentState != LockState.Idle;

        public float CurrentDepth => _currentDepth;
        public float CurrentAngle => _currentAngle;
        public float TargetDepth => _targetDepth;
        public float TargetAngle => _targetAngle;
        public float MaxDepth => maxDepth;
        public float MaxAngle => maxAngle;
        public float AngleTolerance => _angleTolerance;
        public float DangerLevel { get; private set; } = 0f;
        public float AngleDanger { get; private set; } = 0f;
        public float PressureDanger { get; private set; } = 0f;
        public float BlockedOffset => _blockedOffset;
        public float GapProgress => _gapProgress;
        public float VisualDepth => Mathf.Clamp(
            _currentDepth + _blockedOffset + _gapProgress * gapVisualAdvance, 0f, maxDepth);
        public bool IsOverGap { get; private set; } = false;

        public event Action<float> OnForwardBlocked;

        [Header("Core Settings")]
        [SerializeField] private float depthMultiplier = 1f;
        [SerializeField] private float turnMultiplier = 0.8f;

        [Header("Angle Range")]
        [SerializeField] private float maxAngle = 100f;
        [SerializeField] private float safeZoneAngle = 85f;
        [SerializeField] private float maxTargetAngle = 35f;

        [Header("Depth")]
        [SerializeField] private float maxDepth = 150f;

        [Header("Gap Progression")]
        [SerializeField] private float minAngleTolerance = 6f;
        [SerializeField] private float startGapMultiplier = 2f;
        [SerializeField] private float gapDecreasePerLevel = 1f;
        [SerializeField] private float skillBonusPerPoint = 1f;
        [SerializeField] private float minToleranceCap = 1.5f;

        [Header("Gap Push")]
        [SerializeField] private float gapPushDistance = 25f;

        [Header("Danger Zones")]
        [SerializeField] private float safePressurePercent = 0.5f;

        [Header("Pressure")]
        [SerializeField] private float maxPressureDistance = 100f;

        [Header("Speed Thresholds")]
        [SerializeField] private float breakForwardSpeed = 25f;
        [SerializeField] private float breakSidewaysSpeed = 20f;

        [Header("Skill Check")]
        [SerializeField] private bool requireSkill = false;

        [Header("Failure Delay")]
        [SerializeField] private float failureMessageDelay = 2f;

        [Header("Blocked Push Feedback")]
        [SerializeField] private float blockedPushPerUnit = 0.5f;
        [SerializeField] private float blockedMaxOffset = 8f;
        [SerializeField] private float blockedOffsetThreshold = 4f;
        [SerializeField] private float blockedRecoilSpeed = 24f;
        [SerializeField] private float blockedEventCooldown = 0.3f;

        [Header("Gap Slide Visual")]
        [SerializeField] private float gapVisualAdvance = 18f;

        private int _totalPins;
        private int _currentPin;

        private float _currentDepth;
        private float _targetDepth;
        private float _currentAngle;
        private float _targetAngle;
        private float _angleTolerance = 6f;

        private float _pinPressure = 0f;
        private float _blockedOffset = 0f;
        private float _gapProgress = 0f;
        private float _lastBlockedEventTime = -999f;

        private float _pushStartMouseY;
        private float _gapStartMouseY;
        private bool _wasOverGapLastFrame = false;

        private bool _isEnding = false;

        private Action<bool> _onComplete;
        private float _skillValue;
        private PlayerControls _controls;
        private InputAction _adjust;
        private Mouse _pressureMouse;
        private float _inputY, _mouseOffset;
        public bool UsingStick { get; private set; }

        public event Action OnStateChanged;
        public event Action<int, int> OnPinChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
            _adjust = _controls.Lockpick.Adjust;
        }

        private void OnDisable() => _adjust?.Disable();
        private void OnDestroy() => _controls?.Dispose();

        public void StartLockpick(int lockDifficulty, PlayerStats stats, Action<bool> onComplete)
        {
            _totalPins = Mathf.Clamp(lockDifficulty, 2, 8);
            _currentPin = 0;
            _onComplete = onComplete;
            _isEnding = false;
            DangerLevel = 0f;
            AngleDanger = 0f;
            PressureDanger = 0f;
            IsOverGap = false;
            _currentDepth = 0f;
            _targetDepth = 0f;
            _currentAngle = 0f;
            _blockedOffset = 0f;
            _gapProgress = 0f;
            _lastBlockedEventTime = -999f;

            _skillValue = stats != null ? stats.GetStat(StatType.LockPicking) : 0f;

            if (requireSkill && _skillValue < _totalPins)
            {
                onComplete?.Invoke(false);
                return;
            }

            if (LockpickingUI.Instance == null || ModalManager.Instance == null)
            {
                Debug.LogError("[Lockpick] Не найден LockpickingUI или ModalManager!");
                onComplete?.Invoke(false);
                return;
            }

            // Открываем окно через ModalManager
            ModalManager.Instance.OpenModal(LockpickingUI.Instance);
            if (!LockpickingUI.Instance.IsOpen)
            {
                _onComplete = null;
                onComplete?.Invoke(false);
                return;
            }

            _pressureMouse = Mouse.current;
            _inputY = _pressureMouse?.position.ReadValue().y ?? 0f;
            _mouseOffset = 0f;
            UsingStick = GamepadModalPointer.UsingGamepad;
            _adjust.Enable();
            StartNextPin();

            OnPinChanged?.Invoke(_currentPin, _totalPins);
            OnStateChanged?.Invoke();
        }

        private void StartNextPin()
        {
            _currentAngle = 0f;
            _pinPressure = 0f;
            DangerLevel = 0f;
            AngleDanger = 0f;
            PressureDanger = 0f;
            _blockedOffset = 0f;
            _gapProgress = 0f;
            IsOverGap = false;
            _wasOverGapLastFrame = false;

            int pinsRemaining = _totalPins - _currentPin;
            float remainingDistance = maxDepth - _currentDepth;

            if (pinsRemaining <= 1)
            {
                _targetDepth = maxDepth;
            }
            else
            {
                float baseStep = remainingDistance / pinsRemaining;
                float step = UnityEngine.Random.Range(baseStep * 0.75f, baseStep * 1.25f);
                _targetDepth = _currentDepth + step;
                if (_targetDepth > maxDepth) _targetDepth = maxDepth;
            }

            if (_targetDepth <= _currentDepth + 5f)
                _targetDepth = Mathf.Min(_currentDepth + 5f, maxDepth);

            float baseTol = minAngleTolerance * startGapMultiplier;
            float skillBonus = _skillValue * skillBonusPerPoint;
            float pinPenalty = _currentPin * gapDecreasePerLevel;
            _angleTolerance = Mathf.Max(minToleranceCap, baseTol + skillBonus - pinPenalty);

            float safeMaxAngle = safeZoneAngle - _angleTolerance;
            float finalMaxTargetAngle = Mathf.Min(maxTargetAngle, safeMaxAngle);
            if (finalMaxTargetAngle <= 5f) finalMaxTargetAngle = 5f;

            _targetAngle = UnityEngine.Random.Range(-finalMaxTargetAngle, finalMaxTargetAngle);

            CurrentState = LockState.Pushing;
            OnStateChanged?.Invoke();
        }

        private void Update()
        {
            if (!IsActive || CurrentState == LockState.Unlocked || CurrentState == LockState.Broken) return;
            var mouse = Mouse.current;
            var stick = _adjust.ReadValue<Vector2>();
            Vector2 physicalDelta = mouse?.delta.ReadValue() ?? Vector2.zero;
            Vector2 delta = Vector2.zero;
            if (physicalDelta.sqrMagnitude > 0.01f)
            {
                float mouseY = mouse.position.ReadValue().y;
                if (UsingStick || _pressureMouse != mouse) _mouseOffset = _inputY - (mouseY - physicalDelta.y);
                _inputY = mouseY + _mouseOffset;
                delta = physicalDelta;
                _pressureMouse = mouse;
                UsingStick = false;
            }
            else if (stick.sqrMagnitude > 0.01f)
            {
                UsingStick = true;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                delta = Vector2.Scale(stick, new Vector2(90f, 105f)) * dt;
                _inputY += delta.y;
            }

            float currentMouseY = _inputY;

            _blockedOffset = Mathf.MoveTowards(_blockedOffset, 0f, blockedRecoilSpeed * Time.unscaledDeltaTime);

            switch (CurrentState)
            {
                case LockState.Pushing: HandlePushing(delta, currentMouseY); break;
                case LockState.Searching: HandleSearching(delta, currentMouseY); break;
            }
        }

        private void HandlePushing(Vector2 delta, float currentMouseY)
        {
            if (delta.y > breakForwardSpeed) { BreakPick("Слишком сильный рывок вперёд!"); return; }

            _currentDepth += delta.y * depthMultiplier;
            if (_currentDepth < 0) _currentDepth = 0;

            if (_currentDepth >= _targetDepth)
            {
                if (_currentDepth > _targetDepth + 20f)
                {
                    BreakPick("Проскочили штифт!");
                    return;
                }

                _currentDepth = _targetDepth;
                CurrentState = LockState.Searching;

                _pushStartMouseY = currentMouseY;
                _gapStartMouseY = currentMouseY;

                OnStateChanged?.Invoke();
            }
        }

        private void HandleSearching(Vector2 delta, float currentMouseY)
        {
            if (Mathf.Abs(delta.x) > breakSidewaysSpeed) { BreakPick("Слишком резко крутанули!"); return; }

            if (currentMouseY < _pushStartMouseY)
                _pushStartMouseY = currentMouseY;
            _pinPressure = currentMouseY - _pushStartMouseY;

            _currentAngle += delta.x * turnMultiplier;
            IsOverGap = Mathf.Abs(_currentAngle - _targetAngle) <= _angleTolerance;

            // Перекрут в сторону — отдельная опасность
            AngleDanger = 0f;
            if (Mathf.Abs(_currentAngle) > safeZoneAngle)
                AngleDanger = (Mathf.Abs(_currentAngle) - safeZoneAngle) / (maxAngle - safeZoneAngle);
            AngleDanger = Mathf.Clamp01(AngleDanger);

            if (IsOverGap)
            {
                DangerLevel = 0f;
                PressureDanger = 0f;

                if (!_wasOverGapLastFrame) _gapStartMouseY = currentMouseY;
                if (currentMouseY < _gapStartMouseY) _gapStartMouseY = currentMouseY;

                float gapPushAmount = currentMouseY - _gapStartMouseY;
                _gapProgress = Mathf.Clamp01(gapPushAmount / gapPushDistance);
                _blockedOffset = 0f;

                OnStateChanged?.Invoke();

                if (gapPushAmount >= gapPushDistance)
                {
                    _currentPin++;
                    _gapProgress = 0f;

                    if (_currentPin >= _totalPins)
                    {
                        CurrentState = LockState.Unlocked;
                        OnStateChanged?.Invoke();
                        EndLockpick(true);
                    }
                    else
                    {
                        OnPinChanged?.Invoke(_currentPin, _totalPins);
                        StartNextPin();
                    }
                }

                _wasOverGapLastFrame = true;
                return;
            }

            _wasOverGapLastFrame = false;
            _gapStartMouseY = currentMouseY;
            _gapProgress = Mathf.MoveTowards(_gapProgress, 0f, 2f * Time.unscaledDeltaTime);

            // Нажим вперёд без паза: отмычка упирается, пружинит и даёт отдельный сигнал
            if (delta.y > 0.01f)
            {
                _blockedOffset = Mathf.Min(blockedMaxOffset,
                    _blockedOffset + delta.y * blockedPushPerUnit);

                if (_blockedOffset >= blockedOffsetThreshold &&
                    Time.unscaledTime - _lastBlockedEventTime >= blockedEventCooldown)
                {
                    _lastBlockedEventTime = Time.unscaledTime;
                    OnForwardBlocked?.Invoke(Mathf.Clamp01(_blockedOffset / blockedMaxOffset));
                }
            }

            float safePressure = maxPressureDistance * safePressurePercent;
            PressureDanger = 0f;
            if (_pinPressure > safePressure)
                PressureDanger = (_pinPressure - safePressure) / (maxPressureDistance - safePressure);
            PressureDanger = Mathf.Clamp01(PressureDanger);

            DangerLevel = Mathf.Max(AngleDanger, PressureDanger);
            OnStateChanged?.Invoke();

            if (DangerLevel >= 1f)
            {
                BreakPick(PressureDanger >= AngleDanger
                    ? "Отмычка не выдержала нажима вперёд!"
                    : "Отмычка не выдержала перекрута!");
            }
        }

        private void BreakPick(string reason)
        {
            if (_isEnding) return;
            _isEnding = true;

            Debug.Log($"[Lockpick] Отмычка сломалась: {reason}");
            CurrentState = LockState.Broken;
            DangerLevel = 1f;
            OnStateChanged?.Invoke();

            StartCoroutine(EndLockpickDelayed(false, failureMessageDelay));
        }

        private IEnumerator EndLockpickDelayed(bool success, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            EndLockpick(success);
        }

        private void EndLockpick(bool success)
        {
            _adjust.Disable();
            if (LockpickingUI.Instance != null && ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(LockpickingUI.Instance);

            var callback = _onComplete;
            _onComplete = null;
            callback?.Invoke(success);

            CurrentState = LockState.Idle;
            _isEnding = false;
        }

        /// <summary>Отмена без поломки отмычки: Esc или крестик. Замок остаётся запертым.</summary>
        public void CancelLockpick()
        {
            if (!IsActive || _isEnding) return;

            _isEnding = true;
            _adjust.Disable();
            CurrentState = LockState.Idle;
            DangerLevel = 0f;
            AngleDanger = 0f;
            PressureDanger = 0f;
            _blockedOffset = 0f;
            _gapProgress = 0f;

            if (LockpickingUI.Instance != null && ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(LockpickingUI.Instance);

            var callback = _onComplete;
            _onComplete = null;
            callback?.Invoke(false);

            _isEnding = false;
        }
    }
}