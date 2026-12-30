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
        [SerializeField] private GameObject equipLabel;
        [SerializeField] private GameObject headerDivider;

        private bool _showEquipmentOnOpen = true;
        private bool _containerMode;

        [Header("Panel")]
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private Transform gridParent;
        [SerializeField] private GameObject slotPrefab;
        [SerializeField] private Button closeButton;

        [Header("References")]
        [SerializeField] private PlayerInventory inventory;

        [Header("Equip Feedback")]
        [SerializeField] private TextMeshProUGUI equipHintText;

        [Tooltip("Минимум видимых слотов, даже если инвентарь пуст")]
        [SerializeField] private int minSlots = 36;

        private Coroutine _hintRoutine;
        private UnityEngine.UI.Image _panelBackground;
        private UnityEngine.UI.Outline _panelOutline;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Inventory;
        public ModalCategory Category => ModalCategory.Info;
        public bool IsOpen { get; private set; }
        public GameObject FocusRoot => inventoryPanel;

        // ==== Runtime ====
        private List<InventorySlotUI> _spawnedSlots = new();
        private PlayerControls _controls;
        private PlayerStats _stats;
        private bool _statsSubscribed;
        private TextMeshProUGUI _equipStatsText;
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

            ResolveStats();

            if (inventoryPanel != null)
            {
                EnsureEquipmentSlots();
                inventoryPanel.SetActive(false);
                _panelBackground = inventoryPanel.GetComponent<UnityEngine.UI.Image>();
                _panelOutline = inventoryPanel.GetComponent<UnityEngine.UI.Outline>();
            }
            IsOpen = false;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(ForceClose);
            }

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        /// <summary>
        /// В сцене были только слоты Weapon/Shield/Armor/Helmet/Ring1/Ring2.
        /// Добавляем слоты штанов, обуви и перчаток клонированием существующего
        /// слота и раскладываем 9 слотов сеткой 3×3, не меняя сцену.
        /// </summary>
        private void EnsureEquipmentSlots()
        {
            if (inventoryPanel == null) return;
            Transform equipPanel = inventoryPanel.transform.Find("EquipPanel");
            if (equipPanel == null) return;

            EquipmentSlotUI template = null;
            var slots = new Dictionary<EquipmentType, EquipmentSlotUI>();
            foreach (var slot in equipPanel.GetComponentsInChildren<EquipmentSlotUI>(true))
            {
                if (template == null) template = slot;
                EquipmentType type;
                if (TryGetSlotType(slot, out type) && !slots.ContainsKey(type))
                    slots[type] = slot;
            }
            if (template == null) return;

            AddMissingSlot(equipPanel, template, slots, EquipmentType.Pants, "PantsSlot");
            AddMissingSlot(equipPanel, template, slots, EquipmentType.Boots, "BootsSlot");
            AddMissingSlot(equipPanel, template, slots, EquipmentType.Gloves, "GlovesSlot");

            // Сетка 3×3 внутри EquipPanel (280×440): центры -90/0/90 и 125/15/-95.
            PlaceEquipmentSlot(slots, EquipmentType.Helmet, -90f, 125f);
            PlaceEquipmentSlot(slots, EquipmentType.Armor, 0f, 125f);
            PlaceEquipmentSlot(slots, EquipmentType.Pants, 90f, 125f);
            PlaceEquipmentSlot(slots, EquipmentType.Weapon, -90f, 15f);
            PlaceEquipmentSlot(slots, EquipmentType.Shield, 0f, 15f);
            PlaceEquipmentSlot(slots, EquipmentType.Gloves, 90f, 15f);
            PlaceEquipmentSlot(slots, EquipmentType.Ring1, -90f, -95f);
            PlaceEquipmentSlot(slots, EquipmentType.Ring2, 0f, -95f);
            PlaceEquipmentSlot(slots, EquipmentType.Boots, 90f, -95f);

            EnsureEquipStatsUI(equipPanel);
        }

        private void ResolveStats()
        {
            if (_stats == null) _stats = FindFirstObjectByType<PlayerStats>();
            if (_stats != null && !_statsSubscribed)
            {
                _stats.OnStatsChanged += UpdateEquipStats;
                _statsSubscribed = true;
            }
        }

        /// <summary>
        /// Сводка ключевых показателей под сеткой слотов экипировки:
        /// здоровье, стамина, мана, скорость, урон и броня.
        /// </summary>
        private void EnsureEquipStatsUI(Transform equipPanel)
        {
            if (equipPanel == null || _equipStatsText != null) return;

            Transform existing = equipPanel.Find("EquipStats");
            if (existing != null)
            {
                _equipStatsText = existing.GetComponent<TextMeshProUGUI>();
                if (_equipStatsText != null)
                {
                    UpdateEquipStats();
                    return;
                }
            }

            var go = new GameObject("EquipStats", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            go.transform.SetParent(equipPanel, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 10f);
            rt.sizeDelta = new Vector2(264f, 68f);

            _equipStatsText = go.GetComponent<TextMeshProUGUI>();
            _equipStatsText.raycastTarget = false;
            _equipStatsText.alignment = TextAlignmentOptions.TopLeft;
            _equipStatsText.fontSize = 12f;
            _equipStatsText.richText = true;
            _equipStatsText.textWrappingMode = TextWrappingModes.NoWrap;
            _equipStatsText.overflowMode = TextOverflowModes.Overflow;
            _equipStatsText.color = new Color(0.88f, 0.88f, 0.92f, 1f);

            TMP_Text label = equipLabel != null ? equipLabel.GetComponent<TMP_Text>() : null;
            TMP_FontAsset font = label != null && label.font != null ? label.font : TMP_Settings.defaultFontAsset;
            if (font != null)
            {
                _equipStatsText.font = font;
                _equipStatsText.fontSharedMaterial = font.material;
            }

            UpdateEquipStats();
        }

        private static string FormatStat(float value) => value.ToString("0.#");

        private void UpdateEquipStats()
        {
            if (_equipStatsText == null) return;
            if (_stats == null) ResolveStats();
            if (_stats == null) return;

            _equipStatsText.text =
                "<color=#D9B36C><b>ПОКАЗАТЕЛИ</b></color>\n" +
                $"Здоровье: {FormatStat(_stats.GetStat(StatType.HealthMax))}   Стамина: {FormatStat(_stats.GetStat(StatType.StaminaMax))}\n" +
                $"Мана: {FormatStat(_stats.GetStat(StatType.ManaMax))}   Скорость: {FormatStat(_stats.GetStat(StatType.Speed))}\n" +
                $"Урон: {FormatStat(_stats.GetStat(StatType.Damage))}   Броня: {FormatStat(_stats.GetStat(StatType.Armor))}";
        }

        private static EquipmentType GetSlotType(EquipmentSlotUI slot)
        {
            var field = typeof(EquipmentSlotUI).GetField("slotType",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return field != null ? (EquipmentType)field.GetValue(slot) : EquipmentType.None;
        }

        private static bool TryGetSlotType(EquipmentSlotUI slot, out EquipmentType type)
        {
            type = GetSlotType(slot);
            return type != EquipmentType.None;
        }

        private static void AddMissingSlot(Transform equipPanel, EquipmentSlotUI template,
            Dictionary<EquipmentType, EquipmentSlotUI> slots, EquipmentType type, string objectName)
        {
            if (slots.ContainsKey(type)) return;
            GameObject clone = Instantiate(template.gameObject, equipPanel);
            clone.name = objectName;
            EquipmentSlotUI ui = clone.GetComponent<EquipmentSlotUI>();
            if (ui == null) return;
            ui.SetSlotType(type);
            ui.UpdateUI();
            slots[type] = ui;
        }

        private static void PlaceEquipmentSlot(Dictionary<EquipmentType, EquipmentSlotUI> slots,
            EquipmentType type, float x, float y)
        {
            EquipmentSlotUI ui;
            if (!slots.TryGetValue(type, out ui) || ui == null) return;
            RectTransform rt = ui.transform as RectTransform;
            if (rt == null) return;
            rt.anchoredPosition = new Vector2(x, y);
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
            if (_stats != null && _statsSubscribed) _stats.OnStatsChanged -= UpdateEquipStats;
            if (ModalManager.Instance != null) ModalManager.Instance.Unregister(this);
        }

        // ==== IModalWindow ====
        public void OnModalShow()
        {
            IsOpen = true;
            if (inventoryPanel != null) inventoryPanel.SetActive(true);
            ApplyPanelChrome();
            UpdateUI();
            UpdateEquipStats();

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
            _containerMode = false;
        }

        private void ApplyPanelChrome()
        {
            bool showExtras = !_containerMode;

            if (characterPreviewPanel != null)
                characterPreviewPanel.SetActive(showExtras && _showEquipmentOnOpen);
            if (equipLabel != null)
                equipLabel.SetActive(showExtras);
            if (headerDivider != null)
                headerDivider.SetActive(showExtras);

            // В режиме сундука панель инвентаря не должна рисовать свой фон
            // поверх окна сундука — остаются только сетка и подпись.
            if (_panelBackground != null)
            {
                var color = _panelBackground.color;
                color.a = _containerMode ? 0f : 0.98f;
                _panelBackground.color = color;
                _panelBackground.raycastTarget = !_containerMode;
            }
            if (_panelOutline != null)
                _panelOutline.enabled = !_containerMode;

            // У информационных окон один общий крестик в панели вкладок.
            if (closeButton != null)
                closeButton.gameObject.SetActive(false);
        }

        // ==== Хоткей Tab ====
        private void OnTogglePressed(InputAction.CallbackContext ctx)
        {
            if (DialogueRunner.IsDialogueActive) return;
            if (ModalManager.Instance == null) return;

            _containerMode = false;
            _showEquipmentOnOpen = true;
            ModalManager.Instance.ToggleInfoWindow(this);
        }

        // ==== Принудительное открытие (для ContainerUI / TradeUI) ====
        public void ForceOpen()
        {
            if (ModalManager.Instance == null) return;
            if (IsOpen) return;
            _showEquipmentOnOpen = true;
            _containerMode = false;
            ModalManager.Instance.OpenModal(this, force: true);
        }

        /// <summary>Открыть инвентарь БЕЗ панели экипировки (для сундуков, лута).</summary>
        public void ForceOpenInventoryOnly()
        {
            if (ModalManager.Instance == null) return;
            if (IsOpen) return;
            _showEquipmentOnOpen = false;
            _containerMode = true;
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
                slotUI.Setup(i < inventory.Slots.Count ? inventory.Slots[i] : null, inventory);
            }

            for (int i = targetCount; i < _spawnedSlots.Count; i++)
            {
                if (_spawnedSlots[i] != null)
                    _spawnedSlots[i].gameObject.SetActive(false);
            }

            UpdateScrollbarState();
            UpdateEquipStats();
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

            if (ModalManager.Instance != null)
                ModalManager.Instance.ShowToast(message, ToastKind.Warning);

            if (_hintRoutine != null) StopCoroutine(_hintRoutine);
            _hintRoutine = StartCoroutine(HideEquipHintRoutine());
        }

        private IEnumerator HideEquipHintRoutine()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            if (equipHintText != null)
            {
                equipHintText.text = string.Empty;
                equipHintText.gameObject.SetActive(false);
            }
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