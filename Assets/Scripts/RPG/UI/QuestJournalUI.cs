using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class QuestJournalUI : MonoBehaviour, IModalWindow
    {
        public static QuestJournalUI Instance { get; private set; }

        [Header("UI")]
        [SerializeField] private GameObject journalPanel;
        [SerializeField] private Transform questListParent;
        [SerializeField] private GameObject questEntryPrefab;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private TMPro.TextMeshProUGUI titleText;
        [SerializeField] private TMPro.TextMeshProUGUI descText;
        [SerializeField] private TMPro.TextMeshProUGUI objectivesText;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.QuestJournal;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }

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
                QuestManager.Instance.OnQuestsChanged += RefreshList;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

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
                QuestManager.Instance.OnQuestsChanged -= RefreshList;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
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

        // ==== Логика UI (без изменений) ====
        public void RefreshList()
        {
            foreach (var entry in _spawnedEntries) Destroy(entry);
            _spawnedEntries.Clear();

            if (QuestManager.Instance == null)
            {
                ClearDetails();
                return;
            }

            ActiveQuest selected = null;

            foreach (var activeQuest in QuestManager.Instance.ActiveQuests)
            {
                if (activeQuest == null || activeQuest.Quest == null) continue;

                GameObject entryObj = Instantiate(questEntryPrefab, questListParent);
                var entryUI = entryObj.GetComponent<QuestJournalEntryUI>();
                if (entryUI != null)
                {
                    entryUI.Setup(activeQuest, this);
                    entryUI.SetSelected(activeQuest.Quest.QuestId == _selectedQuestId);
                    _spawnedEntries.Add(entryObj);
                }

                if (activeQuest.Quest.QuestId == _selectedQuestId)
                    selected = activeQuest;
            }

            if (selected != null)
                ShowDetailsInternal(selected);
            else
            {
                _selectedQuestId = null;
                ClearDetails();
            }
        }

        public void ShowDetails(ActiveQuest activeQuest)
        {
            if (activeQuest == null || activeQuest.Quest == null) return;

            _selectedQuestId = activeQuest.Quest.QuestId;
            ShowDetailsInternal(activeQuest);

            foreach (var entryObj in _spawnedEntries)
            {
                if (entryObj == null) continue;
                var entryUI = entryObj.GetComponent<QuestJournalEntryUI>();
                if (entryUI != null)
                    entryUI.SetSelected(entryUI.QuestId == _selectedQuestId);
            }
        }

        private void ShowDetailsInternal(ActiveQuest activeQuest)
        {
            if (titleText != null) titleText.text = activeQuest.Quest.Title;
            if (descText != null) descText.text = activeQuest.Quest.Description;
            if (objectivesText != null) objectivesText.text = "";

            int count = Mathf.Min(activeQuest.Quest.Objectives.Count, activeQuest.Progress.Count);
            for (int i = 0; i < count; i++)
            {
                var obj = activeQuest.Quest.Objectives[i];
                int current = activeQuest.Progress[i];
                string objName = FormatObjective(obj);

                string color = current >= obj.RequiredAmount ? "green" : "white";
                if (objectivesText != null)
                    objectivesText.text += $"- <color={color}>{objName}: {current}/{obj.RequiredAmount}</color>\n";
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
                _ => target
            };
        }

        private static string PrettyId(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return "цель";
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