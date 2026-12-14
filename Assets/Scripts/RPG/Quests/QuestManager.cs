using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.RPG
{
    [Serializable]
    public class ActiveQuest
    {
        public QuestDataSO Quest;
        public List<int> Progress = new List<int>();
        public bool IsReadyToTurnIn = false;
        public int CurrentStageIndex = 0;

        public bool IsCompleted
        {
            get
            {
                if (Quest == null) return false;
                var objectives = Quest.GetObjectives(CurrentStageIndex);
                if (objectives == null || objectives.Count == 0) return false;
                for (int i = 0; i < objectives.Count; i++)
                {
                    var obj = objectives[i];
                    int required = obj != null ? Mathf.Max(1, obj.RequiredAmount) : 1;
                    if (i >= Progress.Count || Progress[i] < required)
                        return false;
                }
                return true;
            }
        }
    }

    [Serializable]
    public class QuestRecord
    {
        public QuestDataSO Quest;
        public string OutcomeId;
    }

    public class QuestManager : MonoBehaviour, ISaveable
    {
        public static QuestManager Instance { get; private set; }

        [Header("Active Quests")]
        [SerializeField] private List<ActiveQuest> _activeQuests = new();

        [Header("Quest History")]
        [SerializeField] private List<QuestRecord> _completedQuests = new();
        [SerializeField] private List<QuestRecord> _failedQuests = new();
        [SerializeField] private List<QuestRecord> _abandonedQuests = new();

        [Header("Catalog")]
        [SerializeField] private QuestCatalogSO _questCatalog;

        [Header("References")]
        [SerializeField] private PlayerLeveling _playerLeveling;
        [SerializeField] private PlayerInventory _playerInventory;
        [SerializeField] private PlayerStats _playerStats;
        [SerializeField] private ReputationManager _reputationManager;
        [SerializeField] private DialogueStateManager _dialogueState;

        private const int QuestSaveVersion = 2;

        [Serializable]
        public class QuestSaveData
        {
            public int Version = QuestSaveVersion;
            public List<ActiveQuestSaveData> ActiveQuests = new();
            public List<QuestResultSaveData> Completed = new();
            public List<string> CompletedQuestIds = new();
            public List<string> FailedQuestIds = new();
            public List<string> AbandonedQuestIds = new();
        }

        [Serializable]
        public class ActiveQuestSaveData
        {
            public string QuestId;
            public List<int> Progress = new();
            public bool IsReadyToTurnIn;
            public int StageIndex;
        }

        [Serializable]
        public class QuestResultSaveData
        {
            public string QuestId;
            public string OutcomeId;
        }

        public event Action OnQuestsChanged;
        public event Action<QuestDataSO> OnQuestStarted;
        public event Action<QuestDataSO> OnQuestReady;
        public event Action<QuestDataSO, int> OnQuestStageAdvanced;
        public event Action<QuestDataSO, string> OnQuestCompleted;
        public event Action<QuestDataSO> OnQuestFailed;
        public event Action<QuestDataSO> OnQuestAbandoned;

        public IReadOnlyList<ActiveQuest> ActiveQuests => _activeQuests;
        public IReadOnlyList<QuestRecord> CompletedQuests => _completedQuests;
        public IReadOnlyList<QuestRecord> FailedQuests => _failedQuests;
        public IReadOnlyList<QuestRecord> AbandonedQuests => _abandonedQuests;
        public QuestCatalogSO QuestCatalog => _questCatalog;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            EnsureReferences();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureReferences()
        {
            if (!Application.isPlaying) return;
            if (_playerLeveling == null) _playerLeveling = FindFirstObjectByType<PlayerLeveling>();
            if (_playerInventory == null) _playerInventory = FindFirstObjectByType<PlayerInventory>();
            if (_playerStats == null) _playerStats = FindFirstObjectByType<PlayerStats>();
            if (_reputationManager == null) _reputationManager = FindFirstObjectByType<ReputationManager>();
            if (_dialogueState == null) _dialogueState = FindFirstObjectByType<DialogueStateManager>();
        }

        // ==== СТАРТ КВЕСТА ====
        public bool StartQuest(QuestDataSO quest)
        {
            if (quest == null) return false;

            if (_activeQuests.Any(q => q != null && q.Quest == quest))
            {
                Debug.LogWarning($"[Quest] Квест '{quest.Title}' уже взят!");
                return false;
            }

            if (IsQuestCompleted(quest))
            {
                Debug.LogWarning($"[Quest] Квест '{quest.Title}' уже завершён.");
                return false;
            }

            if (IsQuestFailed(quest))
            {
                Debug.LogWarning($"[Quest] Квест '{quest.Title}' уже провален.");
                return false;
            }

            if (IsQuestAbandoned(quest))
            {
                Debug.LogWarning($"[Quest] Квест '{quest.Title}' уже отменён.");
                return false;
            }

            if (!ArePrerequisitesMet(quest))
            {
                Debug.LogWarning($"[Quest] Нельзя взять квест '{quest.Title}': не выполнены предпосылки.");
                return false;
            }

            var newQuest = new ActiveQuest
            {
                Quest = quest,
                CurrentStageIndex = 0,
                Progress = new List<int>(),
                IsReadyToTurnIn = false
            };
            InitializeProgress(newQuest);
            ApplyRetroactiveProgress(newQuest, includeInventory: true);

            _activeQuests.Add(newQuest);
            Debug.Log($"[Quest] Взят квест: {quest.Title}");
            OnQuestStarted?.Invoke(quest);

            EvaluateQuestState(newQuest);
            OnQuestsChanged?.Invoke();
            return true;
        }

        // ==== ОТСЛЕЖИВАНИЕ СОБЫТИЙ ====
        public void ReportKill(string enemyId)
        {
            ReportProgress(ObjectiveType.KillEnemy, enemyId, string.Empty, 1);
        }

        public void ReportCollect(string itemId, int amount)
        {
            if (amount <= 0) return;
            ReportProgress(ObjectiveType.CollectItem, itemId, string.Empty, amount);
        }

        public void ReportTalk(string npcId, string topicId)
        {
            if (string.IsNullOrWhiteSpace(npcId)) return;
            topicId = topicId ?? string.Empty;
            EnsureReferences();
            SetFlagInternal($"talk:{npcId}", true);
            if (!string.IsNullOrWhiteSpace(topicId))
                SetFlagInternal($"talk:{npcId}:{topicId}", true);
            ReportProgress(ObjectiveType.TalkToNPC, npcId, topicId, 1);
        }

        public void ReportLocation(string locationId)
        {
            if (string.IsNullOrWhiteSpace(locationId)) return;
            EnsureReferences();
            SetFlagInternal($"location:{locationId}", true);
            ReportProgress(ObjectiveType.ReachLocation, locationId, string.Empty, 1);
        }

        public void ReportInteract(string objectId, string topicId = "")
        {
            if (string.IsNullOrWhiteSpace(objectId)) return;
            topicId = topicId ?? string.Empty;
            EnsureReferences();
            SetFlagInternal($"interact:{objectId}", true);
            if (!string.IsNullOrWhiteSpace(topicId))
                SetFlagInternal($"interact:{objectId}:{topicId}", true);
            ReportProgress(ObjectiveType.Interact, objectId, topicId, 1);
        }

        public void ReportEvent(string eventId, int amount = 1)
        {
            if (string.IsNullOrWhiteSpace(eventId)) return;
            if (amount <= 0) amount = 1;
            EnsureReferences();
            SetFlagInternal(eventId, true);
            ReportProgress(ObjectiveType.Custom, eventId, string.Empty, amount);
        }

        public bool GetFlag(string flagId)
        {
            EnsureReferences();
            return _dialogueState != null && _dialogueState.GetFlag(flagId);
        }

        public void SetFlag(string flagId)
        {
            if (string.IsNullOrWhiteSpace(flagId)) return;
            EnsureReferences();
            SetFlagInternal(flagId, true);
            SyncFromFlags();
        }

        public void ClearFlag(string flagId)
        {
            if (string.IsNullOrWhiteSpace(flagId)) return;
            EnsureReferences();
            if (_dialogueState != null) _dialogueState.ClearFlag(flagId);
        }

        private void SetFlagInternal(string flagId, bool value)
        {
            if (string.IsNullOrWhiteSpace(flagId) || _dialogueState == null) return;
            _dialogueState.SetFlag(flagId, value);
        }

        private void ReportProgress(ObjectiveType type, string targetId, string topicId, int amount)
        {
            if (string.IsNullOrWhiteSpace(targetId)) return;
            if (amount <= 0) amount = 1;

            bool anyChanged = false;

            for (int q = _activeQuests.Count - 1; q >= 0; q--)
            {
                var activeQuest = _activeQuests[q];
                if (activeQuest == null || activeQuest.Quest == null) continue;
                if (activeQuest.IsReadyToTurnIn) continue;

                var objectives = activeQuest.Quest.GetObjectives(activeQuest.CurrentStageIndex);
                bool questProgressed = false;

                for (int i = 0; i < objectives.Count; i++)
                {
                    var obj = objectives[i];
                    if (obj == null || obj.Type != type) continue;
                    if (!string.Equals(obj.TargetId, targetId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!MatchesTopic(obj, type, topicId)) continue;

                    if (i >= activeQuest.Progress.Count)
                    {
                        while (activeQuest.Progress.Count <= i)
                            activeQuest.Progress.Add(0);
                    }

                    int required = Mathf.Max(1, obj.RequiredAmount);
                    if (activeQuest.Progress[i] >= required) continue;

                    activeQuest.Progress[i] = Mathf.Min(required, activeQuest.Progress[i] + amount);
                    questProgressed = true;
                    anyChanged = true;
                    Debug.Log($"[Quest] {activeQuest.Quest.Title}: {activeQuest.Progress[i]}/{required}");
                }

                if (questProgressed)
                {
                    bool removed = EvaluateQuestState(activeQuest);
                    if (removed) continue;
                }
            }

            if (anyChanged) OnQuestsChanged?.Invoke();
        }

        private static bool MatchesTopic(QuestObjective objective, ObjectiveType type, string topicId)
        {
            if (type != ObjectiveType.TalkToNPC && type != ObjectiveType.Interact) return true;
            if (string.IsNullOrWhiteSpace(objective.TopicId)) return true;
            return string.Equals(objective.TopicId, topicId, StringComparison.OrdinalIgnoreCase);
        }

        // ==== СДАЧА И ЗАВЕРШЕНИЕ ====
        public bool TurnInQuest(QuestDataSO quest)
        {
            if (quest == null) return false;

            var activeQuest = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);

            if (activeQuest == null)
            {
                Debug.LogWarning($"[Quest] Нельзя сдать квест '{quest.Title}', его нет в активных.");
                return false;
            }

            if (!activeQuest.IsReadyToTurnIn)
            {
                Debug.LogWarning($"[Quest] Нельзя сдать квест '{quest.Title}', цели еще не выполнены.");
                return false;
            }

            return CompleteQuestInternal(activeQuest, ResolveDefaultOutcome(quest));
        }

        public bool CompleteQuest(QuestDataSO quest, string outcomeId = null)
        {
            if (quest == null) return false;
            var activeQuest = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);
            if (activeQuest == null)
            {
                Debug.LogWarning($"[Quest] Нельзя завершить квест '{quest.Title}', его нет в активных.");
                return false;
            }
            string resolvedOutcome = string.IsNullOrWhiteSpace(outcomeId) ? ResolveDefaultOutcome(quest) : outcomeId.Trim();
            return CompleteQuestInternal(activeQuest, resolvedOutcome);
        }

        public bool FailQuest(QuestDataSO quest)
        {
            if (quest == null) return false;
            var activeQuest = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);
            if (activeQuest == null)
            {
                Debug.LogWarning($"[Quest] Нельзя провалить квест '{quest.Title}', его нет в активных.");
                return false;
            }

            _activeQuests.Remove(activeQuest);
            _failedQuests.Add(new QuestRecord { Quest = quest, OutcomeId = "failed" });
            Debug.Log($"[Quest] Квест провален: {quest.Title}");
            OnQuestFailed?.Invoke(quest);
            OnQuestsChanged?.Invoke();
            return true;
        }

        public bool AbandonQuest(QuestDataSO quest)
        {
            if (quest == null) return false;
            var activeQuest = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);
            if (activeQuest == null)
            {
                Debug.LogWarning($"[Quest] Нельзя отменить квест '{quest.Title}', его нет в активных.");
                return false;
            }

            _activeQuests.Remove(activeQuest);
            _abandonedQuests.Add(new QuestRecord { Quest = quest, OutcomeId = "abandoned" });
            Debug.Log($"[Quest] Квест отменён: {quest.Title}");
            OnQuestAbandoned?.Invoke(quest);
            OnQuestsChanged?.Invoke();
            return true;
        }

        private bool CompleteQuestInternal(ActiveQuest activeQuest, string outcomeId)
        {
            var quest = activeQuest.Quest;
            if (quest == null) return false;

            GrantRewards(quest, outcomeId);

            _activeQuests.Remove(activeQuest);
            var existing = _completedQuests.FirstOrDefault(r => r != null && r.Quest == quest);
            if (existing != null)
            {
                existing.OutcomeId = outcomeId;
            }
            else
            {
                _completedQuests.Add(new QuestRecord { Quest = quest, OutcomeId = outcomeId });
            }

            Debug.Log($"[Quest] Квест успешно сдан: {quest.Title}");
            OnQuestCompleted?.Invoke(quest, outcomeId);
            OnQuestsChanged?.Invoke();
            return true;
        }

        // ==== ПРОВЕРКА СОСТОЯНИЯ ====
        public bool IsQuestReadyToTurnIn(QuestDataSO quest)
        {
            var activeQuest = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);
            return activeQuest != null && activeQuest.IsReadyToTurnIn;
        }

        public bool IsQuestActive(QuestDataSO quest)
        {
            if (quest == null) return false;
            return _activeQuests.Any(q => q != null && q.Quest == quest);
        }

        public bool IsQuestCompleted(QuestDataSO quest)
        {
            return quest != null && _completedQuests.Any(r => r != null && r.Quest == quest);
        }

        public bool IsQuestFailed(QuestDataSO quest)
        {
            return quest != null && _failedQuests.Any(r => r != null && r.Quest == quest);
        }

        public bool IsQuestAbandoned(QuestDataSO quest)
        {
            return quest != null && _abandonedQuests.Any(r => r != null && r.Quest == quest);
        }

        public string GetQuestOutcome(QuestDataSO quest)
        {
            if (quest == null) return null;
            var record = _completedQuests.FirstOrDefault(r => r != null && r.Quest == quest);
            return record != null ? record.OutcomeId : null;
        }

        /// <summary>0 — не взят/недоступен, 1 — активен, 2 — готов к сдаче, 3 — завершён, 4 — провален, 5 — отменён.</summary>
        public int GetQuestStateCode(QuestDataSO quest)
        {
            if (quest == null) return 0;
            if (IsQuestCompleted(quest)) return 3;
            if (IsQuestFailed(quest)) return 4;
            if (IsQuestAbandoned(quest)) return 5;
            var active = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);
            if (active == null) return 0;
            return active.IsReadyToTurnIn ? 2 : 1;
        }

        public int GetQuestStateCode(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId) || _questCatalog == null) return 0;
            return GetQuestStateCode(_questCatalog.GetById(questId));
        }

        public int GetQuestStageNumber(QuestDataSO quest)
        {
            var active = _activeQuests.FirstOrDefault(q => q != null && q.Quest == quest);
            return active != null ? active.CurrentStageIndex + 1 : 0;
        }

        public int GetQuestStageNumber(string questId)
        {
            if (string.IsNullOrWhiteSpace(questId) || _questCatalog == null) return 0;
            return GetQuestStageNumber(_questCatalog.GetById(questId));
        }

        private bool ArePrerequisitesMet(QuestDataSO quest)
        {
            if (quest.Prerequisites == null || quest.Prerequisites.Count == 0) return true;
            for (int i = 0; i < quest.Prerequisites.Count; i++)
            {
                var prerequisite = quest.Prerequisites[i];
                if (prerequisite == null) continue;
                if (!IsQuestCompleted(prerequisite)) return false;
            }
            return true;
        }

        // ==== ЭТАПЫ И ПРОГРЕСС ====
        private void InitializeProgress(ActiveQuest activeQuest)
        {
            if (activeQuest == null || activeQuest.Quest == null) return;
            int stageIndex = Mathf.Clamp(activeQuest.CurrentStageIndex, 0, Mathf.Max(0, activeQuest.Quest.StageCount - 1));
            activeQuest.CurrentStageIndex = stageIndex;
            var objectives = activeQuest.Quest.GetObjectives(stageIndex);
            activeQuest.Progress = new List<int>(new int[objectives.Count]);
        }

        private bool EvaluateQuestState(ActiveQuest activeQuest)
        {
            if (activeQuest == null || activeQuest.Quest == null) return false;
            bool changed = false;

            while (_activeQuests.Contains(activeQuest))
            {
                var quest = activeQuest.Quest;
                var objectives = quest.GetObjectives(activeQuest.CurrentStageIndex);
                if (!AreObjectivesComplete(objectives, activeQuest.Progress)) break;

                bool isLastStage = activeQuest.CurrentStageIndex >= quest.StageCount - 1;
                if (!isLastStage)
                {
                    activeQuest.CurrentStageIndex++;
                    InitializeProgressAtCurrentStage(activeQuest);
                    ApplyRetroactiveProgress(activeQuest, includeInventory: true);
                    OnQuestStageAdvanced?.Invoke(quest, activeQuest.CurrentStageIndex);
                    changed = true;
                    continue;
                }

                if (quest.AutoCompleteOnFinalStage)
                {
                    CompleteQuestInternal(activeQuest, ResolveDefaultOutcome(quest));
                    return true;
                }

                if (!activeQuest.IsReadyToTurnIn)
                {
                    activeQuest.IsReadyToTurnIn = true;
                    OnQuestReady?.Invoke(quest);
                    changed = true;
                }
                break;
            }

            return changed;
        }

        private static void InitializeProgressAtCurrentStage(ActiveQuest activeQuest)
        {
            var objectives = activeQuest.Quest.GetObjectives(activeQuest.CurrentStageIndex);
            activeQuest.Progress = new List<int>(new int[objectives.Count]);
            activeQuest.IsReadyToTurnIn = false;
        }

        private static bool AreObjectivesComplete(List<QuestObjective> objectives, IReadOnlyList<int> progress)
        {
            if (objectives == null || objectives.Count == 0) return false;
            for (int i = 0; i < objectives.Count; i++)
            {
                var obj = objectives[i];
                int required = obj != null ? Mathf.Max(1, obj.RequiredAmount) : 1;
                if (progress == null || i >= progress.Count || progress[i] < required)
                    return false;
            }
            return true;
        }

        private void ApplyRetroactiveProgress(ActiveQuest activeQuest, bool includeInventory)
        {
            if (activeQuest == null || activeQuest.Quest == null) return;
            var objectives = activeQuest.Quest.GetObjectives(activeQuest.CurrentStageIndex);
            if (objectives == null) return;

            if (activeQuest.Progress.Count < objectives.Count)
            {
                while (activeQuest.Progress.Count < objectives.Count)
                    activeQuest.Progress.Add(0);
            }

            EnsureReferences();

            for (int i = 0; i < objectives.Count; i++)
            {
                var obj = objectives[i];
                if (obj == null) continue;
                int required = Mathf.Max(1, obj.RequiredAmount);

                if (obj.Type == ObjectiveType.CollectItem)
                {
                    if (!includeInventory) continue;
                    int have = CountInventoryItem(obj.TargetId);
                    if (have > activeQuest.Progress[i])
                        activeQuest.Progress[i] = Mathf.Min(required, have);
                    continue;
                }

                string key = GetFlagKey(obj);
                if (!string.IsNullOrWhiteSpace(key) && GetFlag(key) && activeQuest.Progress[i] < required)
                    activeQuest.Progress[i] = required;
            }
        }

        private string GetFlagKey(QuestObjective obj)
        {
            if (obj == null || string.IsNullOrWhiteSpace(obj.TargetId)) return null;
            switch (obj.Type)
            {
                case ObjectiveType.Custom:
                    return obj.TargetId;
                case ObjectiveType.TalkToNPC:
                    return string.IsNullOrWhiteSpace(obj.TopicId)
                        ? $"talk:{obj.TargetId}"
                        : $"talk:{obj.TargetId}:{obj.TopicId}";
                case ObjectiveType.ReachLocation:
                    return $"location:{obj.TargetId}";
                case ObjectiveType.Interact:
                    return string.IsNullOrWhiteSpace(obj.TopicId)
                        ? $"interact:{obj.TargetId}"
                        : $"interact:{obj.TargetId}:{obj.TopicId}";
                default:
                    return null;
            }
        }

        private int CountInventoryItem(string itemId)
        {
            if (_playerInventory == null || string.IsNullOrWhiteSpace(itemId)) return 0;
            int count = 0;
            foreach (var slot in _playerInventory.Slots)
            {
                if (slot == null || slot.Item == null) continue;
                if (string.Equals(slot.Item.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    count += slot.Amount;
            }
            return count;
        }

        /// <summary>Синхронизирует активные цели с уже установленными флагами/событиями.</summary>
        public void SyncFromFlags()
        {
            if (_activeQuests.Count == 0) return;
            EnsureReferences();
            bool anyChanged = false;

            for (int q = _activeQuests.Count - 1; q >= 0; q--)
            {
                var activeQuest = _activeQuests[q];
                if (activeQuest == null || activeQuest.Quest == null) continue;
                if (activeQuest.IsReadyToTurnIn) continue;

                var objectives = activeQuest.Quest.GetObjectives(activeQuest.CurrentStageIndex);
                bool changed = false;
                for (int i = 0; i < objectives.Count; i++)
                {
                    var obj = objectives[i];
                    if (obj == null) continue;
                    int required = Mathf.Max(1, obj.RequiredAmount);
                    if (i >= activeQuest.Progress.Count)
                    {
                        while (activeQuest.Progress.Count <= i) activeQuest.Progress.Add(0);
                    }
                    string key = GetFlagKey(obj);
                    if (string.IsNullOrWhiteSpace(key)) continue;
                    if (GetFlag(key) && activeQuest.Progress[i] < required)
                    {
                        activeQuest.Progress[i] = required;
                        changed = true;
                    }
                }

                if (changed)
                {
                    anyChanged = true;
                    EvaluateQuestState(activeQuest);
                }
            }

            if (anyChanged) OnQuestsChanged?.Invoke();
        }

        // ==== НАГРАДЫ ====
        private void GrantRewards(QuestDataSO quest, string outcomeId)
        {
            EnsureReferences();
            if (quest.Rewards != null && quest.Rewards.Count > 0)
            {
                for (int i = 0; i < quest.Rewards.Count; i++)
                {
                    var reward = quest.Rewards[i];
                    if (reward == null) continue;
                    if (!string.IsNullOrWhiteSpace(reward.RequiredFlag) && !GetFlag(reward.RequiredFlag)) continue;
                    if (!string.IsNullOrWhiteSpace(reward.ForbiddenFlag) && GetFlag(reward.ForbiddenFlag)) continue;
                    GrantReward(quest, reward);
                }
                return;
            }

            if (quest.RewardXp > 0 && _playerLeveling != null)
            {
                _playerLeveling.AddXp(quest.RewardXp);
                Debug.Log($"[Quest] Получено {quest.RewardXp} XP.");
            }

            if (quest.RewardItem != null && _playerInventory != null)
            {
                _playerInventory.AddItem(quest.RewardItem, quest.RewardItemAmount);
                Debug.Log($"[Quest] Получен предмет: {quest.RewardItem.ItemName} x{quest.RewardItemAmount}.");
            }
        }

        private void GrantReward(QuestDataSO quest, QuestReward reward)
        {
            switch (reward.Type)
            {
                case QuestRewardType.Xp:
                    if (reward.Amount > 0 && _playerLeveling != null)
                    {
                        _playerLeveling.AddXp(reward.Amount);
                        Debug.Log($"[Quest] Получено {reward.Amount} XP.");
                    }
                    break;

                case QuestRewardType.Item:
                {
                    var item = reward.Item ?? DialogueAssetLookup.GetItem(reward.TargetId);
                    if (item != null && _playerInventory != null && reward.Amount > 0)
                    {
                        _playerInventory.AddItem(item, reward.Amount);
                        Debug.Log($"[Quest] Получен предмет: {item.ItemName} x{reward.Amount}.");
                    }
                    break;
                }

                case QuestRewardType.Reputation:
                {
                    if (_reputationManager == null || reward.Amount == 0) break;
                    var faction = DialogueAssetLookup.GetFaction(reward.TargetId);
                    if (faction != null) _reputationManager.ModifyReputation(faction, reward.Amount);
                    break;
                }

                case QuestRewardType.PermanentStat:
                {
                    if (_playerStats == null || reward.Amount == 0) break;
                    if (Enum.TryParse(reward.TargetId, true, out StatType stat))
                    {
                        _playerStats.AddModifier(new StatModifier(
                            stat, ModifierType.Flat, reward.Amount,
                            $"quest:{quest.QuestId}", ModifierSource.QuestReward));
                    }
                    else
                    {
                        Debug.LogWarning($"[Quest] Неизвестная характеристика в награде: '{reward.TargetId}'.");
                    }
                    break;
                }
            }
        }

        private static string ResolveDefaultOutcome(QuestDataSO quest)
        {
            return string.IsNullOrWhiteSpace(quest.DefaultOutcomeId) ? "completed" : quest.DefaultOutcomeId;
        }

        // ==== СОХРАНЕНИЕ (ISaveable) ====
        public string SaveKey => "QuestManager";

        public string CaptureState()
        {
            var data = new QuestSaveData { Version = QuestSaveVersion };

            foreach (var active in _activeQuests)
            {
                if (active == null || active.Quest == null) continue;
                if (string.IsNullOrWhiteSpace(active.Quest.QuestId))
                {
                    Debug.LogWarning($"[Quest] Не сохраняю квест '{active.Quest.name}': пустой QuestId.");
                    continue;
                }

                int stageIndex = Mathf.Clamp(active.CurrentStageIndex, 0, Mathf.Max(0, active.Quest.StageCount - 1));
                var objectives = active.Quest.GetObjectives(stageIndex);
                var saved = new ActiveQuestSaveData
                {
                    QuestId = active.Quest.QuestId,
                    IsReadyToTurnIn = active.IsReadyToTurnIn,
                    StageIndex = stageIndex
                };

                for (int i = 0; i < objectives.Count; i++)
                {
                    var obj = objectives[i];
                    int required = obj != null ? Mathf.Max(1, obj.RequiredAmount) : 1;
                    int value = i < active.Progress.Count ? active.Progress[i] : 0;
                    saved.Progress.Add(Mathf.Clamp(value, 0, required));
                }

                data.ActiveQuests.Add(saved);
            }

            foreach (var completed in _completedQuests)
            {
                if (completed == null || completed.Quest == null || string.IsNullOrWhiteSpace(completed.Quest.QuestId)) continue;
                if (data.Completed.Any(r => r.QuestId == completed.Quest.QuestId)) continue;
                data.Completed.Add(new QuestResultSaveData
                {
                    QuestId = completed.Quest.QuestId,
                    OutcomeId = completed.OutcomeId
                });
            }

            foreach (var failed in _failedQuests)
            {
                if (failed == null || failed.Quest == null || string.IsNullOrWhiteSpace(failed.Quest.QuestId)) continue;
                if (!data.FailedQuestIds.Contains(failed.Quest.QuestId))
                    data.FailedQuestIds.Add(failed.Quest.QuestId);
            }

            foreach (var abandoned in _abandonedQuests)
            {
                if (abandoned == null || abandoned.Quest == null || string.IsNullOrWhiteSpace(abandoned.Quest.QuestId)) continue;
                if (!data.AbandonedQuestIds.Contains(abandoned.Quest.QuestId))
                    data.AbandonedQuestIds.Add(abandoned.Quest.QuestId);
            }

            return JsonUtility.ToJson(data);
        }

        public void RestoreState(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;

            if (_questCatalog == null)
            {
                Debug.LogError("[Quest] Не назначен QuestCatalog — состояние квестов не восстановлено.");
                return;
            }

            QuestSaveData data;
            try
            {
                data = JsonUtility.FromJson<QuestSaveData>(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Quest] Не удалось прочитать сохранение квестов: {exception.Message}");
                return;
            }

            if (data == null) return;

            if (data.Version > QuestSaveVersion)
                Debug.LogWarning($"[Quest] Сейв квестов новее ({data.Version} > {QuestSaveVersion}). Пробую загрузить.");

            if (data.CompletedQuestIds == null) data.CompletedQuestIds = new List<string>();
            if (data.Completed == null) data.Completed = new List<QuestResultSaveData>();
            if (data.ActiveQuests == null) data.ActiveQuests = new List<ActiveQuestSaveData>();
            if (data.FailedQuestIds == null) data.FailedQuestIds = new List<string>();
            if (data.AbandonedQuestIds == null) data.AbandonedQuestIds = new List<string>();

            _activeQuests.Clear();
            _completedQuests.Clear();
            _failedQuests.Clear();
            _abandonedQuests.Clear();

            if (data.Completed.Count > 0)
            {
                foreach (var saved in data.Completed)
                {
                    if (saved == null || string.IsNullOrWhiteSpace(saved.QuestId)) continue;
                    var quest = ResolveQuest(saved.QuestId);
                    if (quest == null) continue;
                    if (IsQuestCompleted(quest)) continue;
                    _completedQuests.Add(new QuestRecord
                    {
                        Quest = quest,
                        OutcomeId = string.IsNullOrWhiteSpace(saved.OutcomeId) ? ResolveDefaultOutcome(quest) : saved.OutcomeId
                    });
                }
            }

            foreach (var questId in data.CompletedQuestIds)
            {
                if (string.IsNullOrWhiteSpace(questId)) continue;
                var completed = ResolveQuest(questId);
                if (completed == null) continue;
                if (IsQuestCompleted(completed)) continue;
                _completedQuests.Add(new QuestRecord { Quest = completed, OutcomeId = ResolveDefaultOutcome(completed) });
            }

            foreach (var questId in data.FailedQuestIds)
            {
                if (string.IsNullOrWhiteSpace(questId)) continue;
                var failed = ResolveQuest(questId);
                if (failed == null) continue;
                if (IsQuestCompleted(failed) || IsQuestFailed(failed)) continue;
                _failedQuests.Add(new QuestRecord { Quest = failed, OutcomeId = "failed" });
            }

            foreach (var questId in data.AbandonedQuestIds)
            {
                if (string.IsNullOrWhiteSpace(questId)) continue;
                var abandoned = ResolveQuest(questId);
                if (abandoned == null) continue;
                if (IsQuestCompleted(abandoned) || IsQuestFailed(abandoned) || IsQuestAbandoned(abandoned)) continue;
                _abandonedQuests.Add(new QuestRecord { Quest = abandoned, OutcomeId = "abandoned" });
            }

            foreach (var saved in data.ActiveQuests)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.QuestId)) continue;

                var quest = ResolveQuest(saved.QuestId);
                if (quest == null) continue;

                if (IsQuestCompleted(quest) || IsQuestFailed(quest) || IsQuestAbandoned(quest)) continue;
                if (_activeQuests.Any(q => q != null && q.Quest == quest)) continue;

                int stageIndex = Mathf.Clamp(saved.StageIndex, 0, Mathf.Max(0, quest.StageCount - 1));
                var progress = BuildProgress(quest, stageIndex, saved.Progress);
                _activeQuests.Add(new ActiveQuest
                {
                    Quest = quest,
                    CurrentStageIndex = stageIndex,
                    Progress = progress,
                    IsReadyToTurnIn = AreObjectivesComplete(quest.GetObjectives(stageIndex), progress)
                });
            }

            OnQuestsChanged?.Invoke();
        }

        private QuestDataSO ResolveQuest(string questId)
        {
            var quest = _questCatalog != null ? _questCatalog.GetById(questId) : null;
            if (quest == null)
                Debug.LogWarning($"[Quest] В каталоге не найден квест с QuestId '{questId}'.");
            return quest;
        }

        private static List<int> BuildProgress(QuestDataSO quest, int stageIndex, List<int> savedProgress)
        {
            var objectives = quest.GetObjectives(stageIndex);
            var progress = new List<int>(objectives.Count);
            for (int i = 0; i < objectives.Count; i++)
            {
                var obj = objectives[i];
                int required = obj != null ? Mathf.Max(1, obj.RequiredAmount) : 1;
                int value = savedProgress != null && i < savedProgress.Count ? savedProgress[i] : 0;
                progress.Add(Mathf.Clamp(value, 0, required));
            }
            return progress;
        }
    }
}
