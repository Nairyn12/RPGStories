using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    /// <summary>Кэш ссылок на ассеты по строковым ID для диалоговых команд и условий.</summary>
    public static class DialogueAssetLookup
    {
        private static Dictionary<string, ItemDataSO> _itemsById;
        private static Dictionary<string, FactionDataSO> _factionsById;

        public static ItemDataSO GetItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            EnsureItems();
            return _itemsById.TryGetValue(itemId.Trim(), out var item) ? item : null;
        }

        public static FactionDataSO GetFaction(string factionId)
        {
            if (string.IsNullOrWhiteSpace(factionId)) return null;
            EnsureFactions();
            return _factionsById.TryGetValue(factionId.Trim(), out var faction) ? faction : null;
        }

        private static void EnsureItems()
        {
            if (_itemsById != null) return;
            _itemsById = new Dictionary<string, ItemDataSO>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in Resources.LoadAll<ItemDataSO>("Items"))
            {
                if (item == null || string.IsNullOrWhiteSpace(item.ItemId)) continue;
                _itemsById[item.ItemId] = item;
            }
        }

        private static void EnsureFactions()
        {
            if (_factionsById != null) return;
            _factionsById = new Dictionary<string, FactionDataSO>(StringComparer.OrdinalIgnoreCase);
            foreach (var faction in Resources.LoadAll<FactionDataSO>("Factions"))
            {
                if (faction == null || string.IsNullOrWhiteSpace(faction.FactionId)) continue;
                _factionsById[faction.FactionId] = faction;
            }
        }
    }
}
