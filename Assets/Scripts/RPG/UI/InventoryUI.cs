using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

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

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Inventory;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }

        // ==== Runtime ====
        private List<InventorySlotUI> _spawnedSlots = new();
        private PlayerControls _controls;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
        }

        private void Start()
        {
            if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory != null) inventory.OnInventoryChanged += MarkDirty;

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
            if (inventory != null) inventory.OnInventoryChanged -= MarkDirty;
            if (ModalManager.Instance != null) ModalManager.Instance.Unregister(this);
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (inventoryPanel != null) inventoryPanel.SetActive(true);
            if (characterPreviewPanel != null) characterPreviewPanel.SetActive(_showEquipmentOnOpen);
            UpdateUI();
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
            if (IsOpen) UpdateUI();
        }

        public void UpdateUI()
        {
            if (inventory == null || gridParent == null || slotPrefab == null) return;

            foreach (var slot in _spawnedSlots)
            {
                if (slot != null) slot.gameObject.SetActive(false);
            }

            for (int i = 0; i < inventory.Slots.Count; i++)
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
                slotUI.Setup(inventory.Slots[i], inventory);
            }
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