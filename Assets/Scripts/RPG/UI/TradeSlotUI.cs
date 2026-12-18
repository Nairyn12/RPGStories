using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System;

namespace Game.RPG
{
    public class TradeSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private TextMeshProUGUI priceText;

        private ItemDataSO _item;
        private int _amount;
        private Action _onClick;
        private string _priceOverride;
        private string _tooltipStatus;
        private Color? _iconColor;

        public void Setup(ItemDataSO item, int amount, int price, Action onClick, string priceOverride = "", string tooltipStatus = null, Color? iconColor = null)
        {
            _item = item;
            _amount = amount;
            _onClick = onClick;
            _priceOverride = priceOverride;
            _tooltipStatus = tooltipStatus;
            _iconColor = iconColor;

            if (priceText != null)
                priceText.gameObject.SetActive(false);

            if (_item == null || _amount <= 0)
            {
                if (iconImage != null)
                {
                    iconImage.gameObject.SetActive(false);
                    iconImage.color = Color.white;
                }
                if (amountText != null) amountText.text = "";
                return;
            }

            if (price > 0)
            {
                string priceLine = $"Цена: {price} g";
                _tooltipStatus = string.IsNullOrEmpty(_tooltipStatus)
                    ? priceLine
                    : $"{_tooltipStatus}\n{priceLine}";
            }

            if (iconImage != null)
            {
                iconImage.gameObject.SetActive(true);
                iconImage.sprite = _item.Icon;
                iconImage.raycastTarget = false;
                iconImage.preserveAspect = true;
                iconImage.color = _iconColor ?? Color.white;
            }

            if (amountText != null)
                amountText.text = _amount > 1 ? _amount.ToString() : "";

            if (priceText != null)
            {
                if (string.IsNullOrEmpty(_priceOverride))
                    priceText.text = $"{price} g";
                else
                    priceText.text = _priceOverride;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
            _onClick?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_item != null && TooltipManager.Instance != null)
                TooltipManager.Instance.ShowTooltip(_item, eventData.position, _tooltipStatus);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }
    }
}