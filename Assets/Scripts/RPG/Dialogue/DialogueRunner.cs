using System;
using System.Collections.Generic;
using Ink.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class DialogueRunner : MonoBehaviour
    {
        public static DialogueRunner Instance { get; private set; }
        public static bool IsDialogueActive { get; private set; } = false;

        [SerializeField] private DialogueUI ui;
        [SerializeField] private PlayerController playerController;

        private DialogueSO _currentDialogue;
        private int _currentNodeIndex;
        private InkDialogueSO _currentInkDialogue;
        private Story _inkStory;
        private GameObject _playerObj;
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

        public void StartInkDialogue(InkDialogueSO dialogue, GameObject player)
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

            if (!string.IsNullOrWhiteSpace(dialogue.StartKnot))
                story.ChoosePathString(dialogue.StartKnot);

            _playerObj = player;
            _currentDialogue = null;
            _currentInkDialogue = dialogue;
            _inkStory = story;
            _currentNpcFaction = null;

            if (ui == null) RefreshReferences();
            if (ModalManager.Instance != null && DialogueUI.Instance != null)
                ModalManager.Instance.OpenModal(DialogueUI.Instance);

            IsDialogueActive = true;
            if (ui != null) ui.SetSpeaker(dialogue.NpcName);

            ContinueInk();
        }

        private void ContinueInk()
        {
            if (_inkStory == null) return;

            string line = null;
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

            if (ui == null) ui = DialogueUI.Instance;
            if (ui == null) return;

            ui.ClearChoices();
            ui.SetText(line ?? string.Empty);

            if (_inkStory.currentChoices.Count > 0)
            {
                foreach (var choice in _inkStory.currentChoices)
                {
                    ui.SpawnChoiceButton(choice.text, choice.index, true, OnInkChoiceSelected);
                }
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

            foreach (string rawTag in tags)
            {
                if (string.IsNullOrWhiteSpace(rawTag)) continue;
                string tag = rawTag.Trim();

                if (tag.StartsWith("start_quest:", StringComparison.OrdinalIgnoreCase))
                {
                    string questId = tag.Substring("start_quest:".Length).Trim();
                    var quest = QuestManager.Instance != null && QuestManager.Instance.QuestCatalog != null
                        ? QuestManager.Instance.QuestCatalog.GetById(questId)
                        : null;

                    if (quest != null)
                        QuestManager.Instance.StartQuest(quest);
                    else
                        Debug.LogWarning($"[Ink] Не найден квест для команды start_quest: '{questId}'.");
                }
                else if (tag.Equals("start_trade", StringComparison.OrdinalIgnoreCase))
                {
                    OpenNearestTrade();
                    if (!IsDialogueActive || _inkStory == null) return;
                }
                else
                {
                    Debug.LogWarning($"[Ink] Неизвестная команда: '{tag}'.");
                }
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

        public void EndDialogue()
        {
            if (ModalManager.Instance != null && DialogueUI.Instance != null)
                ModalManager.Instance.CloseModal(DialogueUI.Instance);
        }

        // 🛠 Вызывается из DialogueUI.OnModalHide()
        public void ForceCleanup()
        {
            IsDialogueActive = false;
            _currentDialogue = null;
            _currentInkDialogue = null;
            _inkStory = null;
            _currentNpcFaction = null;
        }
    }
}