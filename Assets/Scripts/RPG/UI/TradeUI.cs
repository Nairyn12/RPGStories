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

        [Header("Merchant UI")]
        [SerializeField] private Transform merchantInvGrid;
        [SerializeField] private Transform merchantOfferGrid;
        [SerializeField] private Slider merchantGoldSlider;
        [SerializeField] private TextMeshProUGUI merchantGoldText;

        [Header("Deal UI")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button balanceButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject tradeSlotPrefab;

        // ==== IModalWindow ====
        public ModalType Type => ModalType.Trade;
        public ModalCategory Category => ModalCategory.Interactive;
        public bool IsOpen { get; private set; }

        private MerchantInfo _merchant;
        private PlayerInventory _playerInventory;
        private PlayerStats _stats;
        private ReputationManager _rep;

        private List<PlayerInventory.InventorySlot> _playerOffer = new();
        private List<ContainerSlot> _merchantOffer = new();

        private int _playerGoldAmount;
        private int _merchantGoldAmount;
        private int _playerTotalGold;
        private int _merchantTotalGold;

        private List<GameObject> _spawnedSlots = new();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (tradePanel != null) tradePanel.SetActive(false);
            IsOpen = false;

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

            if (!TradeManager.CanTrade(_rep, _merchant.Faction)) return;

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

            _playerOffer.Clear();
            _merchantOffer.Clear();
            _playerGoldAmount = 0;
            _merchantGoldAmount = 0;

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

            // 🛠 УБРАЛИ: InventoryUI.Instance.ForceClose();

            _merchant = null;
            _playerOffer.Clear();
            _merchantOffer.Clear();
        }


        // ==== ОСТАЛЬНОЙ КОД БЕЗ ИЗМЕНЕНИЙ ====

        private void SetupSliders()
        {
            _playerTotalGold = _playerInventory.Slots.Where(s => s.Item != null && s.Item.ItemId == "gold").Sum(s => s.Amount);
            _merchantTotalGold = _merchant.CurrentGold;

            playerGoldSlider.minValue = 0;
            playerGoldSlider.maxValue = Mathf.Max(1, _playerTotalGold);
            playerGoldSlider.value = 0;
            playerGoldSlider.onValueChanged.RemoveAllListeners();
            playerGoldSlider.onValueChanged.AddListener((val) => { _playerGoldAmount = (int)val; UpdateDealStatus(); });

            merchantGoldSlider.minValue = 0;
            merchantGoldSlider.maxValue = Mathf.Max(1, _merchantTotalGold);
            merchantGoldSlider.value = 0;
            merchantGoldSlider.onValueChanged.RemoveAllListeners();
            merchantGoldSlider.onValueChanged.AddListener((val) => { _merchantGoldAmount = (int)val; UpdateDealStatus(); });
        }

        private void RefreshUI()
        {
            if (TooltipManager.Instance != null) TooltipManager.Instance.HideTooltip();

            foreach (var s in _spawnedSlots) Destroy(s);
            _spawnedSlots.Clear();

            foreach (var slot in _playerInventory.Slots)
            {
                if (slot.EquippedSlot != EquipmentType.None || slot.Item.ItemId == "gold" || _playerOffer.Contains(slot)) continue;

                int price = TradeManager.CalculateSellPrice(slot.Item, _stats, _rep, _merchant.Faction);
                CreateSlot(playerInvGrid, slot.Item, slot.Amount, price, () => { _playerOffer.Add(slot); RefreshUI(); });
            }

            var merchantItems = _merchant.Container.GetTradeableSlots();
            foreach (var slot in merchantItems)
            {
                if (slot.IsEmpty) continue;
                if (slot.Item.IsUnique && _stats.GetStat(StatType.Persuasion) < _merchant.RequiredPersuasionForUnique || _merchantOffer.Contains(slot))
                    continue;

                int price = TradeManager.CalculateBuyPrice(slot.Item, _stats, _rep, _merchant.Faction);
                CreateSlot(merchantInvGrid, slot.Item, slot.Amount, price, () => { _merchantOffer.Add(slot); RefreshUI(); });
            }

            foreach (var slot in _playerOffer)
            {
                int price = TradeManager.CalculateSellPrice(slot.Item, _stats, _rep, _merchant.Faction);
                CreateSlot(playerOfferGrid, slot.Item, slot.Amount, price, () => { _playerOffer.Remove(slot); RefreshUI(); }, "X");
            }

            foreach (var slot in _merchantOffer)
            {
                int price = TradeManager.CalculateBuyPrice(slot.Item, _stats, _rep, _merchant.Faction);
                CreateSlot(merchantOfferGrid, slot.Item, slot.Amount, price, () => { _merchantOffer.Remove(slot); RefreshUI(); }, "X");
            }

            UpdateDealStatus();
        }

        private void CreateSlot(Transform parent, ItemDataSO item, int amount, int price, System.Action onClick, string overrideText = "")
        {
            var obj = Instantiate(tradeSlotPrefab, parent);
            obj.GetComponent<TradeSlotUI>().Setup(item, amount, price, onClick, overrideText);
            _spawnedSlots.Add(obj);
        }

        private void UpdateDealStatus()
        {
            int playerItemsValue = _playerOffer.Sum(s => TradeManager.CalculateSellPrice(s.Item, _stats, _rep, _merchant.Faction) * s.Amount);
            int merchantItemsValue = _merchantOffer.Sum(s => TradeManager.CalculateBuyPrice(s.Item, _stats, _rep, _merchant.Faction) * s.Amount);

            int difference = merchantItemsValue - playerItemsValue;
            int finalBalance = difference - _playerGoldAmount + _merchantGoldAmount;

            playerGoldText.text = $"Вы даете: {_playerGoldAmount} g";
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
            int playerItemsValue = _playerOffer.Sum(s => TradeManager.CalculateSellPrice(s.Item, _stats, _rep, _merchant.Faction) * s.Amount);
            int merchantItemsValue = _merchantOffer.Sum(s => TradeManager.CalculateBuyPrice(s.Item, _stats, _rep, _merchant.Faction) * s.Amount);

            int difference = merchantItemsValue - playerItemsValue;

            playerGoldSlider.value = 0;
            merchantGoldSlider.value = 0;

            if (difference > 0)
            {
                if (_playerTotalGold >= difference) playerGoldSlider.value = difference;
                else
                {
                    statusText.text = $"Недостаточно золота! Нужно {difference} g, у вас {_playerTotalGold} g.";
                    statusText.color = Color.red;
                }
            }
            else if (difference < 0)
            {
                int amount = Mathf.Abs(difference);
                if (_merchantTotalGold >= amount) merchantGoldSlider.value = amount;
                else
                {
                    statusText.text = $"У торговца недостаточно золота! Нужно {amount} g, у него {_merchantTotalGold} g.";
                    statusText.color = Color.red;
                }
            }
        }

        private void ConfirmTrade()
        {
            if (_playerGoldAmount > _playerTotalGold || _merchantGoldAmount > _merchantTotalGold) return;

            var pOffer = new List<PlayerInventory.InventorySlot>(_playerOffer);
            var mOffer = new List<ContainerSlot>(_merchantOffer);

            _playerOffer.Clear();
            _merchantOffer.Clear();

            foreach (var slot in pOffer)
            {
                int amount = slot.Amount;
                _playerInventory.RemoveItem(slot, amount);
                _merchant.Container.AddItem(slot.Item, amount);
            }

            foreach (var slot in mOffer)
            {
                int amount = slot.Amount;
                _merchant.Container.RemoveItem(slot, amount);
                _playerInventory.AddItem(slot.Item, amount);
            }

            if (_playerGoldAmount > 0)
            {
                int amountToRemove = _playerGoldAmount;
                foreach (var goldSlot in _playerInventory.Slots.Where(s => s.Item.ItemId == "gold").ToList())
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

            SetupSliders();
            RefreshUI();
        }
    }
}