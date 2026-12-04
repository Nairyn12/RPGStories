using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    public class PickpocketTarget : MonoBehaviour
    {
        [Header("Items in pockets")]
        public List<PlayerInventory.InventorySlot> PocketItems = new();

        [Header("Items equipped (harder to steal)")]
        public List<PlayerInventory.InventorySlot> EquippedItems = new();

        [Header("State")]
        [Tooltip("≈сли NPC спит - все пазы и стоимость внимани€ снижаютс€")]
        public bool IsSleeping = false;

        [HideInInspector] public float LastPickpocketEndTime = -999f;

        public bool HasRecentAttempt(float cooldown) => (Time.time - LastPickpocketEndTime) < cooldown;

        public event Action OnItemsChanged;

        public IReadOnlyList<PlayerInventory.InventorySlot> AllSlots
        {
            get
            {
                var list = new List<PlayerInventory.InventorySlot>();
                list.AddRange(PocketItems);
                list.AddRange(EquippedItems);
                return list;
            }
        }

        public bool RemoveItem(PlayerInventory.InventorySlot slot, int amount = 1)
        {
            if (slot == null) return false;

            slot.Amount -= amount;
            if (slot.Amount <= 0)
            {
                PocketItems.Remove(slot);
                EquippedItems.Remove(slot);
            }
            OnItemsChanged?.Invoke();
            return true;
        }

        public bool IsEquipped(PlayerInventory.InventorySlot slot)
        {
            return EquippedItems.Contains(slot);
        }
    }
}