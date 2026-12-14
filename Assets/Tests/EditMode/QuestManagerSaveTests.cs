using System.Collections.Generic;
using Game.RPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class QuestManagerSaveTests
    {
        private QuestDataSO _quest;
        private QuestCatalogSO _catalog;
        private GameObject _questGo;

        [SetUp]
        public void SetUp()
        {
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
            _questGo = CreateQuestManager();
        }

        [TearDown]
        public void TearDown()
        {
            if (_questGo != null) Object.DestroyImmediate(_questGo);
            if (_catalog != null) Object.DestroyImmediate(_catalog);
            if (_quest != null) Object.DestroyImmediate(_quest);
        }

        private GameObject CreateQuestManager()
        {
            var go = new GameObject("QuestManagerSaveTest");
            var manager = go.AddComponent<QuestManager>();
            TestReflection.SetSerializedObject(manager, "_questCatalog", _catalog);
            TestReflection.InvokePrivate(manager, "Awake");
            return go;
        }

        [Test]
        public void CaptureState_ActiveReadyQuest_RestoresProgressAndReadyState()
        {
            var manager = _questGo.GetComponent<QuestManager>();
            manager.StartQuest(_quest);
            manager.ReportKill("wolf");
            string saved = manager.CaptureState();

            Object.DestroyImmediate(_questGo);
            _questGo = CreateQuestManager();
            var restored = _questGo.GetComponent<QuestManager>();
            restored.RestoreState(saved);

            Assert.IsTrue(restored.IsQuestActive(_quest), "Активный квест должен восстановиться.");
            Assert.IsTrue(restored.IsQuestReadyToTurnIn(_quest), "Готовность к сдаче должна восстановиться.");
            Assert.AreEqual(1, restored.ActiveQuests[0].Progress[0], "Прогресс цели должен восстановиться.");
        }

        [Test]
        public void CaptureState_CompletedQuest_RestoresCompletedAndNotActive()
        {
            var manager = _questGo.GetComponent<QuestManager>();
            manager.StartQuest(_quest);
            manager.ReportKill("wolf");
            manager.TurnInQuest(_quest);
            string saved = manager.CaptureState();

            Object.DestroyImmediate(_questGo);
            _questGo = CreateQuestManager();
            var restored = _questGo.GetComponent<QuestManager>();
            restored.RestoreState(saved);

            Assert.IsTrue(restored.IsQuestCompleted(_quest), "Сданный квест должен восстановиться как завершённый.");
            Assert.IsFalse(restored.IsQuestActive(_quest), "Завершённый квест не должен восстанавливаться активным.");
        }

        [Test]
        public void RestoreState_UnknownQuestId_LogsWarningAndSkipsEntry()
        {
            LogAssert.Expect(LogType.Warning, "[Quest] В каталоге не найден квест с QuestId 'missing_quest'.");
            const string json =
                "{\"Version\":1,\"ActiveQuests\":[{\"QuestId\":\"missing_quest\",\"Progress\":[0],\"IsReadyToTurnIn\":false}],\"CompletedQuestIds\":[]}";

            var manager = _questGo.GetComponent<QuestManager>();
            manager.RestoreState(json);

            Assert.IsFalse(manager.IsQuestActive(_quest), "Неизвестный квест не должен ломать состояние менеджера.");
            Assert.AreEqual(0, manager.ActiveQuests.Count, "В активных не должно остаться записей.");
        }
    }
}
