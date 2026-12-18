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
        private Color _emptyMarkDefaultColor = Color.white;

        public PickpocketSlotState State => _state;

        public bool CanAcceptPlant => _state != null
            && _state.IsRevealed
            && _state.IsEmpty
            && !_state.IsStolen
            && (_state.RealSlot == null || _state.RealSlot.CanPlant);

        private void Awake()
        {
            if (emptyMark != null)
                _emptyMarkDefaultColor = emptyMark.color;
        }

        public void SetPlantTargetHighlight(bool active)
        {
            if (emptyMark == null) return;
            emptyMark.color = active
                ? new Color(0.4f, 1f, 0.5f, 0.95f)
                : _emptyMarkDefaultColor;
        }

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
                iconImage.color = _state.RealSlot.WasPlanted
                    ? new Color(0.82f, 0.62f, 1f, 1f)
                    : Color.white;
            }
            if (amountText != null)
            {
                amountText.text = _state.RealSlot.Amount > 1 ? _state.RealSlot.Amount.ToString() : "";
                amountText.color = _state.RealSlot.WasPlanted
                    ? new Color(0.82f, 0.62f, 1f, 1f)
                    : Color.white;
            }
            if (equippedBadge != null)
                equippedBadge.gameObject.SetActive(_state.IsEquipped);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            if (_state == null || _state.IsStolen) return;

            // Если выбран предмет для подкладывания, работаем только с пустым
            // раскрытым слотом. Иначе легко случайно украсть чужое.
            if (PickpocketUI.Instance != null && PickpocketUI.Instance.HasSelectedPlantItem)
            {
                if (CanAcceptPlant)
                {
                    PickpocketUI.Instance.TryPlantSelected(this);
                }
                else if (!_state.IsRevealed)
                {
                    // Обыскать слот в режиме подкладывания можно — это не кража.
                    _manager.TryRevealSlot(_state);
                    UpdateVisuals();
                    PickpocketUI.Instance.RefreshPlantTargets();
                }
                else
                {
                    PickpocketUI.Instance.ShowPlantTargetInvalid();
                }
                return;
            }

            if (!_state.IsRevealed)
            {
                _manager.TryRevealSlot(_state);
                UpdateVisuals();
                if (PickpocketUI.Instance != null) PickpocketUI.Instance.RefreshPlantTargets();
            }
            else if (!_state.IsEmpty)
            {
                bool success = _manager.TryStealSlot(_state);
                if (success) UpdateVisuals();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (PickpocketUI.Instance != null)
                PickpocketUI.Instance.ShowSlotPreview(_state);

            if (_state == null || !_state.IsRevealed || _state.IsEmpty || _state.IsStolen) return;
            if (TooltipManager.Instance == null) return;

            string status = null;
            if (_state.RealSlot.WasPlanted) status = "Подложено вами";
            else if (_state.RealSlot.IsEquipped) status = "Надето на NPC";
            else if (_state.RealSlot.WasSoldByPlayer) status = "Продано вами";
            else if (_state.RealSlot.CanTrade) status = "Товар торговца";

            TooltipManager.Instance.ShowTooltip(_state.RealSlot.Item, transform.position, status);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (PickpocketUI.Instance != null)
                PickpocketUI.Instance.ClearSlotPreview();
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }
    }
}