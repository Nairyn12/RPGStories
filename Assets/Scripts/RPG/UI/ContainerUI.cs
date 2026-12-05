using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.RPG
{
    public class ContainerUI : MonoBehaviour
    {
        public static ContainerUI Instance { get; private set; }

        [Header("Panel")]
        [SerializeField] private GameObject containerPanel;
        [SerializeField] private Transform containerGridParent;
        [SerializeField] private GameObject containerSlotPrefab;
        [SerializeField] private GameObject characterPanel;
        [SerializeField] private GameObject inventoryPanel;

        public bool IsOpen { get; private set; } = false;

        private ContainerBase _currentContainer;
        private List<ChestSlotUI> _spawnedSlots = new();
        private PlayerControls _controls;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _controls = new PlayerControls();
        }

        private void OnEnable()
        {
            _controls.Player.Enable();
            _controls.Player.Cancel.performed += OnCancel;
        }

        private void OnDisable()
        {
            _controls.Player.Disable();
            _controls.Player.Cancel.performed -= OnCancel;
        }

        private void Start()
        {
            if (containerPanel != null) containerPanel.SetActive(false);
        }

        private void OnCancel(InputAction.CallbackContext ctx)
        {
            if (IsOpen) Close();
        }

        public void Open(ContainerBase container, List<ContainerSlot> slotsToShow)
        {
            if (_currentContainer != null) _currentContainer.OnChanged -= RefreshUI;

            _currentContainer = container;
            _currentContainer.OnChanged += RefreshUI;
            IsOpen = true;

            RefreshUIWithFilter(slotsToShow);

            if (containerPanel != null) containerPanel.SetActive(true);
            if (InventoryUI.Instance != null) InventoryUI.Instance.ForceOpen();
            if (characterPanel != null) characterPanel.SetActive(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;
        }

        public void Close()
        {
            if (!IsOpen) return;

            if (_currentContainer != null) _currentContainer.OnChanged -= RefreshUI;
            _currentContainer = null;
            IsOpen = false;

            if (containerPanel != null) containerPanel.SetActive(false);
            if (InventoryUI.Instance != null) InventoryUI.Instance.ForceClose();
            if (characterPanel != null) characterPanel.SetActive(true);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Time.timeScale = 1f;
        }

        private void RefreshUI()
        {
            if (_currentContainer == null) return;
            RefreshUIWithFilter(_currentContainer.GetLootableSlots());
        }

        private void RefreshUIWithFilter(List<ContainerSlot> slots)
        {
            foreach (var s in _spawnedSlots) Destroy(s.gameObject);
            _spawnedSlots.Clear();

            if (_currentContainer == null) return;

            foreach (var slot in slots)
            {
                var obj = Instantiate(containerSlotPrefab, containerGridParent);
                if (obj.TryGetComponent(out ChestSlotUI slotUI))
                {
                    slotUI.Setup(slot, _currentContainer);
                    _spawnedSlots.Add(slotUI);
                }
            }
        }

        public void Open(ContainerBase container)
        {
            Open(container, container.GetLootableSlots());
            // ↑ Это вызов ДРУГОГО метода (с двумя параметрами), а не самого себя
        }

        // 🛠 Для Drag & Drop из инвентаря в контейнер
        public ContainerBase CurrentContainer => _currentContainer;

        public bool IsPointerOverContainer(Vector2 screenPos, Camera cam)
        {
            if (containerPanel == null || !containerPanel.activeSelf) return false;
            RectTransform rect = containerPanel.GetComponent<RectTransform>();
            return rect != null && RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, cam);
        }
    }
}