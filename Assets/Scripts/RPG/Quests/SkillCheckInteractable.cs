using UnityEngine;

namespace Game.RPG
{
    /// <summary>Интерактивный объект с проверкой навыка/характеристики и наградой-событием.</summary>
    public class SkillCheckInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactionText = "Попробовать";
        [SerializeField] private StatType statToCheck = StatType.Acrobatics;
        [SerializeField] private int difficulty = 3;
        [SerializeField] private string successEventId;
        [SerializeField] private string successFlagId;
        [SerializeField] private string failEventId;
        [SerializeField] private string requiredEquippedItemId;
        [SerializeField] private bool onceOnSuccess = true;

        private bool _succeeded;

        public string GetInteractionText() => interactionText;

        public void Interact(GameObject interactor)
        {
            if (_succeeded && onceOnSuccess) return;

            if (!QuestHookUtility.IsItemEquipped(interactor, requiredEquippedItemId))
            {
                ModalManager.Instance?.ShowToast("Нужен подходящий предмет.", ToastKind.Warning);
                return;
            }

            bool success = SkillCheckService.Check(statToCheck, difficulty);
            var manager = QuestManager.Instance;

            if (success)
            {
                if (manager != null)
                {
                    if (!string.IsNullOrWhiteSpace(successFlagId))
                        manager.SetFlag(successFlagId);
                    if (!string.IsNullOrWhiteSpace(successEventId))
                        manager.ReportEvent(successEventId);
                }
                _succeeded = true;
            }
            else if (manager != null && !string.IsNullOrWhiteSpace(failEventId))
            {
                manager.ReportEvent(failEventId);
            }
            else
            {
                ModalManager.Instance?.ShowToast("Проверка не пройдена.", ToastKind.Warning);
            }
        }
    }
}
