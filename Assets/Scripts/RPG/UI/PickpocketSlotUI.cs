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

        [Header("State Overlays")]
        [Tooltip("Полупрозрачный слой тумана, скрывающий содержимое слота")]
        [SerializeField] private Image fogOverlay;
        [Tooltip("Значок 'пусто' (например, крестик)")]
        [SerializeField] private Image emptyMark;
        [Tooltip("Значок 'украдено' (например, галочка или серый слой)")]
        [SerializeField] private Image stolenMark;

        private PickpocketSlotState _state;
        private PickpocketManager _manager;

        public void Setup(PickpocketSlotState state, PickpocketManager manager)
        {
            _state = state;
            _manager = manager;
            UpdateVisuals();
        }

        private void UpdateVisuals()
        {
            if (_state == null) return;

            // Скрываем всё по умолчанию
            if (iconImage != null) iconImage.gameObject.SetActive(false);
            if (amountText != null) amountText.text = "";
            if (equippedBadge != null) equippedBadge.gameObject.SetActive(false);
            if (emptyMark != null) emptyMark.gameObject.SetActive(false);
            if (stolenMark != null) stolenMark.gameObject.SetActive(false);
            if (fogOverlay != null) fogOverlay.gameObject.SetActive(false);

            // Украдено
            if (_state.IsStolen)
            {
                if (stolenMark != null) stolenMark.gameObject.SetActive(true);
                return;
            }

            // В тумане
            if (!_state.IsRevealed)
            {
                if (fogOverlay != null) fogOverlay.gameObject.SetActive(true);
                return;
            }

            // Раскрыт, но пустой
            if (_state.IsEmpty)
            {
                if (emptyMark != null) emptyMark.gameObject.SetActive(true);
                return;
            }

            // Раскрыт с предметом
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

            if (!_state.IsRevealed)
            {
                // Первый клик — снять туман
                _manager.TryRevealSlot(_state);
                UpdateVisuals();
            }
            else if (!_state.IsEmpty)
            {
                // Второй клик — украсть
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