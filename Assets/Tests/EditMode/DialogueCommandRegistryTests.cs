using System.Collections.Generic;
using Game.RPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class DialogueCommandRegistryTests
    {
        private GameObject _systemsGo;
        private DialogueStateManager _state;
        private PlayerInventory _inventory;
        private ReputationManager _reputation;
        private MiscItemSO _gold;
        private FactionDataSO _village;
        private DialogueCommandRegistry _registry;
        private DialogueCommandContext _context;

        [SetUp]
        public void SetUp()
        {
            _systemsGo = new GameObject("DialogueCommandsTest");
            _state = _systemsGo.AddComponent<DialogueStateManager>();
            _inventory = _systemsGo.AddComponent<PlayerInventory>();
            _reputation = _systemsGo.AddComponent<ReputationManager>();

            _gold = ScriptableObject.CreateInstance<MiscItemSO>();
            _gold.name = "Gold";
            _gold.ItemId = "gold";
            _gold.ItemName = "Золото";
            _gold.MaxStack = 99;

            _village = ScriptableObject.CreateInstance<FactionDataSO>();
            _village.name = "Village";
            _village.FactionId = "village";
            _village.FactionName = "Деревня";

            _registry = new DialogueCommandRegistry(
                id => id == "gold" ? _gold : null,
                id => id == "village" ? _village : null);

            _context = new DialogueCommandContext
            {
                Inventory = _inventory,
                Reputation = _reputation,
                StateManager = _state
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (_systemsGo != null) Object.DestroyImmediate(_systemsGo);
            if (_gold != null) Object.DestroyImmediate(_gold);
            if (_village != null) Object.DestroyImmediate(_village);
        }

        [Test]
        public void Execute_SetFlag_SetsDialogueFlag()
        {
            bool executed = _registry.Execute("set_flag:trader_greeted", _context);

            Assert.IsTrue(executed, "Команда set_flag должна выполняться.");
            Assert.IsTrue(_state.GetFlag("trader_greeted"), "Флаг должен установиться в DialogueStateManager.");
        }

        [Test]
        public void Execute_ClearFlag_ClearsDialogueFlag()
        {
            _state.SetFlag("trader_greeted", true);

            bool executed = _registry.Execute("clear_flag:trader_greeted", _context);

            Assert.IsTrue(executed, "Команда clear_flag должна выполняться.");
            Assert.IsFalse(_state.GetFlag("trader_greeted"), "Флаг должен сняться.");
        }

        [Test]
        public void Execute_GiveItem_AddsItemToInventory()
        {
            bool executed = _registry.Execute("give_item:gold:5", _context);

            Assert.IsTrue(executed, "Команда give_item должна выполняться.");
            Assert.AreEqual(1, _inventory.Slots.Count, "В инвентаре должна появиться одна ячейка.");
            Assert.AreEqual(5, _inventory.Slots[0].Amount, "В ячейку должно добавиться 5 предметов.");
        }

        [Test]
        public void Execute_TakeItem_RemovesRequestedAmount()
        {
            _registry.Execute("give_item:gold:5", _context);

            bool executed = _registry.Execute("take_item:gold:2", _context);

            Assert.IsTrue(executed, "Команда take_item должна выполняться.");
            Assert.AreEqual(1, _inventory.Slots.Count, "Ячейка должна остаться, пока в ней есть предметы.");
            Assert.AreEqual(3, _inventory.Slots[0].Amount, "Из инвентаря должно списаться 2 предмета.");
        }

        [Test]
        public void Execute_ModifyReputation_ChangesFactionValue()
        {
            bool executed = _registry.Execute("modify_reputation:village:10", _context);

            Assert.IsTrue(executed, "Команда modify_reputation должна выполняться.");
            Assert.AreEqual(10, _reputation.GetReputation(_village), "Репутация должна вырасти на 10.");
        }

        [Test]
        public void Execute_StartTrade_InvokesTradeCallback()
        {
            int calls = 0;
            _context.StartTrade = () => calls++;

            bool executed = _registry.Execute("start_trade", _context);

            Assert.IsTrue(executed, "Команда start_trade должна выполняться.");
            Assert.AreEqual(1, calls, "Callback торговли должен вызваться один раз.");
        }

        [Test]
        public void Execute_EndDialogue_InvokesEndCallback()
        {
            int calls = 0;
            _context.EndDialogue = () => calls++;

            bool executed = _registry.Execute("end_dialogue", _context);

            Assert.IsTrue(executed, "Команда end_dialogue должна выполняться.");
            Assert.AreEqual(1, calls, "Callback завершения диалога должен вызваться один раз.");
        }

        [Test]
        public void Execute_UnknownCommand_ReturnsFalseAndLogsWarning()
        {
            LogAssert.Expect(LogType.Warning, "[Ink] Неизвестная команда: 'dance'.");

            bool executed = _registry.Execute("dance", _context);

            Assert.IsFalse(executed, "Неизвестная команда не должна считаться выполненной.");
        }

        [Test]
        public void Execute_GiveItemWithoutAmount_ReturnsFalseAndLogsWarning()
        {
            LogAssert.Expect(LogType.Warning, "[Ink] Команде 'give_item' нужно аргументов: 2.");

            bool executed = _registry.Execute("give_item:gold", _context);

            Assert.IsFalse(executed, "Команда без обязательного аргумента не должна выполняться.");
        }

        [Test]
        public void Execute_GiveItemNonPositiveAmount_ReturnsFalseAndLogsWarning()
        {
            LogAssert.Expect(LogType.Warning, "[Ink] Команда 'give_item': '0' должно быть положительным числом.");

            bool executed = _registry.Execute("give_item:gold:0", _context);

            Assert.IsFalse(executed, "Количество предметов должно быть положительным.");
        }
    }

    public class DialogueCommandQuestTests
    {
        private GameObject _systemsGo;
        private GameObject _questGo;
        private QuestDataSO _quest;
        private QuestCatalogSO _catalog;
        private DialogueStateManager _state;
        private DialogueCommandRegistry _registry;
        private DialogueCommandContext _context;

        [SetUp]
        public void SetUp()
        {
            _systemsGo = new GameObject("DialogueQuestCommandsTest");
            _state = _systemsGo.AddComponent<DialogueStateManager>();

            _quest = ScriptableObject.CreateInstance<QuestDataSO>();
            _quest.name = "Quest_Test";
            _quest.QuestId = "test_quest";
            _quest.Title = "Тестовое задание";
            _quest.Objectives = new List<QuestObjective>
            {
                new QuestObjective { Type = ObjectiveType.KillEnemy, TargetId = "wolf", RequiredAmount = 1 }
            };

            _catalog = ScriptableObject.CreateInstance<QuestCatalogSO>();
            TestReflection.SetSerializedList(_catalog, "quests", _quest);
            _catalog.RebuildCache();

            _questGo = new GameObject("QuestManagerTest");
            var questManager = _questGo.AddComponent<QuestManager>();
            TestReflection.SetSerializedObject(questManager, "_questCatalog", _catalog);
            TestReflection.InvokePrivate(questManager, "Awake");

            _registry = new DialogueCommandRegistry(id => null, id => null);
            _context = new DialogueCommandContext
            {
                StateManager = _state
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (_questGo != null) Object.DestroyImmediate(_questGo);
            if (_systemsGo != null) Object.DestroyImmediate(_systemsGo);
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            if (_quest != null) Object.DestroyImmediate(_quest);
        }

        [Test]
        public void Execute_StartQuest_AddsActiveQuest()
        {
            bool executed = _registry.Execute("start_quest:test_quest", _context);

            Assert.IsTrue(executed, "Команда start_quest должна выполняться.");
            Assert.IsTrue(QuestManager.Instance.IsQuestActive(_quest), "Квест должен стать активным.");
        }

        [Test]
        public void Execute_TurnInQuest_CompletesReadyQuest()
        {
            _registry.Execute("start_quest:test_quest", _context);
            QuestManager.Instance.ReportKill("wolf");

            bool executed = _registry.Execute("turn_in_quest:test_quest", _context);

            Assert.IsTrue(executed, "Команда turn_in_quest должна выполняться.");
            Assert.IsTrue(QuestManager.Instance.IsQuestCompleted(_quest), "Готовый квест должен перейти в завершённые.");
            Assert.IsFalse(QuestManager.Instance.IsQuestActive(_quest), "Завершённый квест не должен оставаться активным.");
        }
    }

    internal static class TestReflection
    {
        public static void SetSerializedObject(Object target, string propertyName, Object value)
        {
            var serialized = new UnityEditor.SerializedObject(target);
            var property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, $"Не найдено сериализованное поле '{propertyName}' у {target.GetType().Name}.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetSerializedList<T>(Object target, string propertyName, params T[] items) where T : Object
        {
            var serialized = new UnityEditor.SerializedObject(target);
            var property = serialized.FindProperty(propertyName);
            Assert.IsNotNull(property, $"Не найдено сериализованное поле '{propertyName}' у {target.GetType().Name}.");
            property.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void InvokePrivate(object target, string methodName)
        {
            var method = target.GetType().GetMethod(
                methodName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"Не найден приватный метод '{methodName}' у {target.GetType().Name}.");
            method.Invoke(target, null);
        }
    }
}
