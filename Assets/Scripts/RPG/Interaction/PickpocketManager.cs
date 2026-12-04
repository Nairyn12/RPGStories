using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    [Serializable]
    public class PickpocketSlotState
    {
        public PlayerInventory.InventorySlot RealSlot;
        public bool IsEquipped = false;
        public bool IsRevealed = false;
        public bool IsStolen = false;
        public bool IsEmpty => RealSlot == null || RealSlot.Item == null;
    }

    public class PickpocketManager : MonoBehaviour
    {
        public static PickpocketManager Instance { get; private set; }

        public enum PickpocketState { Idle, Watching, Suspicious, Caught, Completed }

        [Header("Attention Thresholds")]
        public float SuspiciousThreshold = 50f;
        public float CriticalThreshold = 75f;

        [Header("Reveal Cost (осмотр)")]
        [Tooltip("Стоимость первого осмотра в сессии")]
        public float BaseRevealCost = 15f;
        [Tooltip("На сколько дороже каждый следующий осмотр")]
        public float RevealCostIncrement = 5f;

        [Header("Steal Cost (кража)")]
        [Tooltip("Базовый множитель (2 = удвоенная стоимость)")]
        public float StealCostMultiplier = 2f;
        [Tooltip("Стоимость за уровень сложности предмета (было 10)")]
        public float AttentionPerDifficultyLevel = 10f;
        [Tooltip("Насколько дороже каждая следующая кража в сессии")]
        public float StealCostIncrement = 5f;

        [Header("Decay")]
        public float BaseDecayRate = 1.5f;
        public float BaseTimerDuration = 8f;

        [Header("Skill Bonuses (Stealth)")]
        public float SkillDecayBonus = 0.5f;
        public float SkillTimerBonus = 0.5f;
        public float SkillCostReduction = 0.05f;

        [Header("Repeat Penalty")]
        public float RepeatPenalty = 20f;
        public float PenaltyCooldown = 120f;

        [Header("Environment (NPCs around)")]
        public float NpcScanRadius = 8f;
        public float[] NpcCountMultipliers = { 1f, 1.2f, 1.5f, 2f };

        [Header("Sleeping Bonus")]
        public float SleepingMultiplier = 0.5f;

        [Header("Floor Scaling (пол внимания)")]
        [Tooltip("На сколько растёт пол за каждое пересечение порога 50%")]
        public float FloorIncrementPerCrossing = 10f;
        [Tooltip("Максимальный пол внимания (защита от бесконечного роста)")]
        public float MaxAttentionFloor = 45f;

        public PickpocketState CurrentState { get; private set; } = PickpocketState.Idle;
        public bool IsActive => CurrentState != PickpocketState.Idle;
        public float CurrentAttention { get; private set; }
        public float AttentionFloor => _attentionFloor;
        public float TimerRemaining { get; private set; }
        public float TimerDuration { get; private set; }
        public bool IsTimerActive => CurrentState == PickpocketState.Suspicious;
        public float SkillValue { get; private set; }
        public PickpocketTarget CurrentTarget => _currentTarget;
        public IReadOnlyList<PickpocketSlotState> SessionSlots => _sessionSlots;

        private PickpocketTarget _currentTarget;
        private PlayerStats _stats;
        private PlayerInventory _inventory;
        private PlayerController _playerController;
        private float _decayRate;
        private float _attentionFloor;
        private int _thresholdCrossings;
        private int _revealCount;
        private int _stealCount;
        private Action<bool> _onComplete;
        private bool _isEnding;

        private readonly List<PickpocketSlotState> _sessionSlots = new();

        public event Action OnStateChanged;
        public event Action<PickpocketTarget> OnSessionStarted;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void StartPickpocket(PickpocketTarget target, PlayerStats stats, PlayerInventory inventory, Action<bool> onComplete)
        {
            if (target == null || IsActive) return;

            _currentTarget = target;
            _stats = stats;
            _inventory = inventory;
            _playerController = FindFirstObjectByType<PlayerController>();
            _onComplete = onComplete;
            _isEnding = false;

            SkillValue = stats != null ? stats.GetStat(StatType.Stealth) : 0;
            _decayRate = BaseDecayRate + (SkillValue * SkillDecayBonus);
            TimerDuration = BaseTimerDuration + (SkillValue * SkillTimerBonus);

            CurrentAttention = target.HasRecentAttempt(PenaltyCooldown) ? RepeatPenalty : 0f;
            if (CurrentAttention >= CriticalThreshold) CurrentAttention = CriticalThreshold - 1f;

            _attentionFloor = CurrentAttention;
            _thresholdCrossings = 0;
            _revealCount = 0;
            _stealCount = 0;

            BuildSessionSlots(target);

            CurrentState = CurrentAttention >= SuspiciousThreshold
                ? PickpocketState.Suspicious
                : PickpocketState.Watching;
            if (CurrentState == PickpocketState.Suspicious) TimerRemaining = TimerDuration;

            if (_playerController != null) _playerController.enabled = false;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (PickpocketUI.Instance != null) PickpocketUI.Instance.Show();

            OnSessionStarted?.Invoke(target);
            OnStateChanged?.Invoke();

            Debug.Log($"[Pickpocket] Старт. Слотов: {_sessionSlots.Count} (реальных: {target.PocketItems.Count + target.EquippedItems.Count}). Стартовое внимание: {CurrentAttention:F1}%");
        }

        private void BuildSessionSlots(PickpocketTarget target)
        {
            _sessionSlots.Clear();

            foreach (var slot in target.PocketItems)
                if (slot != null && slot.Item != null)
                    _sessionSlots.Add(new PickpocketSlotState { RealSlot = slot, IsEquipped = false });

            foreach (var slot in target.EquippedItems)
                if (slot != null && slot.Item != null)
                    _sessionSlots.Add(new PickpocketSlotState { RealSlot = slot, IsEquipped = true });

            // Каждому реальному слоту — один пустой
            int realCount = _sessionSlots.Count;
            for (int i = 0; i < realCount; i++)
                _sessionSlots.Add(new PickpocketSlotState { RealSlot = null, IsEquipped = false });

            // Перемешиваем всё (Fisher-Yates)
            for (int i = _sessionSlots.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                var tmp = _sessionSlots[i];
                _sessionSlots[i] = _sessionSlots[j];
                _sessionSlots[j] = tmp;
            }
        }

        private void Update()
        {
            if (!IsActive || _isEnding) return;

            if (CurrentState != PickpocketState.Caught)
            {
                CurrentAttention -= _decayRate * Time.unscaledDeltaTime;
                CurrentAttention = Mathf.Max(_attentionFloor, CurrentAttention);
            }

            if (IsTimerActive)
            {
                TimerRemaining -= Time.unscaledDeltaTime;
                if (TimerRemaining <= 0f) { CatchPlayer("Таймер истёк"); return; }
            }

            // Пересечение порога 50%
            if (CurrentAttention >= SuspiciousThreshold && CurrentState == PickpocketState.Watching)
            {
                _thresholdCrossings++;
                float newFloor = _thresholdCrossings * FloorIncrementPerCrossing;
                _attentionFloor = Mathf.Min(MaxAttentionFloor, Mathf.Max(_attentionFloor, newFloor));

                CurrentState = PickpocketState.Suspicious;
                TimerRemaining = TimerDuration;
                Debug.Log($"[Pickpocket] Порог 50% пересечён ({_thresholdCrossings}). Пол внимания: {_attentionFloor}%");
                OnStateChanged?.Invoke();
            }
            else if (CurrentAttention < SuspiciousThreshold && CurrentState == PickpocketState.Suspicious)
            {
                CurrentState = PickpocketState.Watching;
                OnStateChanged?.Invoke();
            }

            OnStateChanged?.Invoke();
        }

        public bool IsCaught => CurrentState == PickpocketState.Caught;

        public void ExitByUser()
        {
            // Если поймали — это провал, иначе успех
            EndSession(!IsCaught);
        }

        public bool TryRevealSlot(PickpocketSlotState state)
        {
            if (!IsActive || state == null || state.IsRevealed || state.IsStolen) return false;
            if (CurrentState == PickpocketState.Caught) return false;

            // 🛠 Стоимость растёт с каждым осмотром: 15, 20, 25...
            float cost = BaseRevealCost + (_revealCount * RevealCostIncrement);
            cost *= (1f - SkillValue * SkillCostReduction);
            cost *= ComputeEnvironmentMultiplier();
            if (_currentTarget.IsSleeping) cost *= SleepingMultiplier;
            cost = Mathf.Max(0.5f, cost);

            float newAttention = CurrentAttention + cost;
            if (newAttention >= CriticalThreshold) { CatchPlayer("Внимание критично при осмотре"); return false; }

            CurrentAttention = newAttention;
            _revealCount++;
            state.IsRevealed = true;

            OnStateChanged?.Invoke();
            Debug.Log($"[Pickpocket] Осмотр #{_revealCount}. {(state.IsEmpty ? "Пусто" : state.RealSlot.Item.ItemName)}. Внимание: {CurrentAttention:F1}%");
            return true;
        }

        public bool TryStealSlot(PickpocketSlotState state)
        {
            if (!IsActive || state == null || !state.IsRevealed || state.IsEmpty || state.IsStolen) return false;
            if (CurrentState == PickpocketState.Caught) return false;

            // 🛠 База × 2 + 5 за каждую следующую кражу
            float baseCost = state.RealSlot.Item.PickpocketDifficulty * AttentionPerDifficultyLevel * StealCostMultiplier;
            float cost = baseCost + (_stealCount * StealCostIncrement);
            cost *= (1f - SkillValue * SkillCostReduction);
            cost *= ComputeEnvironmentMultiplier();
            if (_currentTarget.IsSleeping) cost *= SleepingMultiplier;
            cost = Mathf.Max(1f, cost);

            float newAttention = CurrentAttention + cost;
            if (newAttention >= CriticalThreshold) { CatchPlayer("Внимание критично при краже"); return false; }

            CurrentAttention = newAttention;
            _stealCount++;

            _inventory.AddItem(state.RealSlot.Item, state.RealSlot.Amount);
            _currentTarget.RemoveItem(state.RealSlot, state.RealSlot.Amount);
            state.IsStolen = true;

            OnStateChanged?.Invoke();
            Debug.Log($"[Pickpocket] Кража #{_stealCount}: {state.RealSlot.Item.ItemName}. Внимание: {CurrentAttention:F1}%");
            return true;
        }

        private float ComputeEnvironmentMultiplier()
        {
            if (_currentTarget == null) return 1f;
            int count = 0;
            var all = FindObjectsByType<PickpocketTarget>(FindObjectsSortMode.None);
            foreach (var t in all)
            {
                if (t == _currentTarget) continue;
                if (Vector3.Distance(t.transform.position, _currentTarget.transform.position) <= NpcScanRadius) count++;
            }
            if (NpcCountMultipliers == null || NpcCountMultipliers.Length == 0) return 1f;
            return NpcCountMultipliers[Mathf.Min(count, NpcCountMultipliers.Length - 1)];
        }

        private void CatchPlayer(string reason)
        {
            if (_isEnding) return;
            _isEnding = true;
            Debug.Log($"[Pickpocket] ПОПАЛСЯ! {reason}");
            CurrentState = PickpocketState.Caught;
            OnStateChanged?.Invoke();
            StartCoroutine(EndAfterDelay(1.5f)); // 🛠 было 2f
        }

        private IEnumerator EndAfterDelay(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            EndSession(false);
        }

        public void EndSession(bool success)
        {
            if (!IsActive) return;

            if (_currentTarget != null) _currentTarget.LastPickpocketEndTime = Time.time;
            _currentTarget = null;
            _sessionSlots.Clear();
            CurrentState = PickpocketState.Idle;
            CurrentAttention = 0f;
            _attentionFloor = 0f;
            _thresholdCrossings = 0;
            _revealCount = 0;
            _stealCount = 0;

            if (_playerController != null) _playerController.enabled = true;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (PickpocketUI.Instance != null) PickpocketUI.Instance.Hide();

            _onComplete?.Invoke(success);
            _isEnding = false;
        }
    }
}