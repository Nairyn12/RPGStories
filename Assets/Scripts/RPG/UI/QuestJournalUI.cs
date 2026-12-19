using System.Collections.Generic;
using Game.RPG;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.RPG
{
    public class QuestJournalUI : MonoBehaviour, IModalWindow
    {
        public enum JournalTab
        {
            Active,
            Completed,
            Failed
        }

        public static QuestJournalUI Instance { get; private set; }

        [Header("UI")]
        [SerializeField] private GameObject journalPanel;
        [SerializeField] private Transform questListParent;
        [SerializeField] private GameObject questEntryPrefab;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMPro.TextMeshProUGUI titleText;
        [SerializeField] private TMPro.TextMeshProUGUI descText;
        [SerializeField] private TMPro.TextMeshProUGUI objectivesText;

        [Header("Tabs")]
        [SerializeField] private Button activeTabButton;
        [SerializeField] private Button completedTabButton;
        [SerializeField] private Button failedTabButton;
        [SerializeField] private Color tabSelectedColor = new Color(0.55f, 0.42f, 0.18f, 0.95f);
        [SerializeField] private Color tabNormalColor = new Color(0.13f, 0.13f, 0.17f, 0.95f);

        // ==== IModalWindow ====
        public ModalType Type => ModalType.QuestJournal;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }
        public GameObject FocusRoot => journalPanel;

        public JournalTab CurrentTab { get; private set; } = JournalTab.Active;
        public string SelectedQuestId => _selectedQuestId;

        private readonly List<GameObject> _spawnedEntries = new();
        private PlayerControls _controls;
        private string _selectedQuestId;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
        }

        private void Start()
        {
            if (journalPanel != null) journalPanel.SetActive(false);
            IsOpen = false;

            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.OnQuestsChanged += RefreshList;
                QuestManager.Instance.OnQuestStarted += HandleQuestStarted;
                QuestManager.Instance.OnQuestReady += HandleQuestReady;
                QuestManager.Instance.OnQuestStageAdvanced += HandleQuestStageAdvanced;
                QuestManager.Instance.OnQuestCompleted += HandleQuestCompleted;
                QuestManager.Instance.OnQuestFailed += HandleQuestFailed;
                QuestManager.Instance.OnQuestAbandoned += HandleQuestAbandoned;
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            if (activeTabButton != null)
            {
                activeTabButton.onClick.RemoveAllListeners();
                activeTabButton.onClick.AddListener(() => SelectTab(JournalTab.Active));
            }
            if (completedTabButton != null)
            {
                completedTabButton.onClick.RemoveAllListeners();
                completedTabButton.onClick.AddListener(() => SelectTab(JournalTab.Completed));
            }
            if (failedTabButton != null)
            {
                failedTabButton.onClick.RemoveAllListeners();
                failedTabButton.onClick.AddListener(() => SelectTab(JournalTab.Failed));
            }

            UpdateTabVisuals();

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.ToggleJournal.performed += OnTogglePressed;
        }

        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.ToggleJournal.performed -= OnTogglePressed;
        }

        private void OnDestroy()
        {
            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.OnQuestsChanged -= RefreshList;
                QuestManager.Instance.OnQuestStarted -= HandleQuestStarted;
                QuestManager.Instance.OnQuestReady -= HandleQuestReady;
                QuestManager.Instance.OnQuestStageAdvanced -= HandleQuestStageAdvanced;
                QuestManager.Instance.OnQuestCompleted -= HandleQuestCompleted;
                QuestManager.Instance.OnQuestFailed -= HandleQuestFailed;
                QuestManager.Instance.OnQuestAbandoned -= HandleQuestAbandoned;
            }

            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
        }

        private void HandleQuestStarted(QuestDataSO quest)
        {
            if (quest != null)
                ModalManager.Instance?.ShowToast($"Новый квест: {quest.Title}", ToastKind.Info);
        }

        private void HandleQuestReady(QuestDataSO quest)
        {
            if (quest != null)
                ModalManager.Instance?.ShowToast($"Квест готов к сдаче: {quest.Title}", ToastKind.Success);
        }

        private void HandleQuestStageAdvanced(QuestDataSO quest, int stageIndex)
        {
            if (quest == null) return;
            string title = quest.GetStageTitle(stageIndex);
            string message = string.IsNullOrWhiteSpace(title)
                ? $"Квест обновлён: {quest.Title}"
                : $"{quest.Title}: {title}";
            ModalManager.Instance?.ShowToast(message, ToastKind.Info);
        }

        private void HandleQuestCompleted(QuestDataSO quest, string outcomeId)
        {
            if (quest != null)
                ModalManager.Instance?.ShowToast($"Квест завершён: {quest.Title}", ToastKind.Success);
        }

        private void HandleQuestFailed(QuestDataSO quest)
        {
            if (quest != null)
                ModalManager.Instance?.ShowToast($"Квест провален: {quest.Title}", ToastKind.Warning);
        }

        private void HandleQuestAbandoned(QuestDataSO quest)
        {
            if (quest != null)
                ModalManager.Instance?.ShowToast($"Квест отменён: {quest.Title}", ToastKind.Warning);
        }

        private void OnTogglePressed(InputAction.CallbackContext ctx)
        {
            if (DialogueRunner.IsDialogueActive) return;
            if (ModalManager.Instance == null) return;

            ModalManager.Instance.ToggleInfoWindow(this);
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (journalPanel != null) journalPanel.SetActive(true);
            _selectedQuestId = null;
            CurrentTab = JournalTab.Active;
            UpdateTabVisuals();
            RefreshList();
            ClearDetails();
        }

        public void Close()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(this);
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (journalPanel != null) journalPanel.SetActive(false);
            if (TooltipManager.Instance != null)
                TooltipManager.Instance.HideTooltip();
        }

        public void SelectTab(JournalTab tab)
        {
            CurrentTab = tab;
            _selectedQuestId = null;
            UpdateTabVisuals();
            RefreshList();
            ClearDetails();
        }

        private void UpdateTabVisuals()
        {
            SetTabColor(activeTabButton, CurrentTab == JournalTab.Active);
            SetTabColor(completedTabButton, CurrentTab == JournalTab.Completed);
            SetTabColor(failedTabButton, CurrentTab == JournalTab.Failed);
        }

        private void SetTabColor(Button button, bool selected)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null) image.color = selected ? tabSelectedColor : tabNormalColor;
        }

        // ==== Логика UI (вызывается кнопками) ====
        public void RefreshList()
        {
            foreach (var entry in _spawnedEntries) Destroy(entry);
            _spawnedEntries.Clear();

            if (QuestManager.Instance == null)
            {
                ClearDetails();
                return;
            }

            if (questListParent == null || questEntryPrefab == null)
            {
                ClearDetails();
                return;
            }

            if (CurrentTab == JournalTab.Active)
            {
                foreach (var activeQuest in QuestManager.Instance.ActiveQuests)
                {
                    if (activeQuest == null || activeQuest.Quest == null) continue;
                    SpawnEntry(activeQuest.Quest, activeQuest, null, CurrentTab);
                }
            }
            else if (CurrentTab == JournalTab.Completed)
            {
                foreach (var record in QuestManager.Instance.CompletedQuests)
                {
                    if (record == null || record.Quest == null) continue;
                    SpawnEntry(record.Quest, null, record, CurrentTab);
                }
            }
            else
            {
                foreach (var record in QuestManager.Instance.FailedQuests)
                {
                    if (record == null || record.Quest == null) continue;
                    SpawnEntry(record.Quest, null, record, CurrentTab);
                }
                foreach (var record in QuestManager.Instance.AbandonedQuests)
                {
                    if (record == null || record.Quest == null) continue;
                    SpawnEntry(record.Quest, null, record, CurrentTab);
                }
            }

            if (!string.IsNullOrEmpty(_selectedQuestId))
                RefreshSelectionVisuals();
        }

        private void SpawnEntry(QuestDataSO quest, ActiveQuest activeQuest, QuestRecord record, JournalTab tab)
        {
            GameObject entryObj = Instantiate(questEntryPrefab, questListParent);
            var entryUI = entryObj.GetComponent<QuestJournalEntryUI>();
            if (entryUI != null)
            {
                if (activeQuest != null) entryUI.Setup(activeQuest, this);
                else entryUI.Setup(record, this, tab);
                entryUI.SetSelected(quest.QuestId == _selectedQuestId);
                _spawnedEntries.Add(entryObj);
            }
            else
            {
                Destroy(entryObj);
            }
        }

        private void RefreshSelectionVisuals()
        {
            foreach (var entryObj in _spawnedEntries)
            {
                if (entryObj == null) continue;
                var entryUI = entryObj.GetComponent<QuestJournalEntryUI>();
                if (entryUI != null)
                    entryUI.SetSelected(entryUI.QuestId == _selectedQuestId);
            }
        }

        public void ShowDetails(QuestDataSO quest, ActiveQuest activeQuest, QuestRecord record, JournalTab tab)
        {
            if (quest == null) return;

            _selectedQuestId = quest.QuestId;
            ShowDetailsInternal(quest, activeQuest, record, tab);
            RefreshSelectionVisuals();
        }

        public void ShowDetails(ActiveQuest activeQuest)
        {
            if (activeQuest == null || activeQuest.Quest == null) return;
            ShowDetails(activeQuest.Quest, activeQuest, null, JournalTab.Active);
        }

        private void ShowDetailsInternal(QuestDataSO quest, ActiveQuest activeQuest, QuestRecord record, JournalTab tab)
        {
            if (titleText != null) titleText.text = quest.Title;

            string description = quest.Description ?? string.Empty;
            if (activeQuest != null)
            {
                var sb = new System.Text.StringBuilder();
                string stageTitle = quest.GetStageTitle(activeQuest.CurrentStageIndex);
                string stageDescription = quest.GetStageDescription(activeQuest.CurrentStageIndex);
                if (!string.IsNullOrWhiteSpace(stageTitle))
                    sb.Append("<b>").Append(stageTitle).Append("</b>");
                if (!string.IsNullOrWhiteSpace(stageDescription))
                {
                    if (sb.Length > 0) sb.Append("\n\n");
                    sb.Append(stageDescription);
                }
                string hint = TestIslandJournalHints.GetActiveHint(quest, activeQuest, QuestManager.Instance);
                if (!string.IsNullOrWhiteSpace(hint))
                {
                    if (sb.Length > 0) sb.Append("\n\n");
                    sb.Append("<color=#C9D6A3>").Append(hint).Append("</color>");
                }
                description = sb.ToString();
            }
            else if (string.IsNullOrWhiteSpace(description))
            {
                description = string.Empty;
            }
            if (descText != null) descText.text = description;

            if (objectivesText == null) return;
            objectivesText.text = string.Empty;

            if (activeQuest != null)
            {
                var objectives = quest.GetObjectives(activeQuest.CurrentStageIndex);
                for (int i = 0; i < objectives.Count; i++)
                {
                    var obj = objectives[i];
                    if (obj == null) continue;
                    int required = Mathf.Max(1, obj.RequiredAmount);
                    int current = i < activeQuest.Progress.Count ? activeQuest.Progress[i] : 0;
                    string objName = FormatObjective(obj);
                    string color = current >= required ? "green" : "white";
                    objectivesText.text += $"- <color={color}>{objName}: {current}/{required}</color>\n";
                }
                if (activeQuest.IsReadyToTurnIn)
                    objectivesText.text += "\n<color=#FFD966>Квест готов к сдаче.</color>";
            }
            else if (tab == JournalTab.Completed)
            {
                string outcomeId = record != null ? record.OutcomeId : null;
                string outcomeTitle = quest.ResolveOutcomeTitle(outcomeId);
                string overrideTitle;
                string overrideDescription;
                if (TestIslandJournalHints.TryGetCompletedOverride(
                        quest, record, QuestManager.Instance, out overrideTitle, out overrideDescription))
                {
                    objectivesText.text = $"<color=#A6E3A1>Итог: {overrideTitle}</color>";
                    if (!string.IsNullOrWhiteSpace(overrideDescription))
                        objectivesText.text += $"\n{overrideDescription}";
                    return;
                }
                objectivesText.text = $"<color=#A6E3A1>Завершён: {outcomeTitle}</color>";
                var outcome = quest.GetOutcome(outcomeId);
                if (outcome != null && !string.IsNullOrWhiteSpace(outcome.Description))
                    objectivesText.text += $"\n{outcome.Description}";
            }
            else
            {
                bool abandoned = record != null && string.Equals(record.OutcomeId, "abandoned", System.StringComparison.OrdinalIgnoreCase);
                objectivesText.text = abandoned
                    ? "<color=#E6B8A2>Квест отменён.</color>"
                    : "<color=#E6A2A2>Квест провален.</color>";
            }
        }

        private static string FormatObjective(QuestObjective obj)
        {
            if (obj == null) return "Цель";
            if (!string.IsNullOrWhiteSpace(obj.DisplayText)) return obj.DisplayText;

            string target = PrettyId(obj.TargetId);
            return obj.Type switch
            {
                ObjectiveType.KillEnemy => $"Убить: {target}",
                ObjectiveType.CollectItem => $"Собрать: {target}",
                ObjectiveType.TalkToNPC => $"Поговорить: {target}",
                ObjectiveType.ReachLocation => $"Посетить: {target}",
                ObjectiveType.Interact => $"Осмотреть: {target}",
                _ => target
            };
        }

        private static string PrettyId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "Цель";
            string text = id.Replace('_', ' ').Trim();
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private void ClearDetails()
        {
            if (titleText != null) titleText.text = "Выберите квест";
            if (descText != null) descText.text = "";
            if (objectivesText != null) objectivesText.text = "";
        }
    }
}
