using TMPro;
using UnityEngine;

namespace Game.RPG
{
    public class InteractionUI : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private PlayerPickpocketer pickpocketer; // 🛠 НОВОЕ
        [SerializeField] private GameObject panel;
        [SerializeField] private TextMeshProUGUI promptText;

        private string _interactPrompt;
        private string _pickpocketPrompt;
        private CanvasGroup _canvasGroup;

        private void Start()
        {
            if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
            if (pickpocketer == null) pickpocketer = FindFirstObjectByType<PlayerPickpocketer>();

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
        }

        private void OnDestroy()
        {
            if (interactor != null)
                interactor.OnInteractPromptChanged -= OnInteractPrompt;

            if (pickpocketer != null)
                pickpocketer.OnPickpocketPromptChanged -= OnPickpocketPrompt;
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

            // Приоритет: сначала проверяем взаимодействие (E), потом воровство (F)
            if (!string.IsNullOrEmpty(_interactPrompt))
            {
                show = true;
                textToShow = _interactPrompt;
                if (!textToShow.StartsWith("[")) textToShow = "[E] " + textToShow;
            }
            else if (!string.IsNullOrEmpty(_pickpocketPrompt))
            {
                show = true;
                textToShow = _pickpocketPrompt;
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
                _canvasGroup.blocksRaycasts = show;
                _canvasGroup.interactable = show;
            }
        }
    }
}