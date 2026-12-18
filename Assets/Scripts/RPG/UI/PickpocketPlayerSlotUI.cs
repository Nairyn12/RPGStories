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
        private bool _canPlant;

        public void Setup(PlayerInventory.InventorySlot slot, PickpocketUI pickpocketUI, bool canPlant = true)
        {
            Slot = slot;
            _pickpocketUI = pickpocketUI;
            _canPlant = canPlant;

            if (Slot == null || Slot.Item == null)
            {
                if (iconImage != null) iconImage.gameObject.SetActive(false);
                if (amountText != null) amountText.text = "";
                SetHighlighted(false);
                return;
            }

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(true);
                iconImage.sprite = Slot.Item.Icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                Color tint = Color.white;
                if (!_canPlant)
                {
                    tint = Slot.Item.ItemId == "gold"
                        ? new Color(1f, 0.9f, 0.55f, 1f)
                        : new Color(0.62f, 0.62f, 0.62f, 1f);
                }
                iconImage.color = tint;
            }
            if (amountText != null)
            {
                amountText.text = Slot.Amount > 1 ? Slot.Amount.ToString() : "";
                amountText.color = _canPlant
                    ? Color.white
                    : (Slot.Item.ItemId == "gold"
                        ? new Color(1f, 0.9f, 0.55f, 1f)
                        : new Color(0.75f, 0.75f, 0.75f, 1f));
            }

            SetHighlighted(false);
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlight != null) highlight.gameObject.SetActive(highlighted);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (eventData.button != PointerEventData.InputButton.Right) return;

            if (_pickpocketUI == null) return;

            if (_canPlant)
                _pickpocketUI.SelectPlayerSlot(Slot);
            else
                _pickpocketUI.ShowPlayerSlotStatus(Slot);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Slot == null || Slot.Item == null || TooltipManager.Instance == null) return;

            string status;
            if (!_canPlant)
            {
                status = Slot.EquippedSlot != EquipmentType.None
                    ? "Надето — снимите, чтобы подложить"
                    : "Золото — нельзя подложить";
            }
            else
            {
                status = "ПКМ — выбрать для подкладывания";
            }

            TooltipManager.Instance.ShowTooltip(Slot.Item, transform.position, status);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }
    }
}