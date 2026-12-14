using System.Collections.Generic;
using Game.RPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class QuestManagerRewardTests
    {
        private GameObject _playerGo;
        private GameObject _questGo;
        private QuestDataSO _quest;
        private QuestCatalogSO _catalog;
        private MiscItemSO _rewardItem;
        private XpCurveSO _xpCurve;

        [SetUp]
        public void SetUp()
        {
            _rewardItem = ScriptableObject.CreateInstance<MiscItemSO>();
            _rewardItem.name = "Gold";
            _rewardItem.ItemId = "gold";
            _rewardItem.ItemName = "Золото";
            _rewardItem.MaxStack = 99;

            _quest = ScriptableObject.CreateInstance<QuestDataSO>();
            _quest.name = "Quest_Reward_Test";
            _quest.QuestId = "reward_test";
            _quest.Title = "Награда за волка";
            _quest.RewardXp = 50;
            _quest.RewardItem = _rewardItem;
            _quest.RewardItemAmount = 3;
            _quest.Objectives = new List<QuestObjective>
            {
                new QuestObjective { Type = ObjectiveType.KillEnemy, TargetId = "wolf", RequiredAmount = 1 }
            };

            _catalog = ScriptableObject.CreateInstance<QuestCatalogSO>();
            TestReflection.SetSerializedList(_catalog, "quests", _quest);
            _catalog.RebuildCache();

            _xpCurve = ScriptableObject.CreateInstance<XpCurveSO>();
            _xpCurve.Curve = AnimationCurve.Constant(1f, 100f, 100f);
            _xpCurve.Multiplier = 1f;
            _xpCurve.MaxLevel = 120;

            _playerGo = new GameObject("QuestRewardPlayer");
            var stats = _playerGo.AddComponent<PlayerStats>();
            TestReflection.InvokePrivate(stats, "Awake");
            var leveling = _playerGo.AddComponent<PlayerLeveling>();
            TestReflection.InvokePrivate(leveling, "Awake");
            TestReflection.SetSerializedObject(leveling, "xpCurve", _xpCurve);
            var inventory = _playerGo.AddComponent<PlayerInventory>();

            _questGo = new GameObject("QuestRewardManager");
            var manager = _questGo.AddComponent<QuestManager>();
            TestReflection.SetSerializedObject(manager, "_questCatalog", _catalog);
            TestReflection.SetSerializedObject(manager, "_playerLeveling", leveling);
            TestReflection.SetSerializedObject(manager, "_playerInventory", inventory);
            TestReflection.InvokePrivate(manager, "Awake");
        }

        [TearDown]
        public void TearDown()
        {
            if (_questGo != null) Object.DestroyImmediate(_questGo);
            if (_playerGo != null) Object.DestroyImmediate(_playerGo);
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            if (_quest != null) Object.DestroyImmediate(_quest);
            if (_rewardItem != null) Object.DestroyImmediate(_rewardItem);
            if (_xpCurve != null) Object.DestroyImmediate(_xpCurve);
        }

        [Test]
        public void TurnInQuest_ReadyQuest_GrantsXpAndItemRewards()
        {
            var manager = _questGo.GetComponent<QuestManager>();
            var leveling = _playerGo.GetComponent<PlayerLeveling>();
            var inventory = _playerGo.GetComponent<PlayerInventory>();
            manager.StartQuest(_quest);
            manager.ReportKill("wolf");

            manager.TurnInQuest(_quest);

            Assert.AreEqual(50, leveling.CurrentXp, "Награда XP должна начислиться при сдаче квеста.");
            Assert.AreEqual(1, inventory.Slots.Count, "Награда-предмет должна попасть в инвентарь.");
            Assert.AreEqual(3, inventory.Slots[0].Amount, "Количество предметов-награды должно совпасть.");
            Assert.IsTrue(manager.IsQuestCompleted(_quest), "Квест должен стать завершённым.");
            Assert.IsFalse(manager.IsQuestActive(_quest), "Завершённый квест не должен оставаться активным.");
        }

        [Test]
        public void StartQuest_AfterCompletion_LogsWarningAndDoesNotRestart()
        {
            var manager = _questGo.GetComponent<QuestManager>();
            manager.StartQuest(_quest);
            manager.ReportKill("wolf");
            manager.TurnInQuest(_quest);
            LogAssert.Expect(LogType.Warning, "[Quest] Квест 'Награда за волка' уже завершён.");

            manager.StartQuest(_quest);

            Assert.IsFalse(manager.IsQuestActive(_quest), "Завершённый квест нельзя взять повторно.");
            Assert.IsTrue(manager.IsQuestCompleted(_quest), "Квест должен остаться завершённым.");
        }

        [Test]
        public void TurnInQuest_NotReadyQuest_LogsWarningAndGrantsNothing()
        {
            var manager = _questGo.GetComponent<QuestManager>();
            var leveling = _playerGo.GetComponent<PlayerLeveling>();
            var inventory = _playerGo.GetComponent<PlayerInventory>();
            manager.StartQuest(_quest);
            LogAssert.Expect(LogType.Warning, "[Quest] Нельзя сдать квест 'Награда за волка', цели еще не выполнены.");

            manager.TurnInQuest(_quest);

            Assert.AreEqual(0, leveling.CurrentXp, "Без выполнения целей XP не начисляется.");
            Assert.AreEqual(0, inventory.Slots.Count, "Без выполнения целей предмет не выдаётся.");
            Assert.IsTrue(manager.IsQuestActive(_quest), "Квест должен остаться активным.");
        }
    }
}
