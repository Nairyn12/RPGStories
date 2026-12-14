using System.Collections.Generic;
using Game.RPG;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.RPG.Tests
{
    public class QuestCoreTests
    {
        private GameObject _systemsGo;
        private GameObject _playerGo;
        private GameObject _managerGo;
        private DialogueStateManager _dialogueState;
        private ReputationManager _reputation;
        private PlayerStats _stats;
        private PlayerLeveling _leveling;
        private PlayerInventory _inventory;
        private QuestManager _manager;

        private MiscItemSO _gold;
        private MiscItemSO _shield;
        private FactionDataSO _village;
        private XpCurveSO _xpCurve;
        private readonly List<Object> _assets = new();

        [SetUp]
        public void SetUp()
        {
            _gold = CreateAsset<MiscItemSO>("Gold");
            _gold.ItemId = "gold";
            _gold.ItemName = "Золото";
            _gold.MaxStack = 99;

            _shield = CreateAsset<MiscItemSO>("Shield");
            _shield.ItemId = "wooden_shield";
            _shield.ItemName = "Щит";
            _shield.MaxStack = 1;

            _village = CreateAsset<FactionDataSO>("Village");
            _village.FactionId = "village";
            _village.FactionName = "Деревня";

            _xpCurve = CreateAsset<XpCurveSO>("XpCurve");
            _xpCurve.Curve = AnimationCurve.Constant(1f, 100f, 100f);
            _xpCurve.Multiplier = 1f;
            _xpCurve.MaxLevel = 120;

            _systemsGo = new GameObject("QuestCoreSystems");
            _dialogueState = _systemsGo.AddComponent<DialogueStateManager>();
            _reputation = _systemsGo.AddComponent<ReputationManager>();

            _playerGo = new GameObject("QuestCorePlayer");
            _stats = _playerGo.AddComponent<PlayerStats>();
            _leveling = _playerGo.AddComponent<PlayerLeveling>();
            TestReflection.InvokePrivate(_leveling, "Awake");
            TestReflection.SetSerializedObject(_leveling, "xpCurve", _xpCurve);
            _inventory = _playerGo.AddComponent<PlayerInventory>();

            _managerGo = new GameObject("QuestCoreManager");
            _manager = _managerGo.AddComponent<QuestManager>();
            TestReflection.InvokePrivate(_manager, "Awake");
            TestReflection.SetSerializedObject(_manager, "_dialogueState", _dialogueState);
            TestReflection.SetSerializedObject(_manager, "_reputationManager", _reputation);
            TestReflection.SetSerializedObject(_manager, "_playerStats", _stats);
            TestReflection.SetSerializedObject(_manager, "_playerLeveling", _leveling);
            TestReflection.SetSerializedObject(_manager, "_playerInventory", _inventory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_managerGo != null) Object.DestroyImmediate(_managerGo);
            if (_playerGo != null) Object.DestroyImmediate(_playerGo);
            if (_systemsGo != null) Object.DestroyImmediate(_systemsGo);
            foreach (var asset in _assets)
                if (asset != null) Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        private T CreateAsset<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _assets.Add(asset);
            return asset;
        }

        private QuestDataSO CreateQuest(string id, string title = null)
        {
            var quest = CreateAsset<QuestDataSO>(id);
            quest.QuestId = id;
            quest.Title = title ?? id;
            quest.Outcomes = new List<QuestOutcomeDefinition>();
            return quest;
        }

        private QuestDataSO CreateSingleStageQuest(string id, params QuestObjective[] objectives)
        {
            var quest = CreateQuest(id);
            var stage = new QuestStage { StageId = "stage_1", Title = "Этап 1" };
            stage.Objectives.AddRange(objectives);
            quest.Stages = new List<QuestStage> { stage };
            return quest;
        }

        private void ConfigureCatalog(params QuestDataSO[] quests)
        {
            var catalog = CreateAsset<QuestCatalogSO>("QuestCatalog_" + _assets.Count);
            TestReflection.SetSerializedList(catalog, "quests", quests);
            catalog.RebuildCache();
            TestReflection.SetSerializedObject(_manager, "_questCatalog", catalog);
        }

        [Test]
        public void StartQuest_WithoutPrerequisite_FailsAndLogsWarning()
        {
            var first = CreateQuest("first");
            var second = CreateQuest("second", "Второй");
            second.Prerequisites = new List<QuestDataSO> { first };
            ConfigureCatalog(first, second);
            LogAssert.Expect(LogType.Warning, "[Quest] Нельзя взять квест 'Второй': не выполнены предпосылки.");

            bool started = _manager.StartQuest(second);

            Assert.IsFalse(started, "Квест с невыполненной предпосылкой не должен стартовать.");
            Assert.IsFalse(_manager.IsQuestActive(second), "Квест не должен оказаться в активных.");
        }

        [Test]
        public void StartQuest_WhenPrerequisiteCompleted_Succeeds()
        {
            var first = CreateSingleStageQuest("first",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "first_done", RequiredAmount = 1 });
            first.AutoCompleteOnFinalStage = true;
            first.DefaultOutcomeId = "done";
            first.Outcomes.Add(new QuestOutcomeDefinition { OutcomeId = "done", Title = "Готово" });

            var second = CreateQuest("second");
            second.Prerequisites = new List<QuestDataSO> { first };
            ConfigureCatalog(first, second);

            _manager.StartQuest(first);
            _manager.ReportEvent("first_done");
            Assert.IsTrue(_manager.IsQuestCompleted(first), "Первый квест должен завершиться автоматически.");

            bool started = _manager.StartQuest(second);

            Assert.IsTrue(started, "После выполнения предпосылки квест должен стартовать.");
            Assert.IsTrue(_manager.IsQuestActive(second), "Второй квест должен стать активным.");
        }

        [Test]
        public void Stages_WhenStageComplete_AdvancesAndFinalStageCompletesWithOutcome()
        {
            var quest = CreateQuest("multi_stage");
            var stage1 = new QuestStage { StageId = "s1", Title = "Первый" };
            stage1.Objectives.Add(new QuestObjective { Type = ObjectiveType.Custom, TargetId = "event_1" });
            var stage2 = new QuestStage { StageId = "s2", Title = "Второй" };
            stage2.Objectives.Add(new QuestObjective { Type = ObjectiveType.Custom, TargetId = "event_2" });
            quest.Stages = new List<QuestStage> { stage1, stage2 };
            quest.AutoCompleteOnFinalStage = true;
            quest.DefaultOutcomeId = "saved";
            quest.Outcomes.Add(new QuestOutcomeDefinition { OutcomeId = "saved", Title = "Спасён" });
            ConfigureCatalog(quest);

            _manager.StartQuest(quest);
            Assert.AreEqual(0, _manager.ActiveQuests[0].CurrentStageIndex, "Квест должен начаться с первого этапа.");

            _manager.ReportEvent("event_1");
            Assert.AreEqual(1, _manager.ActiveQuests[0].CurrentStageIndex, "После первого события должен начаться второй этап.");
            Assert.AreEqual(0, _manager.ActiveQuests[0].Progress[0], "Прогресс нового этапа должен начаться с нуля.");
            Assert.IsTrue(_manager.IsQuestActive(quest), "До выполнения последнего этапа квест остаётся активным.");

            _manager.ReportEvent("event_2");
            Assert.IsTrue(_manager.IsQuestCompleted(quest), "После последнего этапа квест должен завершиться автоматически.");
            Assert.AreEqual("saved", _manager.GetQuestOutcome(quest), "Должен сохраниться исход по умолчанию.");
        }

        [Test]
        public void ReportTalk_OnlyCompletesMatchingTopic()
        {
            var quest = CreateSingleStageQuest("talk_quest",
                new QuestObjective
                {
                    Type = ObjectiveType.TalkToNPC,
                    TargetId = "elder",
                    TopicId = "missing_healer",
                    RequiredAmount = 1
                });
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);

            _manager.ReportTalk("elder", "other_topic");
            Assert.IsFalse(_manager.IsQuestReadyToTurnIn(quest), "Разговор на другую тему не должен закрывать цель.");

            _manager.ReportTalk("elder", "missing_healer");
            Assert.IsTrue(_manager.IsQuestReadyToTurnIn(quest), "Разговор на нужную тему должен закрыть цель.");
        }

        [Test]
        public void StartQuest_AfterTalkAlreadyHappened_CompletesRetroactively()
        {
            var quest = CreateSingleStageQuest("talk_quest",
                new QuestObjective
                {
                    Type = ObjectiveType.TalkToNPC,
                    TargetId = "elder",
                    TopicId = "missing_healer",
                    RequiredAmount = 1
                });
            ConfigureCatalog(quest);
            _manager.ReportTalk("elder", "missing_healer");

            _manager.StartQuest(quest);

            Assert.IsTrue(_manager.IsQuestReadyToTurnIn(quest), "Уже состоявшийся разговор должен засчитаться при старте квеста.");
        }

        [Test]
        public void StartQuest_CollectItem_SyncsExistingInventory()
        {
            var quest = CreateSingleStageQuest("collect_quest",
                new QuestObjective { Type = ObjectiveType.CollectItem, TargetId = "gold", RequiredAmount = 3 });
            ConfigureCatalog(quest);
            _inventory.AddItem(_gold, 3);

            _manager.StartQuest(quest);

            Assert.AreEqual(3, _manager.ActiveQuests[0].Progress[0], "Уже лежащие в инвентаре предметы должны засчитаться.");
            Assert.IsTrue(_manager.IsQuestReadyToTurnIn(quest), "Квест на сбор должен сразу стать готовым к сдаче.");
        }

        [Test]
        public void ReportLocationAndInteract_AdvanceMatchingObjectives()
        {
            var quest = CreateSingleStageQuest("explore_quest",
                new QuestObjective { Type = ObjectiveType.ReachLocation, TargetId = "sacred_grove", RequiredAmount = 1 },
                new QuestObjective { Type = ObjectiveType.Interact, TargetId = "grove_altar", RequiredAmount = 1 });
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);

            _manager.ReportLocation("sacred_grove");
            Assert.AreEqual(1, _manager.ActiveQuests[0].Progress[0], "Посещение локации должно закрыть цель.");
            Assert.IsFalse(_manager.IsQuestReadyToTurnIn(quest), "Вторая цель ещё не выполнена.");

            _manager.ReportInteract("grove_altar");
            Assert.IsTrue(_manager.IsQuestReadyToTurnIn(quest), "Взаимодействие с объектом должно закрыть вторую цель.");
        }

        [Test]
        public void ReportEvent_SetsFlagAndAdvancesCustomObjective()
        {
            var quest = CreateSingleStageQuest("event_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "sheep_clue_found", RequiredAmount = 1 });
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);

            _manager.ReportEvent("sheep_clue_found");

            Assert.IsTrue(_manager.IsQuestReadyToTurnIn(quest), "Событие должно закрыть Custom-цель.");
            Assert.IsTrue(_dialogueState.GetFlag("sheep_clue_found"), "Событие должно установить одноимённый флаг.");
        }

        [Test]
        public void SyncFromFlags_CompletesCustomObjectiveSetDirectly()
        {
            var quest = CreateSingleStageQuest("flag_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "healer_returned", RequiredAmount = 1 });
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);
            _dialogueState.SetFlag("healer_returned", true);

            _manager.SyncFromFlags();

            Assert.IsTrue(_manager.IsQuestReadyToTurnIn(quest), "SyncFromFlags должен закрыть цель по установленному флагу.");
        }

        [Test]
        public void CompleteQuest_AlternativeOutcome_RecordsOutcome()
        {
            var quest = CreateSingleStageQuest("main_like",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "child_healed", RequiredAmount = 1 });
            quest.Outcomes.Add(new QuestOutcomeDefinition { OutcomeId = "healer_saved", Title = "Знахарь спасён" });
            quest.Outcomes.Add(new QuestOutcomeDefinition { OutcomeId = "gnida_side", Title = "Путь Гниды" });
            quest.DefaultOutcomeId = "healer_saved";
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);

            bool completed = _manager.CompleteQuest(quest, "gnida_side");

            Assert.IsTrue(completed, "CompleteQuest с альтернативным исходом должен сработать.");
            Assert.IsTrue(_manager.IsQuestCompleted(quest), "Квест должен стать завершённым.");
            Assert.IsFalse(_manager.IsQuestActive(quest), "Квест не должен оставаться активным.");
            Assert.AreEqual("gnida_side", _manager.GetQuestOutcome(quest), "Исход должен сохраниться в истории.");
        }

        [Test]
        public void Rewards_ConditionalFlags_ControlGrantedRewards()
        {
            var quest = CreateSingleStageQuest("reward_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "done", RequiredAmount = 1 });
            quest.Rewards = new List<QuestReward>
            {
                new QuestReward { Type = QuestRewardType.Xp, Amount = 25 },
                new QuestReward { Type = QuestRewardType.Item, Item = _gold, Amount = 4 },
                new QuestReward
                {
                    Type = QuestRewardType.Item, Item = _shield, Amount = 1,
                    ForbiddenFlag = "hunter_dead"
                }
            };
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);
            _dialogueState.SetFlag("hunter_dead", true);

            _manager.CompleteQuest(quest);

            Assert.AreEqual(25, _leveling.CurrentXp, "XP-награда должна выдаваться.");
            Assert.AreEqual(1, _inventory.Slots.Count, "Щит не должен выдаваться при запрещающем флаге.");
            Assert.AreEqual("gold", _inventory.Slots[0].Item.ItemId, "Должно выдаться только золото.");
            Assert.AreEqual(4, _inventory.Slots[0].Amount, "Количество золота должно совпасть.");
        }

        [Test]
        public void Rewards_PermanentStat_AddsFlatModifier()
        {
            var quest = CreateSingleStageQuest("stat_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "done", RequiredAmount = 1 });
            quest.Rewards = new List<QuestReward>
            {
                new QuestReward { Type = QuestRewardType.PermanentStat, TargetId = "HealthMax", Amount = 2 }
            };
            ConfigureCatalog(quest);
            float before = _stats.GetStat(StatType.HealthMax);
            _manager.StartQuest(quest);

            _manager.CompleteQuest(quest);

            Assert.AreEqual(before + 2f, _stats.GetStat(StatType.HealthMax), 0.001f,
                "PermanentStat-награда должна добавить постоянный модификатор.");
        }

        [Test]
        public void FailQuest_MovesToFailedAndBlocksRestart()
        {
            var quest = CreateSingleStageQuest("fail_me",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "never", RequiredAmount = 1 });
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);

            bool failed = _manager.FailQuest(quest);

            Assert.IsTrue(failed, "FailQuest должен сработать для активного квеста.");
            Assert.IsTrue(_manager.IsQuestFailed(quest), "Квест должен попасть в проваленные.");
            Assert.IsFalse(_manager.IsQuestActive(quest), "Проваленный квест не должен оставаться активным.");
            Assert.AreEqual(4, _manager.GetQuestStateCode(quest), "Код состояния для провала должен быть 4.");
            LogAssert.Expect(LogType.Warning, "[Quest] Квест 'fail_me' уже провален.");
            Assert.IsFalse(_manager.StartQuest(quest), "Проваленный квест нельзя взять повторно.");
        }

        [Test]
        public void AbandonQuest_MovesToAbandonedAndBlocksRestart()
        {
            var quest = CreateSingleStageQuest("abandon_me",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "never", RequiredAmount = 1 });
            ConfigureCatalog(quest);
            _manager.StartQuest(quest);

            bool abandoned = _manager.AbandonQuest(quest);

            Assert.IsTrue(abandoned, "AbandonQuest должен сработать для активного квеста.");
            Assert.IsTrue(_manager.IsQuestAbandoned(quest), "Квест должен попасть в отменённые.");
            Assert.AreEqual(5, _manager.GetQuestStateCode(quest), "Код состояния для отмены должен быть 5.");
            LogAssert.Expect(LogType.Warning, "[Quest] Квест 'abandon_me' уже отменён.");
            Assert.IsFalse(_manager.StartQuest(quest), "Отменённый квест нельзя взять повторно.");
        }

        [Test]
        public void CaptureState_RestoresStagesOutcomesAndHistory()
        {
            var activeQuest = CreateQuest("active_stage_quest");
            var s1 = new QuestStage { StageId = "s1", Title = "Первый" };
            s1.Objectives.Add(new QuestObjective { Type = ObjectiveType.Custom, TargetId = "e1" });
            var s2 = new QuestStage { StageId = "s2", Title = "Второй" };
            s2.Objectives.Add(new QuestObjective { Type = ObjectiveType.CollectItem, TargetId = "gold", RequiredAmount = 2 });
            activeQuest.Stages = new List<QuestStage> { s1, s2 };

            var completedQuest = CreateSingleStageQuest("completed_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "c", RequiredAmount = 1 });
            completedQuest.Outcomes.Add(new QuestOutcomeDefinition { OutcomeId = "good", Title = "Хорошо" });

            var failedQuest = CreateSingleStageQuest("failed_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "f", RequiredAmount = 1 });

            var abandonedQuest = CreateSingleStageQuest("abandoned_quest",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "a", RequiredAmount = 1 });

            ConfigureCatalog(activeQuest, completedQuest, failedQuest, abandonedQuest);

            _manager.StartQuest(activeQuest);
            _manager.ReportEvent("e1");
            _inventory.AddItem(_gold, 1);
            _manager.StartQuest(completedQuest);
            _manager.CompleteQuest(completedQuest, "good");
            _manager.StartQuest(failedQuest);
            _manager.FailQuest(failedQuest);
            _manager.StartQuest(abandonedQuest);
            _manager.AbandonQuest(abandonedQuest);
            string saved = _manager.CaptureState();

            Object.DestroyImmediate(_managerGo);
            _managerGo = new GameObject("QuestCoreManagerRestore");
            _manager = _managerGo.AddComponent<QuestManager>();
            TestReflection.InvokePrivate(_manager, "Awake");
            TestReflection.SetSerializedObject(_manager, "_dialogueState", _dialogueState);
            TestReflection.SetSerializedObject(_manager, "_reputationManager", _reputation);
            TestReflection.SetSerializedObject(_manager, "_playerStats", _stats);
            TestReflection.SetSerializedObject(_manager, "_playerLeveling", _leveling);
            TestReflection.SetSerializedObject(_manager, "_playerInventory", _inventory);
            ConfigureCatalog(activeQuest, completedQuest, failedQuest, abandonedQuest);

            _manager.RestoreState(saved);

            Assert.IsTrue(_manager.IsQuestActive(activeQuest), "Активный квест должен восстановиться.");
            Assert.AreEqual(1, _manager.ActiveQuests[0].CurrentStageIndex, "Этап квеста должен восстановиться.");
            Assert.AreEqual(1, _manager.ActiveQuests[0].Progress[0], "Прогресс текущего этапа должен восстановиться.");
            Assert.IsTrue(_manager.IsQuestCompleted(completedQuest), "Завершённый квест должен восстановиться.");
            Assert.AreEqual("good", _manager.GetQuestOutcome(completedQuest), "Исход завершённого квеста должен восстановиться.");
            Assert.IsTrue(_manager.IsQuestFailed(failedQuest), "Проваленный квест должен восстановиться.");
            Assert.IsTrue(_manager.IsQuestAbandoned(abandonedQuest), "Отменённый квест должен восстановиться.");
        }

        [Test]
        public void RestoreState_LegacyV1_RestoresActiveAndCompleted()
        {
            var done = CreateQuest("old_done");
            var active = CreateSingleStageQuest("old_active",
                new QuestObjective { Type = ObjectiveType.Custom, TargetId = "x", RequiredAmount = 1 });
            ConfigureCatalog(done, active);
            const string legacyJson =
                "{\"Version\":1,\"ActiveQuests\":[{\"QuestId\":\"old_active\",\"Progress\":[0],\"IsReadyToTurnIn\":false}],\"CompletedQuestIds\":[\"old_done\"]}";

            _manager.RestoreState(legacyJson);

            Assert.IsTrue(_manager.IsQuestCompleted(done), "Старый сейв с CompletedQuestIds должен читаться.");
            Assert.IsTrue(_manager.IsQuestActive(active), "Старый сейв с активным квестом должен читаться.");
            Assert.AreEqual(0, _manager.ActiveQuests[0].CurrentStageIndex, "Этап старого сейва считается нулевым.");
        }
    }
}
