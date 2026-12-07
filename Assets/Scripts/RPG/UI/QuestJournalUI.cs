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
        [SerializeField] private TMPro.TextMeshProUGUI titleText;
        [SerializeField] private TMPro.TextMeshProUGUI descText;
        [SerializeField] private TMPro.TextMeshProUGUI objectivesText;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.QuestJournal;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }

        private List<GameObject> _spawnedEntries = new();
        private PlayerControls _controls;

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
            RefreshList();
            ClearDetails();
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (journalPanel != null) journalPanel.SetActive(false);
        }

        // ==== Логика UI (без изменений) ====
        public void RefreshList()
        {
            foreach (var entry in _spawnedEntries) Destroy(entry);
            _spawnedEntries.Clear();
            ClearDetails();

            if (QuestManager.Instance == null) return;

            foreach (var activeQuest in QuestManager.Instance.ActiveQuests)
            {
                GameObject entryObj = Instantiate(questEntryPrefab, questListParent);
                var entryUI = entryObj.GetComponent<QuestJournalEntryUI>();
                if (entryUI != null)
                {
                    entryUI.Setup(activeQuest, this);
                    _spawnedEntries.Add(entryObj);
                }
            }
        }

        public void ShowDetails(ActiveQuest activeQuest)
        {
            if (activeQuest == null) return;

            titleText.text = activeQuest.Quest.Title;
            descText.text = activeQuest.Quest.Description;
            objectivesText.text = "";

            for (int i = 0; i < activeQuest.Quest.Objectives.Count; i++)
            {
                var obj = activeQuest.Quest.Objectives[i];
                int current = activeQuest.Progress[i];
                string objName = obj.TargetId;

                string color = (current >= obj.RequiredAmount) ? "green" : "white";
                objectivesText.text += $"- <color={color}>{objName}: {current}/{obj.RequiredAmount}</color>\n";
            }
        }

        private void ClearDetails()
        {
            titleText.text = "Выберите квест";
            descText.text = "";
            objectivesText.text = "";
        }
    }
}