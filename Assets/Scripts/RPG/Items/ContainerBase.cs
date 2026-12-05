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
        public virtual void AddItem(ItemDataSO item, int amount = 1)
        {
            if (item == null || amount <= 0) return;

            // Стаки
            if (item.MaxStack > 1)
            {
                foreach (var slot in _slots)
                {
                    if (slot.Item == item && slot.Amount < item.MaxStack)
                    {
                        slot.Amount += amount;
                        OnChanged?.Invoke();
                        return;
                    }
                }
            }

            // Новый слот
            var newSlot = new ContainerSlot(item, amount);
            ApplyDefaultFlags(newSlot);
            _slots.Add(newSlot);
            OnChanged?.Invoke();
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
                    IsEquipped = data.IsEquipped[i]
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