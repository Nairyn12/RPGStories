using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.RPG
{
    [Serializable]
    public class PickpocketSlotState
    {
        public ContainerSlot RealSlot;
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

        [Header("Reveal Cost")]
        public float BaseRevealCost = 15f;
        public float RevealCostIncrement = 5f;

        [Header("Steal Cost")]
        public float StealCostMultiplier = 2f;
        public float AttentionPerDifficultyLevel = 10f;
        public float StealCostIncrement = 5f;

        [Header("Plant Cost")]
        public float plantAttentionMultiplier = 1.5f;

        [Header("Decay")]
        public float BaseDecayRate = 1.5f;
        public float BaseTimerDuration = 8f;

        [Header("Skill Bonuses")]
        public float SkillDecayBonus = 0.5f;
        public float SkillTimerBonus = 0.5f;
        public float SkillCostReduction = 0.05f;

        [Header("Penalty Settings")]
        public float PenaltyOnCleanExit = 10f;
        public float PenaltyOnSuspiciousExit = 20f;
        public float PenaltyOnCaught = 50f;

        [Header("Environment")]
        public float NpcScanRadius = 8f;
        public float[] NpcCountMultipliers = { 1f, 1.2f, 1.5f, 2f };

        [Header("Sleeping Bonus")]
        public float SleepingMultiplier = 0.5f;

        [Header("Floor Scaling")]
        public float FloorIncrementPerCrossing = 10f;
        public float MaxAttentionFloor = 45f;

        public PickpocketState CurrentState { get; private set; } = PickpocketState.Idle;
        public bool IsActive => CurrentState != PickpocketState.Idle;
        public bool IsCaught => CurrentState == PickpocketState.Caught;
        public float CurrentAttention { get; private set; }
        public float AttentionFloor => _attentionFloor;
        public float TimerRemaining { get; private set; }
        public float TimerDuration { get; private set; }
        public bool IsTimerActive => CurrentState == PickpocketState.Suspicious;
        public float SkillValue { get; private set; }
        public PickpocketInfo CurrentTarget => _currentTarget;
        public IReadOnlyList<PickpocketSlotState> SessionSlots => _sessionSlots;

        private class Transaction
        {
            public ContainerSlot Slot;
            public bool IsStolen;
        }
        private List<Transaction> _transactions = new();

        private PickpocketInfo _currentTarget;
        private ContainerBase _container;
        private PlayerStats _stats;
        private PlayerInventory _inventory;
        private float _decayRate;
        private float _attentionFloor;
        private float _environmentMultiplier = 1f;
        private int _thresholdCrossings;
        private int _revealCount;
        private int _stealCount;
        private float _maxAttentionThisSession; // 🛠 Трекинг максимального внимания
        private Action<bool> _onComplete;
        private bool _isEnding;

        private readonly List<PickpocketSlotState> _sessionSlots = new();

        public event Action OnStateChanged;
        public event Action<PickpocketInfo> OnSessionStarted;
        public event Action<string> OnActionFailed;
        public event Action<string> OnCaught;

        public float SuspicionThreshold => SuspiciousThreshold;
        public float CriticalAttentionThreshold => CriticalThreshold;
        public float EnvironmentMultiplier => _environmentMultiplier;
        public float ExpectedExitPenalty => _maxAttentionThisSession >= SuspiciousThreshold
            ? PenaltyOnSuspiciousExit
            : PenaltyOnCleanExit;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void StartPickpocket(PickpocketInfo target, PlayerStats stats, PlayerInventory inventory, Action<bool> onComplete)
        {
            if (target == null || IsActive) return;

            _currentTarget = target;
            _container = target.Container;
            _stats = stats;
            _inventory = inventory;
            _onComplete = onComplete;
            _isEnding = false;

            // 🛠 Обновляем затухание штрафа перед стартом
            _currentTarget.UpdatePenaltyDecay();
            // 🛠 Схлопываем стаки в контейнере перед генерацией слотов
            _container.ConsolidateStacks();
            _environmentMultiplier = ComputeEnvironmentMultiplier();

            SkillValue = stats != null ? stats.GetStat(StatType.Stealth) : 0;
            _decayRate = BaseDecayRate + (SkillValue * SkillDecayBonus);
            TimerDuration = BaseTimerDuration + (SkillValue * SkillTimerBonus);

            // 🛠 Стартовое внимание берем из PenaltyLevel
            CurrentAttention = _currentTarget.PenaltyLevel;
            _maxAttentionThisSession = CurrentAttention;

            if (CurrentAttention >= CriticalThreshold) CurrentAttention = CriticalThreshold - 1f;

            _attentionFloor = CurrentAttention;
            _thresholdCrossings = 0;
            _revealCount = 0;
            _stealCount = 0;
            _transactions.Clear();

            BuildSessionSlots();

            CurrentState = CurrentAttention >= SuspiciousThreshold
                ? PickpocketState.Suspicious
                : PickpocketState.Watching;
            if (CurrentState == PickpocketState.Suspicious) TimerRemaining = TimerDuration;

            if (ModalManager.Instance != null && PickpocketUI.Instance != null)
                ModalManager.Instance.OpenModal(PickpocketUI.Instance);

            OnSessionStarted?.Invoke(target);
            OnStateChanged?.Invoke();
        }

        private void BuildSessionSlots()
        {
            _sessionSlots.Clear();

            var stealable = _currentTarget.GetStealableSlots();
            var equipped = _currentTarget.GetEquippedSlots();

            foreach (var s in stealable)
                _sessionSlots.Add(new PickpocketSlotState { RealSlot = s, IsEquipped = false });

            foreach (var s in equipped)
                _sessionSlots.Add(new PickpocketSlotState { RealSlot = s, IsEquipped = true });

            int realCount = _sessionSlots.Count;
            for (int i = 0; i < realCount; i++)
                _sessionSlots.Add(new PickpocketSlotState { RealSlot = null, IsEquipped = false });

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

                // 🛠 Обновляем максимальное внимание за сессию
                if (CurrentAttention > _maxAttentionThisSession)
                    _maxAttentionThisSession = CurrentAttention;
            }

            if (IsTimerActive)
            {
                TimerRemaining -= Time.unscaledDeltaTime;
                if (TimerRemaining <= 0f) { CatchPlayer("Таймер истёк"); return; }
            }

            if (CurrentAttention >= SuspiciousThreshold && CurrentState == PickpocketState.Watching)
            {
                _thresholdCrossings++;
                float newFloor = _thresholdCrossings * FloorIncrementPerCrossing;
                _attentionFloor = Mathf.Min(MaxAttentionFloor, Mathf.Max(_attentionFloor, newFloor));
                CurrentState = PickpocketState.Suspicious;
                TimerRemaining = TimerDuration;
                OnStateChanged?.Invoke();
            }
            else if (CurrentAttention < SuspiciousThreshold && CurrentState == PickpocketState.Suspicious)
            {
                CurrentState = PickpocketState.Watching;
                OnStateChanged?.Invoke();
            }

            OnStateChanged?.Invoke();
        }

        public float GetRevealCost()
        {
            float cost = BaseRevealCost + (_revealCount * RevealCostIncrement);
            cost *= (1f - SkillValue * SkillCostReduction);
            cost *= _environmentMultiplier;
            if (_currentTarget != null && _currentTarget.IsSleeping) cost *= SleepingMultiplier;
            return Mathf.Max(0.5f, cost);
        }

        public float GetStealCost(PickpocketSlotState state)
        {
            if (state == null || state.RealSlot == null || state.RealSlot.Item == null) return 0f;

            float baseCost = state.RealSlot.Item.PickpocketDifficulty *
                             AttentionPerDifficultyLevel * StealCostMultiplier;
            float cost = baseCost + (_stealCount * StealCostIncrement);
            cost *= (1f - SkillValue * SkillCostReduction);
            cost *= _environmentMultiplier;
            if (_currentTarget != null && _currentTarget.IsSleeping) cost *= SleepingMultiplier;
            return Mathf.Max(1f, cost);
        }

        public float GetPlantCost(PlayerInventory.InventorySlot playerSlot)
        {
            if (playerSlot == null || playerSlot.Item == null) return 0f;

            float cost = playerSlot.Item.PickpocketDifficulty *
                         AttentionPerDifficultyLevel * plantAttentionMultiplier;
            cost *= (1f - SkillValue * SkillCostReduction);
            cost *= _environmentMultiplier;
            if (_currentTarget != null && _currentTarget.IsSleeping) cost *= SleepingMultiplier;
            return Mathf.Max(1f, cost);
        }

        public bool WouldBeCaught(float additionalAttention)
        {
            return CurrentAttention + additionalAttention >= CriticalThreshold;
        }

        public bool TryRevealSlot(PickpocketSlotState state)
        {
            if (!IsActive || state == null || state.IsRevealed || state.IsStolen) return false;
            if (CurrentState == PickpocketState.Caught) return false;

            float cost = GetRevealCost();
            float newAttention = CurrentAttention + cost;
            if (newAttention >= CriticalThreshold)
            {
                OnActionFailed?.Invoke("Слишком рискованно: вас заметят");
                CatchPlayer("Внимание критично при осмотре");
                return false;
            }

            CurrentAttention = newAttention;
            _revealCount++;
            state.IsRevealed = true;

            OnStateChanged?.Invoke();
            return true;
        }

        public bool TryStealSlot(PickpocketSlotState state)
        {
            if (!IsActive || state == null || !state.IsRevealed || state.IsEmpty || state.IsStolen)
            {
                if (state != null && !state.IsRevealed)
                    OnActionFailed?.Invoke("Сначала обыщите этот слот");
                return false;
            }
            if (CurrentState == PickpocketState.Caught) return false;

            float cost = GetStealCost(state);
            float newAttention = CurrentAttention + cost;
            if (newAttention >= CriticalThreshold)
            {
                OnActionFailed?.Invoke("Слишком рискованно: вас заметят");
                CatchPlayer("Внимание критично при краже");
                return false;
            }

            CurrentAttention = newAttention;
            _stealCount++;

            _inventory.AddItem(state.RealSlot.Item, state.RealSlot.Amount);
            _container.RemoveItem(state.RealSlot, state.RealSlot.Amount);

            _transactions.Add(new Transaction { Slot = state.RealSlot, IsStolen = true });
            state.IsStolen = true;

            OnStateChanged?.Invoke();
            return true;
        }

        public bool TryPlantSlot(PlayerInventory.InventorySlot playerSlot, PickpocketSlotState targetSlot)
        {
            if (!IsActive || playerSlot == null || playerSlot.Item == null) return false;
            if (targetSlot == null || targetSlot.IsStolen) return false;
            if (CurrentState == PickpocketState.Caught) return false;

            if (!targetSlot.IsRevealed || !targetSlot.IsEmpty)
            {
                OnActionFailed?.Invoke("Нужен пустой раскрытый слот");
                return false;
            }

            if (targetSlot.RealSlot != null && !targetSlot.RealSlot.CanPlant)
            {
                OnActionFailed?.Invoke("Сюда нельзя подложить предмет");
                return false;
            }

            float cost = GetPlantCost(playerSlot);
            float newAttention = CurrentAttention + cost;
            if (newAttention >= CriticalThreshold)
            {
                OnActionFailed?.Invoke("Слишком рискованно: вас заметят");
                CatchPlayer("Внимание критично при подкладывании");
                return false;
            }

            CurrentAttention = newAttention;

            var newSlot = new ContainerSlot(playerSlot.Item, playerSlot.Amount);
            newSlot.CanSteal = true;
            newSlot.CanTrade = false;
            newSlot.CanLoot = true;
            newSlot.CanPlant = false;
            newSlot.IsEquipped = false;
            newSlot.WasPlanted = true;

            // 🛠 Передаем preventStacking = true
            var actualSlot = _container.AddItem(newSlot.Item, newSlot.Amount, preventStacking: true);
            actualSlot.CanSteal = true;
            actualSlot.WasPlanted = true;

            _inventory.RemoveItem(playerSlot, playerSlot.Amount);

            targetSlot.RealSlot = actualSlot;
            targetSlot.IsRevealed = true;

            _transactions.Add(new Transaction { Slot = actualSlot, IsStolen = false });

            OnStateChanged?.Invoke();
            return true;
        }

        private float ComputeEnvironmentMultiplier()
        {
            if (_currentTarget == null) return 1f;
            int count = 0;
            var all = FindObjectsByType<PickpocketInfo>(FindObjectsSortMode.None);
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

            // 🛠 При поимке штраф сразу 50
            if (_currentTarget != null) _currentTarget.SetPenalty(PenaltyOnCaught);

            CurrentState = PickpocketState.Caught;
            OnCaught?.Invoke(reason);
            OnStateChanged?.Invoke();
            StartCoroutine(EndAfterDelay(1.5f));
        }

        private IEnumerator EndAfterDelay(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            EndSession(false);
        }

        public void ExitByUser()
        {
            if (!IsActive) return;
            bool success = CurrentAttention < CriticalThreshold && CurrentState != PickpocketState.Caught;
            EndSession(success);
        }

        public void EndSession(bool success)
        {
            if (!IsActive) return;

            var finishedTarget = _currentTarget;
            var finishedContainer = _container;

            // 🛠 1. СНАЧАЛА начисляем штраф (пока _currentTarget еще существует)
            if (_currentTarget != null)
            {
                if (success) // Успешный выход
                {
                    if (_maxAttentionThisSession >= SuspiciousThreshold)
                        _currentTarget.AddPenalty(PenaltyOnSuspiciousExit); // +20
                    else
                        _currentTarget.AddPenalty(PenaltyOnCleanExit); // +10
                }
                else // Провал (если по какой-то причине не сработало в CatchPlayer)
                {
                    if (_currentTarget.PenaltyLevel < PenaltyOnCaught)
                        _currentTarget.SetPenalty(PenaltyOnCaught); // 50
                }
            }

            // 🛠 2. Откат транзакций при провале
            if (!success)
            {
                foreach (var t in _transactions)
                {
                    if (t.IsStolen)
                    {
                        var pSlot = _inventory.Slots.FirstOrDefault(s => s.Item == t.Slot.Item);
                        if (pSlot != null) _inventory.RemoveItem(pSlot, t.Slot.Amount);
                        _container.AddItem(t.Slot.Item, t.Slot.Amount);
                    }
                    else
                    {
                        _container.RemoveItem(t.Slot, t.Slot.Amount);
                        _inventory.AddItem(t.Slot.Item, t.Slot.Amount);
                    }
                }
                Debug.Log("[Pickpocket] Транзакции отменены из-за провала.");
            }

            // 🛠 3. Закрываем UI (это вызовет ForceCleanup)
            if (ModalManager.Instance != null && PickpocketUI.Instance != null)
                ModalManager.Instance.CloseModal(PickpocketUI.Instance);

            // 🛠 4. Очистка
            _currentTarget = null;
            _container = null;
            _environmentMultiplier = 1f;
            _sessionSlots.Clear();
            CurrentState = PickpocketState.Idle;
            CurrentAttention = 0f;
            _attentionFloor = 0f;
            _thresholdCrossings = 0;
            _revealCount = 0;
            _stealCount = 0;
            _transactions.Clear();

            if (finishedTarget != null && finishedContainer != null &&
                string.Equals(finishedTarget.name, "NPC_Hunter2", System.StringComparison.OrdinalIgnoreCase))
            {
                bool plantedSheepLegs = false;
                foreach (var slot in finishedContainer.Slots)
                {
                    if (slot == null || slot.IsEmpty || !slot.WasPlanted) continue;
                    if (slot.Item != null && string.Equals(slot.Item.ItemId, "sheep_legs", System.StringComparison.OrdinalIgnoreCase))
                    {
                        plantedSheepLegs = true;
                        break;
                    }
                }
                if (QuestManager.Instance != null)
                {
                    if (success && plantedSheepLegs)
                        QuestManager.Instance.SetFlag("sheep_legs_planted_on_hunter2");
                    else if (!success && !plantedSheepLegs)
                        QuestManager.Instance.ClearFlag("sheep_legs_planted_on_hunter2");
                }
            }

            _onComplete?.Invoke(success);
            _isEnding = false;
        }

        public void ForceCleanup()
        {
            if (!IsActive) return;

            // Сброс без штрафов (вызывается из OnModalHide, если окно закрыли извне)
            _currentTarget = null;
            _container = null;
            _environmentMultiplier = 1f;
            _sessionSlots.Clear();
            CurrentState = PickpocketState.Idle;
            CurrentAttention = 0f;
            _transactions.Clear();
            _isEnding = false;
        }
    }
}