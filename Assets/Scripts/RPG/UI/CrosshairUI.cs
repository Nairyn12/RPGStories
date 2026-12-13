using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class CrosshairUI : MonoBehaviour
    {
        [SerializeField] private Image dot;
        [SerializeField] private PlayerInteractor interactor;

        private bool _modalOpen;

        private void Start()
        {
            if (interactor == null)
                interactor = FindFirstObjectByType<PlayerInteractor>();

            if (interactor != null)
                interactor.OnInteractPromptChanged += HandlePrompt;

            if (ModalManager.Instance != null)
            {
                ModalManager.Instance.OnStateChanged += HandleModalState;
                HandleModalState(ModalManager.Instance.CurrentSnapshot);
            }

            HandlePrompt(null);
        }

        private void OnDestroy()
        {
            if (interactor != null)
                interactor.OnInteractPromptChanged -= HandlePrompt;

            if (ModalManager.Instance != null)
                ModalManager.Instance.OnStateChanged -= HandleModalState;
        }

        private void HandlePrompt(string prompt)
        {
            if (dot == null) return;

            bool hasTarget = !string.IsNullOrEmpty(prompt);
            dot.color = hasTarget
                ? new Color(0.4f, 1f, 0.5f, 0.95f)
                : new Color(1f, 1f, 1f, 0.55f);
            dot.enabled = !_modalOpen;
        }

        private void HandleModalState(ModalSnapshot snapshot)
        {
            _modalOpen = snapshot.HasAny;
            if (dot != null)
                dot.enabled = !_modalOpen;
        }
    }
}
