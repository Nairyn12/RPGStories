using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    public class ContainerUI : MonoBehaviour, IModalWindow
    {
        public static ContainerUI Instance { get; private set; }

        [Header("Panel")]
        [SerializeField] private GameObject containerPanel;
        [SerializeField] private Transform containerGridParent;
        [SerializeField] private GameObject containerSlotPrefab;
        [SerializeField] private UnityEngine.UI.Button takeAllButton;

        [Tooltip("Минимум видимых ячеек сундука, даже если он пуст")]
        [SerializeField] private int minSlots = 16;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Chest;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        public ContainerBase CurrentContainer => _currentContainer;

        private ContainerBase _currentContainer;
        private List<ChestSlotUI> _spawnedSlots = new();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (containerPanel != null) containerPanel.SetActive(false);
            IsOpen = false;

            if (takeAllButton != null)
                takeAllButton.onClick.AddListener(TakeAll);

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (_currentContainer != null)
                _currentContainer.OnChanged -= RefreshUI;
        }

        // ==== ПУБЛИЧНЫЙ API ====

        public void Open(ContainerBase container)
        {
            if (container == null) return;
            if (ModalManager.Instance == null)
            {
                Debug.LogError("[ContainerUI] ModalManager не найден!");
                return;
            }

            if (_currentContainer != null)
                _currentContainer.OnChanged -= RefreshUI;

            _currentContainer = container;
            _currentContainer.OnChanged += RefreshUI;

            ModalManager.Instance.OpenModal(this);
        }

        public void Close()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(this);
        }

        // ==== IModalWindow ====

        public void OnModalShow()
        {
            IsOpen = true;
            if (containerPanel != null) containerPanel.SetActive(true);
            RefreshUI();

            if (InventoryUI.Instance != null)
                InventoryUI.Instance.ForceOpenInventoryOnly();
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (containerPanel != null) containerPanel.SetActive(false);

            if (_currentContainer != null)
            {
                _currentContainer.OnChanged -= RefreshUI;
                _currentContainer = null;
            }

            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
                InventoryUI.Instance.ForceClose();
        }

        // ==== UI ====

        private void RefreshUI()
        {
            foreach (var s in _spawnedSlots) Destroy(s.gameObject);
            _spawnedSlots.Clear();

            if (_currentContainer == null) return;

            // 🛠 Каждый раз берём АКТУАЛЬНЫЙ список из контейнера
            var slots = _currentContainer.GetLootableSlots();

            int itemCount = 0;
            foreach (var slot in slots)
                if (!slot.IsEmpty) itemCount++;

            int targetCount = Mathf.Max(minSlots, itemCount);
            int spawned = 0;

            foreach (var slot in slots)
            {
                if (slot.IsEmpty) continue;
                var obj = Instantiate(containerSlotPrefab, containerGridParent);
                if (obj.TryGetComponent(out ChestSlotUI slotUI))
                {
                    slotUI.Setup(slot, _currentContainer);
                    _spawnedSlots.Add(slotUI);
                    spawned++;
                }
            }

            for (int i = spawned; i < targetCount; i++)
            {
                var obj = Instantiate(containerSlotPrefab, containerGridParent);
                if (obj.TryGetComponent(out ChestSlotUI emptyUI))
                {
                    emptyUI.Setup(null, _currentContainer);
                    _spawnedSlots.Add(emptyUI);
                }
            }
        }

        private void TakeAll()
        {
            if (_currentContainer == null) return;

            var inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory == null) return;

            var toTake = new List<ContainerSlot>(_currentContainer.GetLootableSlots());
            foreach (var slot in toTake)
            {
                if (slot.IsEmpty) continue;
                inventory.AddItem(slot.Item, slot.Amount);
                _currentContainer.RemoveItem(slot, slot.Amount);
            }
        }

        // ==== Drag & Drop ====

        public bool IsPointerOverContainer(Vector2 screenPos, Camera cam)
        {
            if (containerPanel == null || !containerPanel.activeSelf) return false;
            RectTransform rect = containerPanel.GetComponent<RectTransform>();
            return rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, cam);
        }
    }
}