using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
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

        private static readonly Key[] ChoiceKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
            Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9
        };

        private static readonly Key[] NumpadChoiceKeys =
        {
            Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5,
            Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9
        };

        private readonly List<Button> _spawnedButtons = new();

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

        private void Update()
        {
            if (!IsOpen) return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseDialogue();
                return;
            }

            if (_spawnedButtons.Count == 1 &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            {
                ClickChoice(0);
                return;
            }

            int count = Mathf.Min(_spawnedButtons.Count, ChoiceKeys.Length);
            for (int i = 0; i < count; i++)
            {
                if (keyboard[ChoiceKeys[i]].wasPressedThisFrame ||
                    keyboard[NumpadChoiceKeys[i]].wasPressedThisFrame)
                {
                    ClickChoice(i);
                    return;
                }
            }
        }

        private void ClickChoice(int index)
        {
            if (index < 0 || index >= _spawnedButtons.Count) return;
            var button = _spawnedButtons[index];
            if (button == null || !button.interactable) return;
            button.onClick.Invoke();
        }

        private void CloseDialogue()
        {
            if (DialogueRunner.Instance != null)
                DialogueRunner.Instance.EndDialogue();
            else if (ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(this);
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
            foreach (var btn in _spawnedButtons)
            {
                if (btn != null) Destroy(btn.gameObject);
            }
            _spawnedButtons.Clear();
        }

        public void SpawnChoiceButton(string text, int targetIndex, bool isAvailable, System.Action<int> onChoiceSelected)
        {
            if (choiceButtonPrefab == null || choicesContainer == null) return;

            GameObject btnObj = Instantiate(choiceButtonPrefab, choicesContainer);
            var tmp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null) tmp.text = text;

            Button btn = btnObj.GetComponent<Button>();
            if (btn == null) return;

            btn.interactable = isAvailable;

            if (!isAvailable && tmp != null) tmp.color = Color.gray;

            btn.onClick.AddListener(() => {
                onChoiceSelected?.Invoke(targetIndex);
            });

            _spawnedButtons.Add(btn);
        }
    }
}