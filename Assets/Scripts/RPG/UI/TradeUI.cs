using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RPG
{
    public class TradeUI : MonoBehaviour, IModalWindow
    {
        public static TradeUI Instance { get; private set; }

        [Header("Main Panels")]
        [SerializeField] private GameObject tradePanel;

        [Header("Player UI")]
        [SerializeField] private Transform playerInvGrid;
        [SerializeField] private Transform playerOfferGrid;
        [SerializeField] private Slider playerGoldSlider;
        [SerializeField] private TextMeshProUGUI playerGoldText;
        [SerializeField] private TextMeshProUGUI playerTotalGoldText;

        [Header("Merchant UI")]
        [SerializeField] private Transform merchantInvGrid;
        [SerializeField] private Transform merchantOfferGrid;
        [SerializeField] private Slider merchantGoldSlider;
        [SerializeField] private TextMeshProUGUI merchantGoldText;
        [SerializeField] private TextMeshProUGUI merchantTotalGoldText;

        [Header("Deal UI")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button balanceButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject tradeSlotPrefab;

        [Header("Quantity Popup")]
        [SerializeField] private GameObject quantityPopup;
        [SerializeField] private TextMeshProUGUI quantityTitleText;
        [SerializeField] private TextMeshProUGUI quantityValueText;
        [SerializeField] private Button quantityMinusButton;
        [SerializeField] private Button quantityPlusButton;
        [SerializeField] private Button quantityAllButton;
        [SerializeField] private Button quantityConfirmButton;
        [SerializeField] private Button quantityRemoveButton;
        [SerializeField] private Button quantityCancelButton;

        [Tooltip("Минимум видимых ячеек в инвентарных сетках торговли")]
        [SerializeField] private int minInventorySlots = 16;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Trade;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }
        public GameObject FocusRoot => tradePanel;

        private MerchantInfo _merchant;
        private PlayerInventory _playerInventory;
        private PlayerStats _stats;
        private ReputationManager _rep;

        private class PlayerOfferEntry
        {
            public PlayerInventory.InventorySlot Source;
            public int Amount;
        }

        private class MerchantOfferEntry
        {
            public ContainerSlot Source;
            public int Amount;
        }

        private readonly List<PlayerOfferEntry> _playerOffer = new();
        private readonly List<MerchantOfferEntry> _merchantOffer = new();

        private int _playerGoldAmount;
        private int _merchantGoldAmount;
        private int _playerTotalGold;
        private int _merchantTotalGold;

        private readonly Dictionary<Transform, List<TradeSlotUI>> _slotPools = new();
        private readonly Dictionary<Transform, int> _slotCursors = new();
        private bool _suppressInventoryRefresh;

        private System.Action<int> _quantityConfirmAction;
        private int _quantityMax;
        private int _quantityValue;
        private bool _quantityAllowRemove;

        private GameObject _playerGoldControl;
        private GameObject _merchantGoldControl;
        private TextMeshProUGUI _playerGoldControlText;
        private TextMeshProUGUI _merchantGoldControlText;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (tradePanel != null) tradePanel.SetActive(false);
            IsOpen = false;

            BuildQuantityPopup();
            BuildGoldControls();
            CloseQuantityPopup();

            if (ModalManager.Instance != null)
                ModalManager.Instance.Register(this);
        }

        private void OnDestroy()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.Unregister(this);
        }

        // ==== ПУБЛИЧНЫЙ API ====

        public void OpenTrade(MerchantInfo merchant)
        {
            if (merchant == null) return;
            if (ModalManager.Instance == null)
            {
                Debug.LogError("[TradeUI] ModalManager не найден!");
                return;
            }

            _merchant = merchant;
            _playerInventory = FindFirstObjectByType<PlayerInventory>();
            _stats = FindFirstObjectByType<PlayerStats>();
            _rep = FindFirstObjectByType<ReputationManager>();

            if (!TradeManager.CanTrade(_rep, _merchant.Faction))
            {
                if (ModalManager.Instance != null)
                    ModalManager.Instance.ShowToast("Торговец не хочет иметь с вами дело", ToastKind.Warning);
                return;
            }

            ModalManager.Instance.OpenModal(this);
        }

        public void CloseTrade()
        {
            if (ModalManager.Instance != null)
                ModalManager.Instance.CloseModal(this);
        }

        // ==== IModalWindow ====

        public void OnModalShow()
        {
            IsOpen = true;
            if (tradePanel != null) tradePanel.SetActive(true);

            CloseQuantityPopup();
            _playerOffer.Clear();
            _merchantOffer.Clear();
            _playerGoldAmount = 0;
            _merchantGoldAmount = 0;

            if (_playerInventory != null)
            {
                _playerInventory.OnInventoryChanged -= HandlePlayerInventoryChanged;
                _playerInventory.OnInventoryChanged += HandlePlayerInventoryChanged;
            }

            SetupSliders();

            balanceButton.onClick.RemoveAllListeners();
            balanceButton.onClick.AddListener(BalanceDeal);

            confirmButton.onClick.RemoveAllListeners();
            confirmButton.onClick.AddListener(ConfirmTrade);

            closeButton.onClick.RemoveAllListeners();
            closeButton.onClick.AddListener(CloseTrade);

            RefreshUI();

            // 🛠 УБРАЛИ: InventoryUI.Instance.ForceOpen();
            // У TradeUI своя сетка playerInvGrid — инвентарь сбоку не нужен.
        }

        public void OnModalHide()
        {
            IsOpen = false;
            if (tradePanel != null) tradePanel.SetActive(false);

            if (_playerInventory != null)
                _playerInventory.OnInventoryChanged -= HandlePlayerInventoryChanged;

            // 🛠 УБРАЛИ: InventoryUI.Instance.ForceClose();

            CloseQuantityPopup();
            if (TooltipManager.Instance != null)
                TooltipManager.Instance.HideTooltip();

            _merchant = null;
            _playerOffer.Clear();
            _merchantOffer.Clear();
            _suppressInventoryRefresh = false;
        }

        private void HandlePlayerInventoryChanged()
        {
            if (_suppressInventoryRefresh || !IsOpen) return;
            RefreshUI();
        }


        // ==== ОСТАЛЬНОЙ КОД БЕЗ ИЗМЕНЕНИЙ ====

        private void SetupSliders()
        {
            _playerTotalGold = _playerInventory.Slots
                .Where(s => s.Item != null && s.Item.ItemId == "gold")
                .Sum(s => s.Amount);
            _merchantTotalGold = _merchant.CurrentGold;

            _playerGoldAmount = 0;
            _merchantGoldAmount = 0;

            if (playerGoldSlider != null) playerGoldSlider.gameObject.SetActive(false);
            if (merchantGoldSlider != null) merchantGoldSlider.gameObject.SetActive(false);

            UpdateGoldControls();
        }

        private void RefreshUI()
        {
            if (_merchant == null || _playerInventory == null) return;
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();

            PruneOffers();

            float playerScroll = GetNormalizedScroll(playerInvGrid);
            float merchantScroll = GetNormalizedScroll(merchantInvGrid);

            BeginSlotRefresh();

            int playerCount = 0;
            foreach (var slot in _playerInventory.Slots)
            {
                if (slot.Item == null) continue;

                var offer = FindPlayerOffer(slot);

                if (slot.EquippedSlot != EquipmentType.None)
                {
                    CreateSlot(playerInvGrid, slot.Item, slot.Amount, 0, null,
                        "", "Надето — снимите, чтобы продать",
                        new Color(0.62f, 0.62f, 0.62f, 1f));
                }
                else if (slot.Item.ItemId == "gold")
                {
                    CreateSlot(playerInvGrid, slot.Item, slot.Amount, 0, null,
                        "", "Валюта",
                        new Color(1f, 0.9f, 0.55f, 1f));
                }
                else
                {
                    int price = TradeManager.CalculateSellPrice(slot.Item, _stats, _rep, _merchant.Faction);
                    string status = offer != null ? $"В сделке: {offer.Amount}" : "Продать";
                    Color? tint = offer != null ? new Color(0.68f, 0.68f, 0.68f, 1f) : null;

                    CreateSlot(playerInvGrid, slot.Item, slot.Amount, price,
                        () => OpenPlayerQuantity(slot), "", status, tint);
                }

                playerCount++;
            }
            for (int i = playerCount; i < minInventorySlots; i++)
                CreateEmptySlot(playerInvGrid);

            int merchantCount = 0;
            foreach (var slot in _merchant.Container.GetTradeableSlots())
            {
                if (slot.IsEmpty) continue;

                bool uniqueLocked = slot.Item.IsUnique &&
                                    _stats.GetStat(StatType.Persuasion) < _merchant.RequiredPersuasionForUnique;
                if (uniqueLocked) continue;

                var offer = FindMerchantOffer(slot);

                string status = slot.WasPlanted
                    ? "Подложено вами"
                    : slot.WasSoldByPlayer
                        ? "Продано вами"
                        : slot.IsEquipped
                            ? "Надето на торговце"
                            : "Товар торговца";

                if (offer != null) status += $" · в сделке: {offer.Amount}";

                int price = TradeManager.CalculateBuyPrice(slot.Item, _stats, _rep, _merchant.Faction);
                Color? tint = offer != null ? new Color(0.68f, 0.68f, 0.68f, 1f) : null;

                CreateSlot(merchantInvGrid, slot.Item, slot.Amount, price,
                    () => OpenMerchantQuantity(slot), "", status, tint);
                merchantCount++;
            }
            for (int i = merchantCount; i < minInventorySlots; i++)
                CreateEmptySlot(merchantInvGrid);

            foreach (var entry in _playerOffer.ToList())
            {
                int price = TradeManager.CalculateSellPrice(entry.Source.Item, _stats, _rep, _merchant.Faction);
                CreateSlot(playerOfferGrid, entry.Source.Item, entry.Amount, price,
                    () => OpenPlayerOfferQuantity(entry), "",
                    "В сделке — нажмите, чтобы изменить");
            }

            foreach (var entry in _merchantOffer.ToList())
            {
                int price = TradeManager.CalculateBuyPrice(entry.Source.Item, _stats, _rep, _merchant.Faction);
                CreateSlot(merchantOfferGrid, entry.Source.Item, entry.Amount, price,
                    () => OpenMerchantOfferQuantity(entry), "",
                    "В сделке — нажмите, чтобы изменить");
            }

            EndSlotRefresh();
            UpdateDealStatus();
            UpdateScrollbars();
            RestoreScroll(playerInvGrid, playerScroll);
            RestoreScroll(merchantInvGrid, merchantScroll);
        }

        private void PruneOffers()
        {
            _playerOffer.RemoveAll(e => e.Source == null || e.Source.Item == null || e.Source.Amount <= 0);
            foreach (var entry in _playerOffer)
                entry.Amount = Mathf.Clamp(entry.Amount, 1, entry.Source.Amount);

            _merchantOffer.RemoveAll(e => e.Source == null || e.Source.Item == null ||
                                          e.Source.IsEmpty || e.Source.Amount <= 0);
            foreach (var entry in _merchantOffer)
                entry.Amount = Mathf.Clamp(entry.Amount, 1, entry.Source.Amount);
        }

        private PlayerOfferEntry FindPlayerOffer(PlayerInventory.InventorySlot slot)
        {
            return _playerOffer.Find(e => e.Source == slot);
        }

        private MerchantOfferEntry FindMerchantOffer(ContainerSlot slot)
        {
            return _merchantOffer.Find(e => e.Source == slot);
        }

        private void BeginSlotRefresh()
        {
            foreach (var key in _slotPools.Keys)
                _slotCursors[key] = 0;
        }

        private TradeSlotUI TakeSlot(Transform parent)
        {
            if (parent == null || tradeSlotPrefab == null) return null;

            if (!_slotPools.TryGetValue(parent, out var list))
            {
                list = new List<TradeSlotUI>();
                _slotPools[parent] = list;
                _slotCursors[parent] = 0;
            }

            int cursor = _slotCursors[parent];
            if (cursor >= list.Count)
            {
                var obj = Instantiate(tradeSlotPrefab, parent);
                var ui = obj.GetComponent<TradeSlotUI>();
                list.Add(ui);
            }

            _slotCursors[parent] = cursor + 1;
            var result = list[cursor];
            if (result != null) result.gameObject.SetActive(true);
            return result;
        }

        private void EndSlotRefresh()
        {
            foreach (var pair in _slotPools)
            {
                int cursor = _slotCursors.TryGetValue(pair.Key, out var value) ? value : 0;
                for (int i = cursor; i < pair.Value.Count; i++)
                {
                    if (pair.Value[i] != null)
                        pair.Value[i].gameObject.SetActive(false);
                }
            }
        }

        private static float GetNormalizedScroll(Transform content)
        {
            var scroll = content != null ? content.GetComponentInParent<ScrollRect>() : null;
            return scroll != null ? scroll.verticalNormalizedPosition : 1f;
        }

        private static void RestoreScroll(Transform content, float normalized)
        {
            var scroll = content != null ? content.GetComponentInParent<ScrollRect>() : null;
            if (scroll == null) return;

            if (scroll.content != null && scroll.viewport != null &&
                scroll.content.rect.height > scroll.viewport.rect.height + 1f)
            {
                scroll.verticalNormalizedPosition = Mathf.Clamp01(normalized);
            }
        }

        private void UpdateScrollbars()
        {
            UpdateScrollbar(playerInvGrid);
            UpdateScrollbar(merchantInvGrid);
        }

        private void UpdateScrollbar(Transform content)
        {
            if (content == null) return;

            var scroll = content.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            var rt = content as RectTransform;
            if (scroll == null || scroll.viewport == null || rt == null) return;

            Canvas.ForceUpdateCanvases();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

            bool overflow = rt.rect.height > scroll.viewport.rect.height + 1f;
            if (scroll.verticalScrollbar != null)
                scroll.verticalScrollbar.gameObject.SetActive(overflow);

            if (!overflow)
                scroll.verticalNormalizedPosition = 1f;
        }

        private void CreateSlot(Transform parent, ItemDataSO item, int amount, int price, System.Action onClick, string overrideText = "", string tooltipStatus = null, Color? iconColor = null)
        {
            var slotUI = TakeSlot(parent);
            if (slotUI != null)
                slotUI.Setup(item, amount, price, onClick, overrideText, tooltipStatus, iconColor);
        }

        private void CreateEmptySlot(Transform parent)
        {
            var slotUI = TakeSlot(parent);
            if (slotUI != null)
                slotUI.Setup(null, 0, 0, null);
        }

        private void UpdateDealStatus()
        {
            int playerItemsValue = _playerOffer.Sum(e =>
                TradeManager.CalculateSellPrice(e.Source.Item, _stats, _rep, _merchant.Faction) * e.Amount);
            int merchantItemsValue = _merchantOffer.Sum(e =>
                TradeManager.CalculateBuyPrice(e.Source.Item, _stats, _rep, _merchant.Faction) * e.Amount);

            int difference = merchantItemsValue - playerItemsValue;
            int finalBalance = difference - _playerGoldAmount + _merchantGoldAmount;

            if (playerTotalGoldText != null)
                playerTotalGoldText.text = $"У вас: {_playerTotalGold} g";
            if (merchantTotalGoldText != null)
                merchantTotalGoldText.text = $"У торговца: {_merchantTotalGold} g";

            if (playerGoldText != null)
                playerGoldText.text = $"Вы даете: {_playerGoldAmount} g";
            if (merchantGoldText != null)
                merchantGoldText.text = $"Торговец дает: {_merchantGoldAmount} g";

            if (_playerOffer.Count == 0 && _merchantOffer.Count == 0 && _playerGoldAmount == 0 && _merchantGoldAmount == 0)
            {
                statusText.text = "Выберите предметы для сделки.";
                statusText.color = Color.white;
                confirmButton.interactable = false;
                return;
            }

            if (finalBalance > 0)
            {
                statusText.text = $"Вы должны доплатить {finalBalance} g";
                statusText.color = Color.yellow;
                confirmButton.interactable = false;
            }
            else if (finalBalance < 0)
            {
                statusText.text = $"Торговец должен вам {Mathf.Abs(finalBalance)} g";
                statusText.color = Color.yellow;
                confirmButton.interactable = false;
            }
            else
            {
                statusText.text = "Сделка сбалансирована!";
                statusText.color = Color.green;
                confirmButton.interactable = true;
            }
        }

        private void BalanceDeal()
        {
            int playerItemsValue = _playerOffer.Sum(e =>
                TradeManager.CalculateSellPrice(e.Source.Item, _stats, _rep, _merchant.Faction) * e.Amount);
            int merchantItemsValue = _merchantOffer.Sum(e =>
                TradeManager.CalculateBuyPrice(e.Source.Item, _stats, _rep, _merchant.Faction) * e.Amount);

            int difference = merchantItemsValue - playerItemsValue;

            _playerGoldAmount = 0;
            _merchantGoldAmount = 0;

            if (difference > 0)
            {
                if (_playerTotalGold >= difference) _playerGoldAmount = difference;
                else
                {
                    statusText.text = $"Недостаточно золота! Нужно {difference} g, у вас {_playerTotalGold} g.";
                    statusText.color = Color.red;
                    if (ModalManager.Instance != null)
                        ModalManager.Instance.ShowToast("Не хватает золота", ToastKind.Warning);
                }
            }
            else if (difference < 0)
            {
                int amount = Mathf.Abs(difference);
                if (_merchantTotalGold >= amount) _merchantGoldAmount = amount;
                else
                {
                    statusText.text = $"У торговца недостаточно золота! Нужно {amount} g, у него {_merchantTotalGold} g.";
                    statusText.color = Color.red;
                    if (ModalManager.Instance != null)
                        ModalManager.Instance.ShowToast("У торговца не хватает золота", ToastKind.Warning);
                }
            }

            UpdateGoldControls();
            UpdateDealStatus();
        }

        private void BuildGoldControls()
        {
            if (playerGoldSlider == null || merchantGoldSlider == null) return;

            var playerParent = playerGoldSlider.transform.parent;
            var merchantParent = merchantGoldSlider.transform.parent;
            if (playerParent == null || merchantParent == null) return;

            playerGoldSlider.gameObject.SetActive(false);
            merchantGoldSlider.gameObject.SetActive(false);
            if (playerGoldText != null) playerGoldText.gameObject.SetActive(false);
            if (merchantGoldText != null) merchantGoldText.gameObject.SetActive(false);

            _playerGoldControl = CreateGoldControl(playerParent, "Вы даёте",
                out _playerGoldControlText, AdjustPlayerGold);
            _merchantGoldControl = CreateGoldControl(merchantParent, "Торговец даёт",
                out _merchantGoldControlText, AdjustMerchantGold);

            UpdateGoldControls();
        }

        private GameObject CreateGoldControl(Transform parent, string title,
            out TextMeshProUGUI valueText, System.Action<int> onDelta)
        {
            var go = new GameObject("GoldControl",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 16f);
            rt.sizeDelta = new Vector2(288f, 52f);

            var image = go.GetComponent<Image>();
            image.color = new Color(0.07f, 0.08f, 0.11f, 0.98f);
            image.raycastTarget = true;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.55f, 0.42f, 0.20f, 0.55f);
            outline.effectDistance = new Vector2(1f, -1f);

            var font = statusText != null ? statusText.font : TMP_Settings.defaultFontAsset;

            valueText = CreatePopupText(go.transform, "Value", title + "\n0 g",
                font, 12f, new Color(0.92f, 0.88f, 0.78f, 1f),
                Vector2.zero, new Vector2(126f, 38f));

            CreatePopupButton(go.transform, "Minus10", "−10", font,
                new Vector2(-118f, 0f), new Vector2(32f, 30f),
                new Color(0.22f, 0.24f, 0.29f, 1f), () => onDelta(-10), 11f);
            CreatePopupButton(go.transform, "Minus1", "−1", font,
                new Vector2(-82f, 0f), new Vector2(32f, 30f),
                new Color(0.22f, 0.24f, 0.29f, 1f), () => onDelta(-1), 12f);
            CreatePopupButton(go.transform, "Plus1", "+1", font,
                new Vector2(82f, 0f), new Vector2(32f, 30f),
                new Color(0.18f, 0.32f, 0.20f, 1f), () => onDelta(1), 12f);
            CreatePopupButton(go.transform, "Plus10", "+10", font,
                new Vector2(118f, 0f), new Vector2(32f, 30f),
                new Color(0.18f, 0.32f, 0.20f, 1f), () => onDelta(10), 11f);

            return go;
        }

        private void AdjustPlayerGold(int delta)
        {
            _playerGoldAmount = Mathf.Clamp(_playerGoldAmount + delta, 0, _playerTotalGold);
            UpdateGoldControls();
            UpdateDealStatus();
        }

        private void AdjustMerchantGold(int delta)
        {
            _merchantGoldAmount = Mathf.Clamp(_merchantGoldAmount + delta, 0, _merchantTotalGold);
            UpdateGoldControls();
            UpdateDealStatus();
        }

        private void UpdateGoldControls()
        {
            if (_playerGoldControlText != null)
                _playerGoldControlText.text = $"Вы даёте\n{_playerGoldAmount} g";
            if (_merchantGoldControlText != null)
                _merchantGoldControlText.text = $"Торговец даёт\n{_merchantGoldAmount} g";
        }

        private void OpenPlayerQuantity(PlayerInventory.InventorySlot slot)
        {
            if (slot == null || slot.Item == null) return;

            var offer = FindPlayerOffer(slot);
            int current = offer != null ? offer.Amount : 1;
            OpenQuantity(slot.Item.ItemName, slot.Amount, current,
                amount => SetPlayerOffer(slot, amount), offer != null);
        }

        private void OpenMerchantQuantity(ContainerSlot slot)
        {
            if (slot == null || slot.Item == null) return;

            var offer = FindMerchantOffer(slot);
            int current = offer != null ? offer.Amount : 1;
            OpenQuantity(slot.Item.ItemName, slot.Amount, current,
                amount => SetMerchantOffer(slot, amount), offer != null);
        }

        private void OpenPlayerOfferQuantity(PlayerOfferEntry entry)
        {
            if (entry == null || entry.Source == null || entry.Source.Item == null) return;
            OpenQuantity(entry.Source.Item.ItemName, entry.Source.Amount, entry.Amount,
                amount => SetPlayerOffer(entry.Source, amount), true);
        }

        private void OpenMerchantOfferQuantity(MerchantOfferEntry entry)
        {
            if (entry == null || entry.Source == null || entry.Source.Item == null) return;
            OpenQuantity(entry.Source.Item.ItemName, entry.Source.Amount, entry.Amount,
                amount => SetMerchantOffer(entry.Source, amount), true);
        }

        private void SetPlayerOffer(PlayerInventory.InventorySlot slot, int amount)
        {
            if (slot == null || slot.Item == null) return;

            var entry = FindPlayerOffer(slot);
            if (amount <= 0)
            {
                if (entry != null) _playerOffer.Remove(entry);
            }
            else
            {
                amount = Mathf.Clamp(amount, 1, slot.Amount);
                if (entry == null)
                    _playerOffer.Add(new PlayerOfferEntry { Source = slot, Amount = amount });
                else
                    entry.Amount = amount;
            }

            RefreshUI();
        }

        private void SetMerchantOffer(ContainerSlot slot, int amount)
        {
            if (slot == null || slot.Item == null) return;

            var entry = FindMerchantOffer(slot);
            if (amount <= 0)
            {
                if (entry != null) _merchantOffer.Remove(entry);
            }
            else
            {
                amount = Mathf.Clamp(amount, 1, slot.Amount);
                if (entry == null)
                    _merchantOffer.Add(new MerchantOfferEntry { Source = slot, Amount = amount });
                else
                    entry.Amount = amount;
            }

            RefreshUI();
        }

        private void OpenQuantity(string title, int max, int current,
            System.Action<int> onConfirm, bool allowRemove)
        {
            if (max <= 0) return;

            if (max == 1 && !allowRemove)
            {
                onConfirm?.Invoke(1);
                return;
            }

            BuildQuantityPopup();
            if (quantityPopup == null) return;

            _quantityConfirmAction = onConfirm;
            _quantityMax = max;
            _quantityValue = Mathf.Clamp(current, 1, max);
            _quantityAllowRemove = allowRemove;

            if (quantityTitleText != null) quantityTitleText.text = title;
            if (quantityRemoveButton != null)
                quantityRemoveButton.gameObject.SetActive(allowRemove);
            UpdateQuantityValue();
            quantityPopup.SetActive(true);
            quantityPopup.transform.SetAsLastSibling();
        }

        private void CloseQuantityPopup()
        {
            if (quantityPopup != null) quantityPopup.SetActive(false);
            _quantityConfirmAction = null;
        }

        private void AdjustQuantity(int delta)
        {
            _quantityValue = Mathf.Clamp(_quantityValue + delta, 1, _quantityMax);
            UpdateQuantityValue();
        }

        private void SetQuantityMax()
        {
            _quantityValue = _quantityMax;
            UpdateQuantityValue();
        }

        private void ConfirmQuantity()
        {
            var action = _quantityConfirmAction;
            int value = _quantityValue;
            CloseQuantityPopup();
            action?.Invoke(value);
        }

        private void RemoveQuantity()
        {
            var action = _quantityConfirmAction;
            CloseQuantityPopup();
            action?.Invoke(0);
        }

        private void UpdateQuantityValue()
        {
            if (quantityValueText != null)
                quantityValueText.text = $"Количество: {_quantityValue} / {_quantityMax}";
        }

        private void BuildQuantityPopup()
        {
            if (quantityPopup != null)
            {
                WireQuantityButtons();
                return;
            }
            if (tradePanel == null) return;

            var font = statusText != null ? statusText.font : TMP_Settings.defaultFontAsset;

            quantityPopup = new GameObject("QuantityPopup",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            quantityPopup.layer = 5;
            quantityPopup.transform.SetParent(tradePanel.transform, false);

            var rootRT = (RectTransform)quantityPopup.transform;
            rootRT.anchorMin = Vector2.zero;
            rootRT.anchorMax = Vector2.one;
            rootRT.offsetMin = Vector2.zero;
            rootRT.offsetMax = Vector2.zero;

            var rootImage = quantityPopup.GetComponent<Image>();
            rootImage.color = new Color(0f, 0f, 0f, 0.55f);
            rootImage.raycastTarget = true;

            var panel = new GameObject("Panel",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.layer = 5;
            panel.transform.SetParent(quantityPopup.transform, false);

            var panelRT = (RectTransform)panel.transform;
            panelRT.anchorMin = new Vector2(0.5f, 0.5f);
            panelRT.anchorMax = new Vector2(0.5f, 0.5f);
            panelRT.pivot = new Vector2(0.5f, 0.5f);
            panelRT.anchoredPosition = Vector2.zero;
            panelRT.sizeDelta = new Vector2(380f, 230f);

            var panelImage = panel.GetComponent<Image>();
            panelImage.color = new Color(0.075f, 0.08f, 0.10f, 0.98f);
            panelImage.raycastTarget = true;

            var outline = panel.AddComponent<Outline>();
            outline.effectColor = new Color(0.85f, 0.7f, 0.35f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            quantityTitleText = CreatePopupText(panel.transform, "Title",
                "Предмет", font, 20f, new Color(1f, 0.87f, 0.55f),
                new Vector2(0f, 88f), new Vector2(340f, 28f));

            quantityValueText = CreatePopupText(panel.transform, "Value",
                "Количество: 1 / 1", font, 17f, Color.white,
                new Vector2(0f, 55f), new Vector2(340f, 24f));

            quantityMinusButton = CreatePopupButton(panel.transform, "Minus", "−",
                font, new Vector2(-120f, 12f), new Vector2(48f, 36f),
                new Color(0.25f, 0.27f, 0.32f, 1f), () => AdjustQuantity(-1));
            quantityPlusButton = CreatePopupButton(panel.transform, "Plus", "+",
                font, new Vector2(0f, 12f), new Vector2(48f, 36f),
                new Color(0.25f, 0.27f, 0.32f, 1f), () => AdjustQuantity(1));
            quantityAllButton = CreatePopupButton(panel.transform, "All", "Всё",
                font, new Vector2(120f, 12f), new Vector2(64f, 36f),
                new Color(0.25f, 0.27f, 0.32f, 1f), SetQuantityMax);

            quantityConfirmButton = CreatePopupButton(panel.transform, "Confirm", "В сделку",
                font, new Vector2(-90f, -55f), new Vector2(150f, 38f),
                new Color(0.18f, 0.38f, 0.20f, 1f), ConfirmQuantity);
            quantityRemoveButton = CreatePopupButton(panel.transform, "Remove", "Убрать",
                font, new Vector2(45f, -55f), new Vector2(80f, 38f),
                new Color(0.42f, 0.18f, 0.16f, 1f), RemoveQuantity);
            quantityCancelButton = CreatePopupButton(panel.transform, "Cancel", "Отмена",
                font, new Vector2(140f, -55f), new Vector2(80f, 38f),
                new Color(0.22f, 0.22f, 0.25f, 1f), CloseQuantityPopup);

            WireQuantityButtons();
            quantityPopup.SetActive(false);
        }

        private void WireQuantityButtons()
        {
            if (quantityMinusButton != null)
            {
                quantityMinusButton.onClick.RemoveAllListeners();
                quantityMinusButton.onClick.AddListener(() => AdjustQuantity(-1));
            }
            if (quantityPlusButton != null)
            {
                quantityPlusButton.onClick.RemoveAllListeners();
                quantityPlusButton.onClick.AddListener(() => AdjustQuantity(1));
            }
            if (quantityAllButton != null)
            {
                quantityAllButton.onClick.RemoveAllListeners();
                quantityAllButton.onClick.AddListener(SetQuantityMax);
            }
            if (quantityConfirmButton != null)
            {
                quantityConfirmButton.onClick.RemoveAllListeners();
                quantityConfirmButton.onClick.AddListener(ConfirmQuantity);
            }
            if (quantityRemoveButton != null)
            {
                quantityRemoveButton.onClick.RemoveAllListeners();
                quantityRemoveButton.onClick.AddListener(RemoveQuantity);
            }
            if (quantityCancelButton != null)
            {
                quantityCancelButton.onClick.RemoveAllListeners();
                quantityCancelButton.onClick.AddListener(CloseQuantityPopup);
            }
        }

        private static TextMeshProUGUI CreatePopupText(Transform parent, string name, string value,
            TMP_FontAsset font, float size, Color color, Vector2 position, Vector2 sizeDelta)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            if (font != null) tmp.fontSharedMaterial = font.material;
            tmp.text = value;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = sizeDelta;
            return tmp;
        }

        private static Button CreatePopupButton(Transform parent, string name, string label,
            TMP_FontAsset font, Vector2 position, Vector2 sizeDelta, Color color,
            System.Action onClick, float fontSize = 16f)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(parent, false);

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick?.Invoke());

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = sizeDelta;

            CreatePopupText(go.transform, "Label", label, font, fontSize, Color.white,
                Vector2.zero, sizeDelta);
            return button;
        }

        private void ConfirmTrade()
        {
            if (_playerGoldAmount > _playerTotalGold || _merchantGoldAmount > _merchantTotalGold) return;

            var pOffer = new List<PlayerOfferEntry>(_playerOffer);
            var mOffer = new List<MerchantOfferEntry>(_merchantOffer);

            CloseQuantityPopup();
            _playerOffer.Clear();
            _merchantOffer.Clear();

            bool previousSuppress = _suppressInventoryRefresh;
            _suppressInventoryRefresh = true;

            foreach (var entry in pOffer)
            {
                if (entry.Source == null || entry.Source.Item == null) continue;

                int amount = Mathf.Clamp(entry.Amount, 0, entry.Source.Amount);
                if (amount <= 0) continue;

                var item = entry.Source.Item;
                _playerInventory.RemoveItem(entry.Source, amount);

                // Проданный товар должен попасть в ассортимент торговца,
                // а не в дефолтный «лут, который можно только украсть».
                var added = _merchant.Container.AddItem(item, amount, preventStacking: true);
                if (added != null)
                {
                    added.CanSteal = true;
                    added.CanTrade = true;
                    added.CanLoot = true;
                    added.CanPlant = false;
                    added.IsEquipped = false;
                    added.WasPlanted = false;
                    added.WasSoldByPlayer = true;
                }
            }

            foreach (var entry in mOffer)
            {
                if (entry.Source == null || entry.Source.Item == null) continue;

                int amount = Mathf.Clamp(entry.Amount, 0, entry.Source.Amount);
                if (amount <= 0) continue;

                var item = entry.Source.Item;
                _merchant.Container.RemoveItem(entry.Source, amount);
                _playerInventory.AddItem(item, amount);
            }

            if (_playerGoldAmount > 0)
            {
                int amountToRemove = _playerGoldAmount;
                foreach (var goldSlot in _playerInventory.Slots
                             .Where(s => s.Item != null && s.Item.ItemId == "gold").ToList())
                {
                    if (amountToRemove <= 0) break;
                    int take = Mathf.Min(goldSlot.Amount, amountToRemove);
                    _playerInventory.RemoveItem(goldSlot, take);
                    amountToRemove -= take;
                }
                _merchant.AddGold(_playerGoldAmount);
            }

            if (_merchantGoldAmount > 0)
            {
                _merchant.RemoveGold(_merchantGoldAmount);
                var goldItem = Resources.LoadAll<ItemDataSO>("Items").FirstOrDefault(i => i.ItemId == "gold");
                if (goldItem != null) _playerInventory.AddItem(goldItem, _merchantGoldAmount);
            }

            _playerGoldAmount = 0;
            _merchantGoldAmount = 0;

            _suppressInventoryRefresh = previousSuppress;

            SetupSliders();
            RefreshUI();

            if (ModalManager.Instance != null)
                ModalManager.Instance.ShowToast("Сделка заключена", ToastKind.Success);
        }
    }
}