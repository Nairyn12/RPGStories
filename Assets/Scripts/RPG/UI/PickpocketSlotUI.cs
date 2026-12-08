using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.RPG
{
    public class PickpocketSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("Visuals")]
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private Image equippedBadge;
        [SerializeField] private Image fogOverlay;
        [SerializeField] private Image emptyMark;
        [SerializeField] private Image stolenMark;

        private PickpocketSlotState _state;
        private PickpocketManager _manager;

        public PickpocketSlotState State => _state;

        public bool CanAcceptPlant => _state != null
            && _state.IsRevealed
            && _state.IsEmpty
            && !_state.IsStolen;

        public void Setup(PickpocketSlotState state, PickpocketManager manager)
        {
            _state = state;
            _manager = manager;
            UpdateVisuals();
        }

        public void RefreshVisuals() => UpdateVisuals();

        private void UpdateVisuals()
        {
            if (_state == null) return;

            if (iconImage != null) iconImage.gameObject.SetActive(false);
            if (amountText != null) amountText.text = "";
            if (equippedBadge != null) equippedBadge.gameObject.SetActive(false);
            if (emptyMark != null) emptyMark.gameObject.SetActive(false);
            if (stolenMark != null) stolenMark.gameObject.SetActive(false);
            if (fogOverlay != null) fogOverlay.gameObject.SetActive(false);

            if (_state.IsStolen)
            {
                if (stolenMark != null) stolenMark.gameObject.SetActive(true);
                return;
            }

            if (!_state.IsRevealed)
            {
                if (fogOverlay != null) fogOverlay.gameObject.SetActive(true);
                return;
            }

            if (_state.IsEmpty)
            {
                if (emptyMark != null) emptyMark.gameObject.SetActive(true);
                return;
            }

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(true);
                iconImage.sprite = _state.RealSlot.Item.Icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }
            if (amountText != null)
                amountText.text = _state.RealSlot.Amount > 1 ? _state.RealSlot.Amount.ToString() : "";
            if (equippedBadge != null)
                equippedBadge.gameObject.SetActive(_state.IsEquipped);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (_state == null || _state.IsStolen) return;

            // 🛠 Если у игрока выбран предмет для подкладывания и слот пустой — подкладываем
            if (PickpocketUI.Instance != null && PickpocketUI.Instance.HasSelectedPlantItem && CanAcceptPlant)
            {
                PickpocketUI.Instance.TryPlantSelected(this);
                return;
            }

            if (!_state.IsRevealed)
            {
                _manager.TryRevealSlot(_state);
                UpdateVisuals();
            }
            else if (!_state.IsEmpty)
            {
                bool success = _manager.TryStealSlot(_state);
                if (success) UpdateVisuals();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_state == null || !_state.IsRevealed || _state.IsEmpty || _state.IsStolen) return;
            if (TooltipManager.Instance != null)
                TooltipManager.Instance.ShowTooltip(_state.RealSlot.Item, transform.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }
    }
}