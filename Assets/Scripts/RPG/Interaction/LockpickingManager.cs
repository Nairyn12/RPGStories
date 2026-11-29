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
        public bool IsOverGap { get; private set; } = false;

        [Header("Core Settings")]
        [SerializeField] private float depthMultiplier = 1f;
        [SerializeField] private float turnMultiplier = 1.5f;

        [Header("Difficulty & Tolerance")]
        [SerializeField] private float maxAngle = 90f;
        [SerializeField] private float maxDepth = 150f;
        [SerializeField] private float maxTargetAngle = 25f;

        [Header("Gap Push Settings")]
        [SerializeField] private float gapPushDistance = 25f;

        [Header("Danger Zones (Warning only near the end)")]
        [Tooltip("Квадрат начнет мигать только за 15 градусов до поломки")]
        [SerializeField] private float safeZoneAngle = 75f;

        [Tooltip("До этого % от maxPressure опасность НЕ показывается (0.5 = половина пути)")]
        [SerializeField] private float safePressurePercent = 0.5f;

        [Header("Pressure Settings")]
        [Tooltip("Сколько пикселей мыши вверх можно сдвинуть до поломки")]
        [SerializeField] private float maxPressureDistance = 100f;

        [Header("Speed Thresholds (Break if exceeded)")]
        [SerializeField] private float breakForwardSpeed = 25f;
        [SerializeField] private float breakSidewaysSpeed = 20f;

        [Header("Skill Check")]
        [SerializeField] private bool requireSkill = false;

        [Header("Failure Delay")]
        [SerializeField] private float failureMessageDelay = 2f;

        [Header("UI Panels To Hide")]
        [SerializeField] private GameObject playerHUD;
        [SerializeField] private GameObject hotbarPanel;

        private int _totalPins;
        private int _currentPin;

        private float _currentDepth;
        private float _targetDepth;
        private float _currentAngle;
        private float _targetAngle;
        private float _angleTolerance = 6f;

        private float _pinPressure = 0f;

        private float _pushStartMouseY;
        private float _gapStartMouseY;
        private bool _wasOverGapLastFrame = false;

        private bool _isEnding = false;

        private Action<bool> _onComplete;
        private PlayerController _playerController;

        public event Action OnStateChanged;
        public event Action<int, int> OnPinChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void StartLockpick(int lockDifficulty, PlayerStats stats, Action<bool> onComplete)
        {
            _totalPins = Mathf.Clamp(lockDifficulty, 2, 8);
            _currentPin = 0;
            _onComplete = onComplete;
            _isEnding = false;
            DangerLevel = 0f;
            IsOverGap = false;

            float skill = stats != null ? stats.GetStat(StatType.Stealth) : 0;
            _angleTolerance = Mathf.Lerp(6f, 16f, Mathf.Clamp01(skill / 10f));
            breakSidewaysSpeed = Mathf.Lerp(10f, 25f, Mathf.Clamp01(skill / 10f));

            if (requireSkill && skill < _totalPins)
            {
                onComplete?.Invoke(false);
                ResetToGame();
                return;
            }

            _playerController = FindFirstObjectByType<PlayerController>();
            if (_playerController != null) _playerController.enabled = false;

            StartNextPin();

            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (LockpickingUI.Instance != null) LockpickingUI.Instance.Show();
            if (playerHUD != null) playerHUD.SetActive(false);
            if (hotbarPanel != null) hotbarPanel.SetActive(false);

            OnPinChanged?.Invoke(_currentPin, _totalPins);
            OnStateChanged?.Invoke();
        }

        private void StartNextPin()
        {
            _currentDepth = 0f;
            _currentAngle = 0f;
            _pinPressure = 0f;
            DangerLevel = 0f;
            IsOverGap = false;
            _wasOverGapLastFrame = false;

            _targetDepth = UnityEngine.Random.Range(40f, maxDepth);
            _targetAngle = UnityEngine.Random.Range(-maxTargetAngle, maxTargetAngle);

            CurrentState = LockState.Pushing;
            OnStateChanged?.Invoke();
        }

        private void Update()
        {
            if (!IsActive || CurrentState == LockState.Unlocked || CurrentState == LockState.Broken) return;
            if (Mouse.current == null) return;

            Vector2 delta = Mouse.current.delta.ReadValue();
            float currentMouseY = Mouse.current.position.ReadValue().y;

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

            // Логика давления на основе абсолютной позиции мыши
            if (currentMouseY < _pushStartMouseY)
            {
                _pushStartMouseY = currentMouseY;
            }
            _pinPressure = currentMouseY - _pushStartMouseY;

            _currentAngle += delta.x * turnMultiplier;
            IsOverGap = Mathf.Abs(_currentAngle - _targetAngle) <= _angleTolerance;

            if (IsOverGap)
            {
                DangerLevel = 0f;

                if (!_wasOverGapLastFrame) _gapStartMouseY = currentMouseY;
                if (currentMouseY < _gapStartMouseY) _gapStartMouseY = currentMouseY;

                float gapPushAmount = currentMouseY - _gapStartMouseY;
                OnStateChanged?.Invoke();

                if (gapPushAmount >= gapPushDistance)
                {
                    _currentPin++;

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

            float angleDanger = 0f;
            if (Mathf.Abs(_currentAngle) > safeZoneAngle)
            {
                angleDanger = (Mathf.Abs(_currentAngle) - safeZoneAngle) / (maxAngle - safeZoneAngle);
            }

            float pressureDanger = 0f;
            float safePressure = maxPressureDistance * safePressurePercent;
            if (_pinPressure > safePressure)
            {
                pressureDanger = (_pinPressure - safePressure) / (maxPressureDistance - safePressure);
            }

            DangerLevel = Mathf.Clamp01(Mathf.Max(angleDanger, pressureDanger));
            OnStateChanged?.Invoke();

            if (DangerLevel >= 1f)
            {
                BreakPick("Отмычка не выдержала нажима!");
                return;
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
            ResetToGame();
            _onComplete?.Invoke(success);
            CurrentState = LockState.Idle;
            _isEnding = false;
        }

        private void ResetToGame()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (_playerController != null) _playerController.enabled = true;
            if (LockpickingUI.Instance != null) LockpickingUI.Instance.Hide();

            if (playerHUD != null) playerHUD.SetActive(true);
            if (hotbarPanel != null) hotbarPanel.SetActive(true);
        }
    }
}