using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.RPG
{
    public class PickpocketPlayerSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private Image highlight;

        public PlayerInventory.InventorySlot Slot { get; private set; }
        private PickpocketUI _pickpocketUI;

        public void Setup(PlayerInventory.InventorySlot slot, PickpocketUI pickpocketUI)
        {
            Slot = slot;
            _pickpocketUI = pickpocketUI;

            if (Slot == null || Slot.Item == null)
            {
                if (iconImage != null) iconImage.gameObject.SetActive(false);
                if (amountText != null) amountText.text = "";
                return;
            }

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(true);
                iconImage.sprite = Slot.Item.Icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }
            if (amountText != null)
                amountText.text = Slot.Amount > 1 ? Slot.Amount.ToString() : "";

            SetHighlighted(false);
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlight != null) highlight.gameObject.SetActive(highlighted);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (_pickpocketUI != null) _pickpocketUI.SelectPlayerSlot(Slot);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Slot != null && Slot.Item != null && TooltipManager.Instance != null)
                TooltipManager.Instance.ShowTooltip(Slot.Item, transform.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }
    }
}