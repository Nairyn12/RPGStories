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

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Chest;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        public ContainerBase CurrentContainer => _currentContainer;

        private ContainerBase _currentContainer;
        private List<ContainerSlot> _slotsToShow;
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
            Open(container, null);
        }

        public void Open(ContainerBase container, List<ContainerSlot> slots)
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
            _slotsToShow = slots ?? container.GetLootableSlots();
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

            // 🛠 Открываем инвентарь БЕЗ экипировки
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
            _slotsToShow = null;

            // Композит: закрываем инвентарь
            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
                InventoryUI.Instance.ForceClose();
        }

        // ==== UI ====

        private void RefreshUI()
        {
            foreach (var s in _spawnedSlots) Destroy(s.gameObject);
            _spawnedSlots.Clear();

            if (_slotsToShow == null) return;

            foreach (var slot in _slotsToShow)
            {
                if (slot.IsEmpty) continue;
                var obj = Instantiate(containerSlotPrefab, containerGridParent);
                if (obj.TryGetComponent(out ChestSlotUI slotUI))
                {
                    slotUI.Setup(slot, _currentContainer);
                    _spawnedSlots.Add(slotUI);
                }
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