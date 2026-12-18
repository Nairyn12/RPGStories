using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>
    /// Универсальный контейнер: сундук, карман NPC, труп, торговый прилавок.
    /// Данные — в slots с флагами. Правила доступа — в отдельных компонентах (Chest, PickpocketInfo, MerchantInfo).
    /// </summary>
    public class ContainerBase : MonoBehaviour, IContainer, ISaveable
    {
        [Header("Content")]
        [SerializeField] protected List<ContainerSlot> _slots = new();

        [Header("Identity")]
        [Tooltip("Уникальный ID для сохранения. Если пусто — генерируется из имени и позиции")]
        [SerializeField] private string _containerId;

        [Header("State")]
        [SerializeField] protected bool _isOwnerDead = false;

        public IReadOnlyList<ContainerSlot> Slots => _slots;
        public bool IsOwnerDead => _isOwnerDead;
        public string ContainerId => string.IsNullOrEmpty(_containerId)
            ? $"{gameObject.name}_{Mathf.RoundToInt(transform.position.x)}_{Mathf.RoundToInt(transform.position.z)}"
            : _containerId;

        public event Action OnChanged;

        // ==== ДОБАВЛЕНИЕ / УДАЛЕНИЕ ====
        // 🛠 Добавили параметр preventStacking
        public virtual ContainerSlot AddItem(ItemDataSO item, int amount = 1, bool preventStacking = false)
        {
            if (item == null || amount <= 0) return null;

            // Стаки (если не запрещено)
            if (!preventStacking && item.MaxStack > 1)
            {
                foreach (var slot in _slots)
                {
                    if (slot.Item == item && slot.Amount < item.MaxStack)
                    {
                        slot.Amount += amount;
                        OnChanged?.Invoke();
                        return slot;
                    }
                }
            }

            // Новый слот
            var newSlot = new ContainerSlot(item, amount);
            ApplyDefaultFlags(newSlot);
            _slots.Add(newSlot);
            OnChanged?.Invoke();
            return newSlot;
        }

        // 🛠 Схлопывание одинаковых предметов в стопки (для перезахода)
        public void ConsolidateStacks()
        {
            var consolidated = new List<ContainerSlot>();

            foreach (var slot in _slots)
            {
                if (slot.IsEmpty) continue;

                // Ищем уже добавленный слот с таким же предметом и тем же происхождением,
                // чтобы не смешивать обычный лут, товар торговца, проданные и подложенные вещи.
                var existing = consolidated.FirstOrDefault(s => CanMergeStacks(s, slot) && s.Amount < s.Item.MaxStack);

                if (existing != null && slot.Item.MaxStack > 1)
                {
                    int spaceLeft = existing.Item.MaxStack - existing.Amount;
                    int amountToMove = Mathf.Min(spaceLeft, slot.Amount);

                    existing.Amount += amountToMove;
                    slot.Amount -= amountToMove;

                    if (slot.Amount > 0) // Если не влезло всё, оставляем остаток как новый слот
                    {
                        consolidated.Add(slot);
                    }
                }
                else
                {
                    consolidated.Add(slot);
                }
            }

            _slots.Clear();
            _slots.AddRange(consolidated);
            OnChanged?.Invoke();
        }

        private static bool CanMergeStacks(ContainerSlot a, ContainerSlot b)
        {
            return a.Item == b.Item
                && a.CanSteal == b.CanSteal
                && a.CanTrade == b.CanTrade
                && a.CanLoot == b.CanLoot
                && a.CanPlant == b.CanPlant
                && a.IsEquipped == b.IsEquipped
                && a.WasPlanted == b.WasPlanted
                && a.WasSoldByPlayer == b.WasSoldByPlayer;
        }

        public virtual bool RemoveItem(ContainerSlot slot, int amount = 1)
        {
            if (slot == null || !_slots.Contains(slot)) return false;

            slot.Amount -= amount;
            if (slot.Amount <= 0) _slots.Remove(slot);
            OnChanged?.Invoke();
            return true;
        }

        // ==== СОСТОЯНИЕ ВЛАДЕЛЬЦА ====
        public void SetOwnerDead(bool dead)
        {
            if (_isOwnerDead == dead) return;
            _isOwnerDead = dead;
            OnChanged?.Invoke();
        }

        // ==== ФИЛЬТРАЦИЯ (для UI) ====
        public List<ContainerSlot> GetSlotsFor(Func<ContainerSlot, bool> filter)
        {
            return _slots.Where(filter).ToList();
        }

        public List<ContainerSlot> GetStealableSlots() => GetSlotsFor(s => s.CanSteal && !s.IsEmpty);
        public List<ContainerSlot> GetTradeableSlots() => GetSlotsFor(s => s.CanTrade && !s.IsEmpty);
        public List<ContainerSlot> GetLootableSlots() => GetSlotsFor(s => s.CanLoot && !s.IsEmpty);

        // ==== ФЛАГИ ПО УМОЛЧАНИЮ (переопределяется в наследниках) ====
        protected virtual void ApplyDefaultFlags(ContainerSlot slot)
        {
            slot.CanSteal = true;
            slot.CanTrade = false;
            slot.CanLoot = true;
        }

        // ==== СОХРАНЕНИЕ ====

        private static readonly HashSet<string> _existingIds = new();

        protected virtual void OnEnable()
        {
            if (!_existingIds.Add(ContainerId))
            {
                Debug.LogError($"[ContainerBase] Дублирующийся ContainerId: '{ContainerId}' на {gameObject.name}. " +
                    "Сейв может конфликтовать. Уникализируй имя или позицию объекта.");
            }
        }

        protected virtual void OnDisable()
        {
            _existingIds.Remove(ContainerId);
        }
        public string SaveKey => $"Container_{ContainerId}";

        [Serializable]
        protected class SaveData
        {
            public List<string> ItemIds = new();
            public List<int> Amounts = new();
            public List<bool> CanSteal = new();
            public List<bool> CanTrade = new();
            public List<bool> CanLoot = new();
            public List<bool> CanPlant = new();
            public List<bool> IsEquipped = new();
            public List<bool> WasPlanted = new();
            public List<bool> WasSoldByPlayer = new();
            public bool IsOwnerDead;
        }

        public virtual string CaptureState()
        {
            var data = new SaveData { IsOwnerDead = _isOwnerDead };
            foreach (var slot in _slots)
            {
                if (slot.IsEmpty) continue;
                data.ItemIds.Add(slot.Item.ItemId);
                data.Amounts.Add(slot.Amount);
                data.CanSteal.Add(slot.CanSteal);
                data.CanTrade.Add(slot.CanTrade);
                data.CanLoot.Add(slot.CanLoot);
                data.CanPlant.Add(slot.CanPlant);
                data.IsEquipped.Add(slot.IsEquipped);
                data.WasPlanted.Add(slot.WasPlanted);
                data.WasSoldByPlayer.Add(slot.WasSoldByPlayer);
            }
            return JsonUtility.ToJson(data);
        }

        public virtual void RestoreState(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null) return;

            _slots.Clear();
            _isOwnerDead = data.IsOwnerDead;

            var allItems = Resources.LoadAll<ItemDataSO>("Items");
            for (int i = 0; i < data.ItemIds.Count; i++)
            {
                var item = allItems.FirstOrDefault(it => it.ItemId == data.ItemIds[i]);
                if (item == null) continue;

                _slots.Add(new ContainerSlot
                {
                    Item = item,
                    Amount = data.Amounts[i],
                    CanSteal = data.CanSteal[i],
                    CanTrade = data.CanTrade[i],
                    CanLoot = data.CanLoot[i],
                    CanPlant = data.CanPlant[i],
                    IsEquipped = data.IsEquipped[i],
                    WasPlanted = data.WasPlanted != null && i < data.WasPlanted.Count && data.WasPlanted[i],
                    WasSoldByPlayer = data.WasSoldByPlayer != null && i < data.WasSoldByPlayer.Count && data.WasSoldByPlayer[i]
                });
            }
            OnChanged?.Invoke();
        }

        // ==== УТИЛИТЫ ДЛЯ ИНСПЕКТОРА ====
        [ContextMenu("Заполнить тестовыми предметами (сундук)")]
        private void FillWithTestLoot()
        {
            _slots.Clear();
            var allItems = Resources.LoadAll<ItemDataSO>("Items");
            if (allItems.Length == 0)
            {
                Debug.LogWarning("[ContainerBase] Нет предметов в Resources/Items");
                return;
            }

            for (int i = 0; i < Mathf.Min(3, allItems.Length); i++)
            {
                var slot = new ContainerSlot(allItems[i], 1);
                ApplyDefaultFlags(slot);
                _slots.Add(slot);
            }
            Debug.Log($"[ContainerBase] Заполнено {_slots.Count} предметами");
        }
    }
}