using System;
using UnityEngine;

namespace Game.RPG
{
    internal static class QuestHookUtility
    {
        public static bool IsItemEquipped(GameObject interactor, string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return true;

            PlayerInventory inventory = null;
            if (interactor != null)
                inventory = interactor.GetComponent<PlayerInventory>();
            if (inventory == null)
                inventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            if (inventory == null) return false;

            foreach (var slot in inventory.Slots)
            {
                if (slot == null || slot.Item == null) continue;
                if (slot.EquippedSlot == EquipmentType.None) continue;
                if (string.Equals(slot.Item.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
