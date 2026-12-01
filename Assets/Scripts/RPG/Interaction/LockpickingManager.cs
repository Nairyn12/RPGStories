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

        [Tooltip("Чувствительность мыши по горизонтали (скорость вращения отмычки)")]
        [SerializeField] private float turnMultiplier = 0.8f;

        [Header("Angle Range (расширенный диапазон)")]
        [Tooltip("Максимальный угол вращения отмычки (было 90, стало 100)")]
        [SerializeField] private float maxAngle = 100f;

        [Tooltip("С какого угла начинается зона вибрации (по умолчанию 85)")]
        [SerializeField] private float safeZoneAngle = 85f;

        [Tooltip("Максимальный угол, на котором может быть паз (в градусах от центра)")]
        [SerializeField] private float maxTargetAngle = 35f;

        [Header("Depth")]
        [SerializeField] private float maxDepth = 150f;

        [Header("Gap Progression (прогрессия паза)")]
        [Tooltip("Базовый допуск паза на минимальном навыке (в градусах)")]
        [SerializeField] private float minAngleTolerance = 6f;

        [Tooltip("Во сколько раз первый штифт шире (2 = в два раза)")]
        [SerializeField] private float startGapMultiplier = 2f;

        [Tooltip("На сколько градусов уменьшается паз с каждым новым штифтом")]
        [SerializeField] private float gapDecreasePerLevel = 1f;

        [Tooltip("На сколько градусов увеличивается паз за каждый уровень навыка взлома")]
        [SerializeField] private float skillBonusPerPoint = 1f;

        [Tooltip("Минимально допустимый паз (защита от невидимого паза)")]
        [SerializeField] private float minToleranceCap = 1.5f;

        [Header("Gap Push Settings")]
        [SerializeField] private float gapPushDistance = 25f;

        [Header("Danger Zones (Warning only near the end)")]
        [Tooltip("До этого % от maxPressure опасность НЕ показывается")]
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
        private float _skillValue = 0f; // 🛠 Храним навык для пересчёта при новом штифте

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
            _currentDepth = 0f; // 🛠 КРИТИЧНЫЙ ФИКС: сбрасываем глубину
            _totalPins = Mathf.Clamp(lockDifficulty, 2, 8);
            _currentPin = 0;           
            _onComplete = onComplete;
            _isEnding = false;
            DangerLevel = 0f;
            IsOverGap = false;

            _skillValue = stats != null ? stats.GetStat(StatType.Stealth) : 0f;

            if (requireSkill && _skillValue < _totalPins)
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
            // 🛠 НЕ сбрасываем _currentDepth - отмычка продолжает путь вглубь

            _currentAngle = 0f;
            _pinPressure = 0f;
            DangerLevel = 0f;
            IsOverGap = false;
            _wasOverGapLastFrame = false;

            int pinsRemaining = _totalPins - _currentPin;
            float remainingDistance = maxDepth - _currentDepth;

            if (pinsRemaining <= 1)
            {
                // Последний штифт - идем до максимума
                _targetDepth = maxDepth;
            }
            else
            {
                // Равномерное распределение: каждый штифт съедает 1/pinsRemaining от остатка
                float baseStep = remainingDistance / pinsRemaining;
                float step = UnityEngine.Random.Range(baseStep * 0.75f, baseStep * 1.25f);
                _targetDepth = _currentDepth + step;

                if (_targetDepth > maxDepth) _targetDepth = maxDepth;
            }

            // 🛠 Защита: цель ОБЯЗАТЕЛЬНО должна быть впереди
            if (_targetDepth <= _currentDepth + 5f)
            {
                _targetDepth = Mathf.Min(_currentDepth + 5f, maxDepth);
            }

            // Логируем для отладки (можно удалить позже)
            Debug.Log($"[Lockpick] Штифт {_currentPin + 1}/{_totalPins}: глубина {_currentDepth:F1} → {_targetDepth:F1}");

            // Расчёт допуска паза (без изменений)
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