using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class ContainerUI : MonoBehaviour, IModalWindow
    {
        public static ContainerUI Instance { get; private set; }

        [Header("Panel")]
        [SerializeField] private GameObject containerPanel;
        [SerializeField] private Transform containerGridParent;
        [SerializeField] private GameObject containerSlotPrefab;
        [SerializeField] private Button takeAllButton;
        [SerializeField] private Button closeButton;

        [Header("Scroll")]
        [SerializeField] private ScrollRect containerScroll;
        [SerializeField] private Scrollbar containerScrollbar;

        [Tooltip("Минимум видимых ячеек сундука, даже если он пуст")]
        [SerializeField] private int minSlots = 16;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Chest;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }
        public GameObject FocusRoot => containerPanel;

        public ContainerBase CurrentContainer => _currentContainer;

        private ContainerBase _currentContainer;
        private readonly List<ChestSlotUI> _spawnedSlots = new();
        private bool _suppressRefresh;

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

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }

            if (containerScroll == null && containerPanel != null)
                containerScroll = containerPanel.GetComponentInChildren<ScrollRect>(true);
            if (containerScrollbar == null && containerScroll != null)
                containerScrollbar = containerScroll.verticalScrollbar;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (_currentContainer != null)
                _currentContainer.OnChanged -= HandleContainerChanged;
        }

        private void HandleContainerChanged()
        {
            RefreshUI();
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
                _currentContainer.OnChanged -= HandleContainerChanged;

            _currentContainer = container;
            _currentContainer.OnChanged += HandleContainerChanged;

            if (container is Chest)
                RpgAudio.PlayChestOpen(container.transform.position);
            else
                RpgAudio.PlayWorldInteract(container.transform.position);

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
            RefreshUI(resetScroll: true);

            if (InventoryUI.Instance != null)
                InventoryUI.Instance.ForceOpenInventoryOnly();
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (containerPanel != null) containerPanel.SetActive(false);

            if (_currentContainer != null)
            {
                _currentContainer.OnChanged -= HandleContainerChanged;
                _currentContainer = null;
            }

            if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
                InventoryUI.Instance.ForceClose();

            if (TooltipManager.Instance != null)
                TooltipManager.Instance.HideTooltip();
        }

        // ==== UI ====

        private void RefreshUI(bool resetScroll = false)
        {
            if (_suppressRefresh) return;

            if (_currentContainer == null)
            {
                HideSlotsFrom(0);
                UpdateScrollbarState();
                return;
            }

            float previousScroll = containerScroll != null
                ? containerScroll.verticalNormalizedPosition
                : 1f;

            // 🛠 Каждый раз берём АКТУАЛЬНЫЙ список из контейнера
            var slots = _currentContainer.GetLootableSlots();
            int targetCount = Mathf.Max(minSlots, slots.Count);

            EnsureSlotCount(targetCount);

            for (int i = 0; i < targetCount; i++)
            {
                var slotUI = _spawnedSlots[i];
                slotUI.gameObject.SetActive(true);
                slotUI.Setup(i < slots.Count ? slots[i] : null, _currentContainer);
            }

            HideSlotsFrom(targetCount);
            UpdateScrollbarState();

            if (containerScroll != null && containerScroll.content != null &&
                containerScroll.viewport != null)
            {
                bool overflow = containerScroll.content.rect.height >
                                containerScroll.viewport.rect.height + 1f;
                if (!overflow || resetScroll)
                    containerScroll.verticalNormalizedPosition = 1f;
                else
                    containerScroll.verticalNormalizedPosition = Mathf.Clamp01(previousScroll);
            }
        }

        private void EnsureSlotCount(int count)
        {
            while (_spawnedSlots.Count < count)
            {
                var obj = Instantiate(containerSlotPrefab, containerGridParent);
                if (obj.TryGetComponent(out ChestSlotUI slotUI))
                    _spawnedSlots.Add(slotUI);
                else
                    Destroy(obj);
            }
        }

        private void HideSlotsFrom(int index)
        {
            for (int i = index; i < _spawnedSlots.Count; i++)
            {
                if (_spawnedSlots[i] != null)
                    _spawnedSlots[i].gameObject.SetActive(false);
            }
        }

        private void UpdateScrollbarState()
        {
            if (containerScroll == null || containerScroll.content == null ||
                containerScroll.viewport == null)
                return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(containerScroll.content);

            bool overflow = containerScroll.content.rect.height >
                            containerScroll.viewport.rect.height + 1f;
            if (containerScrollbar != null)
                containerScrollbar.gameObject.SetActive(overflow);
            if (!overflow)
                containerScroll.verticalNormalizedPosition = 1f;
        }

        private void TakeAll()
        {
            if (_currentContainer == null) return;

            var inventory = FindFirstObjectByType<PlayerInventory>();
            if (inventory == null) return;

            var toTake = new List<ContainerSlot>(_currentContainer.GetLootableSlots());
            int takenAmount = 0;
            _suppressRefresh = true;
            try
            {
                foreach (var slot in toTake)
                {
                    if (slot.IsEmpty) continue;
                    takenAmount += slot.Amount;
                    inventory.AddItem(slot.Item, slot.Amount);
                    _currentContainer.RemoveItem(slot, slot.Amount);
                }
            }
            finally
            {
                _suppressRefresh = false;
            }

            RefreshUI();

            if (takenAmount > 0)
                RpgAudio.PlayPickup(inventory.transform.position);

            if (takenAmount > 0 && ModalManager.Instance != null)
                ModalManager.Instance.ShowToast($"Забрано предметов: {takenAmount}");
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