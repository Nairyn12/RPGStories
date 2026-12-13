using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.RPG
{
    public class InventoryUI : MonoBehaviour, IModalWindow
    {
        public static InventoryUI Instance { get; private set; }

        [Header("Equipment Sub-Panel (внутри InventoryPanel)")]
        [SerializeField] private GameObject characterPreviewPanel;

        private bool _showEquipmentOnOpen = true;

        [Header("Panel")]
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private Transform gridParent;
        [SerializeField] private GameObject slotPrefab;

        [Header("References")]
        [SerializeField] private PlayerInventory inventory;

        [Header("Equip Feedback")]
        [SerializeField] private TextMeshProUGUI equipHintText;

        [Tooltip("Минимум видимых слотов, даже если инвентарь пуст")]
        [SerializeField] private int minSlots = 36;

        private Coroutine _hintRoutine;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Inventory;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }

        // ==== Runtime ====
        private List<InventorySlotUI> _spawnedSlots = new();
        private PlayerControls _controls;
        private int _lastKnownSlotCount = -1;
        private bool _newItemsWhileClosed;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
        }

        private void Start()
        {
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory != null)
            {
                inventory.OnInventoryChanged += MarkDirty;
                inventory.OnEquipBlocked += ShowEquipHint;
                _lastKnownSlotCount = inventory.Slots.Count;
            }

            if (inventoryPanel != null) inventoryPanel.SetActive(false);
            IsOpen = false;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.ToggleInventory.performed += OnTogglePressed;
        }

        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.ToggleInventory.performed -= OnTogglePressed;
        }

        private void OnDestroy()
        {
            if (inventory != null)
            {
                inventory.OnInventoryChanged -= MarkDirty;
                inventory.OnEquipBlocked -= ShowEquipHint;
            }
            if (ModalManager.Instance != null) ModalManager.Instance.Unregister(this);
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (inventoryPanel != null) inventoryPanel.SetActive(true);
            if (characterPreviewPanel != null) characterPreviewPanel.SetActive(_showEquipmentOnOpen);
            UpdateUI();

            // Если предметы добавились, пока инвентарь был закрыт,
            // открываем его на последних ячейках, чтобы новые вещи не терялись.
            if (_newItemsWhileClosed)
            {
                ScrollToNewest();
                _newItemsWhileClosed = false;
            }

            _showEquipmentOnOpen = true; // сброс для следующего открытия
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (inventoryPanel != null) inventoryPanel.SetActive(false);
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();
        }

        // ==== Хоткей Tab ====
        private void OnTogglePressed(InputAction.CallbackContext ctx)
        {
            if (DialogueRunner.IsDialogueActive) return;
            if (ModalManager.Instance == null) return;

            ModalManager.Instance.ToggleInfoWindow(this);
        }

        // ==== Принудительное открытие (для ContainerUI / TradeUI) ====
        public void ForceOpen()
        {
            if (ModalManager.Instance == null) return;
            if (IsOpen) return;
            _showEquipmentOnOpen = true;
            ModalManager.Instance.OpenModal(this, force: true);
        }

        /// <summary>Открыть инвентарь БЕЗ панели экипировки (для сундуков, лута).</summary>
        public void ForceOpenInventoryOnly()
        {
            if (ModalManager.Instance == null) return;
            if (IsOpen) return;
            _showEquipmentOnOpen = false;
            ModalManager.Instance.OpenModal(this, force: true);
        }

        public void ForceClose()
        {
            if (ModalManager.Instance == null) return;
            if (!IsOpen) return;
            ModalManager.Instance.CloseModal(this);
        }

        // ==== ОБНОВЛЕНИЕ UI ====
        private void MarkDirty()
        {
            bool hasNewItems = inventory != null && inventory.Slots.Count > _lastKnownSlotCount;
            if (inventory != null)
                _lastKnownSlotCount = inventory.Slots.Count;

            // Иногда панель уже видима, но IsOpen ещё/уже false из-за смены модалок.
            // В таком случае UI всё равно должен обновиться.
            if (IsOpen || (inventoryPanel != null && inventoryPanel.activeSelf))
            {
                UpdateUI();
                if (hasNewItems) ScrollToNewest();
            }
            else if (hasNewItems)
            {
                _newItemsWhileClosed = true;
            }
        }

        private void ScrollToNewest()
        {
            if (gridParent == null) return;

            var scroll = gridParent.GetComponentInParent<ScrollRect>();
            var content = gridParent as RectTransform;
            if (scroll == null || scroll.viewport == null || content == null) return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (content.rect.height > scroll.viewport.rect.height + 1f)
                scroll.verticalNormalizedPosition = 0f;
        }

        public void UpdateUI()
        {
            if (inventory == null || gridParent == null || slotPrefab == null) return;

            int targetCount = Mathf.Max(minSlots, inventory.Slots.Count);

            for (int i = 0; i < targetCount; i++)
            {
                InventorySlotUI slotUI;
                if (i < _spawnedSlots.Count)
                {
                    slotUI = _spawnedSlots[i];
                }
                else
                {
                    GameObject slotObj = Instantiate(slotPrefab, gridParent);
                    slotUI = slotObj.GetComponent<InventorySlotUI>();
                    _spawnedSlots.Add(slotUI);
                }

                slotUI.gameObject.SetActive(true);
                slotUI.transform.SetAsLastSibling();
                slotUI.Setup(i < inventory.Slots.Count ? inventory.Slots[i] : null, inventory);
            }

            for (int i = targetCount; i < _spawnedSlots.Count; i++)
            {
                if (_spawnedSlots[i] != null)
                    _spawnedSlots[i].gameObject.SetActive(false);
            }

            UpdateScrollbarState();
        }

        private void UpdateScrollbarState()
        {
            if (gridParent == null) return;

            var scroll = gridParent.GetComponentInParent<ScrollRect>();
            var content = gridParent as RectTransform;
            if (scroll == null || scroll.viewport == null || content == null) return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            bool overflow = content.rect.height > scroll.viewport.rect.height + 1f;
            if (scroll.verticalScrollbar != null)
                scroll.verticalScrollbar.gameObject.SetActive(overflow);

            if (!overflow)
                scroll.verticalNormalizedPosition = 1f;
        }

        private void ShowEquipHint(string message)
        {
            if (equipHintText == null || string.IsNullOrEmpty(message)) return;

            equipHintText.text = message;
            equipHintText.color = new Color(1f, 0.55f, 0.35f);
            equipHintText.gameObject.SetActive(true);

            if (_hintRoutine != null) StopCoroutine(_hintRoutine);
            _hintRoutine = StartCoroutine(HideEquipHintRoutine());
        }

        private IEnumerator HideEquipHintRoutine()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            if (equipHintText != null) equipHintText.text = string.Empty;
            _hintRoutine = null;
        }

        // ==== Проверка для Drag&Drop из ContainerUI ====
        public bool IsPointerOverInventory(Vector2 screenPos, Camera cam)
        {
            if (inventoryPanel == null || !inventoryPanel.activeSelf) return false;
            RectTransform rect = inventoryPanel.GetComponent<RectTransform>();
            return rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, cam);
        }
    }
}