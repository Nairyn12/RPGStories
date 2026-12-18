using UnityEngine;

namespace Game.RPG
{
    /// <summary>Универсальный интерактивный объект: отправляет событие/взаимодействие в квестовую систему.</summary>
    public class QuestInteractableEvent : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactionText = "Осмотреть";
        [SerializeField] private string objectId;
        [SerializeField] private string topicId;
        [SerializeField] private string eventId;
        [SerializeField] private string successFlagId;
        [SerializeField] private string requiredEquippedItemId;
        [SerializeField] private string requiredFlag;
        [SerializeField] private string forbiddenFlag;
        [SerializeField] private string blockedMessage = "Нужно что-то ещё.";
        [SerializeField] private bool reportInteract = true;
        [SerializeField] private bool once;

        private bool _used;

        public string GetInteractionText() => interactionText;

        public void Interact(GameObject interactor)
        {
            if (once && _used) return;

            var manager = QuestManager.Instance;
            if (!string.IsNullOrWhiteSpace(requiredFlag) &&
                (manager == null || !manager.GetFlag(requiredFlag)))
            {
                ModalManager.Instance?.ShowToast(blockedMessage, ToastKind.Warning);
                return;
            }

            if (!string.IsNullOrWhiteSpace(forbiddenFlag) &&
                manager != null && manager.GetFlag(forbiddenFlag))
            {
                ModalManager.Instance?.ShowToast(blockedMessage, ToastKind.Warning);
                return;
            }

            if (!QuestHookUtility.IsItemEquipped(interactor, requiredEquippedItemId))
            {
                ModalManager.Instance?.ShowToast(blockedMessage, ToastKind.Warning);
                return;
            }

            _used = true;
            if (manager != null)
            {
                if (!string.IsNullOrWhiteSpace(successFlagId))
                    manager.SetFlag(successFlagId);
                if (!string.IsNullOrWhiteSpace(eventId))
                    manager.ReportEvent(eventId);
                if (reportInteract && !string.IsNullOrWhiteSpace(objectId))
                    manager.ReportInteract(objectId, topicId ?? string.Empty);
            }
        }
    }
}
