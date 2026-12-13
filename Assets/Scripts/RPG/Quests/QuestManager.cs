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

        public bool IsCompleted
        {
            get
            {
                if (Quest == null || Quest.Objectives.Count == 0) return false;
                for (int i = 0; i < Quest.Objectives.Count; i++)
                {
                    if (i >= Progress.Count || Progress[i] < Quest.Objectives[i].RequiredAmount)
                        return false;
                }
                return true;
            }
        }
    }

    public class QuestManager : MonoBehaviour, ISaveable
    {
        public static QuestManager Instance { get; private set; }

        [Header("Active Quests")]
        [SerializeField] private List<ActiveQuest> _activeQuests = new();
        // НОВОЕ: Список сданных квестов, чтобы не брать их повторно
        [SerializeField] private List<QuestDataSO> _completedQuests = new();

        [Header("Catalog")]
        [SerializeField] private QuestCatalogSO _questCatalog;

        [Header("References")]
        [SerializeField] private PlayerLeveling _playerLeveling;
        [SerializeField] private PlayerInventory _playerInventory;

        private const int QuestSaveVersion = 1;

        [Serializable]
        public class QuestSaveData
        {
            public int Version = QuestSaveVersion;
            public List<ActiveQuestSaveData> ActiveQuests = new();
            public List<string> CompletedQuestIds = new();
        }

        [Serializable]
        public class ActiveQuestSaveData
        {
            public string QuestId;
            public List<int> Progress = new();
            public bool IsReadyToTurnIn;
        }

        public event Action OnQuestsChanged;

        // Публичное свойство для UI (если понадобится)
        public IReadOnlyList<ActiveQuest> ActiveQuests => _activeQuests;
        public QuestCatalogSO QuestCatalog => _questCatalog;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (_playerLeveling == null) _playerLeveling = FindFirstObjectByType<PlayerLeveling>();
            if (_playerInventory == null) _playerInventory = FindFirstObjectByType<PlayerInventory>();
        }

        // ==== ВЗЯТИЕ КВЕСТА ====
        public void StartQuest(QuestDataSO quest)
        {
            if (quest == null) return;

            if (_activeQuests.Any(q => q.Quest == quest))
            {
                Debug.LogWarning($"[Quest] Квест '{quest.Title}' уже взят!");
                return;
            }

            if (_completedQuests.Contains(quest))
            {
                Debug.LogWarning($"[Quest] Квест '{quest.Title}' уже завершён.");
                return;
            }

            var newQuest = new ActiveQuest
            {
                Quest = quest,
                Progress = new List<int>(new int[quest.Objectives.Count]),
                IsReadyToTurnIn = false
            };

            _activeQuests.Add(newQuest);
            Debug.Log($"[Quest] Взят квест: {quest.Title}");
            OnQuestsChanged?.Invoke();
        }

        // ==== ОТСЛЕЖИВАНИЕ УБИЙСТВ ====
        public void ReportKill(string enemyId)
        {
            bool anyQuestChanged = false;

            for (int q = 0; q < _activeQuests.Count; q++)
            {
                var activeQuest = _activeQuests[q];

                // Если квест уже готов к сдаче, не обновляем его прогресс
                if (activeQuest.IsReadyToTurnIn) continue;

                for (int i = 0; i < activeQuest.Quest.Objectives.Count; i++)
                {
                    var obj = activeQuest.Quest.Objectives[i];

                    if (obj.Type == ObjectiveType.KillEnemy && obj.TargetId == enemyId && activeQuest.Progress[i] < obj.RequiredAmount)
                    {
                        activeQuest.Progress[i]++;
                        Debug.Log($"[Quest] {activeQuest.Quest.Title}: {activeQuest.Progress[i]}/{obj.RequiredAmount}");
                        anyQuestChanged = true;
                    }
                }

                // Проверяем, выполнены ли теперь ВСЕ цели
                if (activeQuest.IsCompleted && !activeQuest.IsReadyToTurnIn)
                {
                    activeQuest.IsReadyToTurnIn = true;
                    Debug.Log($"[Quest] Квест '{activeQuest.Quest.Title}' ВЫПОЛНЕН! Вернитесь к NPC для сдачи.");
                }
            }

            if (anyQuestChanged) OnQuestsChanged?.Invoke();
        }

        // Вызывается из PlayerInventory при подборе предмета
        public void ReportCollect(string itemId, int amount)
        {
            bool anyQuestChanged = false;

            for (int q = 0; q < _activeQuests.Count; q++)
            {
                var activeQuest = _activeQuests[q];
                if (activeQuest.IsReadyToTurnIn) continue;

                for (int i = 0; i < activeQuest.Quest.Objectives.Count; i++)
                {
                    var obj = activeQuest.Quest.Objectives[i];

                    if (obj.Type == ObjectiveType.CollectItem && obj.TargetId == itemId)
                    {
                        activeQuest.Progress[i] += amount;
                        // Ограничиваем прогресс, чтобы не показывало "5/3"
                        if (activeQuest.Progress[i] > obj.RequiredAmount)
                            activeQuest.Progress[i] = obj.RequiredAmount;

                        Debug.Log($"[Quest] {activeQuest.Quest.Title}: {activeQuest.Progress[i]}/{obj.RequiredAmount}");
                        anyQuestChanged = true;
                    }
                }

                if (activeQuest.IsCompleted && !activeQuest.IsReadyToTurnIn)
                {
                    activeQuest.IsReadyToTurnIn = true;
                    Debug.Log($"[Quest] Квест '{activeQuest.Quest.Title}' ВЫПОЛНЕН! Вернитесь к NPC.");
                }
            }

            if (anyQuestChanged) OnQuestsChanged?.Invoke();
        }

        // ==== СДАЧА КВЕСТА (Вызывается из диалога) ====
        public void TurnInQuest(QuestDataSO quest)
        {
            if (quest == null) return;

            var activeQuest = _activeQuests.FirstOrDefault(q => q.Quest == quest);

            if (activeQuest == null)
            {
                Debug.LogWarning($"[Quest] Нельзя сдать квест '{quest.Title}', его нет в активных.");
                return;
            }

            if (!activeQuest.IsReadyToTurnIn)
            {
                Debug.LogWarning($"[Quest] Нельзя сдать квест '{quest.Title}', цели еще не выполнены.");
                return;
            }

            // Выдаем награды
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

            Debug.Log($"[Quest] Квест успешно сдан: {quest.Title}");

            // Удаляем из активных
            _activeQuests.Remove(activeQuest);

            // НОВОЕ: Запоминаем, что квест выполнен
            if (!_completedQuests.Contains(quest))
                _completedQuests.Add(quest);

            OnQuestsChanged?.Invoke();
        }

        // ==== ПРОВЕРКА ДЛЯ ДИАЛОГОВ ====
        public bool IsQuestReadyToTurnIn(QuestDataSO quest)
        {
            var activeQuest = _activeQuests.FirstOrDefault(q => q.Quest == quest);
            return activeQuest != null && activeQuest.IsReadyToTurnIn;
        }

        // Проверяет, взят ли квест (находится ли он в активных)
        public bool IsQuestActive(QuestDataSO quest)
        {
            if (quest == null) return false;
            return _activeQuests.Any(q => q.Quest == quest);
        }

        public bool IsQuestCompleted(QuestDataSO quest)
        {
            return quest != null && _completedQuests.Contains(quest);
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

                var saved = new ActiveQuestSaveData
                {
                    QuestId = active.Quest.QuestId,
                    IsReadyToTurnIn = active.IsReadyToTurnIn
                };

                for (int i = 0; i < active.Quest.Objectives.Count; i++)
                {
                    int value = i < active.Progress.Count ? active.Progress[i] : 0;
                    saved.Progress.Add(Mathf.Clamp(value, 0, active.Quest.Objectives[i].RequiredAmount));
                }

                data.ActiveQuests.Add(saved);
            }

            foreach (var completed in _completedQuests)
            {
                if (completed == null || string.IsNullOrWhiteSpace(completed.QuestId)) continue;
                if (!data.CompletedQuestIds.Contains(completed.QuestId))
                    data.CompletedQuestIds.Add(completed.QuestId);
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
            if (data.ActiveQuests == null) data.ActiveQuests = new List<ActiveQuestSaveData>();

            _activeQuests.Clear();
            _completedQuests.Clear();

            foreach (var questId in data.CompletedQuestIds)
            {
                var completed = ResolveQuest(questId);
                if (completed == null) continue;
                if (!_completedQuests.Contains(completed))
                    _completedQuests.Add(completed);
            }

            foreach (var saved in data.ActiveQuests)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.QuestId)) continue;

                var quest = ResolveQuest(saved.QuestId);
                if (quest == null) continue;

                // Завершённый квест не должен одновременно висеть в активных.
                if (_completedQuests.Contains(quest)) continue;
                if (_activeQuests.Any(q => q.Quest == quest)) continue;

                var progress = BuildProgress(quest, saved.Progress);
                _activeQuests.Add(new ActiveQuest
                {
                    Quest = quest,
                    Progress = progress,
                    IsReadyToTurnIn = IsObjectivesComplete(quest, progress)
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

        private static List<int> BuildProgress(QuestDataSO quest, List<int> savedProgress)
        {
            var progress = new List<int>(quest.Objectives.Count);
            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                int value = savedProgress != null && i < savedProgress.Count ? savedProgress[i] : 0;
                progress.Add(Mathf.Clamp(value, 0, quest.Objectives[i].RequiredAmount));
            }
            return progress;
        }

        private static bool IsObjectivesComplete(QuestDataSO quest, IReadOnlyList<int> progress)
        {
            if (quest == null || quest.Objectives.Count == 0) return false;

            for (int i = 0; i < quest.Objectives.Count; i++)
            {
                if (i >= progress.Count || progress[i] < quest.Objectives[i].RequiredAmount)
                    return false;
            }
            return true;
        }
    }
}