using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.RPG
{
    public class DialogueCommandContext
    {
        public GameObject Player;
        public PlayerStats Stats;
        public PlayerInventory Inventory;
        public ReputationManager Reputation;
        public DialogueStateManager StateManager;
        public Action EndDialogue;
        public Action StartTrade;
    }

    /// <summary>Реестр команд из тегов Ink (# command:arg1:arg2).</summary>
    public class DialogueCommandRegistry
    {
        private readonly Dictionary<string, Func<DialogueCommandContext, string[], bool>> _handlers =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly Func<string, ItemDataSO> _itemResolver;
        private readonly Func<string, FactionDataSO> _factionResolver;

        public DialogueCommandRegistry(
            Func<string, ItemDataSO> itemResolver = null,
            Func<string, FactionDataSO> factionResolver = null)
        {
            _itemResolver = itemResolver ?? DialogueAssetLookup.GetItem;
            _factionResolver = factionResolver ?? DialogueAssetLookup.GetFaction;
            RegisterBuiltIns();
        }

        public void Register(string commandName, Func<DialogueCommandContext, string[], bool> handler)
        {
            if (string.IsNullOrWhiteSpace(commandName) || handler == null) return;
            _handlers[commandName.Trim()] = handler;
        }

        public bool Execute(string rawTag, DialogueCommandContext context)
        {
            if (string.IsNullOrWhiteSpace(rawTag) || context == null) return false;

            string trimmed = rawTag.Trim();
            string[] parts = trimmed.Split(':');
            string commandName = parts[0].Trim();

            if (!_handlers.TryGetValue(commandName, out var handler))
            {
                Debug.LogWarning($"[Ink] Неизвестная команда: '{commandName}'.");
                return false;
            }

            var args = new string[parts.Length - 1];
            for (int i = 0; i < args.Length; i++)
                args[i] = parts[i + 1].Trim();

            try
            {
                return handler(context, args);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Ink] Ошибка команды '{trimmed}': {exception.Message}");
                return false;
            }
        }

        private void RegisterBuiltIns()
        {
            Register("start_quest", (context, args) =>
            {
                if (!RequireArgs("start_quest", args, 1)) return false;
                var quest = ResolveQuest("start_quest", args[0]);
                if (quest == null) return false;
                QuestManager.Instance.StartQuest(quest);
                return true;
            });

            Register("turn_in_quest", (context, args) =>
            {
                if (!RequireArgs("turn_in_quest", args, 1)) return false;
                var quest = ResolveQuest("turn_in_quest", args[0]);
                if (quest == null) return false;
                QuestManager.Instance.TurnInQuest(quest);
                return true;
            });

            Register("give_item", (context, args) =>
            {
                if (!RequireArgs("give_item", args, 2)) return false;
                if (!TryParsePositiveInt("give_item", args[1], out int amount)) return false;
                if (context.Inventory == null)
                {
                    Debug.LogWarning("[Ink] give_item: нет PlayerInventory.");
                    return false;
                }
                var item = _itemResolver(args[0]);
                if (item == null)
                {
                    Debug.LogWarning($"[Ink] give_item: предмет '{args[0]}' не найден.");
                    return false;
                }
                context.Inventory.AddItem(item, amount);
                return true;
            });

            Register("take_item", (context, args) =>
            {
                if (!RequireArgs("take_item", args, 2)) return false;
                if (!TryParsePositiveInt("take_item", args[1], out int amount)) return false;
                if (context.Inventory == null)
                {
                    Debug.LogWarning("[Ink] take_item: нет PlayerInventory.");
                    return false;
                }
                var item = _itemResolver(args[0]);
                if (item == null)
                {
                    Debug.LogWarning($"[Ink] take_item: предмет '{args[0]}' не найден.");
                    return false;
                }

                int remaining = amount;
                for (int i = context.Inventory.Slots.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    var slot = context.Inventory.Slots[i];
                    if (slot == null || slot.Item == null || slot.Item.ItemId != item.ItemId) continue;
                    int take = Mathf.Min(slot.Amount, remaining);
                    context.Inventory.RemoveItem(slot, take);
                    remaining -= take;
                }
                if (remaining > 0)
                {
                    Debug.LogWarning($"[Ink] take_item: не хватило '{args[0]}' ({remaining}).");
                    return false;
                }
                return true;
            });

            Register("modify_reputation", (context, args) =>
            {
                if (!RequireArgs("modify_reputation", args, 2)) return false;
                if (!int.TryParse(args[1], out int delta))
                {
                    Debug.LogWarning($"[Ink] modify_reputation: '{args[1]}' не число.");
                    return false;
                }
                if (context.Reputation == null)
                {
                    Debug.LogWarning("[Ink] modify_reputation: нет ReputationManager.");
                    return false;
                }
                var faction = _factionResolver(args[0]);
                if (faction == null)
                {
                    Debug.LogWarning($"[Ink] modify_reputation: фракция '{args[0]}' не найдена.");
                    return false;
                }
                context.Reputation.ModifyReputation(faction, delta);
                return true;
            });

            Register("set_flag", (context, args) =>
            {
                if (!RequireArgs("set_flag", args, 1)) return false;
                if (context.StateManager == null)
                {
                    Debug.LogWarning("[Ink] set_flag: нет DialogueStateManager.");
                    return false;
                }
                context.StateManager.SetFlag(args[0], true);
                return true;
            });

            Register("clear_flag", (context, args) =>
            {
                if (!RequireArgs("clear_flag", args, 1)) return false;
                if (context.StateManager == null)
                {
                    Debug.LogWarning("[Ink] clear_flag: нет DialogueStateManager.");
                    return false;
                }
                context.StateManager.ClearFlag(args[0]);
                return true;
            });

            Register("start_trade", (context, args) =>
            {
                context.StartTrade?.Invoke();
                return true;
            });

            Register("end_dialogue", (context, args) =>
            {
                context.EndDialogue?.Invoke();
                return true;
            });
        }

        private static bool RequireArgs(string command, string[] args, int count)
        {
            if (args != null && args.Length >= count)
            {
                bool anyEmpty = false;
                for (int i = 0; i < count; i++)
                    if (string.IsNullOrWhiteSpace(args[i])) anyEmpty = true;
                if (!anyEmpty) return true;
            }
            Debug.LogWarning($"[Ink] Команде '{command}' нужно аргументов: {count}.");
            return false;
        }

        private static bool TryParsePositiveInt(string command, string value, out int result)
        {
            if (int.TryParse(value, out result) && result > 0) return true;
            Debug.LogWarning($"[Ink] Команда '{command}': '{value}' должно быть положительным числом.");
            return false;
        }

        private static QuestDataSO ResolveQuest(string command, string questId)
        {
            if (QuestManager.Instance == null || QuestManager.Instance.QuestCatalog == null)
            {
                Debug.LogWarning($"[Ink] {command}: QuestManager/QuestCatalog недоступны.");
                return null;
            }
            var quest = QuestManager.Instance.QuestCatalog.GetById(questId);
            if (quest == null)
                Debug.LogWarning($"[Ink] {command}: квест '{questId}' не найден.");
            return quest;
        }
    }
}
