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

        private void Start()
        {
            if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
            if (pickpocketer == null) pickpocketer = FindFirstObjectByType<PlayerPickpocketer>();

            panel.SetActive(false);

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
            // Приоритет: сначала проверяем взаимодействие (E), потом воровство (F)
            if (!string.IsNullOrEmpty(_interactPrompt))
            {
                panel.SetActive(true);
                promptText.text = _interactPrompt;
            }
            else if (!string.IsNullOrEmpty(_pickpocketPrompt))
            {
                panel.SetActive(true);
                promptText.text = _pickpocketPrompt;
            }
            else
            {
                panel.SetActive(false);
            }
        }
    }
}