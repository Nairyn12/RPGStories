using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class DialogueUI : MonoBehaviour, IModalWindow
    {
        public static DialogueUI Instance { get; private set; }

        [Header("Panel")]
        [SerializeField] private GameObject dialoguePanel;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI dialogueText;

        [Header("Choices")]
        [SerializeField] private Transform choicesContainer;
        [SerializeField] private GameObject choiceButtonPrefab;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Dialogue;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        private List<GameObject> _spawnedButtons = new();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            IsOpen = false;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (dialoguePanel != null) dialoguePanel.SetActive(true);
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (dialoguePanel != null) dialoguePanel.SetActive(false);
            ClearChoices();

            if (DialogueRunner.Instance != null)
                DialogueRunner.Instance.ForceCleanup();
        }

        // ==== Логика UI ====
        public void SetSpeaker(string npcName)
        {
            if (nameText != null) nameText.text = npcName;
        }

        public void SetText(string text)
        {
            if (dialogueText != null) dialogueText.text = text;
        }

        public void ClearChoices()
        {
            foreach (var btn in _spawnedButtons) Destroy(btn);
            _spawnedButtons.Clear();
        }

        public void SpawnChoiceButton(string text, int targetIndex, bool isAvailable, System.Action<int> onChoiceSelected)
        {
            GameObject btnObj = Instantiate(choiceButtonPrefab, choicesContainer);
            var tmp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            tmp.text = text;

            Button btn = btnObj.GetComponent<Button>();
            btn.interactable = isAvailable;

            if (!isAvailable) tmp.color = Color.gray;

            btn.onClick.AddListener(() => {
                onChoiceSelected?.Invoke(targetIndex);
            });

            _spawnedButtons.Add(btnObj);
        }
    }
}