using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.RPG
{
    public class PlayerInventory : MonoBehaviour, ISaveable
    {
        [Serializable]
        public class InventorySlot
        {
            public ItemDataSO Item;
            public int Amount;

            // Единый источник истины
            public EquipmentType EquippedSlot = EquipmentType.None;
            public int HotbarIndex = -1; // -1 значит не в хотбаре
        }

        [Header("References")]
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private Transform playerTransform;

        [Header("Drop Settings")]
        [SerializeField] private GameObject genericLootBagPrefab;
        [SerializeField] private float dropDistance = 1.5f;

        [Header("Starting Items")]
        [Tooltip("ID предметов из Resources/Items, которые игрок получает в инвентарь при старте игры.")]
        [SerializeField] private string[] startingItemIds =
        {
            "male_cloth_shirt",
            "male_cloth_pants",
            "male_cloth_boots",
            "simple_knife",
            "simple_bow"
        };

        [SerializeField] private List<InventorySlot> _slots = new();
        public IReadOnlyList<InventorySlot> Slots => _slots;
        private PlayerEquipmentVisuals _equipmentVisuals;

        public event Action OnInventoryChanged;
        public event Action OnEquipmentChanged;
        public event Action<string> OnEquipBlocked;
        public event Action<int> OnQuickSlotUsed;

        private void Awake()
        {
            if (stats == null) stats = GetComponent<PlayerStats>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (playerTransform == null) playerTransform = transform;

            // Подстраховка: если висят на разных объектах
            if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
            if (combat == null) combat = FindFirstObjectByType<PlayerCombat>();

            // Визуал надетой одежды/доспехов. Компонент добавляется кодом,
            // чтобы не менять сцену и работать на существующем игроке.
            _equipmentVisuals = GetComponent<PlayerEquipmentVisuals>();
            if (_equipmentVisuals == null) _equipmentVisuals = gameObject.AddComponent<PlayerEquipmentVisuals>();
            _equipmentVisuals.Initialize(this, playerTransform);
        }

        private void Start()
        {
            GrantStartingItems();
        }

        private void GrantStartingItems()
        {
            if (startingItemIds == null || startingItemIds.Length == 0) return;

            var allItems = Resources.LoadAll<ItemDataSO>("Items");
            foreach (string id in startingItemIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;

                var item = allItems.FirstOrDefault(it =>
                    it != null && string.Equals(it.ItemId, id, StringComparison.OrdinalIgnoreCase));
                if (item != null)
                    AddItem(item, 1);
                else
                    Debug.LogWarning($"[Inventory] Стартовый предмет '{id}' не найден в Resources/Items.");
            }
        }

        // ==== ДОБАВЛЕНИЕ / УДАЛЕНИЕ ====
        public void AddItem(ItemDataSO item, int amount = 1)
        {
            if (item == null || amount <= 0) return;

            bool added = false;

            if (item.MaxStack > 1)
            {
                foreach (var slot in _slots)
                {
                    if (slot.Item != null && slot.Item.ItemId == item.ItemId && slot.Amount < item.MaxStack)
                    {
                        slot.Amount += amount;
                        added = true;
                        break;
                    }
                }
            }

            if (!added)
            {
                _slots.Add(new InventorySlot { Item = item, Amount = amount });
            }

            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.ReportCollect(item.ItemId, amount);
            }

            OnInventoryChanged?.Invoke();
        }

        /// <summary>Меняет местами содержимое двух слотов. Надетые предметы не двигаем.</summary>
        public bool SwapSlots(InventorySlot a, InventorySlot b)
        {
            if (a == null || b == null || a == b) return false;
            if (a.Item == null || b.Item == null) return false;
            if (a.EquippedSlot != EquipmentType.None || b.EquippedSlot != EquipmentType.None)
                return false;

            (a.Item, b.Item) = (b.Item, a.Item);
            (a.Amount, b.Amount) = (b.Amount, a.Amount);
            (a.HotbarIndex, b.HotbarIndex) = (b.HotbarIndex, a.HotbarIndex);

            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>Отделяет от стака указанное количество в новый слот.</summary>
        public InventorySlot SplitStack(InventorySlot source, int amount)
        {
            if (source == null || source.Item == null || source.Amount <= 1) return null;

            amount = Mathf.Clamp(amount, 1, source.Amount - 1);
            source.Amount -= amount;

            var split = new InventorySlot
            {
                Item = source.Item,
                Amount = amount,
                HotbarIndex = -1
            };
            _slots.Add(split);

            OnInventoryChanged?.Invoke();
            return split;
        }

        public bool RemoveItem(InventorySlot slot, int amount = 1)
        {
            if (slot == null) return false;

            if (slot.EquippedSlot != EquipmentType.None) UnequipItem(slot.EquippedSlot);
            if (slot.HotbarIndex != -1) ClearQuickSlot(slot.HotbarIndex);

            slot.Amount -= amount;
            if (slot.Amount <= 0) _slots.Remove(slot);

            OnInventoryChanged?.Invoke();
            return true;
        }

        // ==== ЭКИПИРОВКА ====
        public bool IsEquippable(ItemDataSO item)
        {
            return item is WeaponItemSO
                || item is ArmorItemSO
                || item is HelmetItemSO
                || item is ShieldItemSO
                || item is RingItemSO;
        }

        /// <summary>
        /// Можно ли положить предмет в ячейку быстрого доступа. Туда должен
        /// помещаться любой предмет, который можно надеть на персонажа,
        /// даже если у ассета не выставлен флажок CanBeInHotbar.
        /// </summary>
        public bool CanPlaceInHotbar(ItemDataSO item)
        {
            if (item == null) return false;
            return item.CanBeInHotbar || IsEquippable(item);
        }

        private EquipmentType FreeRingSlot()
        {
            if (GetEquippedSlot(EquipmentType.Ring1) == null) return EquipmentType.Ring1;
            if (GetEquippedSlot(EquipmentType.Ring2) == null) return EquipmentType.Ring2;
            return EquipmentType.Ring1;
        }

        private static EquipmentType RequiredSlotFor(ItemDataSO item)
        {
            if (item is WeaponItemSO) return EquipmentType.Weapon;
            if (item is ArmorItemSO armor)
                return armor.EquipSlot != EquipmentType.None ? armor.EquipSlot : EquipmentType.Armor;
            if (item is HelmetItemSO) return EquipmentType.Helmet;
            if (item is ShieldItemSO) return EquipmentType.Shield;
            if (item is RingItemSO) return EquipmentType.Ring1;
            return EquipmentType.None;
        }

        private static string SlotDisplayName(EquipmentType type)
        {
            switch (type)
            {
                case EquipmentType.Weapon: return "оружия";
                case EquipmentType.Armor: return "брони";
                case EquipmentType.Helmet: return "головного убора";
                case EquipmentType.Shield: return "щита";
                case EquipmentType.Pants: return "штанов";
                case EquipmentType.Boots: return "обуви";
                case EquipmentType.Gloves: return "перчаток";
                default: return "этого слота";
            }
        }

        private EquipmentType GetDefaultTargetSlot(ItemDataSO item)
        {
            if (item is WeaponItemSO) return EquipmentType.Weapon;
            if (item is ArmorItemSO armor) return armor.EquipSlot != EquipmentType.None ? armor.EquipSlot : EquipmentType.Armor;
            if (item is HelmetItemSO) return EquipmentType.Helmet;
            if (item is ShieldItemSO) return EquipmentType.Shield;
            if (item is RingItemSO) return FreeRingSlot();
            return item != null ? item.EquipSlot : EquipmentType.None;
        }

        public bool IsSlotBlocked(EquipmentType type)
        {
            if (type != EquipmentType.Shield) return false;

            var weaponSlot = GetEquippedSlot(EquipmentType.Weapon);
            var weapon = weaponSlot != null ? weaponSlot.Item as WeaponItemSO : null;
            return weapon != null && weapon.BlocksShield;
        }

        public void NotifyEquipBlocked(string reason)
        {
            if (!string.IsNullOrEmpty(reason))
                OnEquipBlocked?.Invoke(reason);
        }

        public void EquipItem(InventorySlot targetSlot)
        {
            if (targetSlot == null || targetSlot.Item == null) return;
            if (!IsEquippable(targetSlot.Item)) return;

            TryEquipItem(targetSlot, GetDefaultTargetSlot(targetSlot.Item));
        }

        public bool TryEquipItem(InventorySlot targetSlot, EquipmentType targetType)
        {
            if (targetSlot == null || targetSlot.Item == null) return false;
            if (!IsEquippable(targetSlot.Item)) return false;

            if (targetType == EquipmentType.None)
                targetType = GetDefaultTargetSlot(targetSlot.Item);

            if (targetSlot.Item is RingItemSO &&
                targetType != EquipmentType.Ring1 &&
                targetType != EquipmentType.Ring2)
            {
                targetType = FreeRingSlot();
            }

            string reason;
            if (!CanEquipInSlot(targetSlot.Item, targetType, out reason))
            {
                OnEquipBlocked?.Invoke(reason);
                return false;
            }

            // Если этот предмет уже надет — снимаем, чтобы не задвоить модификаторы
            if (targetSlot.EquippedSlot != EquipmentType.None)
                UnequipItem(targetSlot.EquippedSlot);

            // Освобождаем целевой слот
            var current = _slots.Find(s => s.EquippedSlot == targetType && s != targetSlot);
            if (current != null)
                UnequipItem(targetType);

            targetSlot.EquippedSlot = targetType;
            ApplyItemModifiers(targetSlot.Item, targetSlot);

            if (targetSlot.Item is WeaponItemSO weapon && combat != null)
                combat.EquipWeapon(weapon);

            OnInventoryChanged?.Invoke();
            OnEquipmentChanged?.Invoke();
            return true;
        }

        private bool CanEquipInSlot(ItemDataSO item, EquipmentType targetType, out string reason)
        {
            reason = null;

            if (item is WeaponItemSO weapon)
            {
                if (targetType != EquipmentType.Weapon)
                {
                    reason = "Оружие надевается только в слот оружия";
                    return false;
                }

                if (weapon.BlocksShield && GetEquippedSlot(EquipmentType.Shield) != null)
                {
                    reason = "Снимите щит, чтобы взять двуручное или стрелковое оружие";
                    return false;
                }

                return true;
            }

            if (item is ArmorItemSO)
            {
                var required = RequiredSlotFor(item);
                if (targetType != required)
                {
                    reason = $"Этот предмет надевается только в слот {SlotDisplayName(required)}";
                    return false;
                }
                return true;
            }

            if (item is HelmetItemSO)
            {
                if (targetType != EquipmentType.Helmet)
                {
                    reason = "Шлем надевается только в слот шлема";
                    return false;
                }
                return true;
            }

            if (item is ShieldItemSO)
            {
                if (targetType != EquipmentType.Shield)
                {
                    reason = "Щит надевается только в слот щита";
                    return false;
                }

                var weaponSlot = GetEquippedSlot(EquipmentType.Weapon);
                var equippedWeapon = weaponSlot != null ? weaponSlot.Item as WeaponItemSO : null;
                if (equippedWeapon != null && equippedWeapon.BlocksShield)
                {
                    reason = "Нельзя взять щит с двуручным или стрелковым оружием";
                    return false;
                }

                return true;
            }

            if (item is RingItemSO)
            {
                if (targetType != EquipmentType.Ring1 && targetType != EquipmentType.Ring2)
                {
                    reason = "Кольцо надевается только в слот кольца";
                    return false;
                }
                return true;
            }

            reason = "Этот предмет нельзя надеть";
            return false;
        }

        private List<StatModifier> GetItemModifiers(ItemDataSO item)
        {
            if (item is ArmorItemSO armor) return armor.Modifiers;
            if (item is HelmetItemSO helmet) return helmet.Modifiers;
            if (item is ShieldItemSO shield) return shield.Modifiers;
            if (item is RingItemSO ring) return ring.Modifiers;
            return null;
        }

        private string UniqueModifierSource(StatModifier modifier, InventorySlot owner)
        {
            string baseId = string.IsNullOrEmpty(modifier.SourceId) ? "item" : modifier.SourceId;
            return baseId + "#" + (owner != null ? owner.GetHashCode() : 0);
        }

        private void ApplyItemModifiers(ItemDataSO item, InventorySlot owner)
        {
            if (stats == null) return;
            var modifiers = GetItemModifiers(item);
            if (modifiers == null) return;

            foreach (var mod in modifiers)
            {
                var copy = mod;
                copy.SourceId = UniqueModifierSource(mod, owner);
                stats.AddModifier(copy);
            }
        }

        private void RemoveItemModifiers(ItemDataSO item, InventorySlot owner)
        {
            if (stats == null) return;
            var modifiers = GetItemModifiers(item);
            if (modifiers == null) return;

            foreach (var mod in modifiers)
                stats.RemoveModifiersBySource(UniqueModifierSource(mod, owner));
        }

        public void UnequipItem(EquipmentType type)
        {
            var equipped = _slots.Find(s => s.EquippedSlot == type);
            if (equipped == null) return;

            equipped.EquippedSlot = EquipmentType.None;
            RemoveItemModifiers(equipped.Item, equipped);

            if (equipped.Item is WeaponItemSO && combat != null)
                combat.EquipWeapon(null);

            OnInventoryChanged?.Invoke();
            OnEquipmentChanged?.Invoke();
        }

        public InventorySlot GetEquippedSlot(EquipmentType type)
        {
            return _slots.Find(s => s.EquippedSlot == type);
        }

        // ==== ХОТБАР ====
        public void SetQuickSlot(int index, InventorySlot targetSlot)
        {
            if (targetSlot == null || targetSlot.Item == null) return;
            ClearQuickSlot(index);
            if (targetSlot.HotbarIndex != -1) ClearQuickSlot(targetSlot.HotbarIndex);
            targetSlot.HotbarIndex = index;
            OnInventoryChanged?.Invoke();
        }

        public void ClearQuickSlot(int index)
        {
            var slot = _slots.Find(s => s.HotbarIndex == index);
            if (slot != null)
            {
                slot.HotbarIndex = -1;
                OnInventoryChanged?.Invoke();
            }
        }

        public InventorySlot GetQuickSlot(int index)
        {
            return _slots.Find(s => s.HotbarIndex == index);
        }

        public void UseQuickSlot(int index)
        {
            var slot = GetQuickSlot(index);
            if (slot == null) return;
            UseItem(slot);
            OnQuickSlotUsed?.Invoke(index);
        }

        // ==== ИСПОЛЬЗОВАНИЕ ====
        public void UseItem(InventorySlot slot)
        {
            if (slot == null || slot.Item == null) return;

            if (slot.Item is ConsumableItemSO consumable)
            {
                consumable.Use(gameObject);
                RemoveItem(slot, 1);
            }
            else if (IsEquippable(slot.Item))
            {
                if (slot.EquippedSlot != EquipmentType.None) UnequipItem(slot.EquippedSlot);
                else EquipItem(slot);
            }
        }

        // ==== ВЫБРАСЫВАНИЕ ====
        public void DropItem(InventorySlot slot, int amount = 1)
        {
            if (slot == null || slot.Item == null) return;

            if (slot.EquippedSlot != EquipmentType.None)
            {
                Debug.LogWarning("[Inventory] Нельзя выбросить надетый предмет!");
                return;
            }

            amount = Mathf.Clamp(amount, 1, slot.Amount);
            GameObject prefabToSpawn = slot.Item.WorldPrefab != null ? slot.Item.WorldPrefab : genericLootBagPrefab;

            if (prefabToSpawn != null && playerTransform != null)
            {
                Vector3 dropPosition = playerTransform.position + playerTransform.forward * dropDistance + Vector3.up * 0.5f;
                GameObject spawnedObj = Instantiate(prefabToSpawn, dropPosition, Quaternion.identity);

                var worldItem = spawnedObj.GetComponent<WorldItem>() ?? spawnedObj.AddComponent<WorldItem>();
                worldItem.Setup(slot.Item, amount);
            }

            RemoveItem(slot, amount);
        }

        // ==========================================
        // СОХРАНЕНИЕ И ЗАГРУЗКА (ISaveable)
        // ==========================================
        public string SaveKey => "PlayerInventory";

        [Serializable]
        private class SaveData
        {
            public List<string> ItemIds = new();
            public List<int> Amounts = new();
            public List<int> EquippedSlots = new();
            public List<int> HotbarIndexes = new();
        }

        public string CaptureState()
        {
            var data = new SaveData();
            foreach (var slot in _slots)
            {
                if (slot.Item != null)
                {
                    if (string.IsNullOrEmpty(slot.Item.ItemId))
                    {
                        Debug.LogError($"[Inventory] У предмета {slot.Item.name} ПУСТОЙ ItemId! Он не сохранится.");
                        continue;
                    }
                    data.ItemIds.Add(slot.Item.ItemId);
                    data.Amounts.Add(slot.Amount);
                    data.EquippedSlots.Add((int)slot.EquippedSlot);
                    data.HotbarIndexes.Add(slot.HotbarIndex);
                }
            }
            return JsonUtility.ToJson(data);
        }

        public void RestoreState(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || data.ItemIds == null) return;

            // 1. Снимаем старые модификаторы и бонус урона текущего оружия
            foreach (var slot in _slots)
            {
                if (slot.EquippedSlot != EquipmentType.None)
                    RemoveItemModifiers(slot.Item, slot);
            }
            if (combat != null) combat.EquipWeapon(null);

            _slots.Clear();

            // 2. Загружаем все предметы из Resources
            var allItems = Resources.LoadAll<ItemDataSO>("Items");

            // 3. Восстанавливаем слоты
            for (int i = 0; i < data.ItemIds.Count; i++)
            {
                string savedId = data.ItemIds[i];
                var item = allItems.FirstOrDefault(it => it.ItemId == savedId);

                if (item == null)
                {
                    Debug.LogError($"[Inventory] ОШИБКА: Не найден предмет с ID '{savedId}' в папке Resources/Items!");
                    continue;
                }

                var newSlot = new InventorySlot
                {
                    Item = item,
                    Amount = data.Amounts[i],
                    EquippedSlot = (EquipmentType)data.EquippedSlots[i],
                    HotbarIndex = data.HotbarIndexes[i]
                };
                _slots.Add(newSlot);

                // Возвращаем модификаторы
                if (newSlot.EquippedSlot != EquipmentType.None)
                {
                    ApplyItemModifiers(item, newSlot);
                    if (item is WeaponItemSO weapon && combat != null)
                        combat.EquipWeapon(weapon);
                }
            }

            OnInventoryChanged?.Invoke();
            OnEquipmentChanged?.Invoke();
            Debug.Log($"[Inventory] Успешно загружено предметов: {_slots.Count}");
        }
    }
}