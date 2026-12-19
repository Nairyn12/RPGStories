using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.RPG
{
    public class InventorySlotUI : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("UI Elements")]
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private Outline borderImage;
        [SerializeField] private TextMeshProUGUI hotbarText;

        public PlayerInventory.InventorySlot Slot { get; private set; }
        public static InventorySlotUI CurrentlyHoveredSlot { get; set; }

        private PlayerInventory _inventory;
        private GameObject _dragIcon;

        public void Setup(PlayerInventory.InventorySlot slot, PlayerInventory inventory)
        {
            _inventory = inventory;
            Slot = slot;

            if (Slot == null || Slot.Item == null)
            {
                if (iconImage != null) iconImage.gameObject.SetActive(false);
                if (amountText != null) amountText.text = "";
                if (borderImage != null) borderImage.enabled = false;
                if (hotbarText != null) hotbarText.gameObject.SetActive(false);
                return;
            }

            iconImage.gameObject.SetActive(true);
            iconImage.sprite = Slot.Item.Icon;
            iconImage.raycastTarget = false;
            amountText.text = Slot.Amount > 1 ? Slot.Amount.ToString() : "";
            amountText.raycastTarget = false;

            if (borderImage != null) borderImage.enabled = Slot.EquippedSlot != EquipmentType.None;

            if (hotbarText != null)
            {
                hotbarText.gameObject.SetActive(Slot.HotbarIndex != -1);
                if (Slot.HotbarIndex != -1) hotbarText.text = (Slot.HotbarIndex + 1).ToString();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (Slot == null || Slot.Item == null) return;

            if (eventData.clickCount == 1 && (IsShiftPressed() ||
                eventData is GamepadModalPointer.PointerData && eventData.button == PointerEventData.InputButton.Right))
            {
                var split = _inventory.SplitStack(Slot, Mathf.Max(1, Slot.Amount / 2));
                if (split != null && ModalManager.Instance != null)
                    ModalManager.Instance.ShowToast($"Отделено: {split.Amount}");
                return;
            }

            if (eventData.clickCount == 2) _inventory.UseItem(Slot);
        }

        private static bool IsShiftPressed()
        {
            var keyboard = Keyboard.current;
            return keyboard != null &&
                   (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            CurrentlyHoveredSlot = this;
            if (Slot != null && Slot.Item != null && TooltipManager.Instance != null)
                TooltipManager.Instance.ShowTooltip(Slot.Item, eventData.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (CurrentlyHoveredSlot == this) CurrentlyHoveredSlot = null;
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (Slot == null || Slot.Item == null) return;

            iconImage.color = new Color(1, 1, 1, 0.5f);

            _dragIcon = new GameObject("DragIcon");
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

            // 1. Бросили на слот экипировки
            if (eventData.pointerEnter != null &&
                eventData.pointerEnter.GetComponentInParent<EquipmentSlotUI>() != null) return;

            // 2. Бросили в хотбар
            if (eventData.pointerEnter != null &&
                eventData.pointerEnter.GetComponentInParent<QuickSlotUI>() != null) return;

            // 🛠 Бросок в контейнер (сундук, труп, торговец)
            if (ContainerUI.Instance != null && ContainerUI.Instance.IsOpen &&
                ContainerUI.Instance.IsPointerOverContainer(eventData.position, eventData.pressEventCamera))
            {
                var container = ContainerUI.Instance.CurrentContainer;
                if (container != null)
                {
                    container.AddItem(Slot.Item, Slot.Amount);
                    _inventory.RemoveItem(Slot, Slot.Amount);
                    return;
                }
            }

            // 4. Бросили на другой слот инвентаря — меняем местами
            var targetSlot = eventData.pointerEnter != null
                ? eventData.pointerEnter.GetComponentInParent<InventorySlotUI>()
                : null;
            if (targetSlot != null && targetSlot != this)
            {
                if (targetSlot.Slot == null)
                    return;

                if (!_inventory.SwapSlots(Slot, targetSlot.Slot) && ModalManager.Instance != null)
                    ModalManager.Instance.ShowToast("Нельзя менять местами надетый предмет", ToastKind.Warning);
                return;
            }

            // 5. Бросили в пустоту вне UI (выброс на землю)
            if (eventData is GamepadModalPointer.PointerData ? eventData.pointerEnter == null : !EventSystem.current.IsPointerOverGameObject())
            {
                int amount = IsShiftPressed() ? Slot.Amount : 1;
                _inventory.DropItem(Slot, amount);
            }
        }
    }
}