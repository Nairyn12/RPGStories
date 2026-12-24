using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.EventSystems;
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
        private bool _refreshFocus;
        private string _lastSpokenText;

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
            _lastSpokenText = null;
            if (dialoguePanel != null) dialoguePanel.SetActive(true);
            RpgAudio.PlayDialogueOpen();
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

            if (ModalManager.Instance == null && keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseDialogue();
                return;
            }

            if (_spawnedButtons.Count == 1 &&
                (ManualSubmit(keyboard.enterKey) || ManualSubmit(keyboard.spaceKey)))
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

        private bool ManualSubmit(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            if (!key.wasPressedThisFrame) return false;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == _spawnedButtons[0].gameObject &&
                events.currentInputModule is InputSystemUIInputModule module && module.submit?.action is { enabled: true } submit)
                foreach (var control in submit.controls)
                    if (control == key) return false;
            return true;
        }

        private void LateUpdate()
        {
            if (!_refreshFocus || !IsOpen) return;
            _refreshFocus = false;
            Button first = null, previous = null;
            foreach (var button in _spawnedButtons)
            {
                if (button == null || !button.interactable) continue;
                first ??= button;
                button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = previous };
                if (previous != null)
                {
                    var neighbors = previous.navigation;
                    neighbors.selectOnDown = button;
                    previous.navigation = neighbors;
                }
                previous = button;
            }
            EventSystem.current?.SetSelectedGameObject(first != null ? first.gameObject : null);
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
            if (!string.IsNullOrEmpty(text) && text != _lastSpokenText)
            {
                _lastSpokenText = text;
                RpgAudio.PlayDialogueBlip();
            }
        }

        public void ClearChoices()
        {
            foreach (var btn in _spawnedButtons)
            {
                if (btn == null) continue;
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == btn.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
                btn.gameObject.SetActive(false);
                Destroy(btn.gameObject);
            }
            _spawnedButtons.Clear();
            _refreshFocus = true;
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
            _refreshFocus = true;
        }
    }
}