using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.RPG
{
    public class ChestSlotUI : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI amountText;

        public ContainerSlot Slot { get; private set; }
        private ContainerBase _container;
        private GameObject _dragIcon;

        public void Setup(ContainerSlot slot, ContainerBase container)
        {
            Slot = slot;
            _container = container;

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
                iconImage.raycastTarget = false;
                iconImage.preserveAspect = true;
            }

            if (amountText != null)
            {
                amountText.text = Slot.Amount > 1 ? Slot.Amount.ToString() : "";
                amountText.raycastTarget = false;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (Slot == null || Slot.Item == null) return;

            var inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory != null)
            {
                inventory.AddItem(Slot.Item, Slot.Amount);
                RpgAudio.PlayPickup(inventory.transform.position);
                _container.RemoveItem(Slot, Slot.Amount);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Slot != null && Slot.Item != null && TooltipManager.Instance != null)
                TooltipManager.Instance.ShowTooltip(Slot.Item, eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (Slot == null || Slot.Item == null) return;

            if (iconImage != null) iconImage.color = new Color(1, 1, 1, 0.5f);

            _dragIcon = new GameObject("DragIcon_Chest");
            _dragIcon.transform.SetParent(GetComponentInParent<Canvas>().transform, false);
            Image img = _dragIcon.AddComponent<Image>();
            img.sprite = Slot.Item.Icon;
            img.raycastTarget = false;

            RectTransform rect = _dragIcon.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(80, 80);
            _dragIcon.transform.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_dragIcon != null) _dragIcon.transform.position = eventData.position;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_dragIcon != null) Destroy(_dragIcon);
            if (iconImage != null) iconImage.color = Color.white;
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();

            if (eventData is GamepadModalPointer.PointerData { Cancelled: true } || Slot == null || Slot.Item == null) return;

            // Перетащили в инвентарь — забрали предмет
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
            {
                // Простая проверка: если мышь над инвентарём
                if (eventData.pointerEnter != null &&
                    (eventData.pointerEnter.GetComponent<InventorySlotUI>() != null ||
                     eventData.pointerEnter.GetComponentInParent<InventoryUI>() != null))
                {
                    var inventory = FindFirstObjectByType<PlayerInventory>();
                    if (inventory != null)
                    {
                        inventory.AddItem(Slot.Item, Slot.Amount);
                        RpgAudio.PlayPickup(inventory.transform.position);
                        _container.RemoveItem(Slot, Slot.Amount);
                    }
                }
            }
        }
    }
}