using TMPro;
using UnityEngine;

namespace Game.RPG
{
    public class InteractionUI : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private PlayerPickpocketer pickpocketer; // 🛠 НОВОЕ
        [SerializeField] private PlayerController playerController;
        [SerializeField] private GameObject panel;
        [SerializeField] private TextMeshProUGUI promptText;

        private string _interactPrompt;
        private string _pickpocketPrompt;
        private CanvasGroup _canvasGroup;
        private bool _usingGamepad;

        private void Update()
        {
            if (_usingGamepad == GamepadModalPointer.UsingGamepad) return;
            _usingGamepad = GamepadModalPointer.UsingGamepad;
            UpdatePanel();
        }

        private void Start()
        {
            if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
            if (pickpocketer == null) pickpocketer = FindFirstObjectByType<PlayerPickpocketer>();
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();

            if (panel != null)
            {
                _canvasGroup = panel.GetComponent<CanvasGroup>();
                if (_canvasGroup == null) _canvasGroup = panel.AddComponent<CanvasGroup>();
                panel.SetActive(true);
                _canvasGroup.alpha = 0f;
                _canvasGroup.blocksRaycasts = false;
                _canvasGroup.interactable = false;
            }

            if (promptText != null)
                promptText.text = string.Empty;

            if (interactor != null)
                interactor.OnInteractPromptChanged += OnInteractPrompt;

            if (pickpocketer != null)
                pickpocketer.OnPickpocketPromptChanged += OnPickpocketPrompt;

            if (ModalManager.Instance != null)
                ModalManager.Instance.OnStateChanged += OnModalStateChanged;

            UpdatePanel();
        }

        private void OnDestroy()
        {
            if (interactor != null)
                interactor.OnInteractPromptChanged -= OnInteractPrompt;

            if (pickpocketer != null)
                pickpocketer.OnPickpocketPromptChanged -= OnPickpocketPrompt;

            if (ModalManager.Instance != null)
                ModalManager.Instance.OnStateChanged -= OnModalStateChanged;
        }

        private void OnModalStateChanged(ModalSnapshot snapshot)
        {
            UpdatePanel();
        }

        private void OnInteractPrompt(string text)
        {
            _interactPrompt = text;
            UpdatePanel();
        }

        private void OnPickpocketPrompt(string text)
        {
            _pickpocketPrompt = text;
            UpdatePanel();
        }

        private void UpdatePanel()
        {
            if (panel == null) return;

            bool show = false;
            string textToShow = null;

            bool modalOpen = ModalManager.Instance != null &&
                             ModalManager.Instance.CurrentSnapshot.HasAny;
            bool crouching = playerController != null && playerController.IsCrouching;
            bool npcTarget = interactor != null && interactor.CurrentInteractable is NPCInteractable;

            // В приседе на NPC показываем кражу, в остальное время — обычное действие.
            if (!modalOpen && crouching && npcTarget && !string.IsNullOrEmpty(_pickpocketPrompt))
            {
                show = true;
                textToShow = (_usingGamepad ? "[Y] " : "[F] ") + _pickpocketPrompt;
            }
            else if (!modalOpen && !string.IsNullOrEmpty(_interactPrompt))
            {
                show = true;
                textToShow = _interactPrompt;
                if (!textToShow.StartsWith("[")) textToShow = (_usingGamepad ? "[X] " : "[E] ") + textToShow;
            }

            if (show && !panel.activeSelf)
                panel.SetActive(true);

            if (promptText != null)
            {
                string desired = show ? textToShow : string.Empty;
                if (promptText.text != desired)
                    promptText.text = desired;
            }

            if (_canvasGroup == null)
                _canvasGroup = panel.GetComponent<CanvasGroup>();

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = show ? 1f : 0f;
                // Подсказка не должна перехватывать клики/рейкасты.
                _canvasGroup.blocksRaycasts = false;
                _canvasGroup.interactable = false;
            }
        }
    }
}