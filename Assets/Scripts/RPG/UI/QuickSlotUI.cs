using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.RPG
{
    public class QuickSlotUI : MonoBehaviour, IPointerClickHandler, IDropHandler
    {
        [SerializeField] private int slotIndex;
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI amountText;
        [SerializeField] private TextMeshProUGUI countText;
        [SerializeField] private Image flashImage;
        [SerializeField] private Outline borderImage;

        private PlayerInventory _inventory;
        private Coroutine _flashRoutine;

        private void OnEnable()
        {
            _inventory = FindFirstObjectByType<PlayerInventory>();
            if (_inventory != null)
            {
                _inventory.OnInventoryChanged += UpdateUI;
                _inventory.OnQuickSlotUsed += HandleQuickSlotUsed;
            }

            if (amountText != null) amountText.text = (slotIndex + 1).ToString();
            EnsureVisuals();

            if (flashImage != null)
            {
                var color = flashImage.color;
                color.a = 0f;
                flashImage.color = color;
            }

            // 🛠 ФИКС: Обновляем хотбар при включении
            UpdateUI();
        }

        private void OnDisable()
        {
            if (_inventory != null)
            {
                _inventory.OnInventoryChanged -= UpdateUI;
                _inventory.OnQuickSlotUsed -= HandleQuickSlotUsed;
            }
        }

        private void EnsureVisuals()
        {
            if (countText == null && amountText != null)
            {
                var go = new GameObject("Count", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                go.layer = 5;
                go.transform.SetParent(transform, false);

                countText = go.GetComponent<TextMeshProUGUI>();
                countText.font = amountText.font;
                countText.fontSharedMaterial = amountText.fontSharedMaterial;
                countText.fontSize = 15f;
                countText.alignment = TextAlignmentOptions.BottomRight;
                countText.color = Color.white;
                countText.raycastTarget = false;
                countText.textWrappingMode = TextWrappingModes.NoWrap;

                var outline = go.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
                outline.effectDistance = new Vector2(1f, -1f);

                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-4f, 3f);
                rt.sizeDelta = new Vector2(36f, 20f);
            }

            if (flashImage == null)
            {
                var go = new GameObject("Flash", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = 5;
                go.transform.SetParent(transform, false);
                go.transform.SetAsFirstSibling();

                flashImage = go.GetComponent<Image>();
                flashImage.color = new Color(1f, 0.9f, 0.45f, 0f);
                flashImage.raycastTarget = false;

                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        private void HandleQuickSlotUsed(int usedIndex)
        {
            if (usedIndex != slotIndex) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashRoutine());
        }

        private IEnumerator FlashRoutine()
        {
            if (flashImage == null) yield break;

            const float duration = 0.22f;
            float t = 0f;
            Color color = flashImage.color;
            color.a = 0.45f;
            flashImage.color = color;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                color.a = Mathf.Lerp(0.45f, 0f, t / duration);
                flashImage.color = color;
                yield return null;
            }

            color.a = 0f;
            flashImage.color = color;
            _flashRoutine = null;
        }

        public void UpdateUI()
        {
            if (_inventory == null) return;

            var slot = _inventory.GetQuickSlot(slotIndex);

            if (slot != null && slot.Item != null)
            {
                if (iconImage != null)
                {
                    iconImage.gameObject.SetActive(true);
                    iconImage.sprite = slot.Item.Icon;
                    iconImage.raycastTarget = false;
                }

                if (borderImage != null) borderImage.enabled = slot.EquippedSlot != EquipmentType.None;
                if (countText != null)
                {
                    countText.gameObject.SetActive(slot.Amount > 1);
                    countText.text = slot.Amount > 1 ? slot.Amount.ToString() : string.Empty;
                }
            }
            else
            {
                if (iconImage != null) iconImage.gameObject.SetActive(false);
                if (borderImage != null) borderImage.enabled = false;
                if (countText != null) countText.gameObject.SetActive(false);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_inventory == null) return;

            if (eventData.button == PointerEventData.InputButton.Left)
                _inventory.UseQuickSlot(slotIndex);
            else if (eventData.button == PointerEventData.InputButton.Right)
                _inventory.ClearQuickSlot(slotIndex);
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (_inventory == null) return;
            if (eventData.pointerDrag != null && eventData.pointerDrag.TryGetComponent(out InventorySlotUI invSlotUI))
            {
                if (invSlotUI.Slot != null && invSlotUI.Slot.Item != null)
                {
                    if (!_inventory.CanPlaceInHotbar(invSlotUI.Slot.Item))
                    {
                        if (ModalManager.Instance != null)
                            ModalManager.Instance.ShowToast(
                                $"{invSlotUI.Slot.Item.ItemName} нельзя положить в хотбар",
                                ToastKind.Warning);
                        return;
                    }

                    _inventory.SetQuickSlot(slotIndex, invSlotUI.Slot);
                }
            }
        }
    }
}