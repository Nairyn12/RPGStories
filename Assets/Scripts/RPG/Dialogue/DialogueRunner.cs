using System;
using System.Collections.Generic;
using System.Globalization;
using Ink.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class DialogueRunner : MonoBehaviour
    {
        public static DialogueRunner Instance { get; private set; }
        public static bool IsDialogueActive { get; private set; } = false;

        [Serializable]
        private class InkVariableEntry
        {
            public string Name;
            public string Type;
            public string Value;
        }

        [Serializable]
        private class InkVariableSaveData
        {
            public const string CurrentFormat = "variables";
            public string Format;
            public List<InkVariableEntry> Variables = new();
        }

        [SerializeField] private DialogueUI ui;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private DialogueStateManager dialogueState;

        private DialogueSO _currentDialogue;
        private int _currentNodeIndex;
        private InkDialogueSO _currentInkDialogue;
        private Story _inkStory;
        private string _currentDialogueId;
        private bool _inkRecoveryAttempted;
        private GameObject _playerObj;
        private PlayerStats _playerStats;
        private PlayerInventory _playerInventory;
        private ReputationManager _reputationManager;
        private Dictionary<string, FactionDataSO> _factionsById;
        private readonly DialogueCommandRegistry _commandRegistry = new DialogueCommandRegistry();
        private FactionDataSO _currentNpcFaction;        

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;            
        }      

        public void RefreshReferences()
        {
            ui = FindFirstObjectByType<DialogueUI>();
            playerController = FindFirstObjectByType<PlayerController>();
            Debug.Log("[DialogueRunner] Ссылки обновлены.");
        }

        public void StartDialogue(DialogueSO dialogue, GameObject player, FactionDataSO npcFaction)
        {
            if (dialogue == null || dialogue.Nodes == null || dialogue.Nodes.Count == 0) return;

            _playerObj = player;
            _currentDialogue = dialogue;
            _currentInkDialogue = null;
            _inkStory = null;
            _currentDialogueId = null;
            _currentNpcFaction = npcFaction;

            // 🛠 Вместо ручного управления — открываем через ModalManager
            if (ModalManager.Instance != null && DialogueUI.Instance != null)
                ModalManager.Instance.OpenModal(DialogueUI.Instance);

            IsDialogueActive = true;
            DialogueUI.Instance.SetSpeaker(dialogue.NpcName);

            _currentNodeIndex = FindStartNodeIndex();
            if (_currentNodeIndex == -1) { EndDialogue(); return; }

            DisplayNode(_currentNodeIndex);
        }

        public void StartInkDialogue(InkDialogueSO dialogue, GameObject player, FactionDataSO npcFaction = null)
        {
            if (dialogue == null || dialogue.StoryFile == null) return;

            if (!dialogue.StoryFile.isCompiled)
            {
                Debug.LogError($"[Ink] Диалог '{dialogue.name}' не скомпилирован.");
                return;
            }

            Story story;
            try
            {
                story = new Story(dialogue.StoryFile.storyJson);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Ink] Не удалось открыть диалог '{dialogue.name}': {exception.Message}");
                return;
            }

            BindInkFunctions(story);

            if (dialogueState == null)
                dialogueState = FindFirstObjectByType<DialogueStateManager>();

            _currentDialogueId = ResolveDialogueId(dialogue);
            if (dialogueState != null &&
                dialogueState.TryGetState(_currentDialogueId, out string savedState))
            {
                ApplySavedInkState(story, savedState);
            }

            if (!string.IsNullOrWhiteSpace(dialogue.StartKnot))
                story.ChoosePathString(dialogue.StartKnot);

            _playerObj = player;
            _playerStats = player != null ? player.GetComponent<PlayerStats>() : null;
            if (_playerStats == null) _playerStats = FindFirstObjectByType<PlayerStats>();
            _playerInventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (_playerInventory == null) _playerInventory = FindFirstObjectByType<PlayerInventory>();
            _reputationManager = FindFirstObjectByType<ReputationManager>();
            EnsureFactionCache();

            _currentDialogue = null;
            _currentInkDialogue = dialogue;
            _inkStory = story;
            _currentNpcFaction = npcFaction;
            _currentDialogueId = ResolveDialogueId(dialogue);
            _inkRecoveryAttempted = false;

            if (ui == null) RefreshReferences();
            if (ModalManager.Instance != null && DialogueUI.Instance != null)
                ModalManager.Instance.OpenModal(DialogueUI.Instance);

            IsDialogueActive = true;
            if (ui != null)
            {
                ui.ClearChoices();
                ui.SetText(string.Empty);
                ui.SetSpeaker(dialogue.NpcName);
            }

            ContinueInk();
        }

        private void BindInkFunctions(Story story)
        {
            story.BindExternalFunction<string, int>("has_item",
                (itemId, amount) => (object)HasItem(itemId, amount), true);
            story.BindExternalFunction<string>("item_count",
                itemId => (object)GetItemCount(itemId), true);
            story.BindExternalFunction<string>("quest_state",
                questId => (object)GetQuestState(questId), true);
            story.BindExternalFunction<string>("stat",
                statName => (object)GetStatValue(statName), true);
            story.BindExternalFunction<string>("skill",
                skillId => (object)GetSkillValue(skillId), true);
            story.BindExternalFunction<string>("reputation",
                factionId => (object)GetReputationValue(factionId), true);
            story.BindExternalFunction("npc_reputation",
                () => (object)GetNpcReputationValue(), true);
            story.BindExternalFunction<string>("has_flag",
                flagId => (object)HasFlag(flagId), true);
            story.BindExternalFunction<string>("is_equipped",
                itemId => (object)IsEquipped(itemId), true);
            story.BindExternalFunction<string>("quest_stage",
                questId => (object)GetQuestStage(questId), true);
        }

        private bool HasFlag(string flagId)
        {
            return dialogueState != null && dialogueState.GetFlag(flagId);
        }

        private bool IsEquipped(string itemId)
        {
            if (_playerInventory == null || string.IsNullOrWhiteSpace(itemId)) return false;
            foreach (var slot in _playerInventory.Slots)
            {
                if (slot == null || slot.Item == null) continue;
                if (slot.EquippedSlot == EquipmentType.None) continue;
                if (string.Equals(slot.Item.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private int GetQuestStage(string questId)
        {
            if (QuestManager.Instance == null || QuestManager.Instance.QuestCatalog == null) return 0;
            var quest = QuestManager.Instance.QuestCatalog.GetById(questId);
            if (quest == null)
            {
                Debug.LogWarning($"[Ink] Не найден квест для quest_stage: '{questId}'.");
                return 0;
            }
            return QuestManager.Instance.GetQuestStageNumber(quest);
        }

        private bool HasItem(string itemId, int amount)
        {
            if (amount <= 0) amount = 1;
            return GetItemCount(itemId) >= amount;
        }

        private int GetItemCount(string itemId)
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

        private int GetQuestState(string questId)
        {
            if (QuestManager.Instance == null || QuestManager.Instance.QuestCatalog == null)
                return -1;

            var quest = QuestManager.Instance.QuestCatalog.GetById(questId);
            if (quest == null)
            {
                Debug.LogWarning($"[Ink] Не найден квест для quest_state: '{questId}'.");
                return -1;
            }

            return QuestManager.Instance.GetQuestStateCode(quest);
        }

        private float GetStatValue(string statName)
        {
            if (_playerStats == null || string.IsNullOrWhiteSpace(statName)) return 0f;
            if (!Enum.TryParse(statName, true, out StatType stat))
            {
                Debug.LogWarning($"[Ink] Неизвестная характеристика: '{statName}'.");
                return 0f;
            }
            return _playerStats.GetStat(stat);
        }

        private int GetSkillValue(string skillId)
        {
            if (_playerStats == null || string.IsNullOrWhiteSpace(skillId)) return 0;
            return _playerStats.GetBaseSkillValue(skillId);
        }

        private int GetReputationValue(string factionId)
        {
            if (_reputationManager == null || string.IsNullOrWhiteSpace(factionId)) return 0;
            EnsureFactionCache();

            if (!_factionsById.TryGetValue(factionId, out var faction))
            {
                foreach (var pair in _factionsById)
                {
                    if (string.Equals(pair.Key, factionId, StringComparison.OrdinalIgnoreCase))
                    {
                        faction = pair.Value;
                        break;
                    }
                }
            }

            if (faction == null)
            {
                Debug.LogWarning($"[Ink] Не найдена фракция для reputation: '{factionId}'.");
                return 0;
            }
            return _reputationManager.GetReputation(faction);
        }

        private int GetNpcReputationValue()
        {
            if (_reputationManager == null || _currentNpcFaction == null) return 0;
            return _reputationManager.GetReputation(_currentNpcFaction);
        }

        private void EnsureFactionCache()
        {
            if (_factionsById != null) return;

            _factionsById = new Dictionary<string, FactionDataSO>(StringComparer.OrdinalIgnoreCase);
            foreach (var faction in Resources.LoadAll<FactionDataSO>("Factions"))
            {
                if (faction == null || string.IsNullOrWhiteSpace(faction.FactionId)) continue;
                _factionsById[faction.FactionId] = faction;
            }
        }

        private static string ResolveDialogueId(InkDialogueSO dialogue)
        {
            if (dialogue == null) return string.Empty;
            return !string.IsNullOrWhiteSpace(dialogue.DialogueId)
                ? dialogue.DialogueId.Trim()
                : dialogue.name;
        }

        private void ApplySavedInkState(Story story, string savedState)
        {
            if (story == null || string.IsNullOrWhiteSpace(savedState)) return;

            InkVariableSaveData data = null;
            try
            {
                data = JsonUtility.FromJson<InkVariableSaveData>(savedState);
            }
            catch (Exception)
            {
                // Старый формат — полный StoryState JSON, пробуем ниже.
            }

            bool isVariableFormat = data != null &&
                (data.Format == InkVariableSaveData.CurrentFormat ||
                 (data.Variables != null && data.Variables.Count > 0));
            if (isVariableFormat && data.Variables != null)
            {
                foreach (var entry in data.Variables)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Name)) continue;

                    object value = ParseInkValue(entry.Type, entry.Value);
                    if (value == null) continue;

                    try
                    {
                        story.variablesState[entry.Name] = value;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[Ink] Не удалось восстановить переменную '{entry.Name}': {exception.Message}");
                    }
                }
                return;
            }

            // Совместимость со старыми сейвами, где хранился полный StoryState.
            try
            {
                story.state.LoadJson(savedState);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Ink] Не удалось восстановить состояние диалога '{_currentDialogueId}': {exception.Message}");
                if (dialogueState != null && !string.IsNullOrWhiteSpace(_currentDialogueId))
                    dialogueState.ClearState(_currentDialogueId);
            }
        }

        private static object ParseInkValue(string typeName, string value)
        {
            if (value == null) return null;

            switch (typeName)
            {
                case nameof(Boolean):
                    return bool.TryParse(value, out bool boolValue) ? (object)boolValue : null;
                case nameof(Int32):
                    return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue)
                        ? (object)intValue
                        : null;
                case nameof(Single):
                    return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatValue)
                        ? (object)floatValue
                        : null;
                case nameof(Double):
                    return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleValue)
                        ? (object)doubleValue
                        : null;
                case nameof(String):
                    return value;
                default:
                    return null;
            }
        }

        private void SaveInkState()
        {
            if (dialogueState == null || _inkStory == null ||
                string.IsNullOrWhiteSpace(_currentDialogueId))
                return;

            try
            {
                var data = new InkVariableSaveData
                {
                    Format = InkVariableSaveData.CurrentFormat
                };
                foreach (string variableName in _inkStory.variablesState)
                {
                    object value = _inkStory.variablesState[variableName];
                    if (value == null) continue;

                    data.Variables.Add(new InkVariableEntry
                    {
                        Name = variableName,
                        Type = value.GetType().Name,
                        Value = Convert.ToString(value, CultureInfo.InvariantCulture)
                    });
                }

                dialogueState.SaveState(_currentDialogueId, JsonUtility.ToJson(data));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Ink] Не удалось сохранить состояние диалога '{_currentDialogueId}': {exception.Message}");
            }
        }

        private void ContinueInk()
        {
            if (_inkStory == null) return;

            string line = null;
            try
            {
                while (_inkStory.canContinue)
                {
                    string candidate = _inkStory.Continue();
                    ProcessInkTags(_inkStory.currentTags);

                    if (!IsDialogueActive || _inkStory == null)
                        return;

                    if (!string.IsNullOrWhiteSpace(candidate))
                    {
                        line = candidate.Trim();
                        break;
                    }
                }
            }
            catch (Exception exception)
            {
                HandleInkRuntimeError(exception);
                return;
            }

            if (ui == null) ui = DialogueUI.Instance;
            if (ui == null) return;

            ui.ClearChoices();
            ui.SetText(line ?? string.Empty);

            if (_inkStory.currentChoices.Count > 0)
            {
                foreach (var choice in _inkStory.currentChoices)
                {
                    bool isAvailable = EvaluateInkChoiceAvailability(choice, out string displayText);
                    ui.SpawnChoiceButton(displayText, choice.index, isAvailable, OnInkChoiceSelected);
                }
                SaveInkState();
                return;
            }

            if (_inkStory.canContinue)
            {
                ui.SpawnChoiceButton("[Продолжить]", 0, true, _ => ContinueInk());
            }
            else
            {
                ui.SpawnChoiceButton("[Закончить разговор]", 0, true, _ => EndDialogue());
            }

            SaveInkState();
        }

        private void HandleInkRuntimeError(Exception exception)
        {
            Debug.LogWarning($"[Ink] Ошибка выполнения диалога '{_currentDialogueId}': {exception.Message}");

            if (_currentInkDialogue == null || _currentInkDialogue.StoryFile == null ||
                !_currentInkDialogue.StoryFile.isCompiled)
            {
                EndDialogue();
                return;
            }

            if (_inkRecoveryAttempted)
            {
                if (ui != null)
                {
                    ui.ClearChoices();
                    ui.SetText("Не удалось продолжить разговор.");
                    ui.SpawnChoiceButton("[Закончить разговор]", 0, true, _ => EndDialogue());
                }
                return;
            }

            _inkRecoveryAttempted = true;
            if (dialogueState != null && !string.IsNullOrWhiteSpace(_currentDialogueId))
                dialogueState.ClearState(_currentDialogueId);

            try
            {
                _inkStory = new Story(_currentInkDialogue.StoryFile.storyJson);
                BindInkFunctions(_inkStory);
                if (!string.IsNullOrWhiteSpace(_currentInkDialogue.StartKnot))
                    _inkStory.ChoosePathString(_currentInkDialogue.StartKnot);
            }
            catch (Exception recoveryException)
            {
                Debug.LogError($"[Ink] Не удалось перезапустить диалог '{_currentDialogueId}': {recoveryException.Message}");
                EndDialogue();
                return;
            }

            ContinueInk();
        }

        /// <summary>
        /// Разбирает служебную метку в тексте выбора Ink вида "|req_stat:Charisma:3".
        /// Позволяет показывать недоступные проверки серыми, а не скрывать их из списка.
        /// </summary>
        private bool EvaluateInkChoiceAvailability(Choice choice, out string displayText)
        {
            displayText = choice != null ? choice.text ?? string.Empty : string.Empty;
            if (choice == null || string.IsNullOrEmpty(choice.text)) return true;

            const string marker = "@req_";
            int markerIndex = choice.text.LastIndexOf(marker, StringComparison.Ordinal);
            if (markerIndex < 0) return true;

            displayText = choice.text.Substring(0, markerIndex).TrimEnd();
            string metadata = choice.text.Substring(markerIndex + 1);
            string[] parts = metadata.Split(':');
            if (parts.Length == 0) return true;

            switch (parts[0])
            {
                case "req_stat":
                    if (parts.Length >= 3 &&
                        int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int statThreshold))
                        return GetStatValue(parts[1]) >= statThreshold;
                    return true;

                case "req_flag":
                    if (parts.Length >= 2)
                        return HasFlag(parts[1]);
                    return true;

                case "req_any_stat_flag":
                    if (parts.Length >= 4 &&
                        int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int anyThreshold))
                        return GetStatValue(parts[1]) >= anyThreshold || HasFlag(parts[3]);
                    return true;

                default:
                    return true;
            }
        }

        private void OnInkChoiceSelected(int choiceIndex)
        {
            if (_inkStory == null) return;
            _inkStory.ChooseChoiceIndex(choiceIndex);
            ContinueInk();
        }

        private void ProcessInkTags(List<string> tags)
        {
            if (tags == null) return;

            var context = new DialogueCommandContext
            {
                Player = _playerObj,
                Stats = _playerStats,
                Inventory = _playerInventory,
                Reputation = _reputationManager,
                StateManager = dialogueState,
                EndDialogue = EndDialogue,
                StartTrade = OpenNearestTrade
            };

            foreach (string rawTag in tags)
            {
                if (string.IsNullOrWhiteSpace(rawTag)) continue;
                _commandRegistry.Execute(rawTag.Trim(), context);
                if (QuestManager.Instance != null)
                    QuestManager.Instance.SyncFromFlags();
                if (!IsDialogueActive || _inkStory == null) return;
            }
        }

        private void OpenNearestTrade()
        {
            if (_playerObj == null || TradeUI.Instance == null) return;

            MerchantInfo nearest = null;
            float bestDistance = float.MaxValue;
            foreach (var merchant in FindObjectsByType<MerchantInfo>(FindObjectsSortMode.None))
            {
                float distance = Vector3.Distance(_playerObj.transform.position, merchant.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    nearest = merchant;
                }
            }

            if (nearest == null)
            {
                Debug.LogWarning("[Ink] Рядом не найден торговец для команды start_trade.");
                return;
            }

            EndDialogue();
            TradeUI.Instance.OpenTrade(nearest);
        }

        private int FindStartNodeIndex()
        {
            if (_currentDialogue == null || _currentDialogue.Nodes == null || _currentDialogue.Nodes.Count == 0) return -1;

            var stats = _playerObj != null ? _playerObj.GetComponent<PlayerStats>() : null;
            if (stats == null) stats = FindFirstObjectByType<PlayerStats>();

            var inv = _playerObj != null ? _playerObj.GetComponent<PlayerInventory>() : null;
            if (inv == null) inv = FindFirstObjectByType<PlayerInventory>();

            for (int i = 0; i < _currentDialogue.Nodes.Count; i++)
            {
                var node = _currentDialogue.Nodes[i];
                if (node == null) continue;

                bool isAvailable = true;
                if (node.Conditions != null)
                {
                    foreach (var condition in node.Conditions)
                    {
                        if (condition == null) continue;
                        if (!condition.IsMet(stats, inv, _currentNpcFaction)) { isAvailable = false; break; }
                    }
                }
                if (isAvailable) return i;
            }
            return -1;
        }

        private void DisplayNode(int index)
        {
            if (index < 0 || index >= _currentDialogue.Nodes.Count) { EndDialogue(); return; }

            _currentNodeIndex = index;
            var node = _currentDialogue.Nodes[index];
            if (node == null) { EndDialogue(); return; }

            ExecuteActions(node.OnEnterActions);
            ui.ClearChoices();
            ui.SetText(node.NpcText);

            var stats = _playerObj != null ? _playerObj.GetComponent<PlayerStats>() : null;
            if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
            var inv = _playerObj != null ? _playerObj.GetComponent<PlayerInventory>() : null;
            if (inv == null) inv = FindFirstObjectByType<PlayerInventory>();

            if (node.Choices != null && node.Choices.Count > 0)
            {
                foreach (var choice in node.Choices)
                {
                    if (choice == null) continue;

                    bool isAvailable = true;
                    if (choice.Conditions != null)
                    {
                        foreach (var condition in choice.Conditions)
                        {
                            if (condition == null) continue;
                            if (!condition.IsMet(stats, inv, _currentNpcFaction)) { isAvailable = false; break; }
                        }
                    }

                    ui.SpawnChoiceButton(choice.ChoiceText, choice.NextNodeIndex, isAvailable, (targetIdx) => {
                        ExecuteActions(choice.Actions);
                        DisplayNode(targetIdx);
                    });
                }
                ui.SpawnChoiceButton("[Уйти]", -1, true, (targetIdx) => EndDialogue());
            }
            else
            {
                if (node.EndDialogueHere)
                {
                    ui.SpawnChoiceButton("[Закончить разговор]", -1, true, (targetIdx) => EndDialogue());
                    return;
                }
                int nextIndex = index + 1;
                string btnText = (nextIndex >= _currentDialogue.Nodes.Count) ? "[Закончить разговор]" : "[Продолжить]";
                ui.SpawnChoiceButton(btnText, nextIndex, true, (targetIdx) => DisplayNode(nextIndex));
            }
        }

        private void ExecuteActions(List<DialogueAction> actions)
        {
            if (actions == null || _playerObj == null) return;
            foreach (var action in actions)
            {
                if (action != null) action.Execute(_playerObj);
            }
        }

        private IDialogueParticipant _participant;

        internal void SetParticipant(IDialogueParticipant participant, Transform target)
        {
            if (participant == null || !IsDialogueActive || DialogueUI.Instance == null || !DialogueUI.Instance.IsOpen)
                return;

            _participant = participant;
            participant.SetDialogueTarget(target);
        }

        private void ResumeParticipant()
        {
            var participant = _participant;
            _participant = null;
            if (participant is UnityEngine.Object owner && owner == null)
                return;
            participant?.SetDialogueTarget(null);
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;
            IsDialogueActive = false;
            Instance = null;
            ResumeParticipant();
        }

        public void EndDialogue()
        {
            if (ModalManager.Instance != null && DialogueUI.Instance != null)
                ModalManager.Instance.CloseModal(DialogueUI.Instance);
        }

        // 🛠 Вызывается из DialogueUI.OnModalHide()
        public void ForceCleanup()
        {
            SaveInkState();
            IsDialogueActive = false;
            _currentDialogue = null;
            _currentInkDialogue = null;
            _inkStory = null;
            _currentDialogueId = null;
            _inkRecoveryAttempted = false;
            _currentNpcFaction = null;
            ResumeParticipant();
        }
    }
}