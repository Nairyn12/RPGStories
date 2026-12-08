using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class PickpocketUI : MonoBehaviour, IModalWindow
    {
        public static PickpocketUI Instance { get; private set; }

        [Header("Panel")]
        [SerializeField] private GameObject panel;

        [Header("Attention Bar")]
        [SerializeField] private Image attentionFill;
        [SerializeField] private TextMeshProUGUI attentionText;
        [SerializeField] private TextMeshProUGUI timerText;

        [Header("Fail Screen")]
        [SerializeField] private GameObject failPanel;
        [SerializeField] private TextMeshProUGUI failText;

        [Header("NPC Items")]
        [SerializeField] private Transform gridParent;
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Player Items (for planting)")]
        [SerializeField] private Transform playerGridParent;
        [SerializeField] private GameObject playerSlotPrefab;

        [Header("Buttons")]
        [SerializeField] private Button exitButton;

        public ModalType Type => ModalType.Pickpocket;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        public bool HasSelectedPlantItem => _selectedPlayerSlot != null;
        private PlayerInventory.InventorySlot _selectedPlayerSlot;

        private PlayerInventory _cachedPlayerInventory; // 🛠 Ссылка на инвентарь игрока

        private List<GameObject> _spawnedSlots = new();
        private List<GameObject> _spawnedPlayerSlots = new();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (panel != null) panel.SetActive(false);
            IsOpen = false;

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);

            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted += OnSessionStart;
                PickpocketManager.Instance.OnStateChanged += UpdateAttentionUI;
            }

            if (exitButton != null)
                exitButton.onClick.AddListener(() => PickpocketManager.Instance.ExitByUser());
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
            if (PickpocketManager.Instance != null)
            {
                PickpocketManager.Instance.OnSessionStarted -= OnSessionStart;
                PickpocketManager.Instance.OnStateChanged -= UpdateAttentionUI;
            }
        }

        public void OnModalShow()
        {
            IsOpen = true;
            if (panel != null) panel.SetActive(true);
            if (failPanel != null) failPanel.SetActive(false);
            // Убрали жесткую настройку сеток, они берутся из инспектора
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (panel != null) panel.SetActive(false);
            if (failPanel != null) failPanel.SetActive(false);
            ClearSlots();
            ClearPlayerSlots();
            _selectedPlayerSlot = null;

            // 🛠 Отписываемся от инвентаря при закрытии
            if (_cachedPlayerInventory != null)
            {
                _cachedPlayerInventory.OnInventoryChanged -= RefreshPlayerSlots;
                _cachedPlayerInventory = null;
            }

            if (PickpocketManager.Instance != null)
                PickpocketManager.Instance.ForceCleanup();
        }

        private void OnSessionStart(PickpocketInfo target)
        {
            RefreshSlots(target);

            // 🛠 Подписываемся на изменения инвентаря игрока
            _cachedPlayerInventory = FindFirstObjectByType<PlayerInventory>();
            if (_cachedPlayerInventory != null)
            {
                // Защита от двойной подписки
                _cachedPlayerInventory.OnInventoryChanged -= RefreshPlayerSlots;
                _cachedPlayerInventory.OnInventoryChanged += RefreshPlayerSlots;
            }

            RefreshPlayerSlots();
            _selectedPlayerSlot = null;
        }

        private void RefreshSlots(PickpocketInfo target)
        {
            ClearSlots();
            if (target == null) return;

            if (titleText != null) titleText.text = target.name;

            foreach (var state in PickpocketManager.Instance.SessionSlots)
            {
                var obj = Instantiate(slotPrefab, gridParent);
                if (obj.TryGetComponent(out PickpocketSlotUI slotUI))
                {
                    slotUI.Setup(state, PickpocketManager.Instance);
                    _spawnedSlots.Add(obj);
                }
            }
        }

        private void RefreshPlayerSlots()
        {
            ClearPlayerSlots();

            var inventory = _cachedPlayerInventory ?? FindFirstObjectByType<PlayerInventory>();
            if (inventory == null || playerGridParent == null) return;

            foreach (var slot in inventory.Slots)
            {
                if (slot.Item == null) continue;
                if (slot.EquippedSlot != EquipmentType.None) continue;
                if (slot.Item.ItemId == "gold") continue;

                var obj = Instantiate(playerSlotPrefab, playerGridParent);
                if (obj.TryGetComponent(out PickpocketPlayerSlotUI slotUI))
                {
                    slotUI.Setup(slot, this);
                    _spawnedPlayerSlots.Add(obj);
                }
            }

            // 🛠 Если мы воруем и обновляется инвентарь, надо обновить и подсветку
            RefreshPlayerSlotHighlights();
        }

        public void SelectPlayerSlot(PlayerInventory.InventorySlot slot)
        {
            if (_selectedPlayerSlot == slot) _selectedPlayerSlot = null;
            else _selectedPlayerSlot = slot;
            RefreshPlayerSlotHighlights();
        }

        public void TryPlantSelected(PickpocketSlotUI targetSlotUI)
        {
            if (_selectedPlayerSlot == null) return;
            if (targetSlotUI == null) return;

            bool success = PickpocketManager.Instance.TryPlantSlot(_selectedPlayerSlot, targetSlotUI.State);

            if (success)
            {
                _selectedPlayerSlot = null;
                // RefreshPlayerSlots вызовется автоматически через OnInventoryChanged
                foreach (var s in _spawnedSlots)
                    if (s != null && s.TryGetComponent(out PickpocketSlotUI pSlot))
                        pSlot.RefreshVisuals();
            }
        }

        private void RefreshPlayerSlotHighlights()
        {
            foreach (var obj in _spawnedPlayerSlots)
            {
                if (obj != null && obj.TryGetComponent(out PickpocketPlayerSlotUI slotUI))
                {
                    // Если выбранный слот был удален, снимаем выделение
                    if (slotUI.Slot == _selectedPlayerSlot) slotUI.SetHighlighted(true);
                    else slotUI.SetHighlighted(false);
                }
            }

            // Если выбранного слота больше нет в списке, сбрасываем выбор
            if (_selectedPlayerSlot != null && _cachedPlayerInventory != null)
            {
                if (!_cachedPlayerInventory.Slots.Contains(_selectedPlayerSlot))
                    _selectedPlayerSlot = null;
            }
        }

        private void ClearSlots()
        {
            foreach (var s in _spawnedSlots) Destroy(s);
            _spawnedSlots.Clear();
        }

        private void ClearPlayerSlots()
        {
            foreach (var s in _spawnedPlayerSlots) Destroy(s);
            _spawnedPlayerSlots.Clear();
        }

        private void UpdateAttentionUI()
        {
            if (PickpocketManager.Instance == null) return;
            var m = PickpocketManager.Instance;

            float att = m.CurrentAttention;
            float percent = Mathf.Clamp01(att / 100f);

            if (attentionFill != null)
            {
                attentionFill.fillAmount = percent;
                if (att >= m.CriticalThreshold) attentionFill.color = Color.red;
                else if (att >= m.SuspiciousThreshold) attentionFill.color = Color.yellow;
                else attentionFill.color = Color.green;
            }

            if (attentionText != null) attentionText.text = $"Внимание: {att:F0}%";

            if (timerText != null)
            {
                if (m.IsTimerActive)
                {
                    timerText.gameObject.SetActive(true);
                    timerText.text = $"{m.TimerRemaining:F1}с";
                    timerText.color = Color.red;
                }
                else timerText.gameObject.SetActive(false);
            }

            if (failPanel != null)
            {
                bool caught = m.CurrentState == PickpocketManager.PickpocketState.Caught;
                failPanel.SetActive(caught);
                if (caught && failText != null) { failText.text = "ПРОВАЛ"; failText.color = Color.red; }
            }

            if (m.CurrentState == PickpocketManager.PickpocketState.Caught)
            {
                foreach (var slot in _spawnedSlots) if (slot != null) slot.SetActive(false);
                foreach (var slot in _spawnedPlayerSlots) if (slot != null) slot.SetActive(false);
            }
        }
    }
}